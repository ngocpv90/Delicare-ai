-- [UAT-E2E] KHT-FIX-3 mục 6.6: dữ liệu nền cho tools/uat/week-split.mjs – chạy SAU week-full.seed.sql (dùng chung nguyên liệu, nhà cung cấp). Chỉ chạy trên DB thử, chạy lại được.
--   Thêm suất Sáng 20.000 ₫ vào hợp đồng của khách [UAT-E2E] Thử Luồng 4 (hợp đồng cũ chỉ có Trưa, Tối) và 3 món sáng có số tính tay tròn:
--   Xôi thịt: 200 g thịt sống/suất · Miến gà: 125 g gà sống/suất · Bánh gạo: 80 g gạo/suất
SET NOCOUNT ON; SET XACT_ABORT ON;
declare @u uniqueidentifier = (select top 1 Id from [User] where UserName='admin'), @kg uniqueidentifier = 'F2921AA3-A1D8-4BF5-9C64-ED3BF1B4D696', @sang uniqueidentifier = 'CC65821A-37AD-4D3D-ADD6-E94EB1376D76';
declare @c uniqueidentifier = (select top 1 Id from [Contract] where CustomerId='c9d9a015-2548-42ac-b84c-08df5cd899cf' and Status='Active' and IsDeleted=0 and exists (select 1 from ContractMeal m where m.ContractId=[Contract].Id and m.IsDeleted=0));
declare @d table (Id uniqueidentifier, R uniqueidentifier, Code varchar(20), Name nvarchar(100), S decimal(9,2), I uniqueidentifier, Q decimal(18,6), Cook decimal(9,2), Prep decimal(9,2), Yield decimal(9,2));
insert @d values
 ('A0000099-0000-0000-0000-0000000000D4','A0000099-0000-0000-0000-0000000000E4','UAT-WF-S1',N'[UAT-E2E] Xôi thịt WF',120,'A0000099-0000-0000-0000-0000000000C1',12,25,20,null),
 ('A0000099-0000-0000-0000-0000000000D5','A0000099-0000-0000-0000-0000000000E5','UAT-WF-S2',N'[UAT-E2E] Miến gà WF',100,'A0000099-0000-0000-0000-0000000000C3',10,20,0,null),
 ('A0000099-0000-0000-0000-0000000000D6','A0000099-0000-0000-0000-0000000000E6','UAT-WF-S3',N'[UAT-E2E] Bánh gạo WF',200,'A0000099-0000-0000-0000-0000000000C2',20,0,0,250);
begin tran;
insert ContractMeal (Id, ContractId, MealType, MealName, UnitPrice, Status, CreatedDate, CreatedBy, IsDeleted)
  select 'A0000099-0000-0000-0000-0000000000F1', @c, 'SANG', N'Suất sáng', 20000, 'Active', getdate(), @u, 0 where not exists (select 1 from ContractMeal where ContractId=@c and MealType='SANG' and IsDeleted=0);
insert Dishe (Id, Code, Name, DishCategoryId, Status, StandardServingSize, CreatedDate, CreatedBy, IsDeleted, Note)
  select Id, Code, Name, @sang, 'Active', S, getdate(), @u, 0, N'[DEMO] KHT-FIX-3' from @d x where not exists (select 1 from Dishe where Id=x.Id);
insert Recipe (Id, DishId, VersionNo, VersionCode, Status, LockedAt, IsActive, YieldQuantity, StandardOutputQty, PortionSize, CreatedDate, CreatedBy, IsDeleted)
  select R, Id, 1, 'V1', 'Locked', '2026-12-01', 1, 100, 100, S, getdate(), @u, 0 from @d x where not exists (select 1 from Recipe where Id=x.R);
insert RecipeLine (Id, RecipeId, IngredientId, Quantity, UnitId, UomId, ExpectedWasteRate, WastePercent, YieldPercent, SequenceNo, SortOrder, CreatedDate, CreatedBy, IsDeleted)
  select newid(), R, I, Q, @kg, @kg, Cook, Prep, Yield, 1, 1, getdate(), @u, 0 from @d x where not exists (select 1 from RecipeLine where RecipeId=x.R);
commit;
select (select count(*) from ContractMeal where ContractId=@c and MealType='SANG' and IsDeleted=0) suat_sang, (select count(*) from Dishe where Code like 'UAT-WF-S%') mon;
