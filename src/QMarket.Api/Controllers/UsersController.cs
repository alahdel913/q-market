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

    public UsersController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<UserDto>>> GetAll()
    {
        return await _db.Users.Include(u => u.Role)
            .OrderBy(u => u.FullName)
            .Select(u => new UserDto(u.Id, u.FullName, u.Phone, u.Role.Name, u.Role.NameAr, u.IsActive))
            .ToListAsync();
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest req)
    {
        if (await _db.Users.AnyAsync(u => u.Phone == req.Phone))
            return Conflict(new ApiError("رقم الجوال مسجل مسبقاً"));

        var role = await _db.Roles.FirstOrDefaultAsync(r => r.Name == req.Role);
        if (role is null || role.Name == "Customer")
            return BadRequest(new ApiError("الدور غير صالح؛ الأدوار المسموحة: Admin, Cashier, Delivery"));

        var user = new User
        {
            FullName = req.FullName,
            Phone = req.Phone,
            PasswordHash = PasswordHasher.Hash(req.Password),
            RoleId = role.Id,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return new UserDto(user.Id, user.FullName, user.Phone, role.Name, role.NameAr, user.IsActive);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserDto>> Update(int id, UpdateUserRequest req)
    {
        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return NotFound(new ApiError("المستخدم غير موجود"));

        if (await _db.Users.AnyAsync(u => u.Phone == req.Phone && u.Id != id))
            return Conflict(new ApiError("رقم الجوال مسجل لمستخدم آخر"));

        var role = await _db.Roles.FirstOrDefaultAsync(r => r.Name == req.Role);
        if (role is null || role.Name == "Customer")
            return BadRequest(new ApiError("الدور غير صالح"));

        user.FullName = req.FullName;
        user.Phone = req.Phone;
        user.RoleId = role.Id;
        user.IsActive = req.IsActive;
        if (!string.IsNullOrWhiteSpace(req.NewPassword))
            user.PasswordHash = PasswordHasher.Hash(req.NewPassword);

        await _db.SaveChangesAsync();
        return new UserDto(user.Id, user.FullName, user.Phone, role.Name, role.NameAr, user.IsActive);
    }
}
