/*
  UI-6.55 (D-150 e – anh chốt 2026-12-03): phân loại nhóm quyền bằng cột SẴN CÓ UserGroup.GroupBlock (D-124) – không thêm bảng / cột, không xóa.
    - SYSTEM = nhóm tài khoản máy: agent AI (mã AGENT_…), bot (BOT_…), tích hợp (SVC_… / SVC-…), quản trị hệ thống riêng (ADMIN).
      Chỉ hiện ở tab "Tài khoản hệ thống" + "Đổi nhóm quyền" của quản trị; không cấp cho tài khoản nhân viên (máy chủ chặn).
    - LEGACY = nhóm cũ: mã chỉ gồm chữ số ("1"…"17", "123", "1233", "333"…) và "Administrator" cũ (mã ADMINISTRATOR) – ẩn khỏi mọi bộ chọn,
      vẫn hiện ở màn Nhóm quyền để anh dọn. Quyền / tài khoản đang gắn giữ nguyên.
  Chỉ gán cho nhóm CHƯA có khối (GroupBlock IS NULL) → nhóm admin đã tự xếp khối không bị đổi; chạy lại lần 2 = 0 dòng. Cấu hình hội tụ (deploy/db/scripts.order).
  Ghi ModifiedDate / ModifiedBy (system) + AuditChange.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -i DB/scripts/UI655_usergroup_block.sql
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @SystemUser UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

DECLARE @Plan TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, Code NVARCHAR(100), Name NVARCHAR(200), NewBlock NVARCHAR(30));
INSERT INTO @Plan (Id, Code, Name, NewBlock)
SELECT g.Id, g.Code, g.Name,
       CASE WHEN UPPER(ISNULL(g.Code, g.Name)) LIKE N'AGENT[_]%' OR UPPER(ISNULL(g.Code, g.Name)) LIKE N'BOT[_-]%'
                 OR UPPER(ISNULL(g.Code, g.Name)) LIKE N'SVC[_-]%' OR UPPER(ISNULL(g.Code, g.Name)) = N'ADMIN' THEN N'SYSTEM'
            WHEN ISNULL(g.Code, g.Name) NOT LIKE N'%[^0-9]%' OR UPPER(ISNULL(g.Code, g.Name)) = N'ADMINISTRATOR' THEN N'LEGACY'
       END
FROM dbo.UserGroup g
WHERE ISNULL(g.IsDeleted, 0) = 0 AND g.GroupBlock IS NULL AND ISNULL(g.Code, g.Name) IS NOT NULL;
DELETE FROM @Plan WHERE NewBlock IS NULL;

BEGIN TRANSACTION;
UPDATE g SET g.GroupBlock = p.NewBlock, g.ModifiedDate = @Now, g.ModifiedBy = @SystemUser
FROM dbo.UserGroup g JOIN @Plan p ON p.Id = g.Id;

INSERT INTO dbo.AuditChange (Id, IdChange, EntityName, Action, Changes, CreatedDate, CreatedBy, IsDeleted)
SELECT NEWID(), p.Id, N'UserGroup', N'UI655_GroupBlock',
       N'{"code":"' + REPLACE(ISNULL(p.Code, N''), N'"', N'') + N'","groupBlock":{"from":null,"to":"' + p.NewBlock + N'"}}', @Now, @SystemUser, 0
FROM @Plan p;
COMMIT TRANSACTION;

SELECT p.NewBlock AS [Khối mới], COUNT(*) AS [Số nhóm], STRING_AGG(ISNULL(p.Code, p.Name), N', ') AS [Nhóm] FROM @Plan p GROUP BY p.NewBlock;
SELECT COUNT(*) AS [Nhóm gán khối (UI-6.55)] FROM @Plan;
