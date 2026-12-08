/*
  KHO-2.0 (D-164 a – anh chốt 2026-12-07): từ ngữ kho – "thủ kho" → "Nhân viên kho".
  Dữ liệu cấu hình hội tụ (deploy/db/scripts.order): đổi tên hiển thị nhóm quyền OPS-WH CHỈ KHI tên còn đúng tên cũ "Thủ kho"
  (không ghi đè tên quản trị đã sửa). Mã nhóm (Code), quyền (UserRole), thành viên (UserClaim) KHÔNG đổi.
  Tên menu ("Quản lý Kho", "Xuất kho") đổi qua nguồn CodeGen Seeds.Menu5.cs / Seeds.cs (Z_Menu_sync.sql), nhãn loại kho KITCHEN
  ("Kho bảo quản") ở appsettings ReferenceLists – không ở script này.
  Không thêm bảng / cột, không DELETE. Ghi ModifiedDate / ModifiedBy (system) + AuditChange. Chạy lại lần 2 = 0 việc.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -i DB/scripts/KHO20_tu_ngu.sql
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @SystemUser UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

DECLARE @Plan TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, Code NVARCHAR(100), OldName NVARCHAR(200), NewName NVARCHAR(200));
INSERT INTO @Plan (Id, Code, OldName, NewName)
SELECT g.Id, g.Code, g.Name, N'Nhân viên kho'
FROM dbo.UserGroup g
WHERE ISNULL(g.IsDeleted, 0) = 0 AND g.Code = N'OPS-WH' AND g.Name = N'Thủ kho';

BEGIN TRANSACTION;
UPDATE g SET g.Name = p.NewName, g.ModifiedDate = @Now, g.ModifiedBy = @SystemUser
FROM dbo.UserGroup g JOIN @Plan p ON p.Id = g.Id;

INSERT INTO dbo.AuditChange (Id, IdChange, EntityName, Action, Changes, CreatedDate, CreatedBy, IsDeleted)
SELECT NEWID(), p.Id, N'UserGroup', N'KHO20_Name',
       N'{"code":"' + p.Code + N'","name":{"from":"' + p.OldName + N'","to":"' + p.NewName + N'"}}', @Now, @SystemUser, 0
FROM @Plan p;
COMMIT TRANSACTION;

SELECT COUNT(*) AS [Nhóm đổi tên (KHO-2.0)] FROM @Plan;
