using System.Text.RegularExpressions;

namespace QMarket.Api.Services;

// أرقام الجوال اليمنية: ‎+967 ثم 9 أرقام تبدأ بـ 7 (مثل 7xxxxxxxx أو 07xxxxxxxx)
public static partial class PhoneRules
{
    [GeneratedRegex("[^0-9]")]
    private static partial Regex NonDigits();

    [GeneratedRegex("^(\\+?967|0)?7[0-9]{8}$")]
    private static partial Regex YemeniMobile();

    public const string InvalidMessage = "أدخل رقم جوال يمني صحيح مثل 7xxxxxxxx أو 07xxxxxxxx";

    public static bool IsValidYemeniMobile(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return false;
        return YemeniMobile().IsMatch(phone.Trim());
    }

    // يوحّد الصيغة إلى 07xxxxxxxx — يقبل 7xxxxxxxx / 07xxxxxxxx / 9677xxxxxxxx / ‎+9677xxxxxxxx / ‎00967
    public static string? NormalizeToLocal(string? phone)
    {
        if (!IsValidYemeniMobile(phone)) return null;
        var p = NonDigits().Replace(phone!.Trim(), "");
        if (p.StartsWith("00967")) p = p[2..];
        if (p.StartsWith("967")) p = p[3..];
        if (p.StartsWith("0")) p = p[1..];
        return "0" + p; // 0 + 9 أرقام
    }

    // كل الصيغ الممكنة لنفس الرقم، لمطابقة البيانات المخزنة بأي صيغة سابقة
    public static string[] Candidates(string? phone)
    {
        var norm = NormalizeToLocal(phone);
        if (norm is null) return new[] { (phone ?? "").Trim() };
        var core = norm[1..]; // 7xxxxxxxx
        return new[] { norm, core, "+967" + core, "967" + core };
    }
}
