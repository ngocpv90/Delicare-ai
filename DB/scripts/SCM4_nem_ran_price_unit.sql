/*
  SCM4-E08-1 (UAT-FULL-4, 18/12): giá NCC của Nem rán (GC0009) nạp từ REAL-1 khai đơn vị mua "Cái" nhưng giá trong báo giá gốc là giá theo KG
  (Tool tổng hợp báo giá › Summary: Sơn Lâm "Chả giò đặc biệt / Tính giá theo Kg" 74.074,74; DABACO 75.168 – đặt cạnh nhau ở Price_Compare;
  file chuẩn hóa REAL-1 › Lỗi và xử lý ghi "GC0009 – CAI ≠ BO (Báo giá) – Giữ CAI"). Hệ thống nhân giá kg với số cái → dòng 9.073 Cái × 74.075 = 672 tr.
  Sửa: đổi đơn vị mua của 2 dòng giá này về đúng đơn vị báo giá (kg) – KHÔNG đổi số tiền. Không có quy đổi riêng theo nguyên liệu (D-103 b, GAP-UOM-01)
  nên Cái ↔ kg không quy đổi được → 2 NCC hiện "Không quy đổi được đơn vị", Lập phiếu báo "Chưa có giá NCC" cho Nem rán tới khi Mua hàng
  nhập giá theo cái ở Nguyên liệu › Giá nhà cung cấp (PROPOSED – BA/PO CONFIRM: giá / cái do Mua hàng xác nhận với NCC).
  Chỉ sửa dòng còn khai "Cái" (chạy lại lần 2 = 0 dòng); không tạo / sửa bảng, cột; không DELETE. Ghi AuditChange (người sửa = "system").
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/SCM4_nem_ran_price_unit.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/SCM4_nem_ran_price_unit.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());
DECLARE @Cai UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.UnitMeasure WHERE Code = N'CAI' AND IsDeleted = 0 ORDER BY CreatedDate);
DECLARE @Kg UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.UnitMeasure WHERE Code = N'kg' AND IsDeleted = 0 ORDER BY CreatedDate);

DECLARE @X TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, SupplierCode NVARCHAR(255), UnitPrice DECIMAL(18, 2));
IF @Cai IS NOT NULL AND @Kg IS NOT NULL
    INSERT INTO @X (Id, SupplierCode, UnitPrice)
    SELECT m.Id, s.Code, m.UnitPrice
    FROM dbo.SupplierMaterial m
    JOIN dbo.Ingredient i ON i.Id = m.IngredientId AND i.IsDeleted = 0
    JOIN dbo.Supplier s ON s.Id = m.SupplierId
    WHERE m.IsDeleted = 0 AND i.Code = N'GC0009' AND s.Code IN (N'NCC-SONLAM', N'NCC-DABACO') AND m.PurchaseUomId = @Cai;

SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo, COUNT(*) AS SoDong FROM @X;
SELECT SupplierCode, UnitPrice FROM @X ORDER BY SupplierCode;

IF @DryRun = 0 AND EXISTS (SELECT 1 FROM @X)
BEGIN
    BEGIN TRANSACTION;
    UPDATE t SET PurchaseUomId = @Kg, ModifiedDate = @Now, ModifiedBy = @By FROM dbo.SupplierMaterial t JOIN @X x ON x.Id = t.Id WHERE t.PurchaseUomId = @Cai;
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.Id, N'Modified', N'SupplierMaterial',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | SCM4-E08-1: Nem rán (GC0009) – giá ' + ISNULL(x.SupplierCode, N'') + N' là giá theo kg (báo giá gốc), đơn vị mua Cái → kg; giữ nguyên đơn giá <br />'
           + N'- PurchaseUomId: From ''' + LOWER(CAST(@Cai AS NVARCHAR(36))) + N''' to ''' + LOWER(CAST(@Kg AS NVARCHAR(36))) + N''' <br />', @Now, @By, 0
    FROM @X x;
    COMMIT;
END
