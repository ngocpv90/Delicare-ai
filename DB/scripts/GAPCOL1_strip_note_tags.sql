/*
  GAP-COL-1.2 (D-182 q – anh duyệt 12/12/2026): gỡ thẻ máy cũ khỏi Ghi chú SAU KHI migration 20261212_01_note_tag_columns.sql đã đổ dữ liệu sang cột thật.
  Chỉ gỡ thẻ khi cột tương ứng ĐÃ có giá trị (dữ liệu không mất); code từ GAP-COL-1.2 không còn đọc / ghi các thẻ này.
    PurchaseRequestLine.Note : [NCC:] (SupplierId) · [GIA:] (UnitPrice) · [DUYET] / [TU_CHOI] (DecisionStatus) · [LEN_PHIEU:] (SlipRequestId)
    PurchaseRequest.Note     : [PHIEU_MUA] (RequestKind SLIP) · "[Kế hoạch mua tự động]" → "Kế hoạch mua tự động –" (PLAN_AUTO) · [ĐƠN TUẦN …] (WeeklyOrderNo)
    PurchaseOrderLine.Note   : [PR:<Id>] TRÙNG cột nguồn chính PurchaseRequestId (thẻ nguồn phụ – nguồn thứ 2 trở đi – GIỮ, còn dùng: GAP-COL-1b)
    PurchaseOrder.Note       : [BO_SUNG:] (SupplementOfId) · [BAO_GIAM] (DecreasePending) · [TU_DUYET] (AutoApproved) · [DONG_PHAN_THIEU] (ShortClosed)
    GoodsReceipt.Note        : "[HĐ NCC] <số>" (SupplierInvoiceNo)
    MaterialIssueLine.Note   : [NHAN:] / [RD:] (Received / ThawedQuantity) · [LO_OK] (LotConfirmed) · [LECH_FEFO:] (FefoDeviationReason)
    MaterialLot.Note         : [UU_TIEN_DUNG_TRUOC] (UseFirst)
  GIỮ: [DN_BB:ngày|ca] (khóa chống lập trùng đề nghị bao bì), thẻ QCInspectionLine (không có cột – đọc được cả bản cũ), [DEMO] / [MẪU].
  Không tạo / sửa bảng, cột; không DELETE. Ghi AuditChange tóm tắt (người sửa = "system"). Chạy lại lần 2 = 0 dòng.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/GAPCOL1_strip_note_tags.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/GAPCOL1_strip_note_tags.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @DryRun BIT = $(DryRun);
IF COL_LENGTH(N'dbo.PurchaseRequestLine', N'SupplierId') IS NULL
    THROW 50110, N'Chưa chạy migration 20261212_01_note_tag_columns.sql – không gỡ thẻ.', 1;
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

-- Quy tắc gỡ thẻ "[TIỀN_TỐ…]" (tới dấu ] đầu tiên): bảng · điều kiện cột đã có giá trị · mẫu PATINDEX.
DECLARE @Rules TABLE (Seq INT IDENTITY(1, 1), Tbl SYSNAME, Cond NVARCHAR(400), Pat NVARCHAR(60));
INSERT INTO @Rules (Tbl, Cond, Pat) VALUES
    (N'PurchaseRequestLine', N't.[SupplierId] IS NOT NULL', N'%[[]NCC:%'),
    (N'PurchaseRequestLine', N't.[UnitPrice] IS NOT NULL', N'%[[]GIA:%'),
    (N'PurchaseRequestLine', N't.[DecisionStatus] = ''APPROVED''', N'%[[]DUYET]%'),
    (N'PurchaseRequestLine', N't.[DecisionStatus] = ''REJECTED''', N'%[[]TU_CHOI]%'),
    (N'PurchaseRequestLine', N't.[SlipRequestId] IS NOT NULL', N'%[[]LEN_PHIEU:%'),
    (N'PurchaseRequest', N't.[RequestKind] = ''SLIP''', N'%[[]PHIEU_MUA]%'),
    (N'PurchaseRequest', N't.[WeeklyOrderNo] IS NOT NULL', N'%[[]ĐƠN TUẦN DT-%'),
    (N'PurchaseOrder', N't.[SupplementOfId] IS NOT NULL', N'%[[]BO_SUNG:%'),
    (N'PurchaseOrder', N't.[DecreasePending] = 1', N'%[[]BAO_GIAM]%'),
    (N'PurchaseOrder', N't.[AutoApproved] = 1', N'%[[]TU_DUYET]%'),
    (N'PurchaseOrder', N't.[ShortClosed] = 1', N'%[[]DONG_PHAN_THIEU]%'),
    (N'MaterialIssueLine', N't.[ReceivedQuantity] IS NOT NULL', N'%[[]NHAN:%'),
    (N'MaterialIssueLine', N't.[ThawedQuantity] IS NOT NULL', N'%[[]RD:%'),
    (N'MaterialIssueLine', N't.[LotConfirmed] = 1', N'%[[]LO_OK]%'),
    (N'MaterialIssueLine', N't.[FefoDeviationReason] IS NOT NULL', N'%[[]LECH_FEFO:%'),
    (N'MaterialLot', N't.[UseFirst] = 1', N'%[[]UU_TIEN_DUNG_TRUOC]%');

DECLARE @Count TABLE (Tbl SYSNAME, Pat NVARCHAR(60), N INT);
DECLARE @Seq INT = 1, @Max INT = (SELECT MAX(Seq) FROM @Rules), @Tbl SYSNAME, @Cond NVARCHAR(400), @Pat NVARCHAR(60), @Sql NVARCHAR(MAX), @N INT, @Total INT;

BEGIN TRAN;
WHILE @Seq <= @Max
BEGIN
    SELECT @Tbl = Tbl, @Cond = Cond, @Pat = Pat FROM @Rules WHERE Seq = @Seq;
    IF @DryRun = 1
    BEGIN
        SET @Sql = N'SELECT @n = COUNT(*) FROM dbo.' + QUOTENAME(@Tbl) + N' t WHERE t.[Note] LIKE @pat AND ' + @Cond + N';';
        EXEC sp_executesql @Sql, N'@pat NVARCHAR(60), @n INT OUTPUT', @Pat, @N OUTPUT;
        SET @Total = @N;
    END
    ELSE
    BEGIN
        -- Mỗi vòng gỡ 1 thẻ / dòng (dòng có nhiều thẻ cùng loại → vòng sau).
        SET @Sql = N'UPDATE t SET t.[Note] = STUFF(t.[Note], x.P, CHARINDEX(N'']'', t.[Note], x.P) - x.P + 1, N'''')'
                 + N' FROM dbo.' + QUOTENAME(@Tbl) + N' t CROSS APPLY (SELECT PATINDEX(@pat, t.[Note]) AS P) x'
                 + N' WHERE x.P > 0 AND CHARINDEX(N'']'', t.[Note], x.P) > 0 AND ' + @Cond + N'; SET @n = @@ROWCOUNT;';
        SET @Total = 0;
        SET @N = 1;
        WHILE @N > 0
        BEGIN
            EXEC sp_executesql @Sql, N'@pat NVARCHAR(60), @n INT OUTPUT', @Pat, @N OUTPUT;
            SET @Total += @N;
        END
    END
    INSERT INTO @Count VALUES (@Tbl, @Pat, @Total);
    SET @Seq += 1;
END

-- Thẻ có nội dung theo cột: nguồn chính dòng PO, số hóa đơn NCC, thẻ đầu đề nghị kế hoạch mua.
IF @DryRun = 1
BEGIN
    INSERT INTO @Count SELECT N'PurchaseOrderLine', N'[PR:<nguồn chính>]', COUNT(*) FROM dbo.PurchaseOrderLine
        WHERE PurchaseRequestId IS NOT NULL AND CHARINDEX(N'[PR:' + CONVERT(NVARCHAR(36), PurchaseRequestId) + N']', ISNULL(Note, N'')) > 0;
    INSERT INTO @Count SELECT N'GoodsReceipt', N'[HĐ NCC] <số>', COUNT(*) FROM dbo.GoodsReceipt
        WHERE SupplierInvoiceNo IS NOT NULL AND CHARINDEX(N'[HĐ NCC] ' + SupplierInvoiceNo, ISNULL(Note, N'')) > 0;
    INSERT INTO @Count SELECT N'PurchaseRequest', N'[Kế hoạch mua tự động]', COUNT(*) FROM dbo.PurchaseRequest
        WHERE RequestKind = 'PLAN_AUTO' AND Note LIKE N'%[[]Kế hoạch mua tự động]%';
END
ELSE
BEGIN
    UPDATE dbo.PurchaseOrderLine SET Note = REPLACE(Note, N'[PR:' + CONVERT(NVARCHAR(36), PurchaseRequestId) + N']', N'')
        WHERE PurchaseRequestId IS NOT NULL AND CHARINDEX(N'[PR:' + CONVERT(NVARCHAR(36), PurchaseRequestId) + N']', ISNULL(Note, N'')) > 0;
    INSERT INTO @Count VALUES (N'PurchaseOrderLine', N'[PR:<nguồn chính>]', @@ROWCOUNT);
    UPDATE dbo.GoodsReceipt SET Note = REPLACE(Note, N'[HĐ NCC] ' + SupplierInvoiceNo, N'')
        WHERE SupplierInvoiceNo IS NOT NULL AND CHARINDEX(N'[HĐ NCC] ' + SupplierInvoiceNo, ISNULL(Note, N'')) > 0;
    INSERT INTO @Count VALUES (N'GoodsReceipt', N'[HĐ NCC] <số>', @@ROWCOUNT);
    UPDATE dbo.PurchaseRequest SET Note = REPLACE(Note, N'[Kế hoạch mua tự động]', N'Kế hoạch mua tự động –')
        WHERE RequestKind = 'PLAN_AUTO' AND Note LIKE N'%[[]Kế hoạch mua tự động]%';
    INSERT INTO @Count VALUES (N'PurchaseRequest', N'[Kế hoạch mua tự động]', @@ROWCOUNT);

    -- Dọn khoảng trắng đầu / cuối, ghi chú rỗng → NULL (chỉ các bảng trên).
    UPDATE dbo.PurchaseRequestLine SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.PurchaseRequest SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.PurchaseOrderLine SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.PurchaseOrder SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.GoodsReceipt SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.MaterialIssueLine SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');
    UPDATE dbo.MaterialLot SET Note = NULLIF(LTRIM(RTRIM(Note)), N'') WHERE Note IS NOT NULL AND (Note LIKE N' %' OR Note LIKE N'% ' OR LTRIM(RTRIM(Note)) = N'');

    IF EXISTS (SELECT 1 FROM @Count WHERE N > 0)
        INSERT INTO dbo.AuditChange (Id, IdChange, Action, EntityName, Changes, CreatedDate, CreatedBy, IsDeleted)
        SELECT NEWID(), NULL, N'StripNoteTags', N'GAPCOL1', N'- Gỡ thẻ ghi chú ' + Pat + N' ở ' + Tbl + N': ' + CONVERT(NVARCHAR(20), N) + N' dòng (GAP-COL-1.2)', @Now, @By, 0
        FROM @Count WHERE N > 0;
END
COMMIT;

SELECT Tbl AS [Bảng], Pat AS [Thẻ], N AS [Số dòng], CASE WHEN @DryRun = 1 THEN N'Chạy thử' ELSE N'Đã gỡ' END AS [Chế độ] FROM @Count ORDER BY Tbl, Pat;
