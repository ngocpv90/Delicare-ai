/*
  ROLE-2.3 (D-202 i – anh duyệt mockup vai-thuc-te bản 2, 18/12/2026): chuyển tài khoản khỏi 7 nhóm ngừng sang nhóm của 20 vai thực tế.
    OPS-PLAN, OPS-SCM, SAL-CON, SAL-CS → SAL-SALES (Nhân viên kinh doanh)   OPS-KSTORE → OPS-WH (Nhân viên kho)
    OPS-POS → OPS-DRV (Nhân viên giao vận)                                   OPS-MNT → OPS-KIT (Nhân viên bếp) – PROPOSED: người là trưởng bảo trì
                                                                             thì quản trị thêm OPS-KIT-HEAD (Bếp trưởng) bằng tay
  Nguồn ánh xạ = Seeds.Menu5.Role2Moves (CodeGen) – sửa ở đó thì sửa ở đây.
  Mỗi dòng UserClaim còn hiệu lực trỏ nhóm ngừng: thêm UserClaim nhóm đích (nếu tài khoản chưa có) + xóa mềm dòng cũ (IsDeleted, DeletedDate, DeleteddBy);
  User.PrimaryGroupId đang là nhóm ngừng → nhóm đích. Ma trận quyền nhóm ngừng GIỮ NGUYÊN (vai soi quyền đọc của agent – Seeds.Agents MirrorMatrix).
  Không tạo / sửa bảng, cột; không DELETE. Ghi AuditChange (người sửa = "system"). Chuyển đổi 1 lần (deploy/db/once.order); chạy lại lần 2 = 0.
  Sau khi chạy: xóa cache quyền = khởi động lại API (cache 5′ tự hết hạn).
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/ROLE2_user_groups.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/ROLE2_user_groups.sql -W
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
    (N'OPS-PLAN', N'SAL-SALES'), (N'OPS-SCM', N'SAL-SALES'), (N'SAL-CON', N'SAL-SALES'), (N'SAL-CS', N'SAL-SALES'),
    (N'OPS-KSTORE', N'OPS-WH'), (N'OPS-POS', N'OPS-DRV'), (N'OPS-MNT', N'OPS-KIT');

-- Nhóm (Id) theo mã – nhóm còn hiệu lực đầu tiên.
DECLARE @G TABLE (Code NVARCHAR(100) PRIMARY KEY, Id UNIQUEIDENTIFIER NOT NULL);
INSERT INTO @G (Code, Id)
SELECT x.Code, x.Id FROM (
    SELECT g.Code, g.Id, ROW_NUMBER() OVER (PARTITION BY g.Code ORDER BY g.CreatedDate) AS rn
    FROM dbo.UserGroup g
    WHERE ISNULL(g.IsDeleted, 0) = 0 AND g.Code IN (SELECT FromCode FROM @Move UNION SELECT ToCode FROM @Move)
) x WHERE x.rn = 1;

IF EXISTS (SELECT 1 FROM @Move m WHERE NOT EXISTS (SELECT 1 FROM @G g WHERE g.Code = m.ToCode)
                                    AND EXISTS (SELECT 1 FROM @G g WHERE g.Code = m.FromCode))
    THROW 50102, N'Thiếu nhóm đích (SAL-SALES / OPS-WH / OPS-DRV / OPS-KIT) – chạy D79_permission_matrix.sql trước.', 1;

-- Dòng UserClaim cần chuyển (tài khoản chưa xóa).
DECLARE @X TABLE (ClaimId UNIQUEIDENTIFIER PRIMARY KEY, UserId UNIQUEIDENTIFIER, UserName NVARCHAR(200), FromCode NVARCHAR(100), ToCode NVARCHAR(100),
                  FromId UNIQUEIDENTIFIER, ToId UNIQUEIDENTIFIER);
INSERT INTO @X (ClaimId, UserId, UserName, FromCode, ToCode, FromId, ToId)
SELECT c.Id, c.UserId, u.UserName, m.FromCode, m.ToCode, gf.Id, gt.Id
FROM dbo.UserClaim c
JOIN @G gf ON gf.Id = c.UserGroupId
JOIN @Move m ON m.FromCode = gf.Code
JOIN @G gt ON gt.Code = m.ToCode
JOIN dbo.[User] u ON u.Id = c.UserId AND ISNULL(u.IsDeleted, 0) = 0
WHERE ISNULL(c.IsDeleted, 0) = 0;

-- Claim đích cần thêm (mỗi tài khoản × nhóm đích 1 dòng, chỉ khi chưa có).
DECLARE @Add TABLE (UserId UNIQUEIDENTIFIER, ToId UNIQUEIDENTIFIER, UserName NVARCHAR(200), ToCode NVARCHAR(100), PRIMARY KEY (UserId, ToId));
INSERT INTO @Add (UserId, ToId, UserName, ToCode)
SELECT DISTINCT x.UserId, x.ToId, x.UserName, x.ToCode
FROM @X x
WHERE NOT EXISTS (SELECT 1 FROM dbo.UserClaim c WHERE c.UserId = x.UserId AND c.UserGroupId = x.ToId AND ISNULL(c.IsDeleted, 0) = 0);

-- Vai trò chính đang là nhóm ngừng.
DECLARE @P TABLE (UserId UNIQUEIDENTIFIER PRIMARY KEY, UserName NVARCHAR(200), FromCode NVARCHAR(100), ToId UNIQUEIDENTIFIER, ToCode NVARCHAR(100));
INSERT INTO @P (UserId, UserName, FromCode, ToId, ToCode)
SELECT u.Id, u.UserName, gf.Code, gt.Id, gt.Code
FROM dbo.[User] u
JOIN @G gf ON gf.Id = u.PrimaryGroupId
JOIN @Move m ON m.FromCode = gf.Code
JOIN @G gt ON gt.Code = m.ToCode
WHERE ISNULL(u.IsDeleted, 0) = 0;

SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo,
       (SELECT COUNT(*) FROM @X) AS [Dòng nhóm ngừng xóa mềm], (SELECT COUNT(*) FROM @Add) AS [Dòng nhóm đích thêm], (SELECT COUNT(*) FROM @P) AS [Vai trò chính đổi];
SELECT x.UserName, x.FromCode, x.ToCode, CASE WHEN a.UserId IS NULL THEN N'đã có' ELSE N'thêm' END AS NhomDich
FROM @X x LEFT JOIN @Add a ON a.UserId = x.UserId AND a.ToId = x.ToId ORDER BY x.UserName, x.FromCode;

IF @DryRun = 0 AND (EXISTS (SELECT 1 FROM @X) OR EXISTS (SELECT 1 FROM @P))
BEGIN
    BEGIN TRANSACTION;
    DECLARE @New TABLE (Id UNIQUEIDENTIFIER, UserId UNIQUEIDENTIFIER, UserGroupId UNIQUEIDENTIFIER);
    INSERT INTO dbo.UserClaim (Id, UserId, UserGroupId, CreatedDate, CreatedBy, IsDeleted)
    OUTPUT inserted.Id, inserted.UserId, inserted.UserGroupId INTO @New
    SELECT NEWID(), a.UserId, a.ToId, @Now, @By, 0 FROM @Add a;

    UPDATE c SET IsDeleted = 1, DeletedDate = @Now, DeleteddBy = @By, ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.UserClaim c JOIN @X x ON x.ClaimId = c.Id WHERE ISNULL(c.IsDeleted, 0) = 0;

    UPDATE u SET PrimaryGroupId = p.ToId, ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.[User] u JOIN @P p ON p.UserId = u.Id;

    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), n.Id, N'Added', N'UserClaim',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | ROLE-2 thêm nhóm ' + a.ToCode + N' cho ' + ISNULL(a.UserName, N'') + N' (thay nhóm ngừng) <br />', @Now, @By, 0
    FROM @New n JOIN @Add a ON a.UserId = n.UserId AND a.ToId = n.UserGroupId
    UNION ALL
    SELECT NEWID(), x.ClaimId, N'Deleted', N'UserClaim',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | ROLE-2 bỏ nhóm ngừng ' + x.FromCode + N' của ' + ISNULL(x.UserName, N'') + N' → ' + x.ToCode + N' <br />', @Now, @By, 0
    FROM @X x
    UNION ALL
    SELECT NEWID(), p.UserId, N'Modified', N'User',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | ROLE-2 vai trò chính ' + p.FromCode + N' → ' + p.ToCode + N' <br />', @Now, @By, 0
    FROM @P p;
    COMMIT;
END
