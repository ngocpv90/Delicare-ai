-- delicare-migration: normal
-- GAP-COL-1.1 (D-182 q – anh duyệt đợt P1 ngày 12/12/2026): chuyển thẻ máy trong Ghi chú sang cột thật.
--   Quy tắc: số lượng, tiền, NCC, kết quả duyệt, liên kết chứng từ → cột thật; nhật ký tra cứu → AuditChange.
--   Mọi cột mới NULL hoặc có DEFAULT; không FK vật lý (luật 3.1.2) – chỉ index không unique.
--   Đổ dữ liệu cũ từ thẻ (PATINDEX / SUBSTRING / TRY_CONVERT); chạy lại an toàn (chỉ cập nhật dòng chưa có giá trị).
--   Thẻ cũ để nguyên trong Note; code ngừng ghi thẻ từ GAP-COL-1.2, script 1 lần DB/scripts/GAPCOL1_strip_note_tags.sql gỡ thẻ.
--   Danh sách cột: DECISIONS mục "GAP-COL-1 – Kiểm kê thẻ Ghi chú" (P1, 16 mục). Mục 15 đổi tên SendToPrep → PrepHeld (giữ nghĩa mặc định: 0 = giao sơ chế như cũ).
--   Cú pháp SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- ===== 1–5. PurchaseRequestLine =====
IF COL_LENGTH(N'dbo.PurchaseRequestLine', N'SupplierId') IS NULL
    ALTER TABLE [dbo].[PurchaseRequestLine] ADD [SupplierId] [uniqueidentifier] NULL;
GO
IF COL_LENGTH(N'dbo.PurchaseRequestLine', N'UnitPrice') IS NULL
    ALTER TABLE [dbo].[PurchaseRequestLine] ADD [UnitPrice] [decimal](18, 4) NULL;
GO
IF COL_LENGTH(N'dbo.PurchaseRequestLine', N'DecisionStatus') IS NULL
    ALTER TABLE [dbo].[PurchaseRequestLine] ADD [DecisionStatus] [nvarchar](20) NULL;
GO
IF COL_LENGTH(N'dbo.PurchaseRequestLine', N'DecidedBy') IS NULL
    ALTER TABLE [dbo].[PurchaseRequestLine] ADD [DecidedBy] [uniqueidentifier] NULL;
GO
IF COL_LENGTH(N'dbo.PurchaseRequestLine', N'DecidedDate') IS NULL
    ALTER TABLE [dbo].[PurchaseRequestLine] ADD [DecidedDate] [datetime2](0) NULL;
GO
IF COL_LENGTH(N'dbo.PurchaseRequestLine', N'LineKind') IS NULL
    ALTER TABLE [dbo].[PurchaseRequestLine] ADD [LineKind] [nvarchar](20) NOT NULL CONSTRAINT [DF_PurchaseRequestLine_LineKind] DEFAULT ('INCREASE');
