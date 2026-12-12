-- delicare-migration: normal
-- GAP-COL-1 đợt P2 (D-182 q – anh giao làm tiếp P2 ngày 12/12/2026): chuyển nốt thẻ máy trong Ghi chú sang cột thật.
--   Cùng quy tắc đợt P1 (20261212_01_note_tag_columns.sql): cột mới NULL hoặc có DEFAULT; không FK vật lý – chỉ index không unique;
--   đổ dữ liệu cũ từ thẻ, chạy lại an toàn (chỉ cập nhật dòng chưa có giá trị); thẻ cũ gỡ bằng DB/scripts/GAPCOL1_strip_note_tags_p2.sql.
--   Mục 17–22 theo bảng P2 ở DECISIONS; bổ sung (em chọn trong 3 phương án theo quyền anh giao – ghi DECISIONS GAP-COL-1 P2):
--     · MaterialIssue.MealType (buổi của phiếu xuất bao bì – cùng tên cột Forecast.MealType); ngày ca = IssueDate (không thêm cột ngày).
--     · PurchaseRequest.ShiftCode + ShiftDate: khóa chống lập trùng đề nghị mua bao bì thiếu theo ngày × ca (thay thẻ [DN_BB:]).
--     · DeliveryOrder.MealQuantity decimal(18,3) (cùng kiểu DeliveryStop.PlannedMealQty – đề xuất ban đầu là int).
--     · SupplierIssue (phiếu trả NCC, thay thẻ JSON [TRA_NCC:{…}]): lô, kho, vị trí, đơn vị, số lượng, đơn giá, lý do, phiếu sự cố gốc,
--       giao dịch sổ kho, kết quả (NCC không nhận / hủy), trạng thái lô trước khi tạm giữ. Mặt hàng lấy theo lô; ngày ghi sổ lấy theo giao dịch.
--     · ShiftAssignment: ChangedAfterLock + ChangeNotifiedDate; chữ "ca cũ → ca mới" tính lại từ dòng ca (không lưu).
--     · Thẻ sót khỏi bảng kiểm kê: [DON_BU:] → Order.CustomerComplaintId; [BAO_BI:] → ContainerReturn.PackagingType.
--   Cú pháp SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- ===== 17. MaterialIssue – phiếu xuất theo ca / xuất bao bì =====
IF COL_LENGTH(N'dbo.MaterialIssue', N'IssueKind') IS NULL
    ALTER TABLE [dbo].[MaterialIssue] ADD [IssueKind] [nvarchar](20) NOT NULL CONSTRAINT [DF_MaterialIssue_IssueKind] DEFAULT ('NORMAL');
GO
IF COL_LENGTH(N'dbo.MaterialIssue', N'ShiftCode') IS NULL
    ALTER TABLE [dbo].[MaterialIssue] ADD [ShiftCode] [nvarchar](50) NULL;
GO
IF COL_LENGTH(N'dbo.MaterialIssue', N'ProductionPlanId') IS NULL
    ALTER TABLE [dbo].[MaterialIssue] ADD [ProductionPlanId] [uniqueidentifier] NULL;
GO
IF COL_LENGTH(N'dbo.MaterialIssue', N'MealType') IS NULL
    ALTER TABLE [dbo].[MaterialIssue] ADD [MealType] [nvarchar](20) NULL;
