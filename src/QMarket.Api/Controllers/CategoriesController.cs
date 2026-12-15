using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;
using QMarket.Api.Models;
using QMarket.Api.Security;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoriesController : ControllerBase
{
    private readonly AppDbContext _db;

    public CategoriesController(AppDbContext db) => _db = db;

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<List<CategoryDto>>> GetAll()
    {
        return await _db.Categories
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.IsActive, c.Products.Count(p => p.IsActive)))
            .ToListAsync();
    }

    [HttpGet("all")]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.ProductsView)]
    public async Task<ActionResult<List<CategoryDto>>> GetAllIncludingInactive()
    {
        return await _db.Categories
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.IsActive, c.Products.Count(p => p.IsActive)))
            .ToListAsync();
    }

    [HttpPost]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.CategoriesManage)]
    public async Task<ActionResult<CategoryDto>> Create(CategoryRequest req)
    {
        var cat = new Category { Name = req.Name.Trim(), IsActive = req.IsActive, CreatedAt = DateTime.UtcNow };
        _db.Categories.Add(cat);
        await _db.SaveChangesAsync();
        return new CategoryDto(cat.Id, cat.Name, cat.IsActive, 0);
    }

    [HttpPut("{id:int}")]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.CategoriesManage)]
    public async Task<ActionResult<CategoryDto>> Update(int id, CategoryRequest req)
    {
        var cat = await _db.Categories.FindAsync(id);
        if (cat is null) return NotFound(new ApiError("الفئة غير موجودة"));
        cat.Name = req.Name.Trim();
        cat.IsActive = req.IsActive;
        await _db.SaveChangesAsync();
        var count = await _db.Products.CountAsync(p => p.CategoryId == id && p.IsActive);
        return new CategoryDto(cat.Id, cat.Name, cat.IsActive, count);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var cat = await _db.Categories.FindAsync(id);
        if (cat is null) return NotFound(new ApiError("الفئة غير موجودة"));
        if (await _db.Products.AnyAsync(p => p.CategoryId == id && p.IsActive))
            return Conflict(new ApiError("لا يمكن حذف فئة تحتوي منتجات فعّالة"));
        cat.IsActive = false;
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
