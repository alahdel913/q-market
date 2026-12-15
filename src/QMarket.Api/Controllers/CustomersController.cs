using QMarket.Api.Services;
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
public class CustomersController : ControllerBase
{
    private readonly AppDbContext _db;

    public CustomersController(AppDbContext db) => _db = db;

    [HttpGet]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.CustomersManage)]
    public async Task<ActionResult<List<CustomerDto>>> GetAll([FromQuery] string? q)
    {
        var query = _db.Customers.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(c => c.Name.Contains(q) || c.Phone.Contains(q));
        var customers = await query.OrderBy(c => c.Name).ToListAsync();
        var balances = await GetBalances("Customer");
        return customers.Select(c => new CustomerDto(c.Id, c.Name, c.Phone, c.Address,
            c.Latitude, c.Longitude, c.IsActive, balances.GetValueOrDefault(c.Id, 0m))).ToList();
    }

    [HttpPost]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.CustomersManage)]
    public async Task<ActionResult<CustomerDto>> AddCustomer(CustomerRequest req)
    {
        var newPhone = PhoneRules.NormalizeToLocal(req.Phone);
        if (newPhone is null) return BadRequest(new ApiError(PhoneRules.InvalidMessage));
        var createCandidates = PhoneRules.Candidates(newPhone);
        if (await _db.Customers.AnyAsync(c => createCandidates.Contains(c.Phone)))
            return Conflict(new ApiError("رقم الجوال مسجل لعميل آخر"));
        var c = new Customer
        {
            Name = req.Name.Trim(), Phone = newPhone, Address = req.Address,
            Latitude = req.Latitude, Longitude = req.Longitude,
            IsActive = req.IsActive, CreatedAt = DateTime.UtcNow
        };
        _db.Customers.Add(c);
        await _db.SaveChangesAsync();
        return new CustomerDto(c.Id, c.Name, c.Phone, c.Address, c.Latitude, c.Longitude, c.IsActive, 0m);
    }

    [HttpPut("{id:int}")]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.CustomersManage)]
    public async Task<ActionResult<CustomerDto>> UpdateCustomer(int id, CustomerRequest req)
    {
        var c = await _db.Customers.FindAsync(id);
        if (c is null) return NotFound(new ApiError("العميل غير موجود"));
        var editPhone = PhoneRules.NormalizeToLocal(req.Phone);
        if (editPhone is null) return BadRequest(new ApiError(PhoneRules.InvalidMessage));
        var editCandidates = PhoneRules.Candidates(editPhone);
        if (await _db.Customers.AnyAsync(x => editCandidates.Contains(x.Phone) && x.Id != id))
            return Conflict(new ApiError("رقم الجوال مسجل لعميل آخر"));
        c.Name = req.Name.Trim(); c.Phone = editPhone; c.Address = req.Address;
        c.Latitude = req.Latitude; c.Longitude = req.Longitude; c.IsActive = req.IsActive;
        await _db.SaveChangesAsync();
        var balances = await GetBalances("Customer");
        return new CustomerDto(c.Id, c.Name, c.Phone, c.Address, c.Latitude, c.Longitude, c.IsActive,
            balances.GetValueOrDefault(c.Id, 0m));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteCustomer(int id)
    {
        var c = await _db.Customers.FindAsync(id);
        if (c is null) return NotFound(new ApiError("العميل غير موجود"));
        c.IsActive = false;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    // GET: api/customers/me/statement — كشف حساب الزبون الحالي بنفسه (للموقع والتطبيق)
    [HttpGet("me/statement")]
    [Authorize(Roles = "Customer")]
    public async Task<ActionResult<StatementResponse>> GetMyStatement()
    {
        var claim = User.FindFirst("CustomerId")?.Value;
        if (!int.TryParse(claim, out var id)) return Unauthorized(new ApiError("حساب الزبون غير معروف"));
        return await GetStatement(id);
    }

    // GET: api/customers/me/orders — طلبات الزبون الحالي
    [HttpGet("me/orders")]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> GetMyOrders()
    {
        var claim = User.FindFirst("CustomerId")?.Value;
        if (!int.TryParse(claim, out var id)) return Unauthorized(new ApiError("حساب الزبون غير معروف"));
        var orders = await _db.Orders.Include(o => o.Details)
            .Where(o => o.CustomerId == id)
            .OrderByDescending(o => o.OrderDate)
            .Take(100)
            .ToListAsync();
        return Ok(orders.Select(o => new
        {
            o.Id, o.OrderGuid, o.OrderDate, o.Status, o.SubTotal, o.DeliveryPrice, o.Total,
            o.PaymentMethod, o.FulfillmentType, o.Address,
            Details = o.Details.Select(d => new { d.ProductId, d.ProductName, d.UnitPrice, d.Quantity, d.Total })
        }));
    }

    // GET: api/customers/{id}/statement — كشف حساب: الحركات + الإجماليات + المتبقي
    [HttpGet("{id:int}/statement")]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.CustomersManage)]
    public async Task<ActionResult<StatementResponse>> GetStatement(int id)
    {
        var c = await _db.Customers.FindAsync(id);
        if (c is null) return NotFound(new ApiError("العميل غير موجود"));

        var lines = new List<StatementLine>();

        // كشف الحساب يخص المبيعات الآجلة فقط؛ المبيعات النقدية مسددة فوراً
        var sales = await _db.Sales.Include(s => s.Details)
            .Where(s => s.CustomerId == id && s.PaymentMethod == "Credit")
            .OrderBy(s => s.SaleDate).ToListAsync();
        foreach (var sale in sales)
        {
            var desc = string.Join("، ", sale.Details.Select(d => $"{d.ProductName} ×{d.Quantity}"));
            lines.Add(new StatementLine(sale.SaleDate, "فاتورة آجلة", $"فاتورة رقم {sale.Id}: {desc}", sale.Total, 0m));
        }

        var payments = await _db.Payments
            .Where(p => p.PartyType == "Customer" && p.PartyId == id)
            .OrderBy(p => p.PaymentDate).ToListAsync();
        lines.AddRange(payments.Select(p => new StatementLine(p.PaymentDate, "سداد",
            p.PaymentMethod + (string.IsNullOrEmpty(p.Notes) ? "" : $" - {p.Notes}"), 0m, p.Amount)));

        lines = lines.OrderBy(l => l.Date).ToList();
        var totalDebit = lines.Sum(l => l.Debit);
        var totalCredit = lines.Sum(l => l.Credit);
        return new StatementResponse(c.Id, c.Name, c.Phone, lines, totalDebit, totalCredit, totalDebit - totalCredit);
    }

    // POST: api/customers/{id}/pay — سداد دفعة من العميل
    [HttpPost("{id:int}/pay")]
    [Authorize]
    [RequirePermission(QMarket.Api.Services.Permissions.CustomersPay)]
    public async Task<IActionResult> PayDebt(int id, PayDebtRequest req)
    {
        var c = await _db.Customers.FindAsync(id);
        if (c is null) return NotFound(new ApiError("العميل غير موجود"));
        if (req.Amount <= 0) return BadRequest(new ApiError("المبلغ يجب أن يكون أكبر من صفر"));

        var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        int? userId = int.TryParse(userIdClaim, out var uid) ? uid : null;

        _db.Payments.Add(new Payment
        {
            PartyType = "Customer", PartyId = id, Amount = req.Amount,
            PaymentMethod = req.PaymentMethod, Notes = req.Notes,
            PaymentDate = DateTime.UtcNow, CreatedByUserId = userId, CreatedAt = DateTime.UtcNow
        });
        _db.Debts.Add(new Debt
        {
            PartyType = "Customer", PartyId = id, ReferenceType = "Payment",
            ReferenceId = 0, DebitAmount = 0, CreditAmount = req.Amount, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { message = "تم تسجيل السداد" });
    }

    private async Task<Dictionary<int, decimal>> GetBalances(string partyType)
    {
        var rows = await _db.Debts.Where(d => d.PartyType == partyType)
            .Select(d => new { d.PartyId, d.DebitAmount, d.CreditAmount })
            .ToListAsync();
        return rows.GroupBy(r => r.PartyId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.DebitAmount - r.CreditAmount));
    }
}
