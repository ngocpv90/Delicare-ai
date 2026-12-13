/*
  GOLIVE-1.3 (D-194 gói 8 – G8-1): mô tả tự sinh của Sự cố NCC ghi TRƯỚC bản sửa GAP-DMTC-4.10 còn số kiểu Anh "628.7", "92.1964"
  (dấu chấm thập phân). Đổi dấu chấm nằm GIỮA hai chữ số thành dấu phẩy (kiểu Việt Nam, như PurchasingRules.Qty) – chỉ ở mô tả máy tự sinh
  ("Phiếu nhập …" / "Giao thiếu …"), bỏ qua dòng [DEMO] (có mã như "UI-6.33"). Số đã có dấu phẩy giữ nguyên.
  Không tạo / sửa bảng, cột; không DELETE. Ghi AuditChange (người sửa = "system"). Chạy lại lần 2 không đổi gì.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/GOLIVE1_issue_numbers.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/GOLIVE1_issue_numbers.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

DECLARE @X TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, OldText NVARCHAR(MAX), NewText NVARCHAR(MAX));
INSERT INTO @X (Id, OldText, NewText)
SELECT Id, Description, Description FROM dbo.SupplierIssue
WHERE IsDeleted = 0 AND Description LIKE N'%[0-9].[0-9]%' AND Description NOT LIKE N'%\[DEMO\]%' ESCAPE N'\'
  AND (Description LIKE N'Phiếu nhập %' OR Description LIKE N'Giao thiếu %');

-- Thay lần lượt mọi "<số>.<số>" → "<số>,<số>" (không regex trong SQL Server 2022 – lặp PATINDEX).
DECLARE @i INT = 0;
WHILE EXISTS (SELECT 1 FROM @X WHERE PATINDEX(N'%[0-9].[0-9]%', NewText) > 0) AND @i < 50
BEGIN
    UPDATE @X SET NewText = STUFF(NewText, PATINDEX(N'%[0-9].[0-9]%', NewText) + 1, 1, N',') WHERE PATINDEX(N'%[0-9].[0-9]%', NewText) > 0;
    SET @i += 1;
END

SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo, COUNT(*) AS SoDong FROM @X;
SELECT LEFT(OldText, 120) AS Truoc, LEFT(NewText, 120) AS Sau FROM @X;

IF @DryRun = 0 AND EXISTS (SELECT 1 FROM @X)
BEGIN
    BEGIN TRANSACTION;
    UPDATE t SET Description = x.NewText, ModifiedDate = @Now, ModifiedBy = @By FROM dbo.SupplierIssue t JOIN @X x ON x.Id = t.Id;
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.Id, N'Modified', N'SupplierIssue',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | GOLIVE-1.3 số trong mô tả tự sinh về kiểu Việt Nam (G8-1) <br />', @Now, @By, 0
    FROM @X x;
    COMMIT;
END
