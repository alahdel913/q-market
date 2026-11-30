using Microsoft.Extensions.Configuration;
using QMarket.Api.Models;
using QMarket.Api.Services;

namespace QMarket.Api.Data;

/// <summary>
/// يزرع البيانات الأساسية إن كانت القاعدة فارغة (مطابق لبيانات سكربت SQL).
/// سكربت sql/GroceryDB.sql يزرع نفس البيانات عند تنفيذه على SQL Server.
/// </summary>
public static class DbSeeder
{
    public static void Seed(AppDbContext db, IConfiguration config)
    {
        if (!db.Roles.Any())
        {
            db.Roles.AddRange(
                new Role { Name = "Admin", NameAr = "مدير", CreatedAt = DateTime.UtcNow },
                new Role { Name = "Cashier", NameAr = "كاشير", CreatedAt = DateTime.UtcNow },
                new Role { Name = "Delivery", NameAr = "موصل", CreatedAt = DateTime.UtcNow },
                new Role { Name = "Customer", NameAr = "زبون", CreatedAt = DateTime.UtcNow });
            db.SaveChanges();
        }

        if (!db.Settings.Any())
        {
            db.Settings.Add(new Setting
            {
                StoreName = "كيو ماركت",
                StoreNameEn = "Q Market",
                DeliveryPricePerKm = 150m,
                TaxRate = 15m,
                CurrencyLabel = "ريال",
                UpdatedAt = DateTime.UtcNow
            });
            db.SaveChanges();
        }

        // حساب المدير:
        // - التطوير (Seed:DefaultAdmin:Enabled=true): مدير افتراضي 0500000000 / Admin@123 للتجربة المحلية فقط.
        // - الإنتاج: يُنشأ مدير فريد من Seed:Admin:Phone + Seed:Admin:Password (متغيرات بيئة)،
        //   وبدونهما لا يُزرع أي مدير افتراضي.
        var adminRoleId = db.Roles.First(r => r.Name == "Admin").Id;
        if (!db.Users.Any(u => u.RoleId == adminRoleId))
        {
            var defaultAdminEnabled = config.GetValue("Seed:DefaultAdmin:Enabled", false);
            var prodPhone = config["Seed:Admin:Phone"];
            var prodPassword = config["Seed:Admin:Password"];

            if (defaultAdminEnabled)
            {
                db.Users.Add(new User
                {
                    FullName = "مدير النظام",
                    Phone = "0500000000",
                    PasswordHash = PasswordHasher.Hash("Admin@123"),
                    RoleId = adminRoleId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });
                db.SaveChanges();
            }
            else if (!string.IsNullOrWhiteSpace(prodPhone) && !string.IsNullOrWhiteSpace(prodPassword))
            {
                db.Users.Add(new User
                {
                    FullName = "مدير النظام",
                    Phone = prodPhone.Trim(),
                    PasswordHash = PasswordHasher.Hash(prodPassword),
                    RoleId = adminRoleId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });
                db.SaveChanges();
            }
            else
            {
                Console.WriteLine("[DbSeeder] تحذير: لا يوجد حساب مدير. عيّن Seed__Admin__Phone و Seed__Admin__Password كمتغيرات بيئة لإنشاء المدير الأول.");
            }
        }

        if (!db.Customers.Any(c => c.Phone == "0000000000"))
        {
            db.Customers.Add(new Customer
            {
                Name = "عميل نقدي",
                Phone = "0000000000",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });
            db.SaveChanges();
        }
    }
}
