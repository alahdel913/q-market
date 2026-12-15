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
[Authorize]
[RequirePermission(QMarket.Api.Services.Permissions.ExpensesManage)]
public class ExpensesController : ControllerBase
{
    private readonly AppDbContext _db;

    public ExpensesController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<ExpenseDto>>> GetAll([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var query = _db.Expenses.AsQueryable();
        if (from.HasValue) query = query.Where(e => e.ExpenseDate >= from.Value);
        if (to.HasValue) query = query.Where(e => e.ExpenseDate < to.Value.AddDays(1));
        return await query.OrderByDescending(e => e.ExpenseDate).Take(500)
            .Select(e => new ExpenseDto(e.Id, e.Title, e.Amount, e.ExpenseDate, e.Notes))
            .ToListAsync();
    }

    [HttpPost]
    public async Task<ActionResult<ExpenseDto>> Create(ExpenseRequest req)
    {
        if (req.Amount < 0) return BadRequest(new ApiError("المبلغ غير صالح"));
        var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        int? userId = int.TryParse(userIdClaim, out var uid) ? uid : null;

        var e = new Expense
        {
            Title = req.Title.Trim(), Amount = req.Amount, ExpenseDate = req.ExpenseDate,
            Notes = req.Notes, CreatedByUserId = userId, CreatedAt = DateTime.UtcNow
        };
        _db.Expenses.Add(e);
        await _db.SaveChangesAsync();
        return new ExpenseDto(e.Id, e.Title, e.Amount, e.ExpenseDate, e.Notes);
    }

    [HttpPut("{id:long}")]
    public async Task<ActionResult<ExpenseDto>> Update(long id, ExpenseRequest req)
    {
        var e = await _db.Expenses.FindAsync(id);
        if (e is null) return NotFound(new ApiError("المصروف غير موجود"));
        e.Title = req.Title.Trim(); e.Amount = req.Amount; e.ExpenseDate = req.ExpenseDate; e.Notes = req.Notes;
        await _db.SaveChangesAsync();
        return new ExpenseDto(e.Id, e.Title, e.Amount, e.ExpenseDate, e.Notes);
    }

    [HttpDelete("{id:long}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(long id)
    {
        var e = await _db.Expenses.FindAsync(id);
        if (e is null) return NotFound(new ApiError("المصروف غير موجود"));
        _db.Expenses.Remove(e);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
