/*
  RPT-3.2 (D-155 i – anh chốt 2026-12-03): dọn dòng trùng cũ của KpiMonthlySnapshot – số AMIS (PL_AMIS_*) và Tạm tính (PL_EST_*).
  Trùng = cùng (SnapshotMonth, BranchId, MetricCode, MetricVersion) có > 1 dòng đang hiệu lực (IsDeleted = 0).
  Giữ dòng mới nhất (ModifiedDate, rồi CreatedDate, rồi CalculatedAt), XÓA MỀM các dòng còn lại (IsDeleted = 1) + ghi AuditChange.
  Không tạo / sửa bảng, cột, chỉ mục; không DELETE. Chạy lại lần 2 không đổi gì (hội tụ). Từ RPT-3, nhập AMIS / job Tạm tính tự giữ 1 dòng / mã.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/RPT3_kpi_snapshot_dedupe.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/RPT3_kpi_snapshot_dedupe.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

DECLARE @D TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, SnapshotMonth DATETIME, MetricCode NVARCHAR(200), MetricValue DECIMAL(28, 6) NULL, KeepId UNIQUEIDENTIFIER, KeepValue DECIMAL(28, 6) NULL);
;WITH r AS (
    SELECT k.Id, k.SnapshotMonth, k.MetricCode, k.MetricValue,
           ROW_NUMBER() OVER (PARTITION BY k.SnapshotMonth, k.BranchId, k.MetricCode, k.MetricVersion
                              ORDER BY COALESCE(k.ModifiedDate, k.CreatedDate) DESC, k.CreatedDate DESC, k.CalculatedAt DESC, k.Id) AS rn,
           FIRST_VALUE(k.Id) OVER (PARTITION BY k.SnapshotMonth, k.BranchId, k.MetricCode, k.MetricVersion
                                   ORDER BY COALESCE(k.ModifiedDate, k.CreatedDate) DESC, k.CreatedDate DESC, k.CalculatedAt DESC, k.Id) AS KeepId,
           FIRST_VALUE(k.MetricValue) OVER (PARTITION BY k.SnapshotMonth, k.BranchId, k.MetricCode, k.MetricVersion
                                   ORDER BY COALESCE(k.ModifiedDate, k.CreatedDate) DESC, k.CreatedDate DESC, k.CalculatedAt DESC, k.Id) AS KeepValue
    FROM dbo.KpiMonthlySnapshot k
    WHERE k.IsDeleted = 0 AND (k.MetricCode LIKE N'PL[_]AMIS[_]%' OR k.MetricCode LIKE N'PL[_]EST[_]%')
)
INSERT INTO @D SELECT Id, SnapshotMonth, MetricCode, MetricValue, KeepId, KeepValue FROM r WHERE rn > 1;

SELECT CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ' ELSE N'CHẠY THẬT' END AS CheDo,
       (SELECT COUNT(*) FROM @D) AS SoDongTrungXoaMem,
       (SELECT COUNT(*) FROM (SELECT DISTINCT SnapshotMonth, MetricCode FROM @D) x) AS SoMaBiTrung;
SELECT CONVERT(CHAR(7), SnapshotMonth, 126) AS Thang, MetricCode, COUNT(*) AS SoDongXoa, MAX(KeepValue) AS GiaTriGiuLai,
       MIN(MetricValue) AS GiaTriXoaNhoNhat, MAX(MetricValue) AS GiaTriXoaLonNhat
FROM @D GROUP BY SnapshotMonth, MetricCode ORDER BY SnapshotMonth, MetricCode;

IF @DryRun = 0 AND EXISTS (SELECT 1 FROM @D)
BEGIN
    BEGIN TRANSACTION;
    UPDATE k SET IsDeleted = 1, ModifiedDate = @Now, ModifiedBy = @By
    FROM dbo.KpiMonthlySnapshot k JOIN @D d ON d.Id = k.Id
    WHERE k.IsDeleted = 0;
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), d.Id, N'Deleted', N'KpiMonthlySnapshot',
           N'- Actor: SYSTEM:' + LOWER(CAST(@By AS NVARCHAR(36))) + N' | RPT-3.2 dọn trùng (D-155 i) <br />' + CHAR(13) + CHAR(10)
           + N'- ' + d.MetricCode + N' tháng ' + CONVERT(CHAR(7), d.SnapshotMonth, 126) + N': xóa mềm dòng trùng (giữ ' + LOWER(CAST(d.KeepId AS NVARCHAR(36))) + N') <br />',
           @Now, @By, 0
    FROM @D d;
    COMMIT;
END
