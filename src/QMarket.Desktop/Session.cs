namespace QMarket.Desktop;

/// <summary>جلسة المستخدم الحالي في تطبيق سطح المكتب.</summary>
public static class Session
{
    public static string Token { get; set; } = "";
    public static string FullName { get; set; } = "";
    public static string Role { get; set; } = "";
    public static int UserId { get; set; }

    public static bool IsAdmin => Role == "Admin";
    public static bool IsLoggedIn => !string.IsNullOrEmpty(Token);

    public static void Clear()
    {
        Token = ""; FullName = ""; Role = ""; UserId = 0;
    }
}
