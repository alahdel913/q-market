using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.Models;

namespace QMarket.Api.Services;

public interface IOtpService
{
    bool TestMode { get; }
    bool WhatsAppDelivery { get; }
    Task RequestOtpAsync(string phone);
    Task<bool> VerifyOtpAsync(string phone, string code);
}

/// <summary>
/// خدمة OTP. في وضع الاختبار (Otp:TestMode=true) تستخدم الكود الثابت 123456.
/// للإنتاج: اربط Firebase Phone Auth من جهة العميل واستبدل التحقق هنا بالتحقق من رمز Firebase.
/// </summary>
public class OtpService : IOtpService
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    private readonly WhatsAppOtpSender _whatsApp;

    public OtpService(AppDbContext db, IConfiguration config, WhatsAppOtpSender whatsApp)
    {
        _db = db;
        _config = config;
        _whatsApp = whatsApp;
    }

    public bool TestMode => _config.GetValue("Otp:TestMode", false);

    /// <summary>هل يُسلَّم الرمز فعليًا عبر واتساب (إنتاج + واتساب مفعّل)</summary>
    public bool WhatsAppDelivery => !TestMode && _whatsApp.Enabled;

    public async Task RequestOtpAsync(string phone)
    {
        string code;
        if (TestMode)
        {
            code = _config["Otp:TestCode"]
                ?? throw new InvalidOperationException("وضع اختبار OTP مفعّل بدون Otp:TestCode");
        }
        else
        {
            // إنتاج: كود عشوائي؛ التسليم للعميل يكون عبر Firebase Phone Auth من جهة العميل
            code = Random.Shared.Next(100000, 999999).ToString();
        }

        var expiryMinutes = _config.GetValue("Otp:ExpiryMinutes", 5);
        _db.OtpCodes.Add(new OtpCode
        {
            Phone = phone,
            Code = code,
            ExpiresAt = DateTime.UtcNow.AddMinutes(expiryMinutes),
            IsUsed = false,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        // التسليم الفعلي: واتساب Cloud API عند تفعيله (وإلا لا يصل الرمز لأي جهة)
        if (!TestMode && _whatsApp.Enabled)
            await _whatsApp.SendAsync(phone, code);
    }

    public async Task<bool> VerifyOtpAsync(string phone, string code)
    {
        var otp = await _db.OtpCodes
            .Where(o => o.Phone == phone && !o.IsUsed && o.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync();

        if (otp is null || otp.Code != code) return false;
        otp.IsUsed = true;
        await _db.SaveChangesAsync();
        return true;
    }
}
