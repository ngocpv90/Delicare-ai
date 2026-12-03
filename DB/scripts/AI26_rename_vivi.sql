/*
  AI-26.1 (D-153 a – anh chốt 2026-12-03): agent "Vivi – Điều phối trung tâm" hiển thị "Trợ lý điều hành"; mã nội bộ VIVI giữ nguyên.
  Script DỮ LIỆU: chỉ đổi BotConfiguration.BotName của BotCode = 'VIVI' khi tên đang là tên cũ (bắt đầu bằng "Vivi"); tên admin tự đặt khác → giữ nguyên.
  Không tạo / sửa bảng, cột; không DELETE. Ghi AuditChange (người sửa = "system"). Chạy lại lần 2 không đổi gì.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/AI26_rename_vivi.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/AI26_rename_vivi.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());
DECLARE @New NVARCHAR(200) = N'Trợ lý điều hành';
DECLARE @C TABLE (Id UNIQUEIDENTIFIER, OldName NVARCHAR(400));
INSERT INTO @C SELECT Id, BotName FROM dbo.BotConfiguration WHERE BotCode = N'VIVI' AND IsDeleted = 0 AND BotName LIKE N'Vivi%';
SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo, (SELECT COUNT(*) FROM @C) AS SoDongDoiTen;
SELECT OldName AS TenCu, @New AS TenMoi FROM @C;
IF @DryRun = 0 AND EXISTS (SELECT 1 FROM @C)
BEGIN
    BEGIN TRANSACTION;
    UPDATE b SET BotName = @New, ModifiedDate = @Now, ModifiedBy = @By FROM dbo.BotConfiguration b JOIN @C c ON c.Id = b.Id;
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), c.Id, N'Modified', N'BotConfiguration',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | AI-26.1 đổi tên agent VIVI (D-153 a) <br />' + CHAR(13) + CHAR(10)
           + N'- BotName: ''' + c.OldName + N''' → ''' + @New + N''' <br />', @Now, @By, 0
    FROM @C c;
    COMMIT;
END
SELECT BotCode, BotName FROM dbo.BotConfiguration WHERE BotCode = N'VIVI' AND IsDeleted = 0;