GO
IF COL_LENGTH(N'dbo.PurchaseRequestLine', N'SlipRequestId') IS NULL
    ALTER TABLE [dbo].[PurchaseRequestLine] ADD [SlipRequestId] [uniqueidentifier] NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_PurchaseRequestLine_DecisionStatus')
    ALTER TABLE [dbo].[PurchaseRequestLine] WITH CHECK ADD CONSTRAINT [CK_PurchaseRequestLine_DecisionStatus] CHECK ([DecisionStatus] IS NULL OR [DecisionStatus] IN ('PENDING', 'APPROVED', 'REJECTED'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_PurchaseRequestLine_LineKind')
    ALTER TABLE [dbo].[PurchaseRequestLine] WITH CHECK ADD CONSTRAINT [CK_PurchaseRequestLine_LineKind] CHECK ([LineKind] IN ('INCREASE', 'DECREASE'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PurchaseRequestLine_SupplierId' AND object_id = OBJECT_ID(N'dbo.PurchaseRequestLine'))
    CREATE NONCLUSTERED INDEX [IX_PurchaseRequestLine_SupplierId] ON [dbo].[PurchaseRequestLine] ([SupplierId]) WHERE [SupplierId] IS NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PurchaseRequestLine_SlipRequestId' AND object_id = OBJECT_ID(N'dbo.PurchaseRequestLine'))
    CREATE NONCLUSTERED INDEX [IX_PurchaseRequestLine_SlipRequestId] ON [dbo].[PurchaseRequestLine] ([SlipRequestId]) WHERE [SlipRequestId] IS NOT NULL;
GO

-- ===== 6–7. PurchaseRequest =====
IF COL_LENGTH(N'dbo.PurchaseRequest', N'RequestKind') IS NULL
    ALTER TABLE [dbo].[PurchaseRequest] ADD [RequestKind] [nvarchar](20) NOT NULL CONSTRAINT [DF_PurchaseRequest_RequestKind] DEFAULT ('REQUEST');
GO
IF COL_LENGTH(N'dbo.PurchaseRequest', N'WeeklyOrderNo') IS NULL
    ALTER TABLE [dbo].[PurchaseRequest] ADD [WeeklyOrderNo] [varchar](30) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_PurchaseRequest_RequestKind')
    ALTER TABLE [dbo].[PurchaseRequest] WITH CHECK ADD CONSTRAINT [CK_PurchaseRequest_RequestKind] CHECK ([RequestKind] IN ('REQUEST', 'SLIP', 'PLAN_AUTO', 'AUTO', 'PACKAGING'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PurchaseRequest_RequestKind' AND object_id = OBJECT_ID(N'dbo.PurchaseRequest'))
    CREATE NONCLUSTERED INDEX [IX_PurchaseRequest_RequestKind] ON [dbo].[PurchaseRequest] ([RequestKind], [Status]);
GO

-- ===== 8–10. PurchaseOrderLine / PurchaseOrder =====
IF COL_LENGTH(N'dbo.PurchaseOrderLine', N'PurchaseRequestId') IS NULL
    ALTER TABLE [dbo].[PurchaseOrderLine] ADD [PurchaseRequestId] [uniqueidentifier] NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PurchaseOrderLine_PurchaseRequestId' AND object_id = OBJECT_ID(N'dbo.PurchaseOrderLine'))
    CREATE NONCLUSTERED INDEX [IX_PurchaseOrderLine_PurchaseRequestId] ON [dbo].[PurchaseOrderLine] ([PurchaseRequestId]) WHERE [PurchaseRequestId] IS NOT NULL;
GO
IF COL_LENGTH(N'dbo.PurchaseOrder', N'SupplementOfId') IS NULL
    ALTER TABLE [dbo].[PurchaseOrder] ADD [SupplementOfId] [uniqueidentifier] NULL;
GO
IF COL_LENGTH(N'dbo.PurchaseOrder', N'DecreasePending') IS NULL
    ALTER TABLE [dbo].[PurchaseOrder] ADD [DecreasePending] [bit] NOT NULL CONSTRAINT [DF_PurchaseOrder_DecreasePending] DEFAULT (0);
GO
IF COL_LENGTH(N'dbo.PurchaseOrder', N'AutoApproved') IS NULL
    ALTER TABLE [dbo].[PurchaseOrder] ADD [AutoApproved] [bit] NOT NULL CONSTRAINT [DF_PurchaseOrder_AutoApproved] DEFAULT (0);
GO
IF COL_LENGTH(N'dbo.PurchaseOrder', N'ShortClosed') IS NULL
    ALTER TABLE [dbo].[PurchaseOrder] ADD [ShortClosed] [bit] NOT NULL CONSTRAINT [DF_PurchaseOrder_ShortClosed] DEFAULT (0);
GO

-- ===== 11. GoodsReceipt =====
IF COL_LENGTH(N'dbo.GoodsReceipt', N'SupplierInvoiceNo') IS NULL
    ALTER TABLE [dbo].[GoodsReceipt] ADD [SupplierInvoiceNo] [nvarchar](50) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_GoodsReceipt_SupplierInvoiceNo' AND object_id = OBJECT_ID(N'dbo.GoodsReceipt'))
    CREATE NONCLUSTERED INDEX [IX_GoodsReceipt_SupplierInvoiceNo] ON [dbo].[GoodsReceipt] ([SupplierInvoiceNo]) WHERE [SupplierInvoiceNo] IS NOT NULL;
GO

-- ===== 12–13. MaterialIssueLine =====
IF COL_LENGTH(N'dbo.MaterialIssueLine', N'ReceivedQuantity') IS NULL
    ALTER TABLE [dbo].[MaterialIssueLine] ADD [ReceivedQuantity] [decimal](18, 4) NULL;
GO
IF COL_LENGTH(N'dbo.MaterialIssueLine', N'ThawedQuantity') IS NULL
    ALTER TABLE [dbo].[MaterialIssueLine] ADD [ThawedQuantity] [decimal](18, 4) NULL;
GO
IF COL_LENGTH(N'dbo.MaterialIssueLine', N'LotConfirmed') IS NULL
    ALTER TABLE [dbo].[MaterialIssueLine] ADD [LotConfirmed] [bit] NOT NULL CONSTRAINT [DF_MaterialIssueLine_LotConfirmed] DEFAULT (0);
GO
IF COL_LENGTH(N'dbo.MaterialIssueLine', N'FefoDeviationReason') IS NULL
    ALTER TABLE [dbo].[MaterialIssueLine] ADD [FefoDeviationReason] [nvarchar](250) NULL;
GO

-- ===== 14. WasteStandard.StageCode có THAW (rã đông) =====
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_WasteStandard_Stage' AND definition NOT LIKE N'%THAW%')
    ALTER TABLE [dbo].[WasteStandard] DROP CONSTRAINT [CK_WasteStandard_Stage];
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_WasteStandard_Stage')
    ALTER TABLE [dbo].[WasteStandard] WITH CHECK ADD CONSTRAINT [CK_WasteStandard_Stage] CHECK ([StageCode] IN ('PREP', 'DELIVERY', 'THAW'));
GO

-- ===== 15–16. GoodsReceiptLine / MaterialLot =====
IF COL_LENGTH(N'dbo.GoodsReceiptLine', N'PrepHeld') IS NULL
    ALTER TABLE [dbo].[GoodsReceiptLine] ADD [PrepHeld] [bit] NOT NULL CONSTRAINT [DF_GoodsReceiptLine_PrepHeld] DEFAULT (0);
GO
IF COL_LENGTH(N'dbo.MaterialLot', N'UseFirst') IS NULL
    ALTER TABLE [dbo].[MaterialLot] ADD [UseFirst] [bit] NOT NULL CONSTRAINT [DF_MaterialLot_UseFirst] DEFAULT (0);
GO

-- ===================== ĐỔ DỮ LIỆU CŨ TỪ THẺ (chạy lại an toàn) =====================
-- 6. Loại đề nghị theo tiền tố Note.
UPDATE [dbo].[PurchaseRequest] SET [RequestKind] = 'SLIP'
WHERE [RequestKind] = 'REQUEST' AND [Note] LIKE N'[[]PHIEU_MUA]%';
UPDATE [dbo].[PurchaseRequest] SET [RequestKind] = 'PLAN_AUTO'
WHERE [RequestKind] = 'REQUEST' AND [Note] LIKE N'[[]Kế hoạch mua tự động]%';
UPDATE [dbo].[PurchaseRequest] SET [RequestKind] = 'AUTO'
WHERE [RequestKind] = 'REQUEST' AND [Note] LIKE N'%[[]TU_LAP]%';
UPDATE [dbo].[PurchaseRequest] SET [RequestKind] = 'PACKAGING'
WHERE [RequestKind] = 'REQUEST' AND [Note] LIKE N'%[[]DN_BB:%';
GO
-- 7. Số đơn tuần "[ĐƠN TUẦN DT-YYMMDD-NNN]".
UPDATE r SET [WeeklyOrderNo] = LEFT(x.Rest, CHARINDEX(N']', x.Rest + N']') - 1)
FROM [dbo].[PurchaseRequest] r
CROSS APPLY (SELECT SUBSTRING(r.[Note], PATINDEX(N'%[[]ĐƠN TUẦN DT-%', r.[Note]) + 10, 40) AS Rest) x
WHERE r.[WeeklyOrderNo] IS NULL AND r.[Note] LIKE N'%[[]ĐƠN TUẦN DT-%';
GO
-- 1. NCC "[NCC:<Guid>]".
UPDATE [dbo].[PurchaseRequestLine]
SET [SupplierId] = TRY_CONVERT(uniqueidentifier, SUBSTRING([Note], PATINDEX(N'%[[]NCC:%', [Note]) + 5, 36))
WHERE [SupplierId] IS NULL AND [Note] LIKE N'%[[]NCC:%';
GO
-- 2. Đơn giá "[GIA:<số>]".
UPDATE l SET [UnitPrice] = TRY_CONVERT(decimal(18, 4), LEFT(x.Rest, CHARINDEX(N']', x.Rest + N']') - 1))
FROM [dbo].[PurchaseRequestLine] l
CROSS APPLY (SELECT SUBSTRING(l.[Note], PATINDEX(N'%[[]GIA:%', l.[Note]) + 5, 40) AS Rest) x
WHERE l.[UnitPrice] IS NULL AND l.[Note] LIKE N'%[[]GIA:%';
GO
-- 4. Dòng giảm = số âm → DECREASE + số dương.
UPDATE [dbo].[PurchaseRequestLine] SET [LineKind] = 'DECREASE', [Quantity] = ABS([Quantity])
WHERE [Quantity] < 0;
GO
-- 3. Quyết định trên dòng phiếu mua: thẻ → mã; dòng phiếu chưa có thẻ = PENDING. Người / giờ quyết định lấy ModifiedBy / ModifiedDate của dòng.
UPDATE l SET
    [DecisionStatus] = CASE WHEN l.[Note] LIKE N'%[[]TU_CHOI]%' THEN 'REJECTED' WHEN l.[Note] LIKE N'%[[]DUYET]%' THEN 'APPROVED' ELSE 'PENDING' END,
    [DecidedBy]   = CASE WHEN l.[Note] LIKE N'%[[]TU_CHOI]%' OR l.[Note] LIKE N'%[[]DUYET]%' THEN l.[ModifiedBy] END,
    [DecidedDate] = CASE WHEN l.[Note] LIKE N'%[[]TU_CHOI]%' OR l.[Note] LIKE N'%[[]DUYET]%' THEN l.[ModifiedDate] END
FROM [dbo].[PurchaseRequestLine] l
JOIN [dbo].[PurchaseRequest] r ON r.[Id] = l.[PurchaseRequestId]
WHERE l.[DecisionStatus] IS NULL AND r.[RequestKind] = 'SLIP';
GO
-- 5. Dòng yêu cầu mua đã lên phiếu "[LEN_PHIEU:PM-…]" → Id phiếu mua.
UPDATE l SET [SlipRequestId] = s.[Id]
FROM [dbo].[PurchaseRequestLine] l
CROSS APPLY (SELECT SUBSTRING(l.[Note], PATINDEX(N'%[[]LEN_PHIEU:%', l.[Note]) + 11, 60) AS Rest) x
CROSS APPLY (SELECT TOP (1) p.[Id] FROM [dbo].[PurchaseRequest] p
             WHERE p.[IsDeleted] = 0 AND COALESCE(p.[RequestNumber], p.[RequestNo]) = LTRIM(RTRIM(LEFT(x.Rest, CHARINDEX(N']', x.Rest + N']') - 1)))) s
WHERE l.[SlipRequestId] IS NULL AND l.[Note] LIKE N'%[[]LEN_PHIEU:%';
GO
-- 8. Dòng đơn mua "[PR:<Guid>]" → đề nghị nguồn.
UPDATE [dbo].[PurchaseOrderLine]
SET [PurchaseRequestId] = TRY_CONVERT(uniqueidentifier, SUBSTRING([Note], PATINDEX(N'%[[]PR:%', [Note]) + 4, 36))
WHERE [PurchaseRequestId] IS NULL AND [Note] LIKE N'%[[]PR:%';
GO
-- 9. Đơn bổ sung "[BO_SUNG:PO-…]" → Id đơn gốc.
UPDATE o SET [SupplementOfId] = g.[Id]
FROM [dbo].[PurchaseOrder] o
CROSS APPLY (SELECT SUBSTRING(o.[Note], PATINDEX(N'%[[]BO_SUNG:%', o.[Note]) + 9, 60) AS Rest) x
CROSS APPLY (SELECT TOP (1) p.[Id] FROM [dbo].[PurchaseOrder] p
             WHERE p.[IsDeleted] = 0 AND p.[Id] <> o.[Id] AND COALESCE(p.[PurchaseOrderNumber], p.[PONo]) = LTRIM(RTRIM(LEFT(x.Rest, CHARINDEX(N']', x.Rest + N']') - 1)))) g
WHERE o.[SupplementOfId] IS NULL AND o.[Note] LIKE N'%[[]BO_SUNG:%';
GO
-- 10. Cờ đơn mua.
UPDATE [dbo].[PurchaseOrder] SET [DecreasePending] = 1 WHERE [DecreasePending] = 0 AND [Note] LIKE N'%[[]BAO_GIAM]%';
UPDATE [dbo].[PurchaseOrder] SET [AutoApproved] = 1 WHERE [AutoApproved] = 0 AND [Note] LIKE N'%[[]TU_DUYET]%';
UPDATE [dbo].[PurchaseOrder] SET [ShortClosed] = 1 WHERE [ShortClosed] = 0 AND [Note] LIKE N'%[[]DONG_PHAN_THIEU]%';
GO
-- 11. Số hóa đơn NCC "[HĐ NCC] <số>" (tới khoảng trắng / xuống dòng).
UPDATE g SET [SupplierInvoiceNo] = NULLIF(LEFT(x.Rest, PATINDEX(N'%[ ' + CHAR(9) + CHAR(10) + CHAR(13) + N']%', x.Rest + N' ') - 1), N'')
FROM [dbo].[GoodsReceipt] g
CROSS APPLY (SELECT LTRIM(SUBSTRING(g.[Note], PATINDEX(N'%[[]HĐ NCC]%', g.[Note]) + 8, 60)) AS Rest) x
WHERE g.[SupplierInvoiceNo] IS NULL AND g.[Note] LIKE N'%[[]HĐ NCC]%';
GO
-- 12. Kg bếp cân nhận "[NHAN:x]" + kg sau rã đông "[RD:y]".
UPDATE l SET [ReceivedQuantity] = TRY_CONVERT(decimal(18, 4), LEFT(x.Rest, CHARINDEX(N']', x.Rest + N']') - 1))
FROM [dbo].[MaterialIssueLine] l
CROSS APPLY (SELECT SUBSTRING(l.[Note], PATINDEX(N'%[[]NHAN:%', l.[Note]) + 6, 40) AS Rest) x
WHERE l.[ReceivedQuantity] IS NULL AND l.[Note] LIKE N'%[[]NHAN:%';
UPDATE l SET [ThawedQuantity] = TRY_CONVERT(decimal(18, 4), LEFT(x.Rest, CHARINDEX(N']', x.Rest + N']') - 1))
FROM [dbo].[MaterialIssueLine] l
CROSS APPLY (SELECT SUBSTRING(l.[Note], PATINDEX(N'%[[]RD:%', l.[Note]) + 4, 40) AS Rest) x
WHERE l.[ThawedQuantity] IS NULL AND l.[Note] LIKE N'%[[]RD:%';
GO
-- 13. Xác nhận lô "[LO_OK]" + lệch FEFO "[LECH_FEFO:<mã lý do>]".
UPDATE [dbo].[MaterialIssueLine] SET [LotConfirmed] = 1 WHERE [LotConfirmed] = 0 AND [Note] LIKE N'%[[]LO_OK]%';
UPDATE l SET [FefoDeviationReason] = LEFT(x.Rest, CHARINDEX(N']', x.Rest + N']') - 1)
FROM [dbo].[MaterialIssueLine] l
CROSS APPLY (SELECT SUBSTRING(l.[Note], PATINDEX(N'%[[]LECH_FEFO:%', l.[Note]) + 11, 250) AS Rest) x
WHERE l.[FefoDeviationReason] IS NULL AND l.[Note] LIKE N'%[[]LECH_FEFO:%';
GO
-- 15. Kho để lại chưa giao sơ chế (nhật ký AuditChange PrepHold – KHO-3.1).
UPDATE l SET [PrepHeld] = 1
FROM [dbo].[GoodsReceiptLine] l
WHERE l.[PrepHeld] = 0 AND EXISTS (SELECT 1 FROM [dbo].[AuditChange] a
    WHERE a.[IsDeleted] = 0 AND a.[EntityName] = N'GoodsReceiptLine' AND a.[Action] = N'PrepHold' AND a.[IdChange] = l.[Id]);
GO
-- 16. Ưu tiên dùng trước "[UU_TIEN_DUNG_TRUOC]" trên Note lô (thẻ trên dòng kiểm tra QC: code GAP-COL-1.2 ghi cờ lô lúc tạo lô).
UPDATE [dbo].[MaterialLot] SET [UseFirst] = 1 WHERE [UseFirst] = 0 AND [Note] LIKE N'%[[]UU_TIEN_DUNG_TRUOC]%';
GO
