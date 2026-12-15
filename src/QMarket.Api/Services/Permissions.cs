namespace QMarket.Api.Services;

/// <summary>
/// كتالوج مفاتيح الصلاحيات لكل موظف + القوالب الجاهزة لكل دور.
/// تُخزن للمستخدم كنص مفصول بفواصل في Users.Permissions.
/// </summary>
public static class Permissions
{
    public const string PosSell = "pos.sell";
    public const string PosPrint = "pos.print";
    public const string PosDiscount = "pos.discount";
    public const string ProductsView = "products.view";
    public const string ProductsManage = "products.manage";
    public const string PricesPurchase = "prices.purchase"; // رؤية سعر الشراء والتكاليف
    public const string CategoriesManage = "categories.manage";
    public const string CustomersManage = "customers.manage";
    public const string CustomersPay = "customers.pay";
    public const string ReturnsManage = "returns.manage";
    public const string PurchasesManage = "purchases.manage";
    public const string SuppliersManage = "suppliers.manage";
    public const string ExpensesManage = "expenses.manage";
    public const string InventoryManage = "inventory.manage";
    public const string OffersManage = "offers.manage";
    public const string ReportsView = "reports.view";
    public const string ReportsProfits = "reports.profits";
    public const string OrdersManage = "orders.manage";
    public const string DeliveryManage = "delivery.manage";
    public const string SettingsManage = "settings.manage";
    public const string UsersManage = "users.manage";
    public const string NotificationsSend = "notifications.send";
    public const string PaymentsVerify = "payments.verify"; // تأكيد استلام الدفع فعليا (مراجعة الإشعار/استلام الكاش)

    public static readonly string[] All =
    {
        PosSell, PosPrint, PosDiscount, ProductsView, ProductsManage, PricesPurchase,
        CategoriesManage, CustomersManage, CustomersPay, ReturnsManage, PurchasesManage,
        SuppliersManage, ExpensesManage, InventoryManage, OffersManage, ReportsView,
        ReportsProfits, OrdersManage, DeliveryManage, SettingsManage, UsersManage, NotificationsSend,
        PaymentsVerify
    };

    public static readonly Dictionary<string, string[]> RolePresets = new()
    {
        ["Admin"] = All,
        ["Cashier"] = new[] { PosSell, PosPrint, ProductsView, CustomersManage },
        ["Delivery"] = new[] { DeliveryManage },
        ["Customer"] = Array.Empty<string>()
    };

    public static HashSet<string> Parse(string? stored) =>
        string.IsNullOrWhiteSpace(stored)
            ? new HashSet<string>()
            : new HashSet<string>(stored.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    public static string Serialize(IEnumerable<string> keys) =>
        string.Join(',', keys.Where(k => All.Contains(k)).Distinct().OrderBy(k => k));

    public static string DefaultsForRole(string role) =>
        Serialize(RolePresets.TryGetValue(role, out var set) ? set : Array.Empty<string>());
}
