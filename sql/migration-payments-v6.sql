-- Q Market — هجرة تدفقات الدفع (v6)
-- حقول الدفع على الطلبات + جدول حسابات التحصيل (محافظ/حسابات بنكية)
-- idempotent: آمن للتشغيل أكثر من مرة

IF COL_LENGTH('Orders', 'PaymentChannel') IS NULL
    ALTER TABLE Orders ADD PaymentChannel NVARCHAR(20) NULL;
IF COL_LENGTH('Orders', 'CollectionAccountId') IS NULL
    ALTER TABLE Orders ADD CollectionAccountId INT NULL;
IF COL_LENGTH('Orders', 'ReceiptImagePath') IS NULL
    ALTER TABLE Orders ADD ReceiptImagePath NVARCHAR(300) NULL;
IF COL_LENGTH('Orders', 'PaymentStatus') IS NULL
    ALTER TABLE Orders ADD PaymentStatus NVARCHAR(25) NOT NULL
        CONSTRAINT DF_Orders_PaymentStatus DEFAULT 'Unpaid';
IF COL_LENGTH('Orders', 'PaymentVerifiedByUserId') IS NULL
    ALTER TABLE Orders ADD PaymentVerifiedByUserId INT NULL;
IF COL_LENGTH('Orders', 'PaymentVerifiedAt') IS NULL
    ALTER TABLE Orders ADD PaymentVerifiedAt DATETIME2 NULL;
IF COL_LENGTH('Orders', 'PaymentNote') IS NULL
    ALTER TABLE Orders ADD PaymentNote NVARCHAR(300) NULL;

IF OBJECT_ID('CollectionAccounts', 'U') IS NULL
BEGIN
    CREATE TABLE CollectionAccounts
    (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        Kind NVARCHAR(20) NOT NULL,          -- Wallet / Bank
        Name NVARCHAR(100) NOT NULL,         -- مثل: محفظة جيب، بنك الكريمي
        AccountNumber NVARCHAR(100) NOT NULL,
        AccountName NVARCHAR(100) NULL,      -- اسم صاحب الحساب/المحفظة
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
END

-- إضافة مفتاح payments.verify لصلاحيات الأدمن القائمين (أضيف في v6؛ آمن للتكرار)
UPDATE u SET u.Permissions = u.Permissions + ',payments.verify'
FROM Users u JOIN Roles r ON u.RoleId = r.Id
WHERE r.Name = 'Admin' AND u.Permissions <> '' AND CHARINDEX('payments.verify', u.Permissions) = 0;
