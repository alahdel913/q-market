-- GroceryDB-Part3.sql — دخول الزبائن بحساب Google
-- يضيف عمود البريد الإلكتروني للزبائن والمستخدمين. آمن لإعادة التنفيذ.
IF COL_LENGTH('dbo.Customers', 'Email') IS NULL
    ALTER TABLE dbo.Customers ADD Email NVARCHAR(150) NULL;
GO
IF COL_LENGTH('dbo.Users', 'Email') IS NULL
    ALTER TABLE dbo.Users ADD Email NVARCHAR(150) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Customers_Email' AND object_id = OBJECT_ID('dbo.Customers'))
    CREATE UNIQUE INDEX IX_Customers_Email ON dbo.Customers(Email) WHERE Email IS NOT NULL;
GO
