/*
  ROLE-2 (D-202 a, b, g – anh duyệt mockup vai-thuc-te bản 2, 18/12/2026 12:40): tên hiển thị / mô tả / khối nhóm quyền theo 20 vai thực tế.
  Cấu hình HỘI TỤ (deploy/db/scripts.order, SAU D79_permission_matrix.sql – script đó thêm nhóm mới với Name = mã). Không thêm bảng / cột, không DELETE.
    (a) Đổi TÊN hiển thị (mã giữ nguyên – mã dùng ở người duyệt, agent, bot, test) CHỈ KHI tên đang là mã hoặc tên chuẩn cũ (không ghi đè tên quản trị đã tự sửa);
        mô tả: điền khi trống hoặc đang là mô tả chuẩn cũ; khối: điền khi trống.
    (b) 7 nhóm ngừng (OPS-PLAN, OPS-SCM, OPS-KSTORE, OPS-POS, OPS-MNT, SAL-CON, SAL-CS) → khối LEGACY (ẩn khỏi mọi ô chọn; giữ ma trận làm vai soi agent).
        Chỉ đổi khi khối đang là khối chuẩn cũ (OPS / SAL) – quản trị đã tự xếp khối khác thì giữ.
    (c) OPS-SUPPORT "Hỗ trợ vận hành": thêm nhóm nếu chưa có – khối SYSTEM, KHÔNG có trong ma trận CodeGen (quản trị cấp quyền tay ở Nhóm quyền), không cờ IsAdmin.
  Ghi ModifiedDate / ModifiedBy (system) + AuditChange. Chạy lại lần 2 = 0 dòng.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -i DB/scripts/ROLE2_usergroup.sql
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @SystemUser UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @SystemUser IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

-- Mã · tên mới · tên chuẩn cũ (được phép thay) · mô tả mới · mô tả cũ (được phép thay) · khối
DECLARE @Map TABLE (Code NVARCHAR(100) PRIMARY KEY, Name NVARCHAR(200), OldName NVARCHAR(200) NULL, Description NVARCHAR(500), OldDesc NVARCHAR(500) NULL, Block NVARCHAR(30));
INSERT INTO @Map VALUES
    (N'CEO-PMO', N'Trợ lý TGĐ', N'Trợ lý TGĐ / PMO', N'Điều phối, báo cáo, theo dõi dự án cho Tổng giám đốc', NULL, N'BOARD'),
    (N'FIN-HR-HEAD', N'TP nhân sự', NULL, N'Trưởng phòng nhân sự – phần cộng thêm của nhóm Nhân sự: duyệt nghỉ / đổi ca, duyệt SOP, giao việc. Người là trưởng = Nhân sự + nhóm này', NULL, N'FIN'),
    (N'FIN-ACC-HEAD', N'Kế toán trưởng', NULL, N'Phần cộng thêm của nhóm Nhân viên kế toán: khóa kỳ (Chốt sổ tháng), duyệt kiểm kê cấp 2, duyệt SOP, giao việc. Người là trưởng = Nhân viên kế toán + nhóm này', NULL, N'FIN'),
    (N'FIN-ACC', N'Nhân viên kế toán', N'Kế toán', N'Chứng từ kế toán, bảng kê, chốt đối soát, đối chiếu AMIS (khóa kỳ chỉ xem)', N'Công nợ, đối soát, giá vốn', N'FIN'),
    (N'SAL-HEAD', N'TP kinh doanh', N'Trưởng kinh doanh', N'Trưởng phòng kinh doanh: toàn bộ việc của Nhân viên kinh doanh + duyệt sửa đơn sau chốt, bảng kê, giao việc', N'Duyệt giá, hợp đồng, theo dõi doanh số', N'SAL'),
    (N'SAL-SALES', N'Nhân viên kinh doanh', N'Kinh doanh', N'Khách hàng, hợp đồng, đơn, CSKH, đối soát suất ăn + kế hoạch (thực đơn tuần, kế hoạch sản xuất) + mua hàng (phiếu mua, NCC, giá, nguyên liệu)', N'Khách hàng, báo giá, đơn hàng', N'SAL'),
    (N'QA', N'Nhân viên QA', N'QA / ATTP', N'Kiểm tra chất lượng, an toàn thực phẩm, hậu kiểm', N'Kiểm tra chất lượng, an toàn thực phẩm', N'QA'),
    (N'OPS-KIT-HEAD', N'Bếp trưởng', NULL, N'Phần cộng thêm của nhóm Nhân viên bếp: duyệt công thức cấp 1, SOP bếp, Món ăn / Định mức bao bì / Dây chuyền, bảo trì thiết bị, giao việc. Người là trưởng = Nhân viên bếp + nhóm này', NULL, N'OPS'),
    (N'OPS-KIT', N'Nhân viên bếp', N'Bếp', N'Bếp hôm nay, mẻ nấu, chia suất & đóng gói, ghi ATTP khu bếp', N'Sản xuất, mẻ nấu, chia suất', N'OPS'),
    (N'OPS-SCM-HEAD', N'Quản lý kho', N'Trưởng mua hàng & kho', N'Quản lý kho: việc kho hôm nay, tình trạng kho, duyệt kiểm kê, thiếu hàng lên xe, nguyên liệu (định mức tồn); kế hoạch & phiếu mua, NCC chỉ xem', N'Duyệt mua hàng, quản lý kho', N'OPS'),
    (N'OPS-WH', N'Nhân viên kho', N'Thủ kho', N'Nhận hàng, xuất kho, tồn kho, kiểm kê, kho bảo quản tại bếp', N'Nhận hàng, xuất kho, tồn kho, kiểm kê', N'OPS'),
    (N'OPS-LOG', N'Quản lý giao vận', N'Điều phối giao hàng', N'Giao hàng hôm nay (lập chuyến, xếp xe), sổ giao hàng, khay hộp, điểm phát, duyệt thiếu hàng lên xe', N'Chuyến giao, theo dõi giao hàng, khay hộp', N'OPS'),
    (N'OPS-DRV', N'Nhân viên giao vận', N'Tài xế', N'Chuyến của tôi trên điện thoại – xuất bến, đến điểm, bàn giao + xác nhận nhận suất tại điểm, thu khay, giao thất bại', NULL, N'OPS'),
    (N'SEC-HEAD', N'Quản lý bảo vệ', NULL, N'Trang chủ (công, nghỉ, việc được giao) + Kho tri thức; giao việc cho đội bảo vệ', NULL, N'SEC'),
    (N'SEC', N'Nhân viên bảo vệ', NULL, N'Trang chủ (công, nghỉ, việc được giao) + Kho tri thức', NULL, N'SEC'),
    (N'OPS-SUPPORT', N'Hỗ trợ vận hành', NULL, N'Hỗ trợ vận hành (tương đương quản trị) – quản trị cấp quyền trực tiếp ở Nhóm quyền; không do bộ sinh quyền cấp / thu', NULL, N'SYSTEM');

DECLARE @Legacy TABLE (Code NVARCHAR(100) PRIMARY KEY);
INSERT INTO @Legacy VALUES (N'OPS-PLAN'), (N'OPS-SCM'), (N'OPS-KSTORE'), (N'OPS-POS'), (N'OPS-MNT'), (N'SAL-CON'), (N'SAL-CS');

BEGIN TRANSACTION;

-- (c) OPS-SUPPORT – nhóm SYSTEM (không trong ma trận CodeGen).
DECLARE @Added TABLE (Id UNIQUEIDENTIFIER);
INSERT INTO dbo.UserGroup (Id, Name, Code, Description, GroupBlock, IsDefault, CreatedDate, CreatedBy, IsDeleted)
OUTPUT inserted.Id INTO @Added
SELECT NEWID(), m.Name, m.Code, m.Description, m.Block, 0, @Now, @SystemUser, 0
FROM @Map m
WHERE m.Code = N'OPS-SUPPORT'
  AND NOT EXISTS (SELECT 1 FROM dbo.UserGroup g WHERE ISNULL(NULLIF(g.Code, N''), g.Name) = m.Code AND ISNULL(g.IsDeleted, 0) = 0)
  AND NOT EXISTS (SELECT 1 FROM dbo.UserGroup g WHERE g.Name = m.Name AND ISNULL(g.IsDeleted, 0) = 0);

-- (a) tên / mô tả / khối.
DECLARE @Plan TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, Code NVARCHAR(100), NewName NVARCHAR(200) NULL, NewDesc NVARCHAR(500) NULL, NewBlock NVARCHAR(30) NULL);
INSERT INTO @Plan (Id, Code, NewName, NewDesc, NewBlock)
SELECT g.Id, g.Code,
       CASE WHEN (g.Name = g.Code OR g.Name = m.OldName) AND g.Name <> m.Name
                 AND NOT EXISTS (SELECT 1 FROM dbo.UserGroup x WHERE x.Name = m.Name AND x.Id <> g.Id AND ISNULL(x.IsDeleted, 0) = 0) THEN m.Name END,
       CASE WHEN (g.Description IS NULL OR g.Description = m.OldDesc) AND ISNULL(g.Description, N'') <> m.Description THEN m.Description END,
       CASE WHEN g.GroupBlock IS NULL THEN m.Block END
FROM dbo.UserGroup g JOIN @Map m ON m.Code = g.Code
WHERE ISNULL(g.IsDeleted, 0) = 0;
-- (b) nhóm ngừng → LEGACY (chỉ khi đang ở khối chuẩn cũ / trống).
INSERT INTO @Plan (Id, Code, NewName, NewDesc, NewBlock)
SELECT g.Id, g.Code, NULL, NULL, N'LEGACY'
FROM dbo.UserGroup g JOIN @Legacy l ON l.Code = g.Code
WHERE ISNULL(g.IsDeleted, 0) = 0 AND (g.GroupBlock IS NULL OR g.GroupBlock IN (N'OPS', N'SAL'));
DELETE FROM @Plan WHERE NewName IS NULL AND NewDesc IS NULL AND NewBlock IS NULL;

UPDATE g SET g.Name = ISNULL(p.NewName, g.Name), g.Description = ISNULL(p.NewDesc, g.Description), g.GroupBlock = ISNULL(p.NewBlock, g.GroupBlock),
       g.ModifiedDate = @Now, g.ModifiedBy = @SystemUser
FROM dbo.UserGroup g JOIN @Plan p ON p.Id = g.Id;

INSERT INTO dbo.AuditChange (Id, IdChange, EntityName, Action, Changes, CreatedDate, CreatedBy, IsDeleted)
SELECT NEWID(), p.Id, N'UserGroup', N'ROLE2_UserGroup',
       N'{"code":"' + ISNULL(p.Code, N'') + N'","name":"' + ISNULL(p.NewName, N'') + N'","groupBlock":"' + ISNULL(p.NewBlock, N'') + N'"}', @Now, @SystemUser, 0
FROM @Plan p
UNION ALL
SELECT NEWID(), a.Id, N'UserGroup', N'ROLE2_UserGroup', N'{"code":"OPS-SUPPORT","added":true,"groupBlock":"SYSTEM"}', @Now, @SystemUser, 0
FROM @Added a;
COMMIT TRANSACTION;

SELECT (SELECT COUNT(*) FROM @Added) AS [Nhóm thêm (OPS-SUPPORT)], (SELECT COUNT(*) FROM @Plan) AS [Nhóm đổi tên / mô tả / khối (ROLE-2)];
