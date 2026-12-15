using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QMarket.Api.Models;

[Table("Roles")]
public class Role
{
    public int Id { get; set; }
    [MaxLength(50)] public string Name { get; set; } = "";
    [MaxLength(50)] public string NameAr { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public List<User> Users { get; set; } = new();
}

[Table("Users")]
public class User
{
    public int Id { get; set; }
    [MaxLength(150)] public string FullName { get; set; } = "";
    [MaxLength(20)] public string Phone { get; set; } = "";
    [MaxLength(50)] public string Username { get; set; } = "";
    [MaxLength(150)] public string? Email { get; set; }
    [MaxLength(300)] public string PasswordHash { get; set; } = "";
    // صلاحيات مخصصة لكل موظف (مفصولة بفواصل) — يديرها المدير من تطبيق سطح المكتب
    [MaxLength(1000)] public string Permissions { get; set; } = "";
    // يُزاد عند تعطيل الحساب أو تغيير الدور/الصلاحيات/كلمة المرور لإسقاط الجلسات القديمة
    public int SecurityVersion { get; set; } = 1;
    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}

[Table("OtpCodes")]
public class OtpCode
{
    public long Id { get; set; }
    [MaxLength(20)] public string Phone { get; set; } = "";
    [MaxLength(10)] public string Code { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public bool IsUsed { get; set; }
    public DateTime CreatedAt { get; set; }
}

[Table("Settings")]
public class Setting
{
    public int Id { get; set; }
    [MaxLength(150)] public string StoreName { get; set; } = "";
    [MaxLength(150)] public string? StoreNameEn { get; set; }
    [MaxLength(20)] public string? StorePhone { get; set; }
    [MaxLength(300)] public string? StoreAddress { get; set; }
    [MaxLength(300)] public string? LogoPath { get; set; }
    [MaxLength(20)] public string? WhatsAppNumber { get; set; }
    public decimal DeliveryPricePerKm { get; set; } = 150m;
    public double? StoreLatitude { get; set; }
    public double? StoreLongitude { get; set; }
    public decimal TaxRate { get; set; } = 15m;
    [MaxLength(20)] public string CurrencyLabel { get; set; } = "ريال";
    public DateTime UpdatedAt { get; set; }
}

[Table("AuditLog")]
public class AuditLogEntry
{
    public long Id { get; set; }
    public int? UserId { get; set; }
    [MaxLength(150)] public string? UserName { get; set; }
    [MaxLength(20)] public string Action { get; set; } = "";
    [MaxLength(100)] public string Entity { get; set; } = "";
    [MaxLength(50)] public string? EntityId { get; set; }
    [MaxLength(2000)] public string? Details { get; set; }
    public DateTime CreatedAt { get; set; }
}
