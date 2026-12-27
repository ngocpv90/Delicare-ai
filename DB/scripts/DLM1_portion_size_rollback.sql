-- DLM-1 – QUAY LUI migration 20261227_01_dish_portion_size.sql. KHÔNG tự chạy khi triển khai; chỉ chạy tay khi anh đồng ý, sau khi backup và đã tắt BusinessRules:DishPortionEnabled.
-- sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/DLM1_portion_size_rollback.sql -W   (DryRun=1 chỉ in; DryRun=0 chạy thật). Còn dữ liệu thì dừng, trừ khi sửa @AllowDataLoss = 1 trong tệp.
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @DryRun bit = $(DryRun), @AllowDataLoss bit = 0, @sizes int = 0, @requests int = 0;
IF COL_LENGTH(N'dbo.Recipe', N'PortionSize') IS NOT NULL
    EXEC sp_executesql N'SELECT @n = COUNT(*) FROM dbo.Recipe WHERE PortionSize IS NOT NULL', N'@n int OUTPUT', @n = @sizes OUTPUT;
IF OBJECT_ID(N'dbo.MealSpecialRequest', N'U') IS NOT NULL
    EXEC sp_executesql N'SELECT @n = COUNT(*) FROM dbo.MealSpecialRequest', N'@n int OUTPUT', @n = @requests OUTPUT;
PRINT CONCAT(N'Bản công thức có định lượng: ', @sizes, N'; yêu cầu đặc biệt: ', @requests);
IF (@sizes > 0 OR @requests > 0) AND @AllowDataLoss = 0
BEGIN
    PRINT N'Dừng: còn dữ liệu. Sao lưu rồi đặt @AllowDataLoss = 1 nếu vẫn muốn quay lui.';
    RETURN;
END;
IF @DryRun = 1
BEGIN
    PRINT N'DryRun: chưa thay đổi gì.';
    RETURN;
END;
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.MealSpecialRequest', N'U') IS NOT NULL
    EXEC (N'DROP TABLE dbo.MealSpecialRequest');
IF COL_LENGTH(N'dbo.Recipe', N'PortionSize') IS NOT NULL
    EXEC (N'ALTER TABLE dbo.Recipe DROP COLUMN PortionSize');
IF EXISTS (SELECT 1 FROM sys.extended_properties WHERE class = 0 AND name = N'DelicareMigration:20261227_01_dish_portion_size.sql')
    EXEC sys.sp_dropextendedproperty @name = N'DelicareMigration:20261227_01_dish_portion_size.sql';
COMMIT;
PRINT N'Đã quay lui DLM-1.';
