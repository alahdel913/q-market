namespace QMarket.Desktop;

/// <summary>جلسة المستخدم الحالي في تطبيق سطح المكتب.</summary>
public static class Session
{
    public static string Token { get; set; } = "";
    public static string FullName { get; set; } = "";
    public static string Role { get; set; } = "";
    public static string Username { get; set; } = "";
    public static int UserId { get; set; }
    public static HashSet<string> Permissions { get; private set; } = new();

    public static bool IsAdmin => Role == "Admin";
    public static bool IsLoggedIn => !string.IsNullOrEmpty(Token);

    public static string RoleAr => Role switch
    {
        "Admin" => "مدير",
        "Cashier" => "كاشير",
        "Delivery" => "مندوب توصيل",
        _ => Role
    };

    /// <summary>المدير يملك كل شيء؛ غيره حسب الصلاحيات الممنوحة له من المدير.</summary>
    public static bool Has(string permission) => IsAdmin || Permissions.Contains(permission);

    public static void SetPermissions(IEnumerable<string>? permissions)
        => Permissions = permissions is null ? new() : new HashSet<string>(permissions);

    public static void Clear()
    {
        Token = ""; FullName = ""; Role = ""; Username = ""; UserId = 0;
        Permissions = new();
    }
}
