/*
  KHO-2.1 (D-164 b – anh chốt 2026-12-07): nhóm quyền OPS-KSTORE "Nhân viên kho bảo quản" (kho tại bếp).
  Nhóm do D79_permission_matrix.sql thêm (Name = mã, nguồn CodeGen Seeds.Menu5 NewRoles). Script này điền tên tiếng Việt / mô tả / khối
  CHỈ KHI còn trống / còn bằng mã (không ghi đè tên quản trị đã sửa) – như UI643. Quyền (UserRole), thành viên (UserClaim) KHÔNG đổi.
  Không thêm bảng / cột, không DELETE. Ghi ModifiedDate / ModifiedBy (system) + AuditChange. Cấu hình hội tụ (scripts.order, sau D79). Chạy lại lần 2 = 0.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -i DB/scripts/KHO21_kstore_group.sql
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @SystemUser UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

DECLARE @Plan TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, Code NVARCHAR(100), NewName NVARCHAR(200) NULL, NewDesc NVARCHAR(500) NULL, NewBlock NVARCHAR(30) NULL);
INSERT INTO @Plan (Id, Code, NewName, NewDesc, NewBlock)
SELECT g.Id, g.Code,
       CASE WHEN g.Name = g.Code THEN N'Nhân viên kho bảo quản' END,
       CASE WHEN g.Description IS NULL THEN N'Kho bảo quản tại bếp: nhận hàng dư + thành phẩm chưa chia hết, cấp cho mẻ, hạn giữ, kiểm kê, đề xuất hủy' END,
       CASE WHEN g.GroupBlock IS NULL THEN N'OPS' END
FROM dbo.UserGroup g
WHERE ISNULL(g.IsDeleted, 0) = 0 AND g.Code = N'OPS-KSTORE'
  AND (g.Name = g.Code OR g.Description IS NULL OR g.GroupBlock IS NULL);

BEGIN TRANSACTION;
UPDATE g SET g.Name = ISNULL(p.NewName, g.Name), g.Description = ISNULL(p.NewDesc, g.Description), g.GroupBlock = ISNULL(p.NewBlock, g.GroupBlock),
       g.ModifiedDate = @Now, g.ModifiedBy = @SystemUser
FROM dbo.UserGroup g JOIN @Plan p ON p.Id = g.Id;

INSERT INTO dbo.AuditChange (Id, IdChange, EntityName, Action, Changes, CreatedDate, CreatedBy, IsDeleted)
SELECT NEWID(), p.Id, N'UserGroup', N'KHO21_KStore',
       N'{"code":"OPS-KSTORE","name":"' + ISNULL(p.NewName, N'') + N'","groupBlock":"' + ISNULL(p.NewBlock, N'') + N'"}', @Now, @SystemUser, 0
FROM @Plan p;
COMMIT TRANSACTION;

SELECT COUNT(*) AS [Nhóm OPS-KSTORE điền tên (KHO-2.1)] FROM @Plan;
