/*
  GOLIVE-1.3 (D-194 gói 8 – G8-1): gỡ ghi chú kỹ thuật "Seed T07 – ORG_STRUCTURE.md" khỏi Công ty / Đơn vị tổ chức / Trạm bếp
  (hiện ở Công ty & đơn vị › Hồ sơ pháp nhân › Ghi chú – chữ kỹ thuật trên giao diện, luật 4.5 mục 1).
  Chỉ đổi Note đúng bằng chuỗi seed cũ → NULL (ghi chú người dùng tự nhập không đụng). Seed mới (CodeGen Seeds.cs) không ghi chuỗi này nữa.
  Không tạo / sửa bảng, cột; không DELETE. Ghi AuditChange (người sửa = "system"). Chạy lại lần 2 không đổi gì.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/GOLIVE1_seed_notes.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/GOLIVE1_seed_notes.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());
DECLARE @Old NVARCHAR(100) = N'Seed T07 – ORG_STRUCTURE.md';

DECLARE @X TABLE (Id UNIQUEIDENTIFIER, EntityName NVARCHAR(100));
INSERT INTO @X SELECT Id, N'Company' FROM dbo.Company WHERE Note = @Old;
INSERT INTO @X SELECT Id, N'OrganizationUnit' FROM dbo.OrganizationUnit WHERE Note = @Old;
INSERT INTO @X SELECT Id, N'KitchenWorkstation' FROM dbo.KitchenWorkstation WHERE Note = @Old;

SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo, EntityName AS Bang, COUNT(*) AS SoDong FROM @X GROUP BY EntityName;

IF @DryRun = 0 AND EXISTS (SELECT 1 FROM @X)
BEGIN
    BEGIN TRANSACTION;
    UPDATE t SET Note = NULL, ModifiedDate = @Now, ModifiedBy = @By FROM dbo.Company t JOIN @X x ON x.Id = t.Id AND x.EntityName = N'Company';
    UPDATE t SET Note = NULL, ModifiedDate = @Now, ModifiedBy = @By FROM dbo.OrganizationUnit t JOIN @X x ON x.Id = t.Id AND x.EntityName = N'OrganizationUnit';
    UPDATE t SET Note = NULL, ModifiedDate = @Now, ModifiedBy = @By FROM dbo.KitchenWorkstation t JOIN @X x ON x.Id = t.Id AND x.EntityName = N'KitchenWorkstation';
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.Id, N'Modified', x.EntityName,
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | GOLIVE-1.3 gỡ ghi chú seed kỹ thuật (G8-1) <br />' + CHAR(13) + CHAR(10) + N'- Note: ''' + @Old + N''' → '''' <br />', @Now, @By, 0
    FROM @X x;
    COMMIT;
END
