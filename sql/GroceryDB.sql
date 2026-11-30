-- =============================================================
-- نظام إدارة سوبر ماركت - كيو ماركت Q Market
-- قاعدة البيانات الرئيسية: GroceryDB (SQL Server)
-- تشمل: الجداول، العلاقات، المفاتيح الأساسية والأجنبية، الفهارس، والبيانات الأساسية
-- =============================================================

IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = N'GroceryDB')
BEGIN
    CREATE DATABASE GroceryDB;
END
GO

USE GroceryDB;
GO

-- ---------- الأدوار ----------
IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
CREATE TABLE dbo.Roles (
    Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
    Name        NVARCHAR(50)  NOT NULL CONSTRAINT UQ_Roles_Name UNIQUE,
    NameAr      NVARCHAR(50)  NOT NULL,
    CreatedAt   DATETIME2     NOT NULL CONSTRAINT DF_Roles_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO

-- ---------- المستخدمون ----------
IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE dbo.Users (
    Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    FullName     NVARCHAR(150) NOT NULL,
    Phone        NVARCHAR(20)  NOT NULL CONSTRAINT UQ_Users_Phone UNIQUE,
    PasswordHash NVARCHAR(300) NOT NULL,
    RoleId       INT           NOT NULL CONSTRAINT FK_Users_Roles REFERENCES dbo.Roles(Id),
    IsActive     BIT           NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
    CreatedAt    DATETIME2     NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO

-- ---------- رموز التحقق OTP ----------
IF OBJECT_ID(N'dbo.OtpCodes', N'U') IS NULL
CREATE TABLE dbo.OtpCodes (
    Id         BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OtpCodes PRIMARY KEY,
    Phone      NVARCHAR(20)  NOT NULL,
    Code       NVARCHAR(10)  NOT NULL,
    ExpiresAt  DATETIME2     NOT NULL,
    IsUsed     BIT           NOT NULL CONSTRAINT DF_OtpCodes_IsUsed DEFAULT (0),
    CreatedAt  DATETIME2     NOT NULL CONSTRAINT DF_OtpCodes_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_OtpCodes_Phone ON dbo.OtpCodes(Phone, CreatedAt);
GO

-- ---------- الإعدادات (صف واحد) ----------
IF OBJECT_ID(N'dbo.Settings', N'U') IS NULL
CREATE TABLE dbo.Settings (
    Id                   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Settings PRIMARY KEY,
    StoreName            NVARCHAR(150) NOT NULL,
    StoreNameEn          NVARCHAR(150) NULL,
    StorePhone           NVARCHAR(20)  NULL,
    StoreAddress         NVARCHAR(300) NULL,
    LogoPath             NVARCHAR(300) NULL,
    WhatsAppNumber       NVARCHAR(20)  NULL,
    DeliveryPricePerKm   DECIMAL(10,2) NOT NULL CONSTRAINT DF_Settings_DeliveryPrice DEFAULT (150.00),
    StoreLatitude        FLOAT         NULL,
    StoreLongitude       FLOAT         NULL,
    TaxRate              DECIMAL(5,2)  NOT NULL CONSTRAINT DF_Settings_TaxRate DEFAULT (15.00),
    UpdatedAt            DATETIME2     NOT NULL CONSTRAINT DF_Settings_UpdatedAt DEFAULT (SYSUTCDATETIME())
);
GO

-- ---------- الفئات ----------
IF OBJECT_ID(N'dbo.Categories', N'U') IS NULL
CREATE TABLE dbo.Categories (
    Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Categories PRIMARY KEY,
    Name      NVARCHAR(150) NOT NULL,
    IsActive  BIT NOT NULL CONSTRAINT DF_Categories_IsActive DEFAULT (1),
    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Categories_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Categories_Name ON dbo.Categories(Name);
GO

-- ---------- المنتجات ----------
IF OBJECT_ID(N'dbo.Products', N'U') IS NULL
CREATE TABLE dbo.Products (
    Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Products PRIMARY KEY,
    Name          NVARCHAR(200) NOT NULL,
    Barcode       NVARCHAR(50)  NOT NULL CONSTRAINT UQ_Products_Barcode UNIQUE,
    CategoryId    INT NULL CONSTRAINT FK_Products_Categories REFERENCES dbo.Categories(Id),
    PurchasePrice DECIMAL(12,2) NOT NULL CONSTRAINT CK_Products_PurchasePrice CHECK (PurchasePrice >= 0),
    SalePrice     DECIMAL(12,2) NOT NULL CONSTRAINT CK_Products_SalePrice CHECK (SalePrice >= 0),
    Quantity      DECIMAL(12,3) NOT NULL CONSTRAINT DF_Products_Quantity DEFAULT (0),
    ExpiryDate    DATE          NULL,
    IsActive      BIT NOT NULL CONSTRAINT DF_Products_IsActive DEFAULT (1),
    CreatedAt     DATETIME2 NOT NULL CONSTRAINT DF_Products_CreatedAt DEFAULT (SYSUTCDATETIME()),
    UpdatedAt     DATETIME2 NULL
);
GO
CREATE INDEX IX_Products_Name ON dbo.Products(Name);
CREATE INDEX IX_Products_ExpiryDate ON dbo.Products(ExpiryDate);
CREATE INDEX IX_Products_Quantity ON dbo.Products(Quantity);
CREATE INDEX IX_Products_CategoryId ON dbo.Products(CategoryId);
GO

-- ---------- صور المنتجات ----------
IF OBJECT_ID(N'dbo.ProductImages', N'U') IS NULL
CREATE TABLE dbo.ProductImages (
    Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProductImages PRIMARY KEY,
    ProductId  INT NOT NULL CONSTRAINT FK_ProductImages_Products REFERENCES dbo.Products(Id) ON DELETE CASCADE,
    ImagePath  NVARCHAR(300) NOT NULL,
    IsMain     BIT NOT NULL CONSTRAINT DF_ProductImages_IsMain DEFAULT (0),
    UploadedAt DATETIME2 NOT NULL CONSTRAINT DF_ProductImages_UploadedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_ProductImages_ProductId ON dbo.ProductImages(ProductId);
GO

-- ---------- العملاء ----------
IF OBJECT_ID(N'dbo.Customers', N'U') IS NULL
CREATE TABLE dbo.Customers (
    Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
    Name       NVARCHAR(150) NOT NULL,
    Phone      NVARCHAR(20)  NOT NULL,
    Address    NVARCHAR(300) NULL,
    Latitude   FLOAT NULL,
    Longitude  FLOAT NULL,
    IsActive   BIT NOT NULL CONSTRAINT DF_Customers_IsActive DEFAULT (1),
    CreatedAt  DATETIME2 NOT NULL CONSTRAINT DF_Customers_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Customers_Phone ON dbo.Customers(Phone);
CREATE INDEX IX_Customers_Name ON dbo.Customers(Name);
GO

-- ---------- الموردون ----------
IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NULL
CREATE TABLE dbo.Suppliers (
    Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Suppliers PRIMARY KEY,
    Name      NVARCHAR(150) NOT NULL,
    Phone     NVARCHAR(20)  NULL,
    Address   NVARCHAR(300) NULL,
    IsActive  BIT NOT NULL CONSTRAINT DF_Suppliers_IsActive DEFAULT (1),
    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Suppliers_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Suppliers_Name ON dbo.Suppliers(Name);
GO

-- ---------- المبيعات (رؤوس الفواتير) ----------
IF OBJECT_ID(N'dbo.Sales', N'U') IS NULL
CREATE TABLE dbo.Sales (
    Id            BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Sales PRIMARY KEY,
    InvoiceGuid   UNIQUEIDENTIFIER NOT NULL CONSTRAINT UQ_Sales_InvoiceGuid UNIQUE,
    CustomerId    INT NULL CONSTRAINT FK_Sales_Customers REFERENCES dbo.Customers(Id),
    CashierId     INT NULL CONSTRAINT FK_Sales_Users REFERENCES dbo.Users(Id),
    SellerName    NVARCHAR(150) NULL,
    SaleDate      DATETIME2 NOT NULL CONSTRAINT DF_Sales_SaleDate DEFAULT (SYSUTCDATETIME()),
    SubTotal      DECIMAL(12,2) NOT NULL,
    TaxAmount     DECIMAL(12,2) NOT NULL CONSTRAINT DF_Sales_Tax DEFAULT (0),
    Discount      DECIMAL(12,2) NOT NULL CONSTRAINT DF_Sales_Discount DEFAULT (0),
    DeliveryPrice DECIMAL(12,2) NOT NULL CONSTRAINT DF_Sales_Delivery DEFAULT (0),
    Total         DECIMAL(12,2) NOT NULL,
    PaymentMethod NVARCHAR(20) NOT NULL, -- Cash / Transfer / Card
    Source        NVARCHAR(20) NOT NULL CONSTRAINT DF_Sales_Source DEFAULT ('POS'), -- POS / App / Website
    IsSynced      BIT NOT NULL CONSTRAINT DF_Sales_IsSynced DEFAULT (1),
    CreatedAt     DATETIME2 NOT NULL CONSTRAINT DF_Sales_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Sales_SaleDate ON dbo.Sales(SaleDate);
CREATE INDEX IX_Sales_CustomerId ON dbo.Sales(CustomerId);
GO

-- ---------- تفاصيل المبيعات ----------
IF OBJECT_ID(N'dbo.SaleDetails', N'U') IS NULL
CREATE TABLE dbo.SaleDetails (
    Id            BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SaleDetails PRIMARY KEY,
    SaleId        BIGINT NOT NULL CONSTRAINT FK_SaleDetails_Sales REFERENCES dbo.Sales(Id) ON DELETE CASCADE,
    ProductId     INT NOT NULL CONSTRAINT FK_SaleDetails_Products REFERENCES dbo.Products(Id),
    ProductName   NVARCHAR(200) NOT NULL,
    PurchasePrice DECIMAL(12,2) NOT NULL,
    UnitPrice     DECIMAL(12,2) NOT NULL,
    Quantity      DECIMAL(12,3) NOT NULL CONSTRAINT CK_SaleDetails_Qty CHECK (Quantity > 0),
    Total         DECIMAL(12,2) NOT NULL
);
GO
CREATE INDEX IX_SaleDetails_SaleId ON dbo.SaleDetails(SaleId);
CREATE INDEX IX_SaleDetails_ProductId ON dbo.SaleDetails(ProductId);
GO

-- ---------- المشتريات ----------
IF OBJECT_ID(N'dbo.Purchases', N'U') IS NULL
CREATE TABLE dbo.Purchases (
    Id              BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Purchases PRIMARY KEY,
    SupplierId      INT NOT NULL CONSTRAINT FK_Purchases_Suppliers REFERENCES dbo.Suppliers(Id),
    PurchaseDate    DATETIME2 NOT NULL CONSTRAINT DF_Purchases_PurchaseDate DEFAULT (SYSUTCDATETIME()),
    Total           DECIMAL(12,2) NOT NULL,
    PaymentMethod   NVARCHAR(20) NOT NULL CONSTRAINT DF_Purchases_PayMethod DEFAULT ('Cash'),
    Notes           NVARCHAR(500) NULL,
    CreatedByUserId INT NULL CONSTRAINT FK_Purchases_Users REFERENCES dbo.Users(Id),
    CreatedAt       DATETIME2 NOT NULL CONSTRAINT DF_Purchases_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Purchases_SupplierId ON dbo.Purchases(SupplierId);
CREATE INDEX IX_Purchases_PurchaseDate ON dbo.Purchases(PurchaseDate);
GO

-- ---------- تفاصيل المشتريات ----------
IF OBJECT_ID(N'dbo.PurchaseDetails', N'U') IS NULL
CREATE TABLE dbo.PurchaseDetails (
    Id          BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PurchaseDetails PRIMARY KEY,
    PurchaseId  BIGINT NOT NULL CONSTRAINT FK_PurchaseDetails_Purchases REFERENCES dbo.Purchases(Id) ON DELETE CASCADE,
    ProductId   INT NOT NULL CONSTRAINT FK_PurchaseDetails_Products REFERENCES dbo.Products(Id),
    ProductName NVARCHAR(200) NOT NULL,
    UnitPrice   DECIMAL(12,2) NOT NULL,
    Quantity    DECIMAL(12,3) NOT NULL CONSTRAINT CK_PurchaseDetails_Qty CHECK (Quantity > 0),
    Total       DECIMAL(12,2) NOT NULL
);
GO
CREATE INDEX IX_PurchaseDetails_PurchaseId ON dbo.PurchaseDetails(PurchaseId);
GO

-- ---------- المصروفات ----------
IF OBJECT_ID(N'dbo.Expenses', N'U') IS NULL
CREATE TABLE dbo.Expenses (
    Id          BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Expenses PRIMARY KEY,
    Title       NVARCHAR(200) NOT NULL,
    Amount      DECIMAL(12,2) NOT NULL CONSTRAINT CK_Expenses_Amount CHECK (Amount >= 0),
    ExpenseDate DATETIME2 NOT NULL CONSTRAINT DF_Expenses_ExpenseDate DEFAULT (SYSUTCDATETIME()),
    Notes       NVARCHAR(500) NULL,
    CreatedByUserId INT NULL CONSTRAINT FK_Expenses_Users REFERENCES dbo.Users(Id),
    CreatedAt   DATETIME2 NOT NULL CONSTRAINT DF_Expenses_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Expenses_ExpenseDate ON dbo.Expenses(ExpenseDate);
GO

-- ---------- المرتجعات ----------
IF OBJECT_ID(N'dbo.Returns', N'U') IS NULL
CREATE TABLE dbo.Returns (
    Id                BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Returns PRIMARY KEY,
    SaleId            BIGINT NOT NULL CONSTRAINT FK_Returns_Sales REFERENCES dbo.Sales(Id),
    ReturnDate        DATETIME2 NOT NULL CONSTRAINT DF_Returns_ReturnDate DEFAULT (SYSUTCDATETIME()),
    Total             DECIMAL(12,2) NOT NULL,
    Reason            NVARCHAR(300) NULL,
    ProcessedByUserId INT NULL CONSTRAINT FK_Returns_Users REFERENCES dbo.Users(Id),
    CreatedAt         DATETIME2 NOT NULL CONSTRAINT DF_Returns_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Returns_SaleId ON dbo.Returns(SaleId);
CREATE INDEX IX_Returns_ReturnDate ON dbo.Returns(ReturnDate);
GO

-- ---------- تفاصيل المرتجعات ----------
IF OBJECT_ID(N'dbo.ReturnDetails', N'U') IS NULL
CREATE TABLE dbo.ReturnDetails (
    Id          BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ReturnDetails PRIMARY KEY,
    ReturnId    BIGINT NOT NULL CONSTRAINT FK_ReturnDetails_Returns REFERENCES dbo.Returns(Id) ON DELETE CASCADE,
    ProductId   INT NOT NULL CONSTRAINT FK_ReturnDetails_Products REFERENCES dbo.Products(Id),
    ProductName NVARCHAR(200) NOT NULL,
    PurchasePrice DECIMAL(12,2) NOT NULL,
    UnitPrice   DECIMAL(12,2) NOT NULL,
    Quantity    DECIMAL(12,3) NOT NULL CONSTRAINT CK_ReturnDetails_Qty CHECK (Quantity > 0),
    Total       DECIMAL(12,2) NOT NULL
);
GO
CREATE INDEX IX_ReturnDetails_ReturnId ON dbo.ReturnDetails(ReturnId);
GO

-- ---------- الطلبات (من التطبيق/الموقع) ----------
IF OBJECT_ID(N'dbo.Orders', N'U') IS NULL
CREATE TABLE dbo.Orders (
    Id            BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Orders PRIMARY KEY,
    OrderGuid     UNIQUEIDENTIFIER NOT NULL CONSTRAINT UQ_Orders_OrderGuid UNIQUE,
    CustomerId    INT NOT NULL CONSTRAINT FK_Orders_Customers REFERENCES dbo.Customers(Id),
    OrderDate     DATETIME2 NOT NULL CONSTRAINT DF_Orders_OrderDate DEFAULT (SYSUTCDATETIME()),
    Status        NVARCHAR(20) NOT NULL CONSTRAINT DF_Orders_Status DEFAULT ('New'), -- New / Preparing / Ready / Delivered / Cancelled
    SubTotal      DECIMAL(12,2) NOT NULL,
    DeliveryPrice DECIMAL(12,2) NOT NULL CONSTRAINT DF_Orders_Delivery DEFAULT (0),
    Total         DECIMAL(12,2) NOT NULL,
    Address       NVARCHAR(300) NULL,
    Latitude      FLOAT NULL,
    Longitude     FLOAT NULL,
    Notes         NVARCHAR(500) NULL,
    CreatedAt     DATETIME2 NOT NULL CONSTRAINT DF_Orders_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Orders_CustomerId ON dbo.Orders(CustomerId);
CREATE INDEX IX_Orders_Status ON dbo.Orders(Status);
CREATE INDEX IX_Orders_OrderDate ON dbo.Orders(OrderDate);
GO

-- ---------- تفاصيل الطلبات ----------
IF OBJECT_ID(N'dbo.OrderDetails', N'U') IS NULL
CREATE TABLE dbo.OrderDetails (
    Id          BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OrderDetails PRIMARY KEY,
    OrderId     BIGINT NOT NULL CONSTRAINT FK_OrderDetails_Orders REFERENCES dbo.Orders(Id) ON DELETE CASCADE,
    ProductId   INT NOT NULL CONSTRAINT FK_OrderDetails_Products REFERENCES dbo.Products(Id),
    ProductName NVARCHAR(200) NOT NULL,
    UnitPrice   DECIMAL(12,2) NOT NULL,
    Quantity    DECIMAL(12,3) NOT NULL CONSTRAINT CK_OrderDetails_Qty CHECK (Quantity > 0),
    Total       DECIMAL(12,2) NOT NULL
);
GO
CREATE INDEX IX_OrderDetails_OrderId ON dbo.OrderDetails(OrderId);
GO

-- ---------- المدفوعات (سداد العملاء والموردين) ----------
IF OBJECT_ID(N'dbo.Payments', N'U') IS NULL
CREATE TABLE dbo.Payments (
    Id            BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payments PRIMARY KEY,
    PartyType     NVARCHAR(10) NOT NULL CONSTRAINT CK_Payments_PartyType CHECK (PartyType IN ('Customer','Supplier')),
    PartyId       INT NOT NULL,
    Amount        DECIMAL(12,2) NOT NULL CONSTRAINT CK_Payments_Amount CHECK (Amount > 0),
    PaymentMethod NVARCHAR(20) NOT NULL,
    PaymentDate   DATETIME2 NOT NULL CONSTRAINT DF_Payments_PaymentDate DEFAULT (SYSUTCDATETIME()),
    Notes         NVARCHAR(300) NULL,
    CreatedByUserId INT NULL CONSTRAINT FK_Payments_Users REFERENCES dbo.Users(Id),
    CreatedAt     DATETIME2 NOT NULL CONSTRAINT DF_Payments_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Payments_Party ON dbo.Payments(PartyType, PartyId);
GO

-- ---------- دفتر الديون (مدين/دائن) ----------
IF OBJECT_ID(N'dbo.Debts', N'U') IS NULL
CREATE TABLE dbo.Debts (
    Id            BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Debts PRIMARY KEY,
    PartyType     NVARCHAR(10) NOT NULL CONSTRAINT CK_Debts_PartyType CHECK (PartyType IN ('Customer','Supplier')),
    PartyId       INT NOT NULL,
    ReferenceType NVARCHAR(20) NOT NULL, -- Sale / Purchase / Payment
    ReferenceId   BIGINT NOT NULL,
    DebitAmount   DECIMAL(12,2) NOT NULL CONSTRAINT DF_Debts_Debit DEFAULT (0),
    CreditAmount  DECIMAL(12,2) NOT NULL CONSTRAINT DF_Debts_Credit DEFAULT (0),
    CreatedAt     DATETIME2 NOT NULL CONSTRAINT DF_Debts_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Debts_Party ON dbo.Debts(PartyType, PartyId);
GO

-- ---------- العروض ----------
IF OBJECT_ID(N'dbo.Offers', N'U') IS NULL
CREATE TABLE dbo.Offers (
    Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Offers PRIMARY KEY,
    ProductId INT NOT NULL CONSTRAINT FK_Offers_Products REFERENCES dbo.Products(Id),
    OldPrice  DECIMAL(12,2) NOT NULL,
    NewPrice  DECIMAL(12,2) NOT NULL,
    StartDate DATE NOT NULL,
    EndDate   DATE NOT NULL,
    ImagePath NVARCHAR(300) NULL,
    IsActive  BIT NOT NULL CONSTRAINT DF_Offers_IsActive DEFAULT (1),
    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Offers_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Offers_ProductId ON dbo.Offers(ProductId);
CREATE INDEX IX_Offers_Dates ON dbo.Offers(StartDate, EndDate);
GO

-- ---------- المفضلة ----------
IF OBJECT_ID(N'dbo.Favorites', N'U') IS NULL
CREATE TABLE dbo.Favorites (
    Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Favorites PRIMARY KEY,
    CustomerId INT NOT NULL CONSTRAINT FK_Favorites_Customers REFERENCES dbo.Customers(Id) ON DELETE CASCADE,
    ProductId  INT NOT NULL CONSTRAINT FK_Favorites_Products REFERENCES dbo.Products(Id),
    CreatedAt  DATETIME2 NOT NULL CONSTRAINT DF_Favorites_CreatedAt DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT UQ_Favorites_Customer_Product UNIQUE (CustomerId, ProductId)
);
GO

-- ---------- التقييمات ----------
IF OBJECT_ID(N'dbo.Ratings', N'U') IS NULL
CREATE TABLE dbo.Ratings (
    Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Ratings PRIMARY KEY,
    CustomerId INT NOT NULL CONSTRAINT FK_Ratings_Customers REFERENCES dbo.Customers(Id),
    ProductId  INT NOT NULL CONSTRAINT FK_Ratings_Products REFERENCES dbo.Products(Id),
    Stars      INT NOT NULL CONSTRAINT CK_Ratings_Stars CHECK (Stars BETWEEN 1 AND 5),
    Comment    NVARCHAR(500) NULL,
    CreatedAt  DATETIME2 NOT NULL CONSTRAINT DF_Ratings_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Ratings_ProductId ON dbo.Ratings(ProductId);
GO

-- ---------- الإشعارات ----------
IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
CREATE TABLE dbo.Notifications (
    Id        BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Notifications PRIMARY KEY,
    Title     NVARCHAR(200) NOT NULL,
    Body      NVARCHAR(1000) NOT NULL,
    TargetRole NVARCHAR(50) NULL,
    UserId    INT NULL CONSTRAINT FK_Notifications_Users REFERENCES dbo.Users(Id),
    IsRead    BIT NOT NULL CONSTRAINT DF_Notifications_IsRead DEFAULT (0),
    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Notifications_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_Notifications_CreatedAt ON dbo.Notifications(CreatedAt);
GO

-- ---------- التوصيل ----------
IF OBJECT_ID(N'dbo.Delivery', N'U') IS NULL
CREATE TABLE dbo.Delivery (
    Id             BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Delivery PRIMARY KEY,
    OrderId        BIGINT NOT NULL CONSTRAINT FK_Delivery_Orders REFERENCES dbo.Orders(Id),
    DeliveryUserId INT NULL CONSTRAINT FK_Delivery_Users REFERENCES dbo.Users(Id),
    Status         NVARCHAR(20) NOT NULL CONSTRAINT DF_Delivery_Status DEFAULT ('Assigned'),
    DistanceKm     DECIMAL(10,2) NULL,
    DeliveryPrice  DECIMAL(12,2) NOT NULL CONSTRAINT DF_Delivery_Price DEFAULT (0),
    AssignedAt     DATETIME2 NOT NULL CONSTRAINT DF_Delivery_AssignedAt DEFAULT (SYSUTCDATETIME()),
    DeliveredAt    DATETIME2 NULL
);
GO
CREATE INDEX IX_Delivery_OrderId ON dbo.Delivery(OrderId);
GO

-- ---------- تتبع التوصيل ----------
IF OBJECT_ID(N'dbo.DeliveryTracking', N'U') IS NULL
CREATE TABLE dbo.DeliveryTracking (
    Id         BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DeliveryTracking PRIMARY KEY,
    DeliveryId BIGINT NOT NULL CONSTRAINT FK_DeliveryTracking_Delivery REFERENCES dbo.Delivery(Id) ON DELETE CASCADE,
    Latitude   FLOAT NOT NULL,
    Longitude  FLOAT NOT NULL,
    RecordedAt DATETIME2 NOT NULL CONSTRAINT DF_DeliveryTracking_RecordedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_DeliveryTracking_DeliveryId ON dbo.DeliveryTracking(DeliveryId, RecordedAt);
GO

-- ---------- سجل العمليات (Audit Log) ----------
IF OBJECT_ID(N'dbo.AuditLog', N'U') IS NULL
CREATE TABLE dbo.AuditLog (
    Id         BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLog PRIMARY KEY,
    UserId     INT NULL,
    UserName   NVARCHAR(150) NULL,
    Action     NVARCHAR(20)  NOT NULL, -- Added / Modified / Deleted
    Entity     NVARCHAR(100) NOT NULL,
    EntityId   NVARCHAR(50)  NULL,
    Details    NVARCHAR(2000) NULL,
    CreatedAt  DATETIME2 NOT NULL CONSTRAINT DF_AuditLog_CreatedAt DEFAULT (SYSUTCDATETIME())
);
GO
CREATE INDEX IX_AuditLog_CreatedAt ON dbo.AuditLog(CreatedAt);
CREATE INDEX IX_AuditLog_Entity ON dbo.AuditLog(Entity, EntityId);
GO

-- =============================================================
-- البيانات الأساسية (Seed)
-- =============================================================

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Name = 'Admin')
BEGIN
    INSERT INTO dbo.Roles (Name, NameAr) VALUES
        ('Admin',    N'مدير'),
        ('Cashier',  N'كاشير'),
        ('Delivery', N'موصل'),
        ('Customer', N'زبون');
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Settings)
BEGIN
    INSERT INTO dbo.Settings (StoreName, StoreNameEn, StorePhone, StoreAddress, WhatsAppNumber, DeliveryPricePerKm, TaxRate)
    VALUES (N'كيو ماركت', N'Q Market', NULL, NULL, NULL, 150.00, 15.00);
END
GO


-- العميل النقدي الافتراضي لنقطة البيع
IF NOT EXISTS (SELECT 1 FROM dbo.Customers WHERE Phone = '0000000000')
BEGIN
    INSERT INTO dbo.Customers (Name, Phone, Address) VALUES (N'عميل نقدي', '0000000000', NULL);
END
GO

PRINT N'تم إنشاء قاعدة بيانات GroceryDB بنجاح.';
GO
