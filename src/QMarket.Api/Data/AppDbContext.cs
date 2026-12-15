using Microsoft.EntityFrameworkCore;
using QMarket.Api.Models;

namespace QMarket.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<OtpCode> OtpCodes => Set<OtpCode>();
    public DbSet<Setting> Settings => Set<Setting>();
    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleDetail> SaleDetails => Set<SaleDetail>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PurchaseDetail> PurchaseDetails => Set<PurchaseDetail>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Return> Returns => Set<Return>();
    public DbSet<ReturnDetail> ReturnDetails => Set<ReturnDetail>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderDetail> OrderDetails => Set<OrderDetail>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Debt> Debts => Set<Debt>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<Rating> Ratings => Set<Rating>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<OrderRating> OrderRatings => Set<OrderRating>();
    public DbSet<DeliveryTrackingPoint> DeliveryTracking => Set<DeliveryTrackingPoint>();
    public DbSet<CollectionAccount> CollectionAccounts => Set<CollectionAccount>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // دقة الأرقام العشرية لتطابق سكربت SQL Server
        foreach (var property in modelBuilder.Model.GetEntityTypes()
                     .SelectMany(t => t.GetProperties())
                     .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
        {
            var name = property.Name;
            if (name.Contains("Quantity")) property.SetColumnType("decimal(12,3)");
            else if (name is "TaxRate") property.SetColumnType("decimal(5,2)");
            else if (name is "DistanceKm" or "DeliveryPricePerKm") property.SetColumnType("decimal(10,2)");
            else property.SetColumnType("decimal(12,2)");
        }

        modelBuilder.Entity<Role>().HasIndex(r => r.Name).IsUnique();
        modelBuilder.Entity<User>().HasIndex(u => u.Phone).IsUnique();
        modelBuilder.Entity<Product>().HasIndex(p => p.Barcode).IsUnique();
        modelBuilder.Entity<Sale>().HasIndex(s => s.InvoiceGuid).IsUnique();
        modelBuilder.Entity<Order>().HasIndex(o => o.OrderGuid).IsUnique();
        modelBuilder.Entity<Favorite>().HasIndex(f => new { f.CustomerId, f.ProductId }).IsUnique();

        // منع الحذف المتتالي المتعدد المسارات؛ الحذف المتتالي فقط لتفاصيل الفواتير والصور
        foreach (var fk in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;

        modelBuilder.Entity<Sale>().HasMany(s => s.Details).WithOne(d => d.Sale).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Purchase>().HasMany(p => p.Details).WithOne(d => d.Purchase).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Return>().HasMany(r => r.Details).WithOne(d => d.Return).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Order>().HasMany(o => o.Details).WithOne(d => d.Order).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Product>().HasMany(p => p.Images).WithOne(i => i.Product).OnDelete(DeleteBehavior.Cascade);
    }
}
