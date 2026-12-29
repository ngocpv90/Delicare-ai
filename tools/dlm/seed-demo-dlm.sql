/* DLM-7 (D-230): dữ liệu [DEMO] để kiểm AC trên DB THỬ RIÊNG (không chạy trên DB dùng chung).
   Tuần 04–10/06/2029, 1.000 suất trưa mỗi ngày: khách A 200, khách B 800; 4 món: cá kho 300 g, thịt kho trứng 140 g + 1 quả, nem 2 cái, cơm 250 g (gạo). Chạy lại = 0 việc. */
SET NOCOUNT ON; SET XACT_ABORT ON; SET QUOTED_IDENTIFIER ON;
IF DB_NAME() NOT LIKE N'%[_]DLM%' THROW 51000, N'Chỉ chạy trên DB thử riêng của DLM', 1;
IF EXISTS (SELECT 1 FROM dbo.Dishe WHERE Code = N'DLM-CA') BEGIN PRINT N'Đã có dữ liệu DLM – bỏ qua'; RETURN; END;
BEGIN TRAN;
DECLARE @u uniqueidentifier = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'admin'), @n datetime = GETDATE(), @mon date = '2029-06-04';
DECLARE @kg uniqueidentifier = (SELECT TOP 1 Id FROM dbo.UnitMeasure WHERE Code = N'kg' AND IsDeleted = 0), @qua uniqueidentifier = (SELECT TOP 1 Id FROM dbo.UnitMeasure WHERE Code = N'QUA' AND IsDeleted = 0), @cai uniqueidentifier = (SELECT TOP 1 Id FROM dbo.UnitMeasure WHERE Code = N'CAI' AND IsDeleted = 0);
DECLARE @chinh uniqueidentifier = (SELECT TOP 1 Id FROM dbo.DishCategorie WHERE Name = N'Món chính' AND IsDeleted = 0), @phu uniqueidentifier = (SELECT TOP 1 Id FROM dbo.DishCategorie WHERE Name = N'Món phụ' AND IsDeleted = 0), @com uniqueidentifier = (SELECT TOP 1 Id FROM dbo.DishCategorie WHERE Name LIKE N'%cơm%' AND IsDeleted = 0);
DECLARE @sup uniqueidentifier = NEWID(), @menu uniqueidentifier = NEWID();
DECLARE @shift uniqueidentifier = (SELECT TOP 1 ShiftId FROM dbo.OrderLine WHERE MealType = N'TRUA' AND ShiftId IS NOT NULL AND IsDeleted = 0 GROUP BY ShiftId ORDER BY COUNT(*) DESC);
DECLARE @ing TABLE (K nvarchar(20), Id uniqueidentifier DEFAULT NEWID(), Name nvarchar(100), Unit uniqueidentifier, Waste decimal(9,2), Price decimal(18,2));
INSERT @ing (K, Name, Unit, Waste, Price) VALUES (N'CA', N'[DEMO] Cá nục DLM', @kg, 20, 60000), (N'THIT', N'[DEMO] Thịt ba chỉ DLM', @kg, 5, 120000), (N'TRUNG', N'[DEMO] Trứng gà DLM', @qua, 0, 3000), (N'NEM', N'[DEMO] Nhân nem DLM', @kg, 0, 90000), (N'BANH', N'[DEMO] Bánh đa nem DLM', @cai, 0, 500), (N'GAO', N'[DEMO] Gạo tẻ DLM', @kg, 0, 18000);
INSERT dbo.Ingredient (Id, Code, Name, BaseUnitId, StandardWastePercent, Status, IsDeleted, CreatedBy, CreatedDate) SELECT Id, N'DLM-' + K, Name, Unit, Waste, N'Active', 0, @u, @n FROM @ing;
INSERT dbo.Supplier (Id, Code, Name, Status, IsDeleted, CreatedBy, CreatedDate) VALUES (@sup, N'DLM-NCC', N'[DEMO] Nhà cung cấp DLM', N'Active', 0, @u, @n);
INSERT dbo.SupplierMaterial (Id, SupplierId, IngredientId, IsPreferred, UnitPrice, PurchaseUomId, IsDeleted, CreatedBy, CreatedDate) SELECT NEWID(), @sup, Id, 1, Price, Unit, 0, @u, @n FROM @ing;
DECLARE @dish TABLE (K nvarchar(20), Id uniqueidentifier DEFAULT NEWID(), Rec uniqueidentifier DEFAULT NEWID(), Name nvarchar(100), Cat uniqueidentifier, Unit uniqueidentifier, Qty decimal(9,2), Ord int);
INSERT @dish (K, Name, Cat, Unit, Qty, Ord) VALUES (N'CA', N'[DEMO] Cá kho DLM', @chinh, NULL, 1, 1), (N'THIT', N'[DEMO] Thịt kho trứng DLM', @chinh, NULL, 1, 2), (N'NEM', N'[DEMO] Nem rán DLM', @phu, @cai, 2, 3), (N'COM', N'[DEMO] Cơm trắng DLM', @com, NULL, 1, 4);
INSERT dbo.Dishe (Id, Code, Name, DishCategoryId, DefaultUnitId, Status, IsDeleted, CreatedBy, CreatedDate) SELECT Id, N'DLM-' + K, Name, Cat, Unit, N'Active', 0, @u, @n FROM @dish;
INSERT dbo.Recipe (Id, DishId, VersionNo, VersionCode, Status, IsActive, StandardOutputQty, EffectiveFrom, LockedAt, LockedBy, IsDeleted, CreatedBy, CreatedDate) SELECT Rec, Id, 1, N'DLM-' + K + N'-V1', N'Locked', 1, 100, '2026-12-01', '2026-12-01', @u, 0, @u, @n FROM @dish;
INSERT dbo.RecipeLine (Id, RecipeId, IngredientId, Quantity, UnitId, UomId, WastePercent, ExpectedWasteRate, SequenceNo, SortOrder, IsDeleted, CreatedBy, CreatedDate)
SELECT NEWID(), d.Rec, i.Id, x.Q, i.Unit, i.Unit, i.Waste, x.W, x.S, x.S, 0, @u, @n
FROM (VALUES (N'CA', N'CA', 30, 25, 1), (N'THIT', N'THIT', 9, 30, 1), (N'THIT', N'TRUNG', 100, 0, 2), (N'NEM', N'NEM', 8, 10, 1), (N'NEM', N'BANH', 200, 0, 2), (N'COM', N'GAO', 25, 0, 1)) x (D, I, Q, W, S) JOIN @dish d ON d.K = x.D JOIN @ing i ON i.K = x.I;
INSERT dbo.Menu (Id, Code, Name, VersionNo, Status, MenuType, EffectiveFrom, EffectiveTo, IsDeleted, CreatedBy, CreatedDate) VALUES (@menu, N'DLM-NU', N'[DEMO] Thực đơn tuần DLM', 1, N'Published', N'COMMON', @mon, DATEADD(day, 6, @mon), 0, @u, @n);
INSERT dbo.MenuLine (Id, MenuId, DishId, MealType, DayOfWeek, SequenceNo, SortOrder, PortionQty, IsDeleted, CreatedBy, CreatedDate) SELECT NEWID(), @menu, d.Id, N'TRUA', w.D, 1, d.Ord, d.Qty, 0, @u, @n FROM @dish d CROSS JOIN (VALUES (1),(2),(3),(4),(5),(6),(7)) w (D);
DECLARE @c TABLE (K nchar(1), Cust uniqueidentifier DEFAULT NEWID(), Loc uniqueidentifier DEFAULT NEWID(), Con uniqueidentifier DEFAULT NEWID(), Meal uniqueidentifier DEFAULT NEWID(), Q int);
INSERT @c (K, Q) VALUES (N'A', 200), (N'B', 800);
INSERT dbo.Customer (Id, Code, Name, CIF, CustomerType, DisplayName, Status, IsDeleted, CreatedBy, CreatedDate) SELECT Cust, N'DLM-' + K, N'[DEMO] Khách DLM ' + K, N'DLM-' + K, N'BUSINESS', N'[DEMO] Khách DLM ' + K, N'Active', 0, @u, @n FROM @c;
INSERT dbo.CustomerDeliveryLocation (Id, CustomerId, Code, Name, DeliveryWindowFrom, IsDeleted, CreatedBy, CreatedDate) SELECT Loc, Cust, N'DLM-DG' + K, N'Xưởng ' + K, '11:00', 0, @u, @n FROM @c;
INSERT dbo.Contract (Id, CustomerId, ContractNumber, Status, EffectiveFrom, EffectiveTo, IsDeleted, CreatedBy, CreatedDate) SELECT Con, Cust, N'DLM-HD' + K, N'Active', '2026-12-01', '2029-12-31', 0, @u, @n FROM @c;
INSERT dbo.ContractMeal (Id, ContractId, MealType, UnitPrice, IsDeleted, CreatedBy, CreatedDate) SELECT Meal, Con, N'TRUA', 120000, 0, @u, @n FROM @c;
DECLARE @o TABLE (Id uniqueidentifier DEFAULT NEWID(), K nchar(1), D int, Cust uniqueidentifier, Loc uniqueidentifier, Con uniqueidentifier, Q int);
INSERT @o (K, D, Cust, Loc, Con, Q) SELECT c.K, w.D, c.Cust, c.Loc, c.Con, c.Q FROM @c c CROSS JOIN (VALUES (0),(1),(2),(3),(4)) w (D);
INSERT dbo.[Order] (Id, OrderNumber, OrderNo, CustomerId, ContractId, DeliveryLocationId, OrderDate, MealDate, DeliveryDate, Status, IsDeleted, CreatedBy, CreatedDate) SELECT Id, CONCAT(N'DLM-DH', K, D), CONCAT(N'DLM-DH', K, D), Cust, Con, Loc, @n, DATEADD(day, D, @mon), DATEADD(day, D, @mon), N'Locked', 0, @u, @n FROM @o;
INSERT dbo.OrderLine (Id, OrderId, MenuId, MealType, ShiftId, Quantity, UnitPrice, IsDeleted, CreatedBy, CreatedDate) SELECT NEWID(), Id, @menu, N'TRUA', @shift, Q, 120000, 0, @u, @n FROM @o;
COMMIT;
PRINT N'Đã tạo dữ liệu [DEMO] DLM';
