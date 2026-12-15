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
[RequirePermission(QMarket.Api.Services.Permissions.SuppliersManage)]
public class SuppliersController : ControllerBase
{
    private readonly AppDbContext _db;

    public SuppliersController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<SupplierDto>>> GetAll([FromQuery] string? q)
    {
        var query = _db.Suppliers.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(s => s.Name.Contains(q) || (s.Phone != null && s.Phone.Contains(q)));
        var suppliers = await query.OrderBy(s => s.Name).ToListAsync();
        var debtRows = await _db.Debts.Where(d => d.PartyType == "Supplier")
            .Select(d => new { d.PartyId, d.DebitAmount, d.CreditAmount })
            .ToListAsync();
        var balances = debtRows.GroupBy(r => r.PartyId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.DebitAmount - r.CreditAmount));
        return suppliers.Select(s => new SupplierDto(s.Id, s.Name, s.Phone, s.Address, s.IsActive,
            balances.GetValueOrDefault(s.Id, 0m))).ToList();
    }

    [HttpPost]
    public async Task<ActionResult<SupplierDto>> Create(SupplierRequest req)
    {
        var s = new Supplier { Name = req.Name.Trim(), Phone = req.Phone, Address = req.Address, IsActive = req.IsActive, CreatedAt = DateTime.UtcNow };
        _db.Suppliers.Add(s);
        await _db.SaveChangesAsync();
        return new SupplierDto(s.Id, s.Name, s.Phone, s.Address, s.IsActive, 0m);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<SupplierDto>> Update(int id, SupplierRequest req)
    {
        var s = await _db.Suppliers.FindAsync(id);
        if (s is null) return NotFound(new ApiError("المورد غير موجود"));
        s.Name = req.Name.Trim(); s.Phone = req.Phone; s.Address = req.Address; s.IsActive = req.IsActive;
        await _db.SaveChangesAsync();
        return new SupplierDto(s.Id, s.Name, s.Phone, s.Address, s.IsActive, 0m);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var s = await _db.Suppliers.FindAsync(id);
        if (s is null) return NotFound(new ApiError("المورد غير موجود"));
        s.IsActive = false;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("{id:int}/statement")]
    public async Task<ActionResult<StatementResponse>> GetStatement(int id)
    {
        var s = await _db.Suppliers.FindAsync(id);
        if (s is null) return NotFound(new ApiError("المورد غير موجود"));

        var lines = new List<StatementLine>();
        // كشف حساب المورد يخص المشتريات الآجلة فقط؛ النقدية مسددة فوراً
        var purchases = await _db.Purchases.Include(p => p.Details)
            .Where(p => p.SupplierId == id && p.PaymentMethod == "Credit")
            .OrderBy(p => p.PurchaseDate).ToListAsync();
        foreach (var p in purchases)
        {
            var desc = string.Join("، ", p.Details.Select(d => $"{d.ProductName} ×{d.Quantity}"));
            lines.Add(new StatementLine(p.PurchaseDate, "فاتورة شراء", $"فاتورة رقم {p.Id}: {desc}", p.Total, 0m));
        }

        var payments = await _db.Payments
            .Where(p => p.PartyType == "Supplier" && p.PartyId == id)
            .OrderBy(p => p.PaymentDate).ToListAsync();
        lines.AddRange(payments.Select(p => new StatementLine(p.PaymentDate, "سداد",
            p.PaymentMethod + (string.IsNullOrEmpty(p.Notes) ? "" : $" - {p.Notes}"), 0m, p.Amount)));

        lines = lines.OrderBy(l => l.Date).ToList();
        var totalDebit = lines.Sum(l => l.Debit);
        var totalCredit = lines.Sum(l => l.Credit);
        return new StatementResponse(s.Id, s.Name, s.Phone, lines, totalDebit, totalCredit, totalDebit - totalCredit);
    }

    [HttpPost("{id:int}/pay")]
    public async Task<IActionResult> PayDebt(int id, PayDebtRequest req)
    {
        var s = await _db.Suppliers.FindAsync(id);
        if (s is null) return NotFound(new ApiError("المورد غير موجود"));
        if (req.Amount <= 0) return BadRequest(new ApiError("المبلغ يجب أن يكون أكبر من صفر"));

        var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        int? userId = int.TryParse(userIdClaim, out var uid) ? uid : null;

        _db.Payments.Add(new Payment
        {
            PartyType = "Supplier", PartyId = id, Amount = req.Amount,
            PaymentMethod = req.PaymentMethod, Notes = req.Notes,
            PaymentDate = DateTime.UtcNow, CreatedByUserId = userId, CreatedAt = DateTime.UtcNow
        });
        _db.Debts.Add(new Debt
        {
            PartyType = "Supplier", PartyId = id, ReferenceType = "Payment",
            ReferenceId = 0, DebitAmount = 0, CreditAmount = req.Amount, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { message = "تم تسجيل السداد" });
    }
}
