using System.ComponentModel.DataAnnotations;

namespace QMarket.Api.DTOs;

// ---------- عام ----------
public record ApiError(string Message);
public record IdResponse(long Id);

// ---------- الإعدادات ----------
public record SettingsDto(int Id, string StoreName, string? StoreNameEn, string? StorePhone, string CurrencyLabel,
    string? StoreAddress, string? LogoPath, string? WhatsAppNumber, decimal DeliveryPricePerKm,
    double? StoreLatitude, double? StoreLongitude, decimal TaxRate);

public record UpdateSettingsRequest(string StoreName, string? StoreNameEn, string? StorePhone, string? CurrencyLabel,
    string? StoreAddress, string? LogoPath, string? WhatsAppNumber, decimal DeliveryPricePerKm,
    double? StoreLatitude, double? StoreLongitude, decimal TaxRate);

// ---------- الدخول ----------
public record LoginRequest(string? Phone, string? Username, string Password);
public record LoginResponse(string Token, string FullName, string Role, int UserId, int? CustomerId, bool NeedsPhone = false, List<string>? Permissions = null);
public record GoogleLoginRequest(string IdToken);
public record SetPhoneRequest(string Phone);
public record RequestOtpRequest(string Phone);
public record VerifyOtpRequest(string Phone, string Code);

// ---------- المستخدمون ----------
public record UserDto(int Id, string FullName, string Phone, string Username, string Role, string RoleAr, bool IsActive, List<string> Permissions);
public record CreateUserRequest(string FullName, string Phone, string Username, string Password, string Role, List<string>? Permissions);
public record UpdateUserRequest(string FullName, string Phone, string Username, string Role, string? NewPassword, bool IsActive, List<string>? Permissions);

// ---------- الفئات ----------
public record CategoryDto(int Id, string Name, bool IsActive, int ProductCount);
public record CategoryRequest(string Name, bool IsActive);

// ---------- المنتجات ----------
public record AdminProductDto(int Id, string Name, string Barcode, int? CategoryId, string? CategoryName,
    decimal PurchasePrice, decimal SalePrice, decimal Quantity, DateTime? ExpiryDate, bool IsActive, string? ImageUrl);

// نسخة الزبون: بدون سعر الشراء إطلاقاً
public record PublicProductDto(int Id, string Name, string Barcode, string? CategoryName,
    decimal SalePrice, decimal? OfferPrice, bool InStock, string? ImageUrl, double? AverageRating);

public record ProductRequest(string Name, string Barcode, int? CategoryId,
    decimal PurchasePrice, decimal SalePrice, decimal Quantity, DateTime? ExpiryDate, bool IsActive);

// ---------- المبيعات ----------
public record SaleItemRequest(int ProductId, decimal Quantity, decimal? UnitPrice);
public record CreateSaleRequest(Guid InvoiceGuid, int? CustomerId, string? SellerName,
    List<SaleItemRequest> Items, string PaymentMethod, decimal Discount, decimal DeliveryPrice, string? Source);

public record SaleDetailDto(long Id, int ProductId, string ProductName, decimal UnitPrice, decimal Quantity, decimal Total);
public record SaleDto(long Id, Guid InvoiceGuid, int? CustomerId, string? CustomerName, string? CustomerPhone,
    string? CashierName, string? SellerName, DateTime SaleDate, decimal SubTotal, decimal TaxAmount,
    decimal Discount, decimal DeliveryPrice, decimal Total, string PaymentMethod, string Source, List<SaleDetailDto> Details);

// ---------- المرتجعات ----------
public record ReturnItemRequest(int ProductId, decimal Quantity);
public record CreateReturnRequest(long SaleId, List<ReturnItemRequest> Items, string? Reason);

// ---------- الطلبات ----------
public record OrderItemRequest(int ProductId, decimal Quantity);
public record CreateOrderRequest(Guid OrderGuid, List<OrderItemRequest> Items,
    string? Address, double? Latitude, double? Longitude, string? Notes,
    string? PaymentMethod, string? FulfillmentType,
    string? PaymentChannel = null, int? CollectionAccountId = null);
public record GuestOrderRequest(Guid OrderGuid, string Name, string Phone, string? Address,
    double? Latitude, double? Longitude, List<OrderItemRequest> Items,
    string? PaymentMethod, string? FulfillmentType, string? Notes,
    string? PaymentChannel = null, int? CollectionAccountId = null);
public record RateOrderRequest(int OrderStars, int CourierStars, string? Comment);
public record UpdateOrderStatusRequest(string Status);

