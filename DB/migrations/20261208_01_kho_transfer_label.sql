-- delicare-migration: normal
-- KHO-2.1 (D-164 m – anh duyệt 2026-12-07): GAP-SCB-08, GAP-SCB-09.
--   GAP-SCB-08 bảng StockTransfer (phiếu chuyển kho CK-YYMMDD-NNNN, 2 bước Xuất chuyển → Nhận chuyển) + StockTransferLine (dòng theo lô).
--   GAP-SCB-09 MaterialLot.LabelPrintedAt (null = Chờ in tem) + MaterialLot.LabelPrintCount (số tem đã in, mặc định 0); lô CŨ đánh dấu đã in
--              (chỉ lô có trước migration – không dồn hàng nghìn lô cũ vào Chờ in tem).
-- Ngoài các mục trên không thêm bảng / cột. Không xóa dữ liệu. Chạy lại được. Cú pháp SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- ---------- GAP-SCB-09 ----------
IF COL_LENGTH(N'dbo.MaterialLot', N'LabelPrintedAt') IS NULL
BEGIN
    ALTER TABLE [dbo].[MaterialLot] ADD [LabelPrintedAt] [datetime2](0) NULL;
    -- Lô có trước KHO-2.1 coi như đã in (D-164 m) – chỉ chạy đúng lần thêm cột.
    EXEC (N'UPDATE [dbo].[MaterialLot] SET [LabelPrintedAt] = ISNULL([ModifiedDate], [CreatedDate]) WHERE [LabelPrintedAt] IS NULL;');
END;
GO
IF COL_LENGTH(N'dbo.MaterialLot', N'LabelPrintCount') IS NULL
    ALTER TABLE [dbo].[MaterialLot] ADD [LabelPrintCount] [int] NOT NULL CONSTRAINT [DF_MaterialLot_LabelPrintCount] DEFAULT (0);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MaterialLot_LabelPending' AND object_id = OBJECT_ID(N'dbo.MaterialLot'))
    CREATE NONCLUSTERED INDEX [IX_MaterialLot_LabelPending] ON [dbo].[MaterialLot] ([CreatedDate]) WHERE [LabelPrintedAt] IS NULL AND [IsDeleted] = 0;
GO

-- ---------- GAP-SCB-08 ----------
IF OBJECT_ID(N'dbo.StockTransfer', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[StockTransfer] (
        [Id]                   [uniqueidentifier] NOT NULL,
        [TransferNumber]       [nvarchar](50)     NULL,       -- CK-YYMMDD-NNNN (máy chủ tự sinh – G1)
        [FromWarehouseId]      [uniqueidentifier] NOT NULL,   -- kho đi
        [ToWarehouseId]        [uniqueidentifier] NOT NULL,   -- kho đến
        [Status]               [nvarchar](30)     NOT NULL,   -- Draft / InTransit / Received / Cancelled
        [ShippedAt]            [datetime2](0)     NULL,       -- giờ Xuất chuyển
        [ShippedBy]            [uniqueidentifier] NULL,       -- người Xuất chuyển (User)
        [ReceivedAt]           [datetime2](0)     NULL,       -- giờ Nhận chuyển
        [ReceivedBy]           [uniqueidentifier] NULL,       -- người Nhận chuyển (User)
        [Note]                 [nvarchar](1000)   NULL,
        [CreatedDate]          [datetime2](0)     NOT NULL,
        [CreatedBy]            [uniqueidentifier] NULL,
        [ModifiedDate]         [datetime2](0)     NULL,
        [ModifiedBy]           [uniqueidentifier] NULL,
        [IsDeleted]            [bit]              NOT NULL CONSTRAINT [DF_StockTransfer_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_StockTransfer] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StockTransfer_FromWarehouse')
    ALTER TABLE [dbo].[StockTransfer] WITH CHECK ADD CONSTRAINT [FK_StockTransfer_FromWarehouse] FOREIGN KEY ([FromWarehouseId]) REFERENCES [dbo].[Warehouse] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StockTransfer_ToWarehouse')
    ALTER TABLE [dbo].[StockTransfer] WITH CHECK ADD CONSTRAINT [FK_StockTransfer_ToWarehouse] FOREIGN KEY ([ToWarehouseId]) REFERENCES [dbo].[Warehouse] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_StockTransfer_Status')
    ALTER TABLE [dbo].[StockTransfer] WITH CHECK ADD CONSTRAINT [CK_StockTransfer_Status] CHECK ([Status] IN (N'Draft', N'InTransit', N'Received', N'Cancelled'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockTransfer_Status_Date' AND object_id = OBJECT_ID(N'dbo.StockTransfer'))
    CREATE NONCLUSTERED INDEX [IX_StockTransfer_Status_Date] ON [dbo].[StockTransfer] ([Status], [CreatedDate]) WHERE [IsDeleted] = 0;
GO

IF OBJECT_ID(N'dbo.StockTransferLine', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[StockTransferLine] (
        [Id]                 [uniqueidentifier] NOT NULL,
        [StockTransferId]    [uniqueidentifier] NOT NULL,
        [IngredientId]       [uniqueidentifier] NOT NULL,
        [LotId]              [uniqueidentifier] NULL,       -- lô ở kho đi (MaterialLot)
        [ShippedQuantity]    [decimal](18, 4)   NOT NULL,   -- SL xuất chuyển
        [ReceivedQuantity]   [decimal](18, 4)   NULL,       -- SL kho đến cân nhận (chênh → hao hụt vận chuyển)
        [UnitOfMeasureId]    [uniqueidentifier] NULL,
        [Note]               [nvarchar](500)    NULL,
        [CreatedDate]        [datetime2](0)     NOT NULL,
        [CreatedBy]          [uniqueidentifier] NULL,
        [ModifiedDate]       [datetime2](0)     NULL,
        [ModifiedBy]         [uniqueidentifier] NULL,
        [IsDeleted]          [bit]              NOT NULL CONSTRAINT [DF_StockTransferLine_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_StockTransferLine] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StockTransferLine_StockTransfer')
    ALTER TABLE [dbo].[StockTransferLine] WITH CHECK ADD CONSTRAINT [FK_StockTransferLine_StockTransfer] FOREIGN KEY ([StockTransferId]) REFERENCES [dbo].[StockTransfer] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StockTransferLine_Ingredient')
    ALTER TABLE [dbo].[StockTransferLine] WITH CHECK ADD CONSTRAINT [FK_StockTransferLine_Ingredient] FOREIGN KEY ([IngredientId]) REFERENCES [dbo].[Ingredient] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_StockTransferLine_MaterialLot')
    ALTER TABLE [dbo].[StockTransferLine] WITH CHECK ADD CONSTRAINT [FK_StockTransferLine_MaterialLot] FOREIGN KEY ([LotId]) REFERENCES [dbo].[MaterialLot] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_StockTransferLine_Transfer' AND object_id = OBJECT_ID(N'dbo.StockTransferLine'))
    CREATE NONCLUSTERED INDEX [IX_StockTransferLine_Transfer] ON [dbo].[StockTransferLine] ([StockTransferId]) WHERE [IsDeleted] = 0;
GO
