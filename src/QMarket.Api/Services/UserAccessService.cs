using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using QMarket.Api.Data;

namespace QMarket.Api.Services;

/// <summary>لقطة صلاحيات المستخدم الحية: تفعيل الحساب، نسخة الأمان، الدور، الصلاحيات.</summary>
public record UserAccess(bool Found, bool IsActive, int SecurityVersion, string Role, HashSet<string> Permissions);

/// <summary>
/// قراءة صلاحيات المستخدم مع كاش قصير (45 ثانية) — حد الإلغاء الفعلي بعد التعطيل أو تغيير الصلاحيات.
/// يُبطل الكاش فورًا عند أي تعديل على المستخدم من نفس العملية.
/// </summary>
public class UserAccessService
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(45);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMemoryCache _cache;

    public UserAccessService(IServiceScopeFactory scopeFactory, IMemoryCache cache)
    {
        _scopeFactory = scopeFactory;
        _cache = cache;
    }

    public async Task<UserAccess> GetAsync(int userId)
    {
        if (_cache.TryGetValue(userId, out UserAccess? cached) && cached is not null)
            return cached;

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.AsNoTracking().Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == userId);
        var access = user is null
            ? new UserAccess(false, false, 0, "", new HashSet<string>())
            : new UserAccess(true, user.IsActive, user.SecurityVersion, user.Role.Name,
                QMarket.Api.Services.Permissions.Parse(user.Permissions));
        _cache.Set(userId, access, CacheTtl);
        return access;
    }

    public void Invalidate(int userId) => _cache.Remove(userId);
}
