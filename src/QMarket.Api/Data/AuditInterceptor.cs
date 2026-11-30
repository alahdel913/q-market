using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using QMarket.Api.Models;

namespace QMarket.Api.Data;

/// <summary>
/// يسجل كل عملية إضافة/تعديل/حذف على الكيانات في جدول AuditLog تلقائياً.
/// </summary>
public class AuditInterceptor : SaveChangesInterceptor
{
    private readonly IHttpContextAccessor _http;
    private List<(string Action, EntityEntry Entry)> _pending = new();

    public AuditInterceptor(IHttpContextAccessor http) => _http = http;

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            foreach (var entry in eventData.Context.ChangeTracker.Entries()
                         .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                                  && e.Entity is not AuditLogEntry && e.Entity is not OtpCode))
            {
                _pending.Add((entry.State.ToString(), entry));
            }
        }
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (_pending.Count > 0 && eventData.Context is AppDbContext db)
        {
            var batch = _pending;
            _pending = new List<(string, EntityEntry)>();

            var principal = _http.HttpContext?.User;
            int? userId = null;
            if (int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var uid)) userId = uid;
            var userName = principal?.FindFirstValue(ClaimTypes.Name);

            foreach (var (action, entry) in batch)
            {
                string? entityId = null;
                var keyProp = entry.Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey());
                if (keyProp?.CurrentValue is not null) entityId = keyProp.CurrentValue.ToString();

                var details = string.Join("; ", entry.Properties
                    .Where(p => p.Metadata.Name != "PasswordHash" && (action != "Modified" || p.IsModified))
                    .Take(10)
                    .Select(p => $"{p.Metadata.Name}={Trim(p.CurrentValue)}"));

                db.AuditLog.Add(new AuditLogEntry
                {
                    UserId = userId,
                    UserName = userName,
                    Action = action,
                    Entity = entry.Entity.GetType().Name,
                    EntityId = entityId,
                    Details = details.Length > 2000 ? details[..2000] : details,
                    CreatedAt = DateTime.UtcNow
                });
            }
            await db.SaveChangesAsync(cancellationToken);
        }
        return result;
    }

    private static string? Trim(object? value)
    {
        var s = value?.ToString();
        if (s is not null && s.Length > 100) s = s[..100];
        return s;
    }
}
