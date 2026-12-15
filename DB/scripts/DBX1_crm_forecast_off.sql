/*
  DBX-1.2 (D-175 a – anh chốt 2026-12-10): bỏ màn "Độ chính xác dự báo" (#/crm-forecast) khỏi menu + quyền MỌI vai trò.
  Seed UserRole_seed.sql chỉ THÊM dòng (không thu quyền) → script này thu quyền đã cấp trên DB đang chạy: mọi dòng UserRole của mục #/crm-forecast
  về 0 (không xóa dòng), mục menu IsActive = 0 (Z_Menu_sync.sql cũng đặt). API Forecast kiểm quyền theo màn Đăng ký suất tuần (ScreenMap.ParentByClass).
  Không tạo / sửa bảng, cột; không DELETE. Ghi AuditChange (người sửa = "system"). Chạy lại lần 2 không đổi gì.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/DBX1_crm_forecast_off.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/DBX1_crm_forecast_off.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());
DECLARE @R TABLE (Id UNIQUEIDENTIFIER, GroupName NVARCHAR(400));
INSERT INTO @R
SELECT r.Id, g.Name
FROM dbo.UserRole r
JOIN dbo.ObjectMenu m ON m.Id = r.ObjectMenuId AND m.MetaLink = N'#/crm-forecast' AND m.IsDeleted = 0
LEFT JOIN dbo.UserGroup g ON g.Id = r.UserGroupId
WHERE r.IsDeleted = 0
  AND (r.AllowAccess = 1 OR r.AllowAdd = 1 OR r.AllowEdit = 1 OR r.AllowDelete = 1 OR r.AllowPrint = 1 OR r.AllowExport = 1 OR r.AllowImport = 1);
DECLARE @M TABLE (Id UNIQUEIDENTIFIER);
INSERT INTO @M SELECT Id FROM dbo.ObjectMenu WHERE MetaLink = N'#/crm-forecast' AND IsDeleted = 0 AND ISNULL(IsActive, 0) = 1;
SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo, (SELECT COUNT(*) FROM @R) AS SoDongThuQuyen, (SELECT COUNT(*) FROM @M) AS SoMenuTat;
SELECT GroupName AS NhomQuyen FROM @R ORDER BY GroupName;
IF @DryRun = 0 AND (EXISTS (SELECT 1 FROM @R) OR EXISTS (SELECT 1 FROM @M))
BEGIN
    BEGIN TRANSACTION;
    UPDATE r SET AllowAccess = 0, AllowAdd = 0, AllowEdit = 0, AllowDelete = 0, AllowPrint = 0, AllowExport = 0, AllowImport = 0, ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.UserRole r JOIN @R x ON x.Id = r.Id;
    UPDATE m SET IsActive = 0, ModifiedDate = @Now, ModifiedBy = @By FROM dbo.ObjectMenu m JOIN @M x ON x.Id = m.Id;
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.Id, N'Modified', N'UserRole',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | DBX-1.2 thu quyền #/crm-forecast (D-175 a) – nhóm ' + ISNULL(x.GroupName, N'') + N' <br />', @Now, @By, 0
    FROM @R x;
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.Id, N'Modified', N'ObjectMenu',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | DBX-1.2 tắt mục menu #/crm-forecast (D-175 a) <br />' + CHAR(13) + CHAR(10) + N'- IsActive: ''1'' → ''0'' <br />', @Now, @By, 0
    FROM @M x;
    COMMIT;
END
