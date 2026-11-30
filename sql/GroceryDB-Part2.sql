-- =====================================================================
-- Q Market - ترقية قاعدة البيانات للجزء الثاني (Part 2)
-- تنفَّذ بعد sql/GroceryDB.sql على SQL Server
-- تضيف: طريقة الدفع ونوع الاستلام للطلبات + جدول تقييمات الطلبات
-- =====================================================================
USE GroceryDB;
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Orders') AND name = 'PaymentMethod')
    ALTER TABLE Orders ADD PaymentMethod NVARCHAR(30) NOT NULL CONSTRAINT DF_Orders_PaymentMethod DEFAULT 'CashOnDelivery';
GO
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Orders') AND name = 'FulfillmentType')
    ALTER TABLE Orders ADD FulfillmentType NVARCHAR(20) NOT NULL CONSTRAINT DF_Orders_FulfillmentType DEFAULT 'Delivery';
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Settings') AND name = 'CurrencyLabel')
    ALTER TABLE Settings ADD CurrencyLabel NVARCHAR(20) NOT NULL CONSTRAINT DF_Settings_Currency DEFAULT N'ريال';
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'OrderRatings')
BEGIN
    CREATE TABLE OrderRatings (
        Id BIGINT IDENTITY(1,1) PRIMARY KEY,
        OrderId BIGINT NOT NULL REFERENCES Orders(Id),
        CustomerId INT NOT NULL REFERENCES Customers(Id),
        OrderStars TINYINT NOT NULL CHECK (OrderStars BETWEEN 1 AND 5),
        CourierStars TINYINT NOT NULL CHECK (CourierStars BETWEEN 1 AND 5),
        Comment NVARCHAR(500) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
    CREATE UNIQUE INDEX UQ_OrderRatings_Order_Customer ON OrderRatings(OrderId, CustomerId);
END
GO
