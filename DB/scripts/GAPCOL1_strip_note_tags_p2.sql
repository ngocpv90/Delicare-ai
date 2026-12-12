/*
  GAP-COL-1 đợt P2 (D-182 q – anh giao làm tiếp P2 ngày 12/12/2026): gỡ thẻ máy cũ khỏi Ghi chú SAU KHI migration 20261212_02_note_tag_columns_p2.sql
  đã đổ dữ liệu sang cột thật. Chỉ gỡ khi cột tương ứng ĐÃ có giá trị (dữ liệu không mất); code từ GAP-COL-1 P2 không còn đọc / ghi các thẻ này.
    MaterialIssue.Note        : [XUAT_CA:] (IssueKind SHIFT) · [XUAT_BB:] (IssueKind PACKAGING)
    DeliveryOrder.Note        : [SUAT:n] (MealQuantity)
    Forecast.Note             : [GOI_Y=n] (SuggestedQuantity)
    PurchaseRequestLine.Note  : [tính=x] (ComputedQuantity) · [vượt tỷ lệ thay thế của công thức] (OverShare)
    PurchaseRequest.Note      : [DN_BB:ngày|ca] (ShiftDate + ShiftCode)
    Order.Note                : [PHAT_SINH:] (ExtraReasonCode) · [DON_BU:] (CustomerComplaintId)
    ProductionOrder.Note      : [BO_SUNG:] (SourceOrderId)
    SupplierIssue.Description : [TRA_NCC:{…}] cuối mô tả (MaterialLotId …)
    ShiftAssignment.Note      : [Đổi sau chốt: …] / [Đã báo đổi: …] (ChangedAfterLock / ChangeNotifiedDate) – giữ chữ "Đổi sang ca …"
    ContainerReturn.Note      : [BAO_BI:] đầu ghi chú (PackagingType)
  Chuyển sang nhật ký AuditChange (không cột – D-182 q "nhật ký → AuditChange") rồi gỡ khỏi ghi chú:
    Order.Note dòng "[LECH_DU_BAO] …" / "[LECH_TB_4_TUAN] …" / "[SAU_GIO_CHOT] …" → AuditChange (Order, ForecastVariance / HistoryVariance / ChangeAfterCutoff)
    ProductionPlan.Note JSON khóa "AutoRun" → AuditChange (ProductionPlan, AutoRun)
  GIỮ: AttendanceEvent.Note "[BỔ SUNG]" (sổ chỉ ghi thêm – không sửa; code vẫn đọc dòng cũ), [DEMO] / [UAT] / [MẪU].
  Không tạo / sửa bảng, cột; không DELETE. Ghi AuditChange tóm tắt (người sửa = "system"). Chạy lại lần 2 = 0 dòng.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/GAPCOL1_strip_note_tags_p2.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/GAPCOL1_strip_note_tags_p2.sql -W
  Cú pháp SQL Server 2022 (D-61): STRING_SPLIT(…, 1) có thứ tự, STRING_AGG … WITHIN GROUP, JSON_VALUE / JSON_MODIFY.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @DryRun BIT = $(DryRun);
IF COL_LENGTH(N'dbo.MaterialIssue', N'IssueKind') IS NULL OR COL_LENGTH(N'dbo.ContainerReturn', N'PackagingType') IS NULL
    THROW 50110, N'Chưa chạy migration 20261212_02_note_tag_columns_p2.sql – không gỡ thẻ.', 1;
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

-- Quy tắc gỡ thẻ "[TIỀN_TỐ…]" (tới dấu ] đầu tiên): bảng · cột chữ · điều kiện cột thật đã có giá trị · mẫu PATINDEX.
DECLARE @Rules TABLE (Seq INT IDENTITY(1, 1), Tbl SYSNAME, Col SYSNAME, Cond NVARCHAR(400), Pat NVARCHAR(80));
INSERT INTO @Rules (Tbl, Col, Cond, Pat) VALUES
    (N'MaterialIssue', N'Note', N't.[IssueKind] = ''SHIFT''', N'%[[]XUAT_CA:%'),
    (N'MaterialIssue', N'Note', N't.[IssueKind] = ''PACKAGING''', N'%[[]XUAT_BB:%'),
    (N'DeliveryOrder', N'Note', N't.[MealQuantity] IS NOT NULL', N'%[[]SUAT:%'),
    (N'Forecast', N'Note', N't.[SuggestedQuantity] IS NOT NULL', N'%[[]GOI_Y=%'),
    (N'PurchaseRequestLine', N'Note', N't.[ComputedQuantity] IS NOT NULL', N'%[[]tính=%'),
    (N'PurchaseRequestLine', N'Note', N't.[OverShare] = 1', N'%[[]vượt tỷ lệ thay thế của công thức]%'),
    (N'PurchaseRequest', N'Note', N't.[ShiftDate] IS NOT NULL', N'%[[]DN_BB:%'),
    (N'Order', N'Note', N't.[ExtraReasonCode] IS NOT NULL', N'%[[]PHAT_SINH:%'),
    (N'Order', N'Note', N't.[CustomerComplaintId] IS NOT NULL', N'%[[]DON_BU:%'),
    (N'ProductionOrder', N'Note', N't.[SourceOrderId] IS NOT NULL', N'%[[]BO_SUNG:%'),
    (N'ShiftAssignment', N'Note', N't.[ChangedAfterLock] = 1', N'%[[]Đổi sau chốt: %'),
    (N'ShiftAssignment', N'Note', N't.[ChangeNotifiedDate] IS NOT NULL', N'%[[]Đã báo đổi: %'),
    (N'ContainerReturn', N'Note', N't.[PackagingType] IS NOT NULL', N'[[]BAO_BI:%');

DECLARE @Count TABLE (Tbl SYSNAME, Pat NVARCHAR(80), N INT);
DECLARE @Seq INT = 1, @Max INT = (SELECT MAX(Seq) FROM @Rules), @Tbl SYSNAME, @Col SYSNAME, @Cond NVARCHAR(400), @Pat NVARCHAR(80), @Sql NVARCHAR(MAX), @N INT, @Total INT;

-- Dòng nhật ký của đơn trong Note (mỗi dòng 1 thẻ) và lời ghi tự chạy của kế hoạch.
DECLARE @OrderLog TABLE (OrderId UNIQUEIDENTIFIER, Ord BIGINT, Action NVARCHAR(50), Txt NVARCHAR(MAX));
INSERT INTO @OrderLog (OrderId, Ord, Action, Txt)
SELECT o.Id, s.ordinal,
       CASE WHEN LTRIM(s.value) LIKE N'[[]LECH_DU_BAO]%' THEN N'ForecastVariance' WHEN LTRIM(s.value) LIKE N'[[]LECH_TB_4_TUAN]%' THEN N'HistoryVariance' ELSE N'ChangeAfterCutoff' END,
       LTRIM(RTRIM(REPLACE(SUBSTRING(LTRIM(s.value), CHARINDEX(N']', LTRIM(s.value)) + 1, 4000), CHAR(13), N'')))
FROM dbo.[Order] o
CROSS APPLY STRING_SPLIT(o.Note, CHAR(10), 1) s
WHERE (o.Note LIKE N'%[[]LECH_DU_BAO]%' OR o.Note LIKE N'%[[]LECH_TB_4_TUAN]%' OR o.Note LIKE N'%[[]SAU_GIO_CHOT]%')
  AND (LTRIM(s.value) LIKE N'[[]LECH_DU_BAO]%' OR LTRIM(s.value) LIKE N'[[]LECH_TB_4_TUAN]%' OR LTRIM(s.value) LIKE N'[[]SAU_GIO_CHOT]%');

DECLARE @PlanLog TABLE (PlanId UNIQUEIDENTIFIER, Txt NVARCHAR(MAX));
INSERT INTO @PlanLog (PlanId, Txt)
SELECT p.Id, JSON_VALUE(p.Note, N'$.AutoRun') FROM dbo.ProductionPlan p
WHERE ISJSON(p.Note) = 1 AND JSON_VALUE(p.Note, N'$.AutoRun') IS NOT NULL;

BEGIN TRAN;
WHILE @Seq <= @Max
BEGIN
    SELECT @Tbl = Tbl, @Col = Col, @Cond = Cond, @Pat = Pat FROM @Rules WHERE Seq = @Seq;
    IF @DryRun = 1
    BEGIN
        SET @Sql = N'SELECT @n = COUNT(*) FROM dbo.' + QUOTENAME(@Tbl) + N' t WHERE t.' + QUOTENAME(@Col) + N' LIKE @pat AND ' + @Cond + N';';
        EXEC sp_executesql @Sql, N'@pat NVARCHAR(80), @n INT OUTPUT', @Pat, @N OUTPUT;
        SET @Total = @N;
    END
    ELSE
    BEGIN
        -- Mỗi vòng gỡ 1 thẻ / dòng (dòng có nhiều thẻ cùng loại → vòng sau).
        SET @Sql = N'UPDATE t SET t.' + QUOTENAME(@Col) + N' = STUFF(t.' + QUOTENAME(@Col) + N', x.P, CHARINDEX(N'']'', t.' + QUOTENAME(@Col) + N', x.P) - x.P + 1, N'''')'
                 + N' FROM dbo.' + QUOTENAME(@Tbl) + N' t CROSS APPLY (SELECT PATINDEX(@pat, t.' + QUOTENAME(@Col) + N') AS P) x'
                 + N' WHERE x.P > 0 AND CHARINDEX(N'']'', t.' + QUOTENAME(@Col) + N', x.P) > 0 AND ' + @Cond + N'; SET @n = @@ROWCOUNT;';
        SET @Total = 0;
        SET @N = 1;
        WHILE @N > 0
        BEGIN
            EXEC sp_executesql @Sql, N'@pat NVARCHAR(80), @n INT OUTPUT', @Pat, @N OUTPUT;
            SET @Total += @N;
        END
    END
    INSERT INTO @Count VALUES (@Tbl, @Pat, @Total);
    SET @Seq += 1;
END

IF @DryRun = 1
BEGIN
    INSERT INTO @Count SELECT N'SupplierIssue', N'[TRA_NCC:{…}]', COUNT(*) FROM dbo.SupplierIssue WHERE MaterialLotId IS NOT NULL AND Description LIKE N'%[[]TRA_NCC:{%';
    INSERT INTO @Count SELECT N'Order', N'[LECH_*] / [SAU_GIO_CHOT] → AuditChange', COUNT(DISTINCT OrderId) FROM @OrderLog;
    INSERT INTO @Count SELECT N'ProductionPlan', N'AutoRun (Note JSON) → AuditChange', COUNT(*) FROM @PlanLog;
END
ELSE
BEGIN
    -- Trả NCC: thẻ JSON nằm cuối mô tả → cắt từ thẻ tới hết (JSON không có dấu ] trước dấu đóng thẻ).
    UPDATE dbo.SupplierIssue SET Description = NULLIF(RTRIM(LEFT(Description, PATINDEX(N'%[[]TRA_NCC:{%', Description) - 1)), N'')
        WHERE MaterialLotId IS NOT NULL AND Description LIKE N'%[[]TRA_NCC:{%';
    INSERT INTO @Count VALUES (N'SupplierIssue', N'[TRA_NCC:{…}]', @@ROWCOUNT);

    -- Đơn: chép từng dòng thẻ sang nhật ký (giữ thứ tự), rồi bỏ các dòng đó khỏi Note.
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), l.OrderId, l.Action, N'Order', N'- ' + l.Txt + N' (chuyển từ ghi chú – GAP-COL-1 P2)', DATEADD(MILLISECOND, l.Ord, @Now), @By, 0 FROM @OrderLog l;
    UPDATE o SET o.Note = NULLIF(LTRIM(RTRIM(ISNULL(k.Kept, N''))), N'')
    FROM dbo.[Order] o
    OUTER APPLY (SELECT STRING_AGG(CAST(s.value AS NVARCHAR(MAX)), CHAR(10)) WITHIN GROUP (ORDER BY s.ordinal) AS Kept
                 FROM STRING_SPLIT(o.Note, CHAR(10), 1) s
                 WHERE NOT (LTRIM(s.value) LIKE N'[[]LECH_DU_BAO]%' OR LTRIM(s.value) LIKE N'[[]LECH_TB_4_TUAN]%' OR LTRIM(s.value) LIKE N'[[]SAU_GIO_CHOT]%')) k
    WHERE o.Id IN (SELECT OrderId FROM @OrderLog);
    INSERT INTO @Count VALUES (N'Order', N'[LECH_*] / [SAU_GIO_CHOT] → AuditChange', @@ROWCOUNT);

    -- Kế hoạch: lời ghi tự chạy → nhật ký; bỏ khóa AutoRun khỏi Note JSON (các khóa khác giữ).
    INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
    SELECT NEWID(), l.PlanId, N'AutoRun', N'ProductionPlan', l.Txt, @Now, @By, 0 FROM @PlanLog l;
    UPDATE p SET p.Note = JSON_MODIFY(p.Note, N'$.AutoRun', NULL) FROM dbo.ProductionPlan p WHERE p.Id IN (SELECT PlanId FROM @PlanLog);
    INSERT INTO @Count VALUES (N'ProductionPlan', N'AutoRun (Note JSON) → AuditChange', @@ROWCOUNT);

    -- Ca: phần còn lại bắt đầu bằng " | " sau khi gỡ thẻ → bỏ dấu nối.
    UPDATE dbo.ShiftAssignment SET Note = LTRIM(STUFF(LTRIM(Note), 1, 1, N'')) WHERE (ChangedAfterLock = 1 OR ChangeNotifiedDate IS NOT NULL) AND LTRIM(Note) LIKE N'|%';

    -- Dọn khoảng trắng đầu / cuối, ghi chú rỗng → NULL (chỉ các bảng trên).
    UPDATE dbo.MaterialIssue SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.DeliveryOrder SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.Forecast SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.PurchaseRequestLine SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.PurchaseRequest SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.[Order] SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.ProductionOrder SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.ShiftAssignment SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.ContainerReturn SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');

    IF EXISTS (SELECT 1 FROM @Count WHERE N > 0)
        INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
        SELECT NEWID(), NULL, N'StripNoteTags', N'GAPCOL1', N'- Gỡ thẻ ghi chú ' + Pat + N' ở ' + Tbl + N': ' + CONVERT(NVARCHAR(20), N) + N' dòng (GAP-COL-1 P2)', @Now, @By, 0
        FROM @Count WHERE N > 0;
END
COMMIT;

SELECT Tbl AS [Bảng], Pat AS [Thẻ], N AS [Số dòng], CASE WHEN @DryRun = 1 THEN N'Chạy thử' ELSE N'Đã gỡ' END AS [Chế độ] FROM @Count ORDER BY Tbl, Pat;