public record OrderDetailDto(int ProductId, string ProductName, decimal UnitPrice, decimal Quantity, decimal Total);
public record OrderDto(long Id, Guid OrderGuid, int CustomerId, string CustomerName, string CustomerPhone,
    DateTime OrderDate, string Status, decimal SubTotal, decimal DeliveryPrice, decimal Total,
    string? Address, double? Latitude, double? Longitude, string? Notes, List<OrderDetailDto> Details,
    string PaymentMethod = "CashOnDelivery", string FulfillmentType = "Delivery",
    string? PaymentChannel = null, int? CollectionAccountId = null,
    string? ReceiptImagePath = null, string PaymentStatus = "Unpaid",
    int? PaymentVerifiedByUserId = null, DateTime? PaymentVerifiedAt = null, string? PaymentNote = null);

// ---------- العملاء والموردون ----------
public record CustomerDto(int Id, string Name, string Phone, string? Address,
    double? Latitude, double? Longitude, bool IsActive, decimal Balance);
public record CustomerRequest(string Name, string Phone, string? Address, double? Latitude, double? Longitude, bool IsActive);

public record SupplierDto(int Id, string Name, string? Phone, string? Address, bool IsActive, decimal Balance);
public record SupplierRequest(string Name, string? Phone, string? Address, bool IsActive);

public record StatementLine(DateTime Date, string Type, string Description, decimal Debit, decimal Credit);
public record StatementResponse(int PartyId, string Name, string? Phone,
    List<StatementLine> Lines, decimal TotalDebit, decimal TotalCredit, decimal Balance);
public record PayDebtRequest(decimal Amount, string PaymentMethod, string? Notes);

// ---------- المخزون ----------
public record LowStockDto(int Id, string Name, string Barcode, decimal Quantity);
public record ExpiringDto(int Id, string Name, string Barcode, DateTime ExpiryDate, decimal Quantity, int DaysLeft);
public record ExpiringAlertDto(int Id, string Name, string Barcode, DateTime ExpiryDate, decimal Quantity, int DaysLeft, string AlertLevel);
public record StagnantDto(int Id, string Name, string Barcode, decimal Quantity, DateTime? LastSoldAt, decimal SalePrice);

// ---------- التقارير ----------
public record ReportRow(string Label, int Count, decimal Amount);
public record ReportResponse(string Title, List<ReportRow> Rows, decimal Total);
public record ProfitReport(decimal SalesTotal, decimal ReturnsTotal, decimal CostOfGoods,
    decimal GrossProfit, decimal ExpensesTotal, decimal NetProfit);
public record ProductPerformanceRow(int ProductId, string Name, decimal QuantitySold, decimal Revenue);

// ---------- العروض ----------
public record OfferDto(int Id, int ProductId, string ProductName, decimal OldPrice, decimal NewPrice,
    DateTime StartDate, DateTime EndDate, string? ImagePath, bool IsActive);
public record OfferRequest(int ProductId, decimal OldPrice, decimal NewPrice,
    DateTime StartDate, DateTime EndDate, string? ImagePath, bool IsActive);

// ---------- التوصيل ----------
public record DeliveryPriceResponse(double DistanceKm, decimal PricePerKm, decimal TotalPrice);
public record TrackingPointDto(double Latitude, double Longitude, DateTime RecordedAt);
public record TrackDeliveryResponse(long DeliveryId, long OrderId, string Status,
    decimal? DistanceKm, decimal DeliveryPrice, List<TrackingPointDto> Points);
public record LocationUpdateRequest(double Latitude, double Longitude);

// ---------- التقييمات والمفضلة ----------
public record RatingRequest(int ProductId, int Stars, string? Comment);
public record RatingDto(int Id, int ProductId, string CustomerName, int Stars, string? Comment, DateTime CreatedAt);
public record FavoriteRequest(int ProductId);

// ---------- الإشعارات ----------
public record NotificationDto(long Id, string Title, string Body, DateTime CreatedAt, bool IsRead);
public record SendNotificationRequest(string Title, string Body, string? TargetRole);

// ---------- المصروفات ----------
public record ExpenseDto(long Id, string Title, decimal Amount, DateTime ExpenseDate, string? Notes);
public record ExpenseRequest(string Title, decimal Amount, DateTime ExpenseDate, string? Notes);

// ---------- المشتريات ----------
public record PurchaseItemRequest(int ProductId, decimal Quantity, decimal UnitPrice);
public record CreatePurchaseRequest(int SupplierId, List<PurchaseItemRequest> Items, string PaymentMethod, string? Notes);
public record PurchaseDetailDto(int ProductId, string ProductName, decimal UnitPrice, decimal Quantity, decimal Total);
public record PurchaseDto(long Id, int SupplierId, string SupplierName, DateTime PurchaseDate,
    decimal Total, string PaymentMethod, string? Notes, List<PurchaseDetailDto> Details);

// ---------- حسابات التحصيل (محافظ/حسابات المتجر) ----------
public record CollectionAccountDto(int Id, string Kind, string Name, string AccountNumber, string? AccountName, bool IsActive);
public record CollectionAccountRequest(string Kind, string Name, string AccountNumber, string? AccountName, bool IsActive);
public record UpdatePaymentStatusRequest(string PaymentStatus, string? Note);
