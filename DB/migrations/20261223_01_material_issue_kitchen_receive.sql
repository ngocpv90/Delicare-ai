-- delicare-migration: normal
-- XNK-1.0 (D-218 g, i, o; GAP-XNK-01 – anh duyệt 2026-12-23): thêm ĐÚNG 2 cột MaterialIssue cho bếp nhận một lần cả ca:
--   KitchenReceivedBy    người bếp bấm Nhận (User.Id – tài khoản đăng nhập, không gõ tay)
--   KitchenReceivedDate  giờ bếp bấm Nhận (giờ Việt Nam, như CreatedDate)
-- Số bếp nhận từng dòng dùng MaterialIssueLine.ReceivedQuantity sẵn có. Phiếu cũ để trống (giao diện hiện "–", không đoán).
-- Cột NULL, không FK vật lý, chạy lại an toàn (COL_LENGTH). SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.MaterialIssue', N'KitchenReceivedBy') IS NULL
    ALTER TABLE [dbo].[MaterialIssue] ADD [KitchenReceivedBy] [uniqueidentifier] NULL;
GO

IF COL_LENGTH(N'dbo.MaterialIssue', N'KitchenReceivedDate') IS NULL
    ALTER TABLE [dbo].[MaterialIssue] ADD [KitchenReceivedDate] [datetime] NULL;
GO
