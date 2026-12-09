-- delicare-migration: normal
-- SCB-3.1 (D-161 f, l – anh duyệt 2026-12-06): GAP-SCB-06 PurchaseOrder.WeeklyOrderNo + PurchaseOrder.OrderKind.
--   WeeklyOrderNo: số đơn mua tuần (DT-YYMMDD-NNN, YYMMDD = Thứ 2 của tuần giao) gom các PO theo ngày của cùng một tuần; null = đơn ngày thường.
--   OrderKind: DAILY (đơn ngày – như trước D-161, mặc định) · WEEKLY (lập khi chốt đơn tuần) · ADHOC (đơn phát sinh trong tuần cho phần chênh).
-- Ngoài 2 cột trên không thêm bảng / cột. Dữ liệu cũ giữ nguyên (mặc định DAILY). Chạy lại được. Cú pháp SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.PurchaseOrder', N'WeeklyOrderNo') IS NULL
    ALTER TABLE [dbo].[PurchaseOrder] ADD [WeeklyOrderNo] [varchar](30) NULL;
GO
IF COL_LENGTH(N'dbo.PurchaseOrder', N'OrderKind') IS NULL
    ALTER TABLE [dbo].[PurchaseOrder] ADD [OrderKind] [varchar](20) NOT NULL CONSTRAINT [DF_PurchaseOrder_OrderKind] DEFAULT ('DAILY');
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_PurchaseOrder_OrderKind')
    ALTER TABLE [dbo].[PurchaseOrder] WITH CHECK ADD CONSTRAINT [CK_PurchaseOrder_OrderKind] CHECK ([OrderKind] IN ('DAILY', 'WEEKLY', 'ADHOC'));
GO
-- Tra cứu PO theo số đơn tuần (màn Đơn mua tuần) – index không unique.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PurchaseOrder_WeeklyOrderNo' AND object_id = OBJECT_ID(N'dbo.PurchaseOrder'))
    CREATE NONCLUSTERED INDEX [IX_PurchaseOrder_WeeklyOrderNo] ON [dbo].[PurchaseOrder] ([WeeklyOrderNo]) WHERE [WeeklyOrderNo] IS NOT NULL;
GO
