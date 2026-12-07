/*
  ORG-LOC-1.1 (D-159 f – GAP-HR-ATTLOC, anh duyệt 2026-12-04): chuyển trạm đang dùng để CHẤM CÔNG sang WorkstationKind = 'ATTENDANCE'.
  Trạm chấm công = có đủ Vĩ độ + Kinh độ, HOẶC đã từng "In lại mã mới" QR (IntegrationLog CorrelationId 'attqr:<id>').
  Trạm còn lại giữ 'COOKING' (Bàn nấu). Cần migration 20261204_01_workstation_kind.sql chạy trước.
  Chuyển đổi 1 lần (deploy/db/once.order): trạm tạo SAU khi chạy script do người dùng chọn loại ở màn – không chuyển lại.
  Chạy lại lần 2: 0 dòng (chỉ chọn trạm còn COOKING). Không tạo / sửa bảng, cột; không DELETE. Ghi ModifiedDate / ModifiedBy (system) + AuditChange.
  (Câu lệnh đụng cột mới chạy qua sp_executesql để script biên dịch được cả khi chưa có cột – báo lỗi rõ thay vì lỗi biên dịch.)
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/ORGLOC1_workstation_kind.sql -W   (liệt kê, không đổi)
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/ORGLOC1_workstation_kind.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @DryRun BIT = $(DryRun);
IF COL_LENGTH(N'dbo.KitchenWorkstation', N'WorkstationKind') IS NULL
    THROW 50101, N'Thiếu cột KitchenWorkstation.WorkstationKind – chạy migration 20261204_01_workstation_kind.sql trước.', 1;
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

CREATE TABLE #Plan (Id UNIQUEIDENTIFIER PRIMARY KEY, Code NVARCHAR(50), Name NVARCHAR(255), Reason NVARCHAR(40));
EXEC sp_executesql N'
INSERT INTO #Plan (Id, Code, Name, Reason)
SELECT w.Id, w.Code, w.Name,
       CASE WHEN w.Latitude IS NOT NULL AND w.Longitude IS NOT NULL THEN N''có tọa độ'' ELSE N''đã in lại mã QR'' END
FROM dbo.KitchenWorkstation w
WHERE ISNULL(w.IsDeleted, 0) = 0 AND w.WorkstationKind = ''COOKING''
  AND ((w.Latitude IS NOT NULL AND w.Longitude IS NOT NULL)
       OR EXISTS (SELECT 1 FROM dbo.IntegrationLog l
                  WHERE ISNULL(l.IsDeleted, 0) = 0 AND l.CorrelationId = N''attqr:'' + LOWER(REPLACE(CONVERT(NVARCHAR(36), w.Id), N''-'', N''''))));';

SELECT p.Reason AS [Lý do], COUNT(*) AS [Số trạm -> ATTENDANCE] FROM #Plan p GROUP BY p.Reason;
SELECT TOP 50 p.Code AS [Mã trạm], p.Name AS [Tên], p.Reason AS [Lý do] FROM #Plan p ORDER BY p.Code;
IF @DryRun = 1
BEGIN
    PRINT N'DryRun=1 – không đổi dữ liệu.';
    RETURN;
END

BEGIN TRANSACTION;
EXEC sp_executesql N'UPDATE w SET w.WorkstationKind = ''ATTENDANCE'', w.ModifiedDate = @Now, w.ModifiedBy = @By
FROM dbo.KitchenWorkstation w JOIN #Plan p ON p.Id = w.Id;', N'@Now DATETIME, @By UNIQUEIDENTIFIER', @Now, @By;
INSERT INTO dbo.AuditChange (Id, IdChange, EntityName, Action, Changes, CreatedDate, CreatedBy, IsDeleted)
SELECT NEWID(), p.Id, N'KitchenWorkstation', N'ORGLOC1_WorkstationKind',
       N'- Loại trạm ' + ISNULL(p.Code, N'') + N': Bàn nấu → Điểm chấm công (' + p.Reason + N')', @Now, @By, 0
FROM #Plan p;
COMMIT TRANSACTION;
SELECT COUNT(*) AS [Trạm chuyển sang Điểm chấm công (ORG-LOC-1)] FROM #Plan;
DROP TABLE #Plan;
