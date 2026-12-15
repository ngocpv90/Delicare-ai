-- delicare-migration: normal
-- GH-1.1 (D-194 gói 3 – anh duyệt 13/12/2026 thêm cột DeliveryOrder.ShiftId, NULL được): giao hàng theo ca.
--   Mỗi đơn hàng × ca → 1 đơn giao ghi rõ ca; chuyến = ca của các đơn giao trên chuyến (không thêm cột ở chuyến).
--   Đơn giao cũ để trống = cả ngày như trước. Không FK vật lý – chỉ index không unique. Chạy lại an toàn.
--   Cú pháp SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.DeliveryOrder', N'ShiftId') IS NULL
    ALTER TABLE [dbo].[DeliveryOrder] ADD [ShiftId] [uniqueidentifier] NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DeliveryOrder_DeliveryDate_ShiftId' AND object_id = OBJECT_ID(N'dbo.DeliveryOrder'))
    CREATE NONCLUSTERED INDEX [IX_DeliveryOrder_DeliveryDate_ShiftId] ON [dbo].[DeliveryOrder] ([DeliveryDate], [ShiftId]) INCLUDE ([OrderId], [DeliveryRouteId], [Status]);
GO
