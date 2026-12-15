using System.Text.Json.Serialization;

namespace QMarket.Desktop;

public record LoginResponse(string Token, string FullName, string Role, int UserId, int? CustomerId, bool NeedsPhone = false, List<string>? Permissions = null);
public record ApiError(string Message);

public record SettingsDto(int Id, string StoreName, string? StoreNameEn, string? StorePhone,
    string? StoreAddress, string? LogoPath, string? WhatsAppNumber, decimal DeliveryPricePerKm,
    double? StoreLatitude, double? StoreLongitude, decimal TaxRate);

public record CategoryDto(int Id, string Name, bool IsActive, int ProductCount);

public record AdminProductDto(int Id, string Name, string Barcode, int? CategoryId, string? CategoryName,
    decimal PurchasePrice, decimal SalePrice, decimal Quantity, DateTime? ExpiryDate, bool IsActive, string? ImageUrl);

public record CustomerDto(int Id, string Name, string Phone, string? Address,
    double? Latitude, double? Longitude, bool IsActive, decimal Balance);

public record SupplierDto(int Id, string Name, string? Phone, string? Address, bool IsActive, decimal Balance);

public record SaleDetailDto(long Id, int ProductId, string ProductName, decimal UnitPrice, decimal Quantity, decimal Total);
public record SaleDto(long Id, Guid InvoiceGuid, int? CustomerId, string? CustomerName, string? CustomerPhone,
    string? CashierName, string? SellerName, DateTime SaleDate, decimal SubTotal, decimal TaxAmount,
    decimal Discount, decimal DeliveryPrice, decimal Total, string PaymentMethod, string Source, List<SaleDetailDto> Details);

public record StatementLine(DateTime Date, string Type, string Description, decimal Debit, decimal Credit);
public record StatementResponse(int PartyId, string Name, string? Phone,
    List<StatementLine> Lines, decimal TotalDebit, decimal TotalCredit, decimal Balance);

public record LowStockDto(int Id, string Name, string Barcode, decimal Quantity);
public record ExpiringDto(int Id, string Name, string Barcode, DateTime ExpiryDate, decimal Quantity, int DaysLeft, string? AlertLevel);
public record StagnantDto(int Id, string Name, string Barcode, decimal Quantity, DateTime? LastSoldAt, decimal SalePrice);

public record ReportRow(string Label, int Count, decimal Amount);
public record ReportResponse(string Title, List<ReportRow> Rows, decimal Total);
public record ProfitReport(decimal SalesTotal, decimal ReturnsTotal, decimal CostOfGoods,
    decimal GrossProfit, decimal ExpensesTotal, decimal NetProfit);
public record ProductPerformanceRow(int ProductId, string Name, decimal QuantitySold, decimal Revenue);

public record OfferDto(int Id, int ProductId, string ProductName, decimal OldPrice, decimal NewPrice,
    DateTime StartDate, DateTime EndDate, string? ImagePath, bool IsActive);

public record ExpenseDto(long Id, string Title, decimal Amount, DateTime ExpenseDate, string? Notes);

public record PurchaseDetailDto(int ProductId, string ProductName, decimal UnitPrice, decimal Quantity, decimal Total);
public record PurchaseDto(long Id, int SupplierId, string SupplierName, DateTime PurchaseDate,
    decimal Total, string PaymentMethod, string? Notes, List<PurchaseDetailDto> Details);

public record UserDto(int Id, string FullName, string Phone, string Username, string Role, string RoleAr, bool IsActive, List<string> Permissions);

public record CollectionAccountDto(int Id, string Kind, string Name, string AccountNumber, string? AccountName, bool IsActive);

public record OrderDetailDto(int ProductId, string ProductName, decimal UnitPrice, decimal Quantity, decimal Total);
public record OrderDto(long Id, Guid OrderGuid, int CustomerId, string CustomerName, string CustomerPhone,
    DateTime OrderDate, string Status, decimal SubTotal, decimal DeliveryPrice, decimal Total,
    string? Address, double? Latitude, double? Longitude, string? Notes, List<OrderDetailDto> Details,
    string PaymentMethod = "CashOnDelivery", string FulfillmentType = "Delivery",
    string? PaymentChannel = null, int? CollectionAccountId = null,
    string? ReceiptImagePath = null, string PaymentStatus = "Unpaid",
    int? PaymentVerifiedByUserId = null, DateTime? PaymentVerifiedAt = null, string? PaymentNote = null);

/// <summary>فاتورة محفوظة محلياً بانتظار المزامنة (وضع عدم الاتصال).</summary>
public class PendingInvoice
{
    public string InvoiceGuid { get; set; } = "";
    public string JsonPayload { get; set; } = "";
    public string CreatedAt { get; set; } = "";
    public int Synced { get; set; }
    public string VoidedReason { get; set; } = "";
    public string VoidedAt { get; set; } = "";
    public string VoidedBy { get; set; } = "";
}
