-- هجرة نظام الصلاحيات v5 — كيو ماركت
-- تشغل مرة واحدة على GroceryDB قبل نشر API v5
-- آمنة للتكرار (IF NOT EXISTS)

IF COL_LENGTH('Users', 'Username') IS NULL
    ALTER TABLE Users ADD Username NVARCHAR(50) NOT NULL CONSTRAINT DF_Users_Username DEFAULT '';
IF COL_LENGTH('Users', 'Permissions') IS NULL
    ALTER TABLE Users ADD Permissions NVARCHAR(1000) NOT NULL CONSTRAINT DF_Users_Permissions DEFAULT '';
IF COL_LENGTH('Users', 'SecurityVersion') IS NULL
    ALTER TABLE Users ADD SecurityVersion INT NOT NULL CONSTRAINT DF_Users_SecVer DEFAULT 1;

-- صلاحيات قوالب الأدوار للمستخدمين القائمين
DECLARE @adminPerms NVARCHAR(1000) = 'categories.manage,customers.manage,customers.pay,delivery.manage,expenses.manage,inventory.manage,notifications.send,offers.manage,orders.manage,payments.verify,pos.discount,pos.print,pos.sell,prices.purchase,products.manage,products.view,purchases.manage,reports.profits,reports.view,returns.manage,settings.manage,suppliers.manage,users.manage';
DECLARE @cashierPerms NVARCHAR(1000) = 'customers.manage,pos.print,pos.sell,products.view';
DECLARE @deliveryPerms NVARCHAR(1000) = 'delivery.manage';

UPDATE u SET u.Permissions = @adminPerms
FROM Users u JOIN Roles r ON u.RoleId = r.Id WHERE r.Name = 'Admin' AND u.Permissions = '';
UPDATE u SET u.Permissions = @cashierPerms
FROM Users u JOIN Roles r ON u.RoleId = r.Id WHERE r.Name = 'Cashier' AND u.Permissions = '';
UPDATE u SET u.Permissions = @deliveryPerms
FROM Users u JOIN Roles r ON u.RoleId = r.Id WHERE r.Name = 'Delivery' AND u.Permissions = '';

-- اسم مستخدم افتراضي للموظفين القائمين (غير الزبائن): u{Id} — يغيّره المدير لاحقًا من شاشة المستخدمين
UPDATE u SET u.Username = 'u' + CAST(u.Id AS NVARCHAR(10))
FROM Users u JOIN Roles r ON u.RoleId = r.Id WHERE r.Name <> 'Customer' AND u.Username = '';

-- فهرس فريد لاسم المستخدم (القيم الفارغة للزبائن مستثناة)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Users_Username' AND object_id = OBJECT_ID('Users'))
    CREATE UNIQUE INDEX UX_Users_Username ON Users(Username) WHERE Username <> '';
GO
