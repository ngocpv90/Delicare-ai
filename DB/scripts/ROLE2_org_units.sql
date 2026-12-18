/*
  ROLE-2.3 (D-202 – mockup vai-thuc-te bản 2, 18/12/2026; cây PROPOSED – BA/PO CONFIRM): đơn vị cũ → 10 bộ phận (docs/claude/ORG_STRUCTURE.md mục 1).
  Seed OrganizationUnit_seed.sql (sinh từ ORG_STRUCTURE) đã đổi tên / loại / cha của 16 đơn vị còn dùng + thêm SEC "Bảo vệ".
  Script này (chuyển đổi 1 lần, deploy/db/once.order – chạy sau nhóm seed):
    (1) Employee.OrganizationUnitId ở đơn vị cũ → bộ phận mới:
        CEO-PMO, OPS, FIN, ADV → CEO (Ban Giám đốc) – riêng nhân viên CEO-PMO chức vụ CV-QUAN-LY-DU-LIEU-HE-THONG → FIN-IT (Quản trị hệ thống)
        FIN-TRN → FIN-HR · SAL-SALES, SAL-CON, SAL-CS, SAL-DEV, OPS-PLAN → SAL · QA-IN, QA-PROC, QA-FG, QA-5S, QA-IMP → QA
        OPS-MNT → OPS-KIT · OPS-POS → OPS-LOG
        nhân viên OPS-SCM (Kho) có tài khoản ở nhóm SAL-SALES hoặc OPS-SCM (mua hàng cũ) mà KHÔNG ở OPS-WH / OPS-SCM-HEAD → SAL (Kinh doanh)
    (2) 17 đơn vị cũ → Status 'Inactive' (Ngừng hoạt động) – không xóa (dữ liệu cũ, trưởng đơn vị, lịch sử còn trỏ tới).
  Đơn vị cha của bộ phận còn dùng do seed đặt (không làm ở đây). Không tạo / sửa bảng, cột; không DELETE. Ghi AuditChange (người sửa = "system").
  Chạy lại lần 2 = 0. Sau khi chạy: Nhân sự xếp tay nhân viên gắn thẳng vào công ty (DLC).
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/ROLE2_org_units.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/ROLE2_org_units.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

DECLARE @Move TABLE (FromCode NVARCHAR(100) PRIMARY KEY, ToCode NVARCHAR(100) NOT NULL);
INSERT INTO @Move VALUES
    (N'CEO-PMO', N'CEO'), (N'OPS', N'CEO'), (N'FIN', N'CEO'), (N'ADV', N'CEO'),
    (N'FIN-TRN', N'FIN-HR'),
    (N'SAL-SALES', N'SAL'), (N'SAL-CON', N'SAL'), (N'SAL-CS', N'SAL'), (N'SAL-DEV', N'SAL'), (N'OPS-PLAN', N'SAL'),
    (N'QA-IN', N'QA'), (N'QA-PROC', N'QA'), (N'QA-FG', N'QA'), (N'QA-5S', N'QA'), (N'QA-IMP', N'QA'),
    (N'OPS-MNT', N'OPS-KIT'), (N'OPS-POS', N'OPS-LOG');

DECLARE @U TABLE (Code NVARCHAR(100) PRIMARY KEY, Id UNIQUEIDENTIFIER NOT NULL, Status NVARCHAR(50) NULL);
INSERT INTO @U (Code, Id, Status)
SELECT x.Code, x.Id, x.Status FROM (
    SELECT o.Code, o.Id, o.Status, ROW_NUMBER() OVER (PARTITION BY o.Code ORDER BY o.CreatedDate) AS rn
    FROM dbo.OrganizationUnit o WHERE ISNULL(o.IsDeleted, 0) = 0 AND o.Code IS NOT NULL
) x WHERE x.rn = 1;

-- (1) nhân viên cần chuyển.
DECLARE @E TABLE (EmployeeId UNIQUEIDENTIFIER PRIMARY KEY, FullName NVARCHAR(300), FromCode NVARCHAR(100), ToCode NVARCHAR(100), ToId UNIQUEIDENTIFIER);
INSERT INTO @E (EmployeeId, FullName, FromCode, ToCode, ToId)
SELECT e.Id, e.FullName, uf.Code, t.Code, t.Id
FROM dbo.Employee e
JOIN @U uf ON uf.Id = e.OrganizationUnitId
JOIN @Move m ON m.FromCode = uf.Code
LEFT JOIN dbo.Position p ON p.Id = e.PositionId
CROSS APPLY (SELECT TOP 1 u.Code, u.Id FROM @U u
             WHERE u.Code = CASE WHEN uf.Code = N'CEO-PMO' AND p.Code = N'CV-QUAN-LY-DU-LIEU-HE-THONG' THEN N'FIN-IT' ELSE m.ToCode END) t
WHERE ISNULL(e.IsDeleted, 0) = 0;

-- Nhân viên Kho làm mua hàng (tài khoản ở SAL-SALES / OPS-SCM, không ở OPS-WH / OPS-SCM-HEAD) → Kinh doanh.
INSERT INTO @E (EmployeeId, FullName, FromCode, ToCode, ToId)
SELECT e.Id, e.FullName, N'OPS-SCM', N'SAL', s.Id
FROM dbo.Employee e
JOIN @U k ON k.Id = e.OrganizationUnitId AND k.Code = N'OPS-SCM'
JOIN @U s ON s.Code = N'SAL'
JOIN dbo.[User] usr ON usr.PersonId = e.PersonId AND e.PersonId IS NOT NULL AND ISNULL(usr.IsDeleted, 0) = 0
WHERE ISNULL(e.IsDeleted, 0) = 0
  AND EXISTS (SELECT 1 FROM dbo.UserClaim c JOIN dbo.UserGroup g ON g.Id = c.UserGroupId
              WHERE c.UserId = usr.Id AND ISNULL(c.IsDeleted, 0) = 0 AND g.Code IN (N'SAL-SALES', N'OPS-SCM'))
  AND NOT EXISTS (SELECT 1 FROM dbo.UserClaim c JOIN dbo.UserGroup g ON g.Id = c.UserGroupId
                  WHERE c.UserId = usr.Id AND ISNULL(c.IsDeleted, 0) = 0 AND g.Code IN (N'OPS-WH', N'OPS-SCM-HEAD'))
  AND NOT EXISTS (SELECT 1 FROM @E x WHERE x.EmployeeId = e.Id);

-- (2) đơn vị cũ còn hoạt động.
DECLARE @Off TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, Code NVARCHAR(100));
INSERT INTO @Off (Id, Code)
SELECT u.Id, u.Code FROM @U u JOIN @Move m ON m.FromCode = u.Code
WHERE ISNULL(u.Status, N'') <> N'Inactive';

SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo,
       (SELECT COUNT(*) FROM @E) AS [Nhân viên chuyển bộ phận], (SELECT COUNT(*) FROM @Off) AS [Đơn vị ngừng hoạt động];
SELECT FromCode, ToCode, COUNT(*) AS SoNhanVien FROM @E GROUP BY FromCode, ToCode ORDER BY ToCode, FromCode;

IF @DryRun = 0 AND (EXISTS (SELECT 1 FROM @E) OR EXISTS (SELECT 1 FROM @Off))
BEGIN
    BEGIN TRANSACTION;
    UPDATE e SET OrganizationUnitId = x.ToId, ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.Employee e JOIN @E x ON x.EmployeeId = e.Id;

    UPDATE o SET Status = N'Inactive', ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.OrganizationUnit o JOIN @Off f ON f.Id = o.Id;

    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), x.EmployeeId, N'Modified', N'Employee',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | ROLE-2 đơn vị ' + x.FromCode + N' → ' + x.ToCode + N' <br />', @Now, @By, 0
    FROM @E x
    UNION ALL
    SELECT NEWID(), f.Id, N'Modified', N'OrganizationUnit',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | ROLE-2 đơn vị ' + f.Code + N' → Ngừng hoạt động <br />', @Now, @By, 0
    FROM @Off f;
    COMMIT;
END