GO
IF COL_LENGTH(N'dbo.MaterialIssue', N'Portions') IS NULL
    ALTER TABLE [dbo].[MaterialIssue] ADD [Portions] [decimal](18, 2) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MaterialIssue_IssueKind')
    ALTER TABLE [dbo].[MaterialIssue] WITH CHECK ADD CONSTRAINT [CK_MaterialIssue_IssueKind] CHECK ([IssueKind] IN ('NORMAL', 'SHIFT', 'PACKAGING'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MaterialIssue_IssueKind' AND object_id = OBJECT_ID(N'dbo.MaterialIssue'))
    CREATE NONCLUSTERED INDEX [IX_MaterialIssue_IssueKind] ON [dbo].[MaterialIssue] ([IssueKind], [Status], [IssueDate]) WHERE [IssueKind] <> 'NORMAL';
GO
-- [XUAT_CA:<số KH>|<mã ca>] … → SHIFT
UPDATE i SET
    i.IssueKind = 'SHIFT',
    i.ShiftCode = NULLIF(SUBSTRING(t.Body, CHARINDEX('|', t.Body) + 1, 50), N''),
    i.ProductionPlanId = (SELECT TOP (1) p.Id FROM [dbo].[ProductionPlan] p WHERE LEFT(t.Body, CHARINDEX('|', t.Body) - 1) IN (p.PlanNumber, p.PlanNo) ORDER BY p.IsDeleted, p.CreatedDate DESC)
FROM [dbo].[MaterialIssue] i
CROSS APPLY (SELECT SUBSTRING(i.Note, 10, CHARINDEX(']', i.Note) - 10) AS Body) t
WHERE i.IssueKind = 'NORMAL' AND i.Note LIKE N'[[]XUAT_CA:%|%]%' AND CHARINDEX(']', i.Note) > 10 AND CHARINDEX('|', t.Body) > 1;
GO
-- [XUAT_BB:yyyyMMdd|ca|buổi|suất] … → PACKAGING
UPDATE i SET
    i.IssueKind = 'PACKAGING',
    i.ShiftCode = NULLIF(PARSENAME(REPLACE(REPLACE(t.Body, '.', '~'), '|', '.'), 3), N''),
    i.MealType = NULLIF(PARSENAME(REPLACE(REPLACE(t.Body, '.', '~'), '|', '.'), 2), N''),
    i.Portions = TRY_CONVERT(decimal(18, 2), REPLACE(PARSENAME(REPLACE(REPLACE(t.Body, '.', '~'), '|', '.'), 1), '~', '.'))
FROM [dbo].[MaterialIssue] i
CROSS APPLY (SELECT SUBSTRING(i.Note, PATINDEX(N'%[[]XUAT_BB:%', i.Note) + 9, CHARINDEX(']', i.Note, PATINDEX(N'%[[]XUAT_BB:%', i.Note)) - PATINDEX(N'%[[]XUAT_BB:%', i.Note) - 9) AS Body) t
WHERE i.IssueKind = 'NORMAL' AND i.Note LIKE N'%[[]XUAT_BB:%|%|%|%]%';
GO

-- ===== 18. DeliveryOrder.MealQuantity =====
IF COL_LENGTH(N'dbo.DeliveryOrder', N'MealQuantity') IS NULL
    ALTER TABLE [dbo].[DeliveryOrder] ADD [MealQuantity] [decimal](18, 3) NULL;
GO
UPDATE [dbo].[DeliveryOrder]
SET MealQuantity = TRY_CONVERT(decimal(18, 3), SUBSTRING(Note, 7, CHARINDEX(']', Note) - 7))
WHERE MealQuantity IS NULL AND Note LIKE N'[[]SUAT:%]%' AND CHARINDEX(']', Note) > 7;
GO

-- ===== 19. Forecast.SuggestedQuantity =====
IF COL_LENGTH(N'dbo.Forecast', N'SuggestedQuantity') IS NULL
    ALTER TABLE [dbo].[Forecast] ADD [SuggestedQuantity] [decimal](18, 4) NULL;
GO
UPDATE [dbo].[Forecast]
SET SuggestedQuantity = TRY_CONVERT(decimal(18, 4), SUBSTRING(Note, 8, CHARINDEX(']', Note) - 8))
WHERE SuggestedQuantity IS NULL AND Note LIKE N'[[]GOI_Y=%]%' AND CHARINDEX(']', Note) > 8;
GO

-- ===== 20. PurchaseRequestLine.ComputedQuantity / OverShare =====
IF COL_LENGTH(N'dbo.PurchaseRequestLine', N'ComputedQuantity') IS NULL
    ALTER TABLE [dbo].[PurchaseRequestLine] ADD [ComputedQuantity] [decimal](18, 4) NULL;
GO
IF COL_LENGTH(N'dbo.PurchaseRequestLine', N'OverShare') IS NULL
    ALTER TABLE [dbo].[PurchaseRequestLine] ADD [OverShare] [bit] NOT NULL CONSTRAINT [DF_PurchaseRequestLine_OverShare] DEFAULT (0);
GO
UPDATE l SET l.ComputedQuantity = TRY_CONVERT(decimal(18, 4), SUBSTRING(l.Note, p.At + 6, CHARINDEX(']', l.Note, p.At) - p.At - 6))
FROM [dbo].[PurchaseRequestLine] l
CROSS APPLY (SELECT PATINDEX(N'%[[]tính=%', l.Note) AS At) p
WHERE l.ComputedQuantity IS NULL AND p.At > 0 AND CHARINDEX(']', l.Note, p.At) > p.At + 6;
GO
UPDATE [dbo].[PurchaseRequestLine] SET OverShare = 1
WHERE OverShare = 0 AND Note LIKE N'%[[]vượt tỷ lệ thay thế của công thức]%';
GO

-- ===== 21. Order.ExtraReasonCode =====
IF COL_LENGTH(N'dbo.Order', N'ExtraReasonCode') IS NULL
    ALTER TABLE [dbo].[Order] ADD [ExtraReasonCode] [nvarchar](30) NULL;
GO
UPDATE o SET o.ExtraReasonCode = CASE WHEN c.Colon > p.At AND c.Colon < e.Ending THEN LTRIM(RTRIM(SUBSTRING(o.Note, c.Colon + 1, e.Ending - c.Colon - 1))) ELSE 'OTHER' END
FROM [dbo].[Order] o
CROSS APPLY (SELECT PATINDEX(N'%[[]PHAT_SINH%', o.Note) AS At) p
CROSS APPLY (SELECT CHARINDEX(':', o.Note, p.At) AS Colon, CHARINDEX(']', o.Note, p.At) AS Ending0) c
CROSS APPLY (SELECT c.Ending0 AS Ending) e
WHERE o.ExtraReasonCode IS NULL AND p.At > 0 AND e.Ending > p.At;
GO

-- ===== 22. ProductionOrder.SourceOrderId =====
IF COL_LENGTH(N'dbo.ProductionOrder', N'SourceOrderId') IS NULL
    ALTER TABLE [dbo].[ProductionOrder] ADD [SourceOrderId] [uniqueidentifier] NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ProductionOrder_SourceOrderId' AND object_id = OBJECT_ID(N'dbo.ProductionOrder'))
    CREATE NONCLUSTERED INDEX [IX_ProductionOrder_SourceOrderId] ON [dbo].[ProductionOrder] ([SourceOrderId]) WHERE [SourceOrderId] IS NOT NULL;
GO
UPDATE po SET po.SourceOrderId = (SELECT TOP (1) o.Id FROM [dbo].[Order] o WHERE t.No IN (o.OrderNumber, o.OrderNo) ORDER BY o.IsDeleted, o.CreatedDate DESC)
FROM [dbo].[ProductionOrder] po
CROSS APPLY (SELECT PATINDEX(N'%[[]BO_SUNG:%', po.Note) AS At) p
CROSS APPLY (SELECT SUBSTRING(po.Note, p.At + 9, CHARINDEX(']', po.Note, p.At) - p.At - 9) AS No) t
WHERE po.SourceOrderId IS NULL AND p.At > 0 AND CHARINDEX(']', po.Note, p.At) > p.At + 9;
GO

-- ===== Khóa đề nghị mua bao bì thiếu: PurchaseRequest.ShiftCode / ShiftDate (thay [DN_BB:yyyyMMdd|ca]) =====
IF COL_LENGTH(N'dbo.PurchaseRequest', N'ShiftCode') IS NULL
    ALTER TABLE [dbo].[PurchaseRequest] ADD [ShiftCode] [nvarchar](50) NULL;
GO
IF COL_LENGTH(N'dbo.PurchaseRequest', N'ShiftDate') IS NULL
    ALTER TABLE [dbo].[PurchaseRequest] ADD [ShiftDate] [date] NULL;
GO
UPDATE r SET
    r.ShiftDate = TRY_CONVERT(date, LEFT(t.Body, 8), 112),
    r.ShiftCode = NULLIF(SUBSTRING(t.Body, 10, 50), N''),
    r.RequestKind = 'PACKAGING'
FROM [dbo].[PurchaseRequest] r
CROSS APPLY (SELECT PATINDEX(N'%[[]DN_BB:%', r.Note) AS At) p
CROSS APPLY (SELECT SUBSTRING(r.Note, p.At + 7, CHARINDEX(']', r.Note, p.At) - p.At - 7) AS Body) t
WHERE r.ShiftDate IS NULL AND p.At > 0 AND CHARINDEX(']', r.Note, p.At) > p.At + 16;
GO

-- ===== Phiếu trả NCC: SupplierIssue (thay thẻ JSON [TRA_NCC:{…}] cuối Description) =====
IF COL_LENGTH(N'dbo.SupplierIssue', N'MaterialLotId') IS NULL
    ALTER TABLE [dbo].[SupplierIssue] ADD [MaterialLotId] [uniqueidentifier] NULL;
GO
IF COL_LENGTH(N'dbo.SupplierIssue', N'WarehouseId') IS NULL
    ALTER TABLE [dbo].[SupplierIssue] ADD [WarehouseId] [uniqueidentifier] NULL;
GO
IF COL_LENGTH(N'dbo.SupplierIssue', N'LocationId') IS NULL
    ALTER TABLE [dbo].[SupplierIssue] ADD [LocationId] [uniqueidentifier] NULL;
GO
IF COL_LENGTH(N'dbo.SupplierIssue', N'UnitId') IS NULL
    ALTER TABLE [dbo].[SupplierIssue] ADD [UnitId] [uniqueidentifier] NULL;
GO
IF COL_LENGTH(N'dbo.SupplierIssue', N'Quantity') IS NULL
    ALTER TABLE [dbo].[SupplierIssue] ADD [Quantity] [decimal](18, 4) NULL;
GO
IF COL_LENGTH(N'dbo.SupplierIssue', N'UnitCost') IS NULL
    ALTER TABLE [dbo].[SupplierIssue] ADD [UnitCost] [decimal](18, 4) NULL;
GO
IF COL_LENGTH(N'dbo.SupplierIssue', N'ReasonCode') IS NULL
    ALTER TABLE [dbo].[SupplierIssue] ADD [ReasonCode] [nvarchar](30) NULL;
GO
IF COL_LENGTH(N'dbo.SupplierIssue', N'LinkedIssueId') IS NULL
    ALTER TABLE [dbo].[SupplierIssue] ADD [LinkedIssueId] [uniqueidentifier] NULL;
GO
IF COL_LENGTH(N'dbo.SupplierIssue', N'InventoryTransactionId') IS NULL
    ALTER TABLE [dbo].[SupplierIssue] ADD [InventoryTransactionId] [uniqueidentifier] NULL;
GO
IF COL_LENGTH(N'dbo.SupplierIssue', N'ReturnOutcome') IS NULL
    ALTER TABLE [dbo].[SupplierIssue] ADD [ReturnOutcome] [nvarchar](20) NULL;
GO
IF COL_LENGTH(N'dbo.SupplierIssue', N'PrevLotStatus') IS NULL
    ALTER TABLE [dbo].[SupplierIssue] ADD [PrevLotStatus] [nvarchar](50) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SupplierIssue_MaterialLotId' AND object_id = OBJECT_ID(N'dbo.SupplierIssue'))
    CREATE NONCLUSTERED INDEX [IX_SupplierIssue_MaterialLotId] ON [dbo].[SupplierIssue] ([MaterialLotId]) WHERE [MaterialLotId] IS NOT NULL;
GO
UPDATE s SET
    s.MaterialLotId = TRY_CONVERT(uniqueidentifier, JSON_VALUE(j.Js, '$.lot')),
    s.WarehouseId = TRY_CONVERT(uniqueidentifier, JSON_VALUE(j.Js, '$.wh')),
    s.LocationId = TRY_CONVERT(uniqueidentifier, JSON_VALUE(j.Js, '$.loc')),
    s.UnitId = TRY_CONVERT(uniqueidentifier, JSON_VALUE(j.Js, '$.unit')),
    s.Quantity = TRY_CONVERT(decimal(18, 4), JSON_VALUE(j.Js, '$.qty')),
    s.UnitCost = TRY_CONVERT(decimal(18, 4), JSON_VALUE(j.Js, '$.cost')),
    s.ReasonCode = LEFT(JSON_VALUE(j.Js, '$.rs'), 30),
    s.LinkedIssueId = TRY_CONVERT(uniqueidentifier, JSON_VALUE(j.Js, '$.link')),
    s.InventoryTransactionId = TRY_CONVERT(uniqueidentifier, JSON_VALUE(j.Js, '$.txn')),
    s.ReturnOutcome = CASE WHEN JSON_VALUE(j.Js, '$.st') IN ('RETURN_REFUSED', 'RETURN_CANCELLED') THEN JSON_VALUE(j.Js, '$.st') END,
    s.PrevLotStatus = LEFT(JSON_VALUE(j.Js, '$.prev'), 50)
FROM [dbo].[SupplierIssue] s
CROSS APPLY (SELECT LEN(s.Description) - CHARINDEX(REVERSE(N'[TRA_NCC:'), REVERSE(s.Description)) - 7 AS At) p
CROSS APPLY (SELECT SUBSTRING(s.Description, p.At + 9, LEN(s.Description) - p.At - 9) AS Js) j
WHERE s.MaterialLotId IS NULL AND s.Description LIKE N'%[[]TRA_NCC:{%}]' AND ISJSON(j.Js) = 1;
GO

-- ===== ShiftAssignment: đổi ca sau chốt (thay [Đổi sau chốt: …] / [Đã báo đổi: …]) =====
IF COL_LENGTH(N'dbo.ShiftAssignment', N'ChangedAfterLock') IS NULL
    ALTER TABLE [dbo].[ShiftAssignment] ADD [ChangedAfterLock] [bit] NOT NULL CONSTRAINT [DF_ShiftAssignment_ChangedAfterLock] DEFAULT (0);
GO
IF COL_LENGTH(N'dbo.ShiftAssignment', N'ChangeNotifiedDate') IS NULL
    ALTER TABLE [dbo].[ShiftAssignment] ADD [ChangeNotifiedDate] [datetime2](0) NULL;
GO
UPDATE [dbo].[ShiftAssignment] SET ChangedAfterLock = 1
WHERE ChangedAfterLock = 0 AND (Note LIKE N'%[[]Đổi sau chốt: %' OR Note LIKE N'%[[]Đã báo đổi: %');
GO
UPDATE [dbo].[ShiftAssignment] SET ChangeNotifiedDate = ISNULL(ModifiedDate, CreatedDate)
WHERE ChangeNotifiedDate IS NULL AND Note LIKE N'%[[]Đã báo đổi: %';
GO

-- ===== Đơn bù do phản ánh: Order.CustomerComplaintId (thay thẻ [DON_BU:<số đơn gốc>|<số phản ánh>]; đơn gốc = CustomerComplaint.OrderId) =====
--   Thẻ này không có trong bảng kiểm kê GAP-COL-1.0 (sót) – em thêm theo quy tắc D-182 q (liên kết chứng từ → cột), chọn 1 cột thay vì 2 (đơn gốc lấy qua phản ánh).
IF COL_LENGTH(N'dbo.Order', N'CustomerComplaintId') IS NULL
    ALTER TABLE [dbo].[Order] ADD [CustomerComplaintId] [uniqueidentifier] NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Order_CustomerComplaintId' AND object_id = OBJECT_ID(N'dbo.Order'))
    CREATE NONCLUSTERED INDEX [IX_Order_CustomerComplaintId] ON [dbo].[Order] ([CustomerComplaintId]) WHERE [CustomerComplaintId] IS NOT NULL;
GO
UPDATE o SET
    o.CustomerComplaintId = (SELECT TOP (1) c.Id FROM [dbo].[CustomerComplaint] c WHERE c.ComplaintNo = SUBSTRING(t.Body, CHARINDEX('|', t.Body) + 1, 100) ORDER BY c.IsDeleted, c.CreatedDate DESC),
    o.ExtraReasonCode = ISNULL(o.ExtraReasonCode, 'COMPENSATION')
FROM [dbo].[Order] o
CROSS APPLY (SELECT PATINDEX(N'%[[]DON_BU:%', o.Note) AS At) p
CROSS APPLY (SELECT SUBSTRING(o.Note, p.At + 8, CHARINDEX(']', o.Note, p.At) - p.At - 8) AS Body) t
WHERE o.CustomerComplaintId IS NULL AND p.At > 0 AND CHARINDEX(']', o.Note, p.At) > p.At + 8 AND CHARINDEX('|', t.Body) > 0;
GO

-- ===== Phiếu thu hồi bao bì: ContainerReturn.PackagingType (thay thẻ [BAO_BI:<loại>] đầu Note – GAP-PKG-02) =====
--   Thẻ này không có trong bảng kiểm kê GAP-COL-1.0 (sót) – em thêm theo D-182 q (số khay thu hồi phải gắn loại bao bì bằng cột thật). "⟧" trong thẻ = "]".
IF COL_LENGTH(N'dbo.ContainerReturn', N'PackagingType') IS NULL
    ALTER TABLE [dbo].[ContainerReturn] ADD [PackagingType] [nvarchar](100) NULL;
GO
UPDATE c SET c.PackagingType = LEFT(REPLACE(LTRIM(RTRIM(SUBSTRING(c.Note, 9, CHARINDEX(']', c.Note) - 9))), N'⟧', N']'), 100)
FROM [dbo].[ContainerReturn] c
WHERE c.PackagingType IS NULL AND c.Note LIKE N'[[]BAO_BI:%' AND CHARINDEX(']', c.Note) > 9;
GO
