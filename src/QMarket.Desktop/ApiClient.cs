using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace QMarket.Desktop;

/// <summary>عميل الـ API المركزي: كل الاتصال بقاعدة البيانات يمر عبره.</summary>
public static class ApiClient
{
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private static readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    public static string BaseUrl { get; set; } = "https://qmarket-api.runasp.net/"; // الـ API المباشر (افتراضي)

    private static string Url(string path) => BaseUrl.TrimEnd('/') + "/api/" + path.TrimStart('/');

    private static void ApplyAuth()
    {
        _http.DefaultRequestHeaders.Authorization =
            Session.IsLoggedIn ? new AuthenticationHeaderValue("Bearer", Session.Token) : null;
    }

    public static async Task<bool> IsOnlineAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            var res = await _http.GetAsync(BaseUrl.TrimEnd('/') + "/", cts.Token);
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public static async Task<T?> GetAsync<T>(string path)
    {
        ApplyAuth();
        var res = await _http.GetAsync(Url(path));
        await EnsureOk(res);
        return await res.Content.ReadFromJsonAsync<T>(_json);
    }

    public static async Task<T?> PostAsync<T>(string path, object body)
    {
        ApplyAuth();
        var res = await _http.PostAsJsonAsync(Url(path), body, _json);
        await EnsureOk(res);
        return await res.Content.ReadFromJsonAsync<T>(_json);
    }

    public static async Task<T?> PutAsync<T>(string path, object body)
    {
        ApplyAuth();
        var res = await _http.PutAsJsonAsync(Url(path), body, _json);
        await EnsureOk(res);
        return await res.Content.ReadFromJsonAsync<T>(_json);
    }

    public static async Task DeleteAsync(string path)
    {
        ApplyAuth();
        var res = await _http.DeleteAsync(Url(path));
        await EnsureOk(res);
    }

    public static async Task<string?> UploadFileAsync(string path, string filePath)
    {
        ApplyAuth();
        using var form = new MultipartFormDataContent();
        await using var fs = File.OpenRead(filePath);
        using var content = new StreamContent(fs);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(content, "file", Path.GetFileName(filePath));
        var res = await _http.PostAsync(Url(path), form);
        await EnsureOk(res);
        var json = await res.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty("path", out var p) ? p.GetString() : null;
    }

    /// <summary>تنزيل ملف محمي بالتوكن (مثل صورة الإشعار) إلى مسار محلي.</summary>
    public static async Task<byte[]> GetBytesAsync(string path)
    {
        ApplyAuth();
        var res = await _http.GetAsync(Url(path));
        await EnsureOk(res);
        return await res.Content.ReadAsByteArrayAsync();
    }

    private static async Task EnsureOk(HttpResponseMessage res)
    {
        if (res.IsSuccessStatusCode) return;
        var body = await res.Content.ReadAsStringAsync();
        string message = $"خطأ من الخادم ({(int)res.StatusCode})";
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("message", out var m)) message = m.GetString() ?? message;
        }
        catch { /* نص غير JSON */ }
        throw new InvalidOperationException(message);
    }
}
