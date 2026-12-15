/*
  PM-1 (D-180 d, f, h – anh chốt 2026-12-10): một màn "Mua hàng" + "Phê duyệt › Phiếu mua" thay luồng cũ.
  Seed UserRole_seed.sql chỉ THÊM dòng (không thu quyền) → script này, trên DB đang chạy:
    (1) thu MỌI quyền (về 0, không xóa dòng) + tắt mục menu (IsActive = 0) của: Kế hoạch mua #/scm-requirement, Đề nghị mua #/scm-pr,
        Phê duyệt › Đề nghị mua cấp 1 / cấp 2, Đơn mua hàng, Đơn mua ≥ 50 triệu (#/wf-inbox?type=scm-pr-l1 | scm-pr-l2 | scm-po | scm-po-director);
    (2) Đơn mua #/scm-po chỉ còn tra cứu: bỏ Thêm / Sửa / Xóa / Nhập của mọi nhóm (giữ Xem / In / Xuất) – đơn mua chỉ sinh từ phiếu mua đã duyệt.
  Không tạo / sửa bảng, cột; không DELETE. Ghi AuditChange (người sửa = "system"). Chạy lại lần 2 không đổi gì.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/PM1_purchase_menu_off.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/PM1_purchase_menu_off.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());
DECLARE @Off TABLE (Link NVARCHAR(200));
INSERT INTO @Off VALUES (N'#/scm-requirement'), (N'#/scm-pr'), (N'#/wf-inbox?type=scm-pr-l1'), (N'#/wf-inbox?type=scm-pr-l2'),
    (N'#/wf-inbox?type=scm-po'), (N'#/wf-inbox?type=scm-po-director');

DECLARE @R TABLE (Id UNIQUEIDENTIFIER, Link NVARCHAR(200), GroupName NVARCHAR(400));
INSERT INTO @R
SELECT r.Id, m.MetaLink, g.Name
FROM dbo.UserRole r
JOIN dbo.ObjectMenu m ON m.Id = r.ObjectMenuId AND m.IsDeleted = 0
JOIN @Off o ON o.Link = m.MetaLink
LEFT JOIN dbo.UserGroup g ON g.Id = r.UserGroupId
WHERE r.IsDeleted = 0
  AND (r.AllowAccess = 1 OR r.AllowAdd = 1 OR r.AllowEdit = 1 OR r.AllowDelete = 1 OR r.AllowPrint = 1 OR r.AllowExport = 1 OR r.AllowImport = 1);

DECLARE @Po TABLE (Id UNIQUEIDENTIFIER, GroupName NVARCHAR(400));
INSERT INTO @Po
SELECT r.Id, g.Name
FROM dbo.UserRole r
JOIN dbo.ObjectMenu m ON m.Id = r.ObjectMenuId AND m.IsDeleted = 0 AND m.MetaLink = N'#/scm-po'
LEFT JOIN dbo.UserGroup g ON g.Id = r.UserGroupId
WHERE r.IsDeleted = 0 AND (r.AllowAdd = 1 OR r.AllowEdit = 1 OR r.AllowDelete = 1 OR r.AllowImport = 1);

DECLARE @M TABLE (Id UNIQUEIDENTIFIER, Link NVARCHAR(200));
INSERT INTO @M SELECT m.Id, m.MetaLink FROM dbo.ObjectMenu m JOIN @Off o ON o.Link = m.MetaLink WHERE m.IsDeleted = 0 AND ISNULL(m.IsActive, 0) = 1;

SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo, (SELECT COUNT(*) FROM @R) AS SoDongThuQuyen,
       (SELECT COUNT(*) FROM @Po) AS SoDongDonMuaChiXem, (SELECT COUNT(*) FROM @M) AS SoMenuTat;
SELECT Link, GroupName AS NhomQuyen FROM @R UNION ALL SELECT N'#/scm-po (chỉ xem)', GroupName FROM @Po ORDER BY 1, 2;

IF @DryRun = 0 AND (EXISTS (SELECT 1 FROM @R) OR EXISTS (SELECT 1 FROM @Po) OR EXISTS (SELECT 1 FROM @M))
BEGIN
    BEGIN TRANSACTION;
    UPDATE r SET AllowAccess = 0, AllowAdd = 0, AllowEdit = 0, AllowDelete = 0, AllowPrint = 0, AllowExport = 0, AllowImport = 0, ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.UserRole r JOIN @R x ON x.Id = r.Id;
    UPDATE r SET AllowAdd = 0, AllowEdit = 0, AllowDelete = 0, AllowImport = 0, ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.UserRole r JOIN @Po x ON x.Id = r.Id;
    UPDATE m SET IsActive = 0, ModifiedDate = @Now, ModifiedBy = @By FROM dbo.ObjectMenu m JOIN @M x ON x.Id = m.Id;
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.Id, N'Modified', N'UserRole',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | PM-1 thu quyền ' + x.Link + N' (D-180) – nhóm ' + ISNULL(x.GroupName, N'') + N' <br />', @Now, @By, 0
    FROM @R x;
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.Id, N'Modified', N'UserRole',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | PM-1 Đơn mua #/scm-po chỉ tra cứu (D-180 h) – nhóm ' + ISNULL(x.GroupName, N'') + N' <br />', @Now, @By, 0
    FROM @Po x;
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.Id, N'Modified', N'ObjectMenu',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | PM-1 tắt mục menu ' + x.Link + N' (D-180 f) <br />' + CHAR(13) + CHAR(10) + N'- IsActive: ''1'' → ''0'' <br />', @Now, @By, 0
    FROM @M x;
    COMMIT;
END
