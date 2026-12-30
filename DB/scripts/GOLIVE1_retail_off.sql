/*
  GOLIVE-1.1 (D-194 gói 8 – anh duyệt 2026-12-13 13:10): TẠM TẮT Bán lẻ giai đoạn này.
  Tắt mục menu (ObjectMenu.IsActive = 0) của nhóm "Bán lẻ" (#/group/02c) + Đơn khách lẻ (#/sal-retail-order) + Sản phẩm bán lẻ (#/sal-retail-product)
  ở MỌI vai trò. (Bản đầu tắt cả Nội dung trang khách #/sal-portal-content – PORTAL-BV-1, D-234 l mở lại 30/12/2026.)
    - GIỮ mã quyền: không đụng UserRole (ma trận quyền giữ nguyên – bật lại là có quyền như cũ).
    - Không xóa dữ liệu (RetailOrder / RetailProduct / RetailCustomer giữ nguyên).
    - Mục menu tắt → PermissionService không cấp quyền màn đó (máy chủ 403), sidebar không hiện.
    - Cổng khách lẻ / chuông / job tắt bằng cấu hình BusinessRules:Retail:Enabled = false (appsettings.json).
  BẬT LẠI: đặt BusinessRules:Retail:Enabled = true + bỏ 4 mục khỏi Seeds.Ui6HiddenLinks (tools/AppDelicare.CodeGen/Seeds.cs) rồi sinh lại / chạy Z_Menu_sync.
  Script chuyển đổi 1 LẦN (deploy/db/once.order); trạng thái ẩn được Z_Menu_sync giữ theo nguồn CodeGen (CHECK_menu_permission = 0).
  Không tạo / sửa bảng, cột; không DELETE. Ghi AuditChange (người sửa = "system"). Chạy lại lần 2 không đổi gì.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/GOLIVE1_retail_off.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/GOLIVE1_retail_off.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());
DECLARE @Off TABLE (Link NVARCHAR(200));
INSERT INTO @Off VALUES (N'#/group/02c'), (N'#/sal-retail-order'), (N'#/sal-retail-product'); -- PORTAL-BV-1 (D-234 l): bỏ #/sal-portal-content (mục hiện lại ở Danh mục & tài liệu; DB mới chạy script này không tắt nhầm)

DECLARE @M TABLE (Id UNIQUEIDENTIFIER, Link NVARCHAR(200));
INSERT INTO @M SELECT m.Id, m.MetaLink FROM dbo.ObjectMenu m JOIN @Off o ON o.Link = m.MetaLink WHERE m.IsDeleted = 0 AND ISNULL(m.IsActive, 0) = 1;

SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo, (SELECT COUNT(*) FROM @M) AS SoMenuTat;
SELECT Link FROM @M ORDER BY Link;

IF @DryRun = 0 AND EXISTS (SELECT 1 FROM @M)
BEGIN
    BEGIN TRANSACTION;
    UPDATE m SET IsActive = 0, ModifiedDate = @Now, ModifiedBy = @By FROM dbo.ObjectMenu m JOIN @M x ON x.Id = m.Id;
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.Id, N'Modified', N'ObjectMenu',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | GOLIVE-1.1 tạm tắt Bán lẻ – tắt mục menu ' + x.Link + N' (D-194 gói 8, giữ quyền) <br />' + CHAR(13) + CHAR(10) + N'- IsActive: ''1'' → ''0'' <br />', @Now, @By, 0
    FROM @M x;
    COMMIT;
END
