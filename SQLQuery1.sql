-- ==================================================
-- Create Business Tables
-- ==================================================

CREATE TABLE [dbo].[Customers](
	[CustomerId] [int] IDENTITY(1,1) NOT NULL,
	[CustomerName] [nvarchar](max) NOT NULL,
	[ContactNumber] [nvarchar](max) NULL,
	[ContactAddress] [nvarchar](max) NULL,
 CONSTRAINT [PK_dbo.Customers] PRIMARY KEY CLUSTERED ([CustomerId] ASC)
)
GO

CREATE TABLE [dbo].[ProductCategories](
	[ProductCategoryId] [int] IDENTITY(1,1) NOT NULL,
	[CategoryName] [nvarchar](max) NOT NULL,
	[CategoryDescription] [nvarchar](max) NULL,
 CONSTRAINT [PK_dbo.ProductCategories] PRIMARY KEY CLUSTERED ([ProductCategoryId] ASC)
)
GO

CREATE TABLE [dbo].[Products](
	[ProductId] [int] IDENTITY(1,1) NOT NULL,
	[ProductName] [nvarchar](max) NOT NULL,
	[Unit] [nvarchar](max) NULL,
	[UnitPrice] [decimal](18, 2) NOT NULL,
	[AvailableQuantity] [int] NOT NULL,
	[ProductImage] [nvarchar](max) NULL,
	[ProductCategoryId] [int] NULL,
 CONSTRAINT [PK_dbo.Products] PRIMARY KEY CLUSTERED ([ProductId] ASC)
)
GO

CREATE TABLE [dbo].[Orders](
	[OrderId] [int] IDENTITY(1,1) NOT NULL,
	[CustomerId] [int] NULL,
	[OrderDate] [datetime] NOT NULL,
	[TotalAmount] [decimal](18, 2) NOT NULL,
 CONSTRAINT [PK_dbo.Orders] PRIMARY KEY CLUSTERED ([OrderId] ASC)
)
GO

CREATE TABLE [dbo].[OrderDetails](
	[OrderDetailId] [int] IDENTITY(1,1) NOT NULL,
	[OrderId] [int] NULL,
	[ProductCategoryId] [int] NULL,
	[ProductId] [int] NULL,
	[OrderQuantity] [int] NOT NULL,
	[OrderUnit] [nvarchar](max) NULL,
	[UnitPrice] [decimal](18, 2) NOT NULL,
	[Amount] [decimal](18, 2) NOT NULL,
 CONSTRAINT [PK_dbo.OrderDetails] PRIMARY KEY CLUSTERED ([OrderDetailId] ASC)
)
GO

-- ==================================================
-- Add Foreign Keys
-- ==================================================

ALTER TABLE [dbo].[Products] WITH CHECK 
ADD CONSTRAINT [FK_dbo.Products_dbo.ProductCategories_ProductCategoryId] 
FOREIGN KEY([ProductCategoryId]) 
REFERENCES [dbo].[ProductCategories] ([ProductCategoryId])
GO

ALTER TABLE [dbo].[Orders] WITH CHECK 
ADD CONSTRAINT [FK_dbo.Orders_dbo.Customers_CustomerId] 
FOREIGN KEY([CustomerId]) 
REFERENCES [dbo].[Customers] ([CustomerId])
GO

ALTER TABLE [dbo].[OrderDetails] WITH CHECK 
ADD CONSTRAINT [FK_dbo.OrderDetails_dbo.Orders_OrderId] 
FOREIGN KEY([OrderId]) 
REFERENCES [dbo].[Orders] ([OrderId])
GO

ALTER TABLE [dbo].[OrderDetails] WITH CHECK 
ADD CONSTRAINT [FK_dbo.OrderDetails_dbo.Products_ProductId] 
FOREIGN KEY([ProductId]) 
REFERENCES [dbo].[Products] ([ProductId])
GO

ALTER TABLE [dbo].[OrderDetails] WITH CHECK 
ADD CONSTRAINT [FK_dbo.OrderDetails_dbo.ProductCategories_ProductCategoryId] 
FOREIGN KEY([ProductCategoryId]) 
REFERENCES [dbo].[ProductCategories] ([ProductCategoryId])
GO


-- Add IsActive column to Products table
ALTER TABLE [dbo].[Products]
ADD [IsActive] [bit] NOT NULL DEFAULT(1);
GO

PRINT 'IsActive column added to Products table successfully!'
-- Run this to verify the column was added
   SELECT TOP 1 * FROM Products
   GO



-- ==================================================
-- Create Stored Procedure
-- ==================================================

CREATE PROCEDURE [dbo].[GetCustomerOrderSummary]
    @CustomerId INT
AS
BEGIN
    -- 1. Customer Information
    SELECT
        c.CustomerId,
        c.CustomerName,
        c.ContactNumber,
        c.ContactAddress,
        COUNT(DISTINCT o.OrderId) as TotalOrders,
        ISNULL(SUM(o.TotalAmount), 0) as TotalSpent,
        MAX(o.OrderDate) as LastOrderDate
    FROM Customers c
    LEFT JOIN Orders o ON c.CustomerId = o.CustomerId
    WHERE c.CustomerId = @CustomerId
    GROUP BY c.CustomerId, c.CustomerName, c.ContactNumber, c.ContactAddress
    
    -- 2. Orders List
    SELECT
        o.OrderId,
        o.OrderDate,
        o.TotalAmount,
        COUNT(od.OrderDetailId) as NumberOfItems
    FROM Orders o
    LEFT JOIN OrderDetails od ON o.OrderId = od.OrderId
    WHERE o.CustomerId = @CustomerId
    GROUP BY o.OrderId, o.OrderDate, o.TotalAmount
    ORDER BY o.OrderDate DESC
    
    -- 3. Order Details
    SELECT
        od.OrderId,
        od.OrderDetailId,
        p.ProductName,
        pc.CategoryName,
        od.OrderQuantity,
        od.OrderUnit,
        od.UnitPrice,
        od.Amount,
        p.AvailableQuantity as CurrentStock
    FROM OrderDetails od
    INNER JOIN Products p ON od.ProductId = p.ProductId
    INNER JOIN ProductCategories pc ON od.ProductCategoryId = pc.ProductCategoryId
    INNER JOIN Orders o ON od.OrderId = o.OrderId
    WHERE o.CustomerId = @CustomerId
    ORDER BY o.OrderDate DESC, od.OrderDetailId
END
GO

-- ==================================================
-- Create RolePermissions Table
-- ==================================================

CREATE TABLE [dbo].[RolePermissions](
    [Id] [int] IDENTITY(1,1) NOT NULL,
    [RoleId] [nvarchar](450) NOT NULL,
    [ControllerName] [nvarchar](100) NOT NULL,
    [ActionName] [nvarchar](100) NOT NULL,
 CONSTRAINT [PK_RolePermissions] PRIMARY KEY CLUSTERED ([Id] ASC)
)
GO

-- Add Foreign Key to AspNetRoles
ALTER TABLE [dbo].[RolePermissions] WITH CHECK 
ADD CONSTRAINT [FK_RolePermissions_AspNetRoles_RoleId] 
FOREIGN KEY([RoleId]) 
REFERENCES [dbo].[AspNetRoles] ([Id])
ON DELETE CASCADE
GO

PRINT 'Database setup completed successfully!'



SELECT TABLE_NAME 
FROM INFORMATION_SCHEMA.TABLES 
WHERE TABLE_TYPE = 'BASE TABLE'
ORDER BY TABLE_NAME