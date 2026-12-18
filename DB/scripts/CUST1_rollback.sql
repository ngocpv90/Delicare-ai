/*
  CUST-1.A (D-205 b, e): LÙI dữ liệu của CUST1_migrate_contacts.sql – CHẠY TAY, chỉ khi anh quyết định lùi CUST-1 (deploy/db/scripts.merged).
    - Xóa mềm liên hệ do script chuyển dữ liệu TẠO (tìm theo AuditChange "CUST-1 chuyển dữ liệu" Action Added) – không DELETE.
    - Xóa giá trị Roles / SortOrder của CustomerContact và IsDefault / SortOrder của CustomerDeliveryLocation (về NULL / 0) – không DROP cột
      (cột ở lại; bỏ cột = migration mới nếu anh duyệt).
    - Cột cũ LegalRepresentativeName / ContactPerson* không bị CUST-1 xóa nên không cần trả lại; DisplayName không đổi (cột NOT NULL).
    - Lưu ý: liên hệ / điểm giao người dùng nhập qua form mới SAU khi chuyển dữ liệu vẫn giữ (chỉ mất vai trò / mặc định / thứ tự).
      Dòng liên hệ có sẵn đã được gộp vai trò: SĐT / email đã điền thêm giữ nguyên.
  Ghi AuditChange (người thao tác "system"). Chạy lại lần 2 = 0.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/CUST1_rollback.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/CUST1_rollback.sql -W
  Sau khi lùi dữ liệu phải triển khai lại bản API / giao diện trước CUST-1 (bản mới đọc vai trò để biết đại diện pháp luật).
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

DECLARE @Created TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @Created
SELECT DISTINCT k.Id FROM dbo.CustomerContact k
JOIN dbo.AuditChange a ON a.IdChange = k.Id AND a.EntityName = N'CustomerContact' AND a.Action = N'Added' AND a.Changes LIKE N'%CUST-1 chuyển dữ liệu%'
WHERE ISNULL(k.IsDeleted, 0) = 0;

DECLARE @CntRoles INT = (SELECT COUNT(*) FROM dbo.CustomerContact WHERE Roles IS NOT NULL OR SortOrder IS NOT NULL);
DECLARE @LocVals INT = (SELECT COUNT(*) FROM dbo.CustomerDeliveryLocation WHERE IsDefault = 1 OR SortOrder IS NOT NULL);

SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo,
       (SELECT COUNT(*) FROM @Created) AS [Liên hệ do script tạo – xóa mềm],
       @CntRoles AS [Liên hệ xóa vai trò / thứ tự], @LocVals AS [Điểm giao xóa mặc định / thứ tự];

IF @DryRun = 0 AND (EXISTS (SELECT 1 FROM @Created) OR @CntRoles > 0 OR @LocVals > 0)
BEGIN
    BEGIN TRANSACTION;
    UPDATE k SET IsDeleted = 1, DeletedDate = @Now, DeleteddBy = @By, ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.CustomerContact k JOIN @Created c ON c.Id = k.Id;
    UPDATE dbo.CustomerContact SET Roles = NULL, SortOrder = NULL WHERE Roles IS NOT NULL OR SortOrder IS NOT NULL;
    UPDATE dbo.CustomerDeliveryLocation SET IsDefault = 0, SortOrder = NULL WHERE IsDefault = 1 OR SortOrder IS NOT NULL;
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), c.Id, N'Deleted', N'CustomerContact',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | CUST-1 lùi dữ liệu: xóa mềm liên hệ do script chuyển dữ liệu tạo <br />', @Now, @By, 0
    FROM @Created c;
    COMMIT;
END
