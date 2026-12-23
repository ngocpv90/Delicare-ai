-- delicare-migration: normal
-- GV-1.6 / GV-1.7 (D-213 h, e; GAP-GV-02 – anh duyệt 2026-12-22): thêm ĐÚNG 1 cột DeliveryEvent.Quantity – số kèm sự kiện giao vận:
--   RECOUNT        số chênh khi tài xế đếm lại suất trên xe (đếm thật − số máy tính, âm = thiếu)
--   ORDER_CHANGED  số suất của điểm giao TRƯỚC khi đơn đổi (nhãn "Đơn đổi a → b")
--   ORDER_KEEP     số suất OPS-LOG chọn giữ theo kế hoạch
-- Sổ DeliveryEvent vẫn chỉ ghi thêm. Cột NULL, không FK vật lý, chạy lại an toàn (COL_LENGTH). SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.DeliveryEvent', N'Quantity') IS NULL
    ALTER TABLE [dbo].[DeliveryEvent] ADD [Quantity] [decimal](18, 3) NULL;
GO
