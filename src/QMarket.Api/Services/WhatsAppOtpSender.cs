using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace QMarket.Api.Services;

/// <summary>
/// مرسل رموز التحقق عبر WhatsApp Cloud API (ميتا). كل الإعدادات من متغيرات البيئة — لا أسرار في الكود:
///   WhatsApp__Enabled=true
///   WhatsApp__PhoneNumberId=<معرّف رقم الهاتف من لوحة Meta>
///   WhatsApp__AccessToken=<توكن الوصول الدائم — يُضبط كمتغير بيئة فقط>
///   WhatsApp__TemplateName=otp_code   (قالب Authentication بزر Copy Code)
///   WhatsApp__TemplateLanguage=ar     (أو en_US حسب القالب المعتمد)
/// </summary>
public class WhatsAppOtpSender
{
    private readonly IConfiguration _config;
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<WhatsAppOtpSender> _logger;

    public WhatsAppOtpSender(IConfiguration config, IHttpClientFactory httpFactory, ILogger<WhatsAppOtpSender> logger)
    {
        _config = config; _httpFactory = httpFactory; _logger = logger;
    }

    public bool Enabled => _config.GetValue("WhatsApp:Enabled", false)
        && !string.IsNullOrWhiteSpace(_config["WhatsApp:PhoneNumberId"])
        && !string.IsNullOrWhiteSpace(_config["WhatsApp:AccessToken"])
        && !string.IsNullOrWhiteSpace(_config["WhatsApp:TemplateName"]);

    /// <summary>يبني حمولة رسالة قالب المصادقة برمز التحقق (زر نسخ الرمز).</summary>
    public static object BuildPayload(string toE164Digits, string template, string language, string code) => new
    {
        messaging_product = "whatsapp",
        to = toE164Digits,
        type = "template",
        template = new
        {
            name = template,
            language = new { code = language },
            components = new object[]
            {
                new { type = "body", parameters = new object[] { new { type = "text", text = code } } },
                new { type = "button", sub_type = "url", index = "0",
                      parameters = new object[] { new { type = "text", text = code } } }
            }
        }
    };

    /// <summary>يرسل الرمز. يرمي استثناء عند فشل الإرسال ليظهر سبب حقيقي للمشغّل.</summary>
    public async Task SendAsync(string phone, string code, CancellationToken ct = default)
    {
        var phoneNumberId = _config["WhatsApp:PhoneNumberId"]!;
        var template = _config["WhatsApp:TemplateName"]!;
        var language = _config["WhatsApp:TemplateLanguage"] ?? "ar";
        // التطبيع: إزالة + والمسافات — Cloud API يتوقع أرقامًا دولية بلا رموز
        var to = new string(phone.Where(char.IsDigit).ToArray());
        if (to.StartsWith("00")) to = to[2..];

        var payload = BuildPayload(to, template, language, code);
        var http = _httpFactory.CreateClient();
        var req = new HttpRequestMessage(HttpMethod.Post,
            $"https://graph.facebook.com/v21.0/{phoneNumberId}/messages");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _config["WhatsApp:AccessToken"]);
        req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        var res = await http.SendAsync(req, ct);
        var body = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode)
        {
            _logger.LogError("فشل إرسال OTP عبر واتساب: {Status} {Body}", (int)res.StatusCode, body);
            throw new InvalidOperationException($"تعذر إرسال رمز التحقق عبر واتساب (خطأ {(int)res.StatusCode})");
        }
        _logger.LogInformation("أُرسل رمز تحقق واتساب إلى {Phone}", to);
    }
}
