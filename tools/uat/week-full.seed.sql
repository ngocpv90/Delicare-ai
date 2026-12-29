-- (Thịt, gà để nhóm "Nguyên liệu khác" – không qua phiếu sơ chế; luồng sơ chế kiểm ở full-flow và kho-day)
-- [UAT-E2E] KHT-FINAL mục 10: dữ liệu nền cho tools/uat/week-full.mjs – 3 nguyên liệu, 3 món có số tính tay tròn, 1 NCC riêng. Chỉ chạy trên DB thử, chạy lại được.
--   Thịt kho 120 g chín, hao nấu 25 %, hao sơ chế 20 % → cần mua 200 g sống/suất · Cơm 200 g chín, nở 2,5 lần → 80 g gạo · Gà rán 100 g chín, hao nấu 20 % → 125 g
SET NOCOUNT ON; SET XACT_ABORT ON;
declare @u uniqueidentifier = (select top 1 Id from [User] where UserName='admin');
declare @kg uniqueidentifier = 'F2921AA3-A1D8-4BF5-9C64-ED3BF1B4D696', @khac uniqueidentifier = '21115DDA-A975-4442-8811-F8C809CD258B', @gao uniqueidentifier = 'CCC037D9-82BB-49DD-B67B-40008D43BC8A';
declare @chinh uniqueidentifier = '7C4DA110-2BBB-4C32-8026-5D4F42DCEEF6', @phu uniqueidentifier = '61729D6B-FA1A-48E9-8454-A920A2313D7C', @sup uniqueidentifier = 'A0000099-0000-0000-0000-0000000000A1';
declare @i table (Id uniqueidentifier, Code varchar(20), Name nvarchar(100), Waste decimal(9,2), Storage varchar(20), Price decimal(18,2));
insert @i values ('A0000099-0000-0000-0000-0000000000C1','UAT-WF-THIT',N'[UAT-E2E] Thịt heo WF',20,'CHILLED',150000),
 ('A0000099-0000-0000-0000-0000000000C2','UAT-WF-GAO',N'[UAT-E2E] Gạo WF',0,'DRY',20000),
 ('A0000099-0000-0000-0000-0000000000C3','UAT-WF-GA',N'[UAT-E2E] Thịt gà WF',0,'CHILLED',100000);
declare @d table (Id uniqueidentifier, R uniqueidentifier, Code varchar(20), Name nvarchar(100), Cat uniqueidentifier, S decimal(9,2), I uniqueidentifier, Q decimal(18,6), Cook decimal(9,2), Prep decimal(9,2), Yield decimal(9,2));
insert @d values
 ('A0000099-0000-0000-0000-0000000000D1','A0000099-0000-0000-0000-0000000000E1','UAT-WF-TK',N'[UAT-E2E] Thịt kho WF',@chinh,120,'A0000099-0000-0000-0000-0000000000C1',12,25,20,null),
 ('A0000099-0000-0000-0000-0000000000D2','A0000099-0000-0000-0000-0000000000E2','UAT-WF-CO',N'[UAT-E2E] Cơm WF',@phu,200,'A0000099-0000-0000-0000-0000000000C2',20,0,0,250),
 ('A0000099-0000-0000-0000-0000000000D3','A0000099-0000-0000-0000-0000000000E3','UAT-WF-GR',N'[UAT-E2E] Gà rán WF',@chinh,100,'A0000099-0000-0000-0000-0000000000C3',10,20,0,null);
begin tran;
if not exists (select 1 from Supplier where Id=@sup)
  insert Supplier (Id, Code, Name, Status, CreatedDate, CreatedBy, IsDeleted) values (@sup, 'UATWF', N'[UAT-E2E] NCC WF', 'Active', getdate(), @u, 0);
insert Ingredient (Id, Code, Name, BaseUnitId, IngredientCategoryId, StandardWastePercent, StorageType, ShelfLifeDays, IsExpiryManaged, QcRequired, Status, CreatedDate, CreatedBy, IsDeleted, Note)
  select Id, Code, Name, @kg, case Storage when 'DRY' then @gao else @khac end, Waste, Storage, case Storage when 'DRY' then 180 else 5 end, 1, 1, 'Active', getdate(), @u, 0, N'[DEMO] KHT-FINAL' from @i x where not exists (select 1 from Ingredient where Id=x.Id);
insert SupplierMaterial (Id, SupplierId, IngredientId, IsPreferred, UnitPrice, PurchaseUomId, Status, CreatedDate, CreatedBy, IsDeleted)
  select newid(), @sup, Id, 1, Price, @kg, 'Active', getdate(), @u, 0 from @i x where not exists (select 1 from SupplierMaterial where IngredientId=x.Id);
insert Dishe (Id, Code, Name, DishCategoryId, Status, StandardServingSize, CreatedDate, CreatedBy, IsDeleted, Note)
  select Id, Code, Name, Cat, 'Active', S, getdate(), @u, 0, N'[DEMO] KHT-FINAL' from @d x where not exists (select 1 from Dishe where Id=x.Id);
insert Recipe (Id, DishId, VersionNo, VersionCode, Status, LockedAt, IsActive, YieldQuantity, StandardOutputQty, PortionSize, CreatedDate, CreatedBy, IsDeleted)
  select R, Id, 1, 'V1', 'Locked', '2026-12-01', 1, 100, 100, S, getdate(), @u, 0 from @d x where not exists (select 1 from Recipe where Id=x.R);
insert RecipeLine (Id, RecipeId, IngredientId, Quantity, UnitId, UomId, ExpectedWasteRate, WastePercent, YieldPercent, SequenceNo, SortOrder, CreatedDate, CreatedBy, IsDeleted)
  select newid(), R, I, Q, @kg, @kg, Cook, Prep, Yield, 1, 1, getdate(), @u, 0 from @d x where not exists (select 1 from RecipeLine where RecipeId=x.R);
commit;
select (select count(*) from Ingredient where Code like 'UAT-WF-%') ing, (select count(*) from Dishe where Code like 'UAT-WF-%') dish, (select count(*) from RecipeLine where RecipeId in (select R from @d)) line;
