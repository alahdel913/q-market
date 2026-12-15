using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;
using QMarket.Api.Models;
using QMarket.Api.Services;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserAccessService _access;

    public UsersController(AppDbContext db, UserAccessService access)
    {
        _db = db;
        _access = access;
    }

    // GET: api/users/permissions-catalog — مفاتيح الصلاحيات المتاحة لبناء شاشة الإدارة
    [HttpGet("permissions-catalog")]
    public ActionResult<string[]> PermissionsCatalog()
        => QMarket.Api.Services.Permissions.All;

    [HttpGet]
    public async Task<ActionResult<List<UserDto>>> GetAll()
    {
        var users = await _db.Users.Include(u => u.Role).OrderBy(u => u.FullName).ToListAsync();
        return users.Select(u => new UserDto(u.Id, u.FullName, u.Phone, u.Username,
            u.Role.Name, u.Role.NameAr, u.IsActive,
            QMarket.Api.Services.Permissions.Parse(u.Permissions).ToList())).ToList();
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest req)
    {
        var newPhone = PhoneRules.NormalizeToLocal(req.Phone);
        if (newPhone is null) return BadRequest(new ApiError(PhoneRules.InvalidMessage));
        var createCandidates = PhoneRules.Candidates(newPhone);
        if (await _db.Users.AnyAsync(u => createCandidates.Contains(u.Phone)))
            return Conflict(new ApiError("رقم الجوال مسجل مسبقاً"));

        var username = (req.Username ?? "").Trim();
        if (username.Length < 3)
            return BadRequest(new ApiError("اسم المستخدم مطلوب (3 أحرف على الأقل)"));
        if (await _db.Users.AnyAsync(u => u.Username != "" && u.Username.ToLower() == username.ToLower()))
            return Conflict(new ApiError("اسم المستخدم مسجل مسبقاً"));

        var role = await _db.Roles.FirstOrDefaultAsync(r => r.Name == req.Role);
        if (role is null || role.Name == "Customer")
            return BadRequest(new ApiError("الدور غير صالح؛ الأدوار المسموحة: Admin, Cashier, Delivery"));

        // بلا صلاحيات ممررة: قالب الدور الجاهز
        var perms = req.Permissions is null
            ? QMarket.Api.Services.Permissions.DefaultsForRole(role.Name)
            : QMarket.Api.Services.Permissions.Serialize(req.Permissions);

        var user = new User
        {
            FullName = req.FullName,
            Phone = newPhone,
            Username = username,
            PasswordHash = PasswordHasher.Hash(req.Password),
            RoleId = role.Id,
            Permissions = perms,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return new UserDto(user.Id, user.FullName, user.Phone, user.Username,
            role.Name, role.NameAr, user.IsActive,
            QMarket.Api.Services.Permissions.Parse(user.Permissions).ToList());
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserDto>> Update(int id, UpdateUserRequest req)
    {
        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return NotFound(new ApiError("المستخدم غير موجود"));

        var editPhone = PhoneRules.NormalizeToLocal(req.Phone);
        if (editPhone is null) return BadRequest(new ApiError(PhoneRules.InvalidMessage));
        var editCandidates = PhoneRules.Candidates(editPhone);
        if (await _db.Users.AnyAsync(u => editCandidates.Contains(u.Phone) && u.Id != id))
            return Conflict(new ApiError("رقم الجوال مسجل لمستخدم آخر"));

        var username = (req.Username ?? "").Trim();
        if (username.Length < 3)
            return BadRequest(new ApiError("اسم المستخدم مطلوب (3 أحرف على الأقل)"));
        if (await _db.Users.AnyAsync(u => u.Id != id && u.Username != "" && u.Username.ToLower() == username.ToLower()))
            return Conflict(new ApiError("اسم المستخدم مسجل لمستخدم آخر"));

        var role = await _db.Roles.FirstOrDefaultAsync(r => r.Name == req.Role);
        if (role is null || role.Name == "Customer")
            return BadRequest(new ApiError("الدور غير صالح"));

        // أي تغيير مؤثر يرفع نسخة الأمان لإسقاط الجلسات القائمة
        var bump = user.RoleId != role.Id || user.IsActive != req.IsActive
            || !string.IsNullOrWhiteSpace(req.NewPassword) || user.Username != username;
        var newPerms = req.Permissions is null
            ? user.Permissions
            : QMarket.Api.Services.Permissions.Serialize(req.Permissions);
        if (newPerms != user.Permissions) bump = true;

        user.FullName = req.FullName;
        user.Phone = editPhone;
        user.Username = username;
        user.RoleId = role.Id;
        user.IsActive = req.IsActive;
        user.Permissions = newPerms;
        if (!string.IsNullOrWhiteSpace(req.NewPassword))
            user.PasswordHash = PasswordHasher.Hash(req.NewPassword);
        if (bump) user.SecurityVersion++;

        await _db.SaveChangesAsync();
        _access.Invalidate(user.Id);
        return new UserDto(user.Id, user.FullName, user.Phone, user.Username,
            role.Name, role.NameAr, user.IsActive,
            QMarket.Api.Services.Permissions.Parse(user.Permissions).ToList());
    }
}
