using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;

using QMarket.Api.Security;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[RequirePermission(QMarket.Api.Services.Permissions.ReportsView)]
public class ReportsController : ControllerBase
{
    private readonly AppDbContext _db;

    public ReportsController(AppDbContext db) => _db = db;

    // GET: api/reports/sales — المبيعات اليومية بعد خصم المرتجعات
    [HttpGet("sales")]
    public async Task<ActionResult<ReportResponse>> Sales([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var (f, t) = Range(from, to);
        var saleRows = await _db.Sales.Where(s => s.SaleDate >= f && s.SaleDate < t)
            .Select(s => new { s.SaleDate, s.Total }).ToListAsync();
        var sales = saleRows.GroupBy(s => s.SaleDate.Date)
            .Select(g => new { Date = g.Key, Count = g.Count(), Amount = g.Sum(s => s.Total) })
            .ToList();
        var returnRows = await _db.Returns.Where(r => r.ReturnDate >= f && r.ReturnDate < t)
            .Select(r => new { r.ReturnDate, r.Total }).ToListAsync();
        var returns = returnRows.GroupBy(r => r.ReturnDate.Date)
            .Select(g => new { Date = g.Key, Count = g.Count(), Amount = g.Sum(r => r.Total) })
            .ToList();

        var dates = sales.Select(s => s.Date).Union(returns.Select(r => r.Date)).OrderBy(d => d);
        var rows = dates.Select(d =>
        {
            var s = sales.FirstOrDefault(x => x.Date == d);
            var r = returns.FirstOrDefault(x => x.Date == d);
            var net = (s?.Amount ?? 0m) - (r?.Amount ?? 0m);
            var label = $"{d:yyyy-MM-dd} (مرتجع: {(r?.Amount ?? 0m):0.##})";
            return new ReportRow(label, (s?.Count ?? 0) + (r?.Count ?? 0), net);
        }).ToList();

        return new ReportResponse("تقرير المبيعات (صافي بعد المرتجعات)", rows, rows.Sum(r => r.Amount));
    }

    // GET: api/reports/purchases
    [HttpGet("purchases")]
    [RequirePermission(QMarket.Api.Services.Permissions.ReportsProfits)]
    public async Task<ActionResult<ReportResponse>> Purchases([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var (f, t) = Range(from, to);
        var purchaseRows = await _db.Purchases.Where(p => p.PurchaseDate >= f && p.PurchaseDate < t)
            .Select(p => new { p.PurchaseDate, p.Total }).ToListAsync();
        var rows = purchaseRows.GroupBy(p => p.PurchaseDate.Date)
            .Select(g => new ReportRow(g.Key.ToString("yyyy-MM-dd"), g.Count(), g.Sum(p => p.Total)))
            .OrderBy(r => r.Label).ToList();
        return new ReportResponse("تقرير المشتريات", rows, rows.Sum(r => r.Amount));
    }

    // GET: api/reports/expenses
    [HttpGet("expenses")]
    public async Task<ActionResult<ReportResponse>> Expenses([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var (f, t) = Range(from, to);
        var expenseRows = await _db.Expenses.Where(e => e.ExpenseDate >= f && e.ExpenseDate < t)
            .Select(e => new { e.ExpenseDate, e.Amount }).ToListAsync();
        var rows = expenseRows.GroupBy(e => e.ExpenseDate.Date)
            .Select(g => new ReportRow(g.Key.ToString("yyyy-MM-dd"), g.Count(), g.Sum(e => e.Amount)))
            .OrderBy(r => r.Label).ToList();
        return new ReportResponse("تقرير المصروفات", rows, rows.Sum(r => r.Amount));
    }

    // GET: api/reports/profits — مجمل الربح بعد خصم ربح المرتجعات، وصافي الربح بعد المصروفات
    [HttpGet("profits")]
    [RequirePermission(QMarket.Api.Services.Permissions.ReportsProfits)]
    public async Task<ActionResult<ProfitReport>> Profits([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var (f, t) = Range(from, to);

        var salesTotal = (await _db.Sales.Where(s => s.SaleDate >= f && s.SaleDate < t).Select(s => s.Total).ToListAsync()).Sum();
        var returnsTotal = (await _db.Returns.Where(r => r.ReturnDate >= f && r.ReturnDate < t).Select(r => r.Total).ToListAsync()).Sum();
        var cogs = (await _db.SaleDetails.Where(d => d.Sale.SaleDate >= f && d.Sale.SaleDate < t)
            .Select(d => d.PurchasePrice * d.Quantity).ToListAsync()).Sum();
        var returnedCogs = (await _db.ReturnDetails.Where(d => d.Return.ReturnDate >= f && d.Return.ReturnDate < t)
            .Select(d => d.PurchasePrice * d.Quantity).ToListAsync()).Sum();
        var expensesTotal = (await _db.Expenses.Where(e => e.ExpenseDate >= f && e.ExpenseDate < t)
            .Select(e => e.Amount).ToListAsync()).Sum();

        var netCogs = cogs - returnedCogs;
        var netSales = salesTotal - returnsTotal;
        var gross = netSales - netCogs;
        return new ProfitReport(salesTotal, returnsTotal, netCogs, gross, expensesTotal, gross - expensesTotal);
    }

    // GET: api/reports/top-products — أفضل 10 منتجات مبيعاً
    [HttpGet("top-products")]
    public Task<ActionResult<List<ProductPerformanceRow>>> Top10Products([FromQuery] DateTime? from, [FromQuery] DateTime? to) =>
        ProductPerformance(from, to, descending: true);

    // GET: api/reports/worst-products — أسوأ 10 منتجات مبيعاً
    [HttpGet("worst-products")]
    public Task<ActionResult<List<ProductPerformanceRow>>> Worst10Products([FromQuery] DateTime? from, [FromQuery] DateTime? to) =>
        ProductPerformance(from, to, descending: false);

    private async Task<ActionResult<List<ProductPerformanceRow>>> ProductPerformance(DateTime? from, DateTime? to, bool descending)
    {
        var (f, t) = Range(from, to);
        var detailRows = await _db.SaleDetails
            .Where(d => d.Sale.SaleDate >= f && d.Sale.SaleDate < t)
            .Select(d => new { d.ProductId, d.ProductName, d.Quantity, d.Total })
            .ToListAsync();
        var rows = detailRows
            .GroupBy(d => new { d.ProductId, d.ProductName })
            .Select(g => new ProductPerformanceRow(g.Key.ProductId, g.Key.ProductName,
                g.Sum(d => d.Quantity), g.Sum(d => d.Total)))
            .ToList();
        rows = descending
            ? rows.OrderByDescending(r => r.QuantitySold).Take(10).ToList()
            : rows.OrderBy(r => r.QuantitySold).Take(10).ToList();
        return rows;
    }

    private static (DateTime From, DateTime To) Range(DateTime? from, DateTime? to)
    {
        var f = from?.Date ?? DateTime.UtcNow.Date.AddDays(-30);
        var t = (to?.Date ?? DateTime.UtcNow.Date).AddDays(1);
        return (f, t);
    }
}
