using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;
using QMarket.Api.Models;

namespace QMarket.Api.Controllers;

/// <summary>
/// حسابات التحصيل: محافظ المتجر الإلكترونية وحساباته البنكية.
/// العرض للزبائن عند الدفع (الفعّالة فقط)، والإدارة للمدير وحده من تطبيق سطح المكتب.
/// </summary>
[ApiController]
[Route("api/payments")]
public class PaymentsController : ControllerBase
{
    private static readonly string[] ValidKinds = { "Wallet", "Bank" };

    private readonly AppDbContext _db;

    public PaymentsController(AppDbContext db) => _db = db;

    private static CollectionAccountDto ToDto(CollectionAccount a) =>
        new(a.Id, a.Kind, a.Name, a.AccountNumber, a.AccountName, a.IsActive);

    // GET: api/payments/collection-accounts — الحسابات الفعالة المعروضة للزبون عند الدفع (عام)
    [HttpGet("collection-accounts")]
    [AllowAnonymous]
    public async Task<ActionResult<List<CollectionAccountDto>>> GetActiveAccounts()
    {
        var accounts = await _db.CollectionAccounts
            .Where(a => a.IsActive)
            .OrderBy(a => a.Kind).ThenBy(a => a.Name)
            .ToListAsync();
        return accounts.Select(ToDto).ToList();
    }

    // GET: api/payments/collection-accounts/all — كل الحسابات للمدير
    [HttpGet("collection-accounts/all")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<List<CollectionAccountDto>>> GetAllAccounts()
    {
        var accounts = await _db.CollectionAccounts
            .OrderBy(a => a.Kind).ThenBy(a => a.Name)
            .ToListAsync();
        return accounts.Select(ToDto).ToList();
    }

    // POST: api/payments/collection-accounts — إضافة محفظة/حساب (المدير فقط)
    [HttpPost("collection-accounts")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<CollectionAccountDto>> CreateAccount(CollectionAccountRequest req)
    {
        var error = Validate(req);
        if (error is not null) return BadRequest(new ApiError(error));

        var account = new CollectionAccount
        {
            Kind = req.Kind.Trim(),
            Name = req.Name.Trim(),
            AccountNumber = req.AccountNumber.Trim(),
            AccountName = string.IsNullOrWhiteSpace(req.AccountName) ? null : req.AccountName.Trim(),
            IsActive = req.IsActive,
            CreatedAt = DateTime.UtcNow
        };
        _db.CollectionAccounts.Add(account);
        await _db.SaveChangesAsync();
        return ToDto(account);
    }

    // PUT: api/payments/collection-accounts/{id} — تعديل (المدير فقط)
    [HttpPut("collection-accounts/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<CollectionAccountDto>> UpdateAccount(int id, CollectionAccountRequest req)
    {
        var account = await _db.CollectionAccounts.FindAsync(id);
        if (account is null) return NotFound(new ApiError("الحساب غير موجود"));
        var error = Validate(req);
        if (error is not null) return BadRequest(new ApiError(error));

        account.Kind = req.Kind.Trim();
        account.Name = req.Name.Trim();
        account.AccountNumber = req.AccountNumber.Trim();
        account.AccountName = string.IsNullOrWhiteSpace(req.AccountName) ? null : req.AccountName.Trim();
        account.IsActive = req.IsActive;
        await _db.SaveChangesAsync();
        return ToDto(account);
    }

    // DELETE: api/payments/collection-accounts/{id} — حذف، أو تعطيل إن كان مستخدما في طلبات (المدير فقط)
    [HttpDelete("collection-accounts/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteAccount(int id)
    {
        var account = await _db.CollectionAccounts.FindAsync(id);
        if (account is null) return NotFound(new ApiError("الحساب غير موجود"));

        var inUse = await _db.Orders.AnyAsync(o => o.CollectionAccountId == id);
        if (inUse)
        {
            account.IsActive = false;
            await _db.SaveChangesAsync();
            return Ok(new { message = "الحساب مستخدم في طلبات سابقة؛ تم تعطيله بدلا من حذفه" });
        }
        _db.CollectionAccounts.Remove(account);
        await _db.SaveChangesAsync();
        return Ok(new { message = "تم حذف الحساب" });
    }

    private static string? Validate(CollectionAccountRequest req)
    {
        if (!ValidKinds.Contains(req.Kind)) return "نوع الحساب يجب أن يكون Wallet أو Bank";
        if (string.IsNullOrWhiteSpace(req.Name)) return "اسم المحفظة أو البنك مطلوب";
        if (string.IsNullOrWhiteSpace(req.AccountNumber)) return "رقم الحساب أو المحفظة مطلوب";
        return null;
    }
}
