/*
  PLAN-MRP (13/12): đơn tạo khi tuần chưa có thực đơn chung Đã công bố → dòng đơn trống MenuId → kế hoạch SX / tính nhu cầu NL bỏ qua
  ("Không có đơn Đã chốt nào … có thực đơn cho ngày đó"). Từ bản sửa này Menu/Publish tự gắn; script gắn cho dữ liệu đã có:
  dòng đơn trống MenuId của đơn chưa vào sản xuất (Nháp / Đã gửi / Đã xác nhận / Đã chốt) → thực đơn chung (MenuType = COMMON) Đã công bố
  hiệu lực tại ngày ăn (mới nhất trước) có món đúng loại suất ở thứ của ngày ăn – cùng quy tắc MenuAssignmentService.CommonMenuAsync.
  Không tạo / sửa bảng, cột; không DELETE. Ghi AuditChange (người sửa = "system"). Chạy lại lần 2 không đổi gì.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/PLANMRP_attach_menu.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/PLANMRP_attach_menu.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

DECLARE @X TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, MenuId UNIQUEIDENTIFIER NOT NULL, MenuCode NVARCHAR(100), MealDate DATE, MealType NVARCHAR(50));
INSERT INTO @X (Id, MenuId, MenuCode, MealDate, MealType)
SELECT l.Id, m.Id, m.Code, CAST(o.MealDate AS DATE), l.MealType
FROM dbo.OrderLine l
JOIN dbo.[Order] o ON o.Id = l.OrderId AND o.IsDeleted = 0
CROSS APPLY (
    SELECT TOP 1 mm.Id, mm.Code
    FROM dbo.Menu mm
    WHERE mm.IsDeleted = 0 AND mm.MenuType = N'COMMON' AND mm.Status = N'Published'
      AND (mm.EffectiveFrom IS NULL OR mm.EffectiveFrom <= o.MealDate) AND (mm.EffectiveTo IS NULL OR mm.EffectiveTo >= CAST(o.MealDate AS DATE))
      AND EXISTS (SELECT 1 FROM dbo.MenuLine ml WHERE ml.MenuId = mm.Id AND ml.IsDeleted = 0
                  AND UPPER(LTRIM(RTRIM(ml.MealType))) = UPPER(LTRIM(RTRIM(l.MealType)))
                  -- Thứ trong tuần như MenuService.MenuDayOf: T2 = 1 … CN = 7 (không phụ thuộc DATEFIRST).
                  AND ml.DayOfWeek = ((DATEDIFF(DAY, '19000101', o.MealDate) % 7) + 1))
    ORDER BY mm.EffectiveFrom DESC, mm.CreatedDate DESC
) m
WHERE l.IsDeleted = 0 AND l.MenuId IS NULL AND o.Status IN (N'Draft', N'Submitted', N'Confirmed', N'Locked');

SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo, COUNT(*) AS SoDong FROM @X;
SELECT MenuCode, MealDate, MealType, COUNT(*) AS SoDong FROM @X GROUP BY MenuCode, MealDate, MealType ORDER BY MealDate, MealType;

IF @DryRun = 0 AND EXISTS (SELECT 1 FROM @X)
BEGIN
    BEGIN TRANSACTION;
    UPDATE t SET MenuId = x.MenuId, ModifiedDate = @Now, ModifiedBy = @By FROM dbo.OrderLine t JOIN @X x ON x.Id = t.Id WHERE t.MenuId IS NULL;
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.Id, N'Modified', N'OrderLine',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | PLAN-MRP gắn thực đơn chung đã công bố ' + ISNULL(x.MenuCode, N'') + N' cho dòng đơn trống thực đơn <br />', @Now, @By, 0
    FROM @X x;
    COMMIT;
END
