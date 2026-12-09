-- delicare-migration: normal
-- SCB-2.1 (D-161 e, h, l – anh duyệt 2026-12-06): GAP-SCB-04 bảng KitchenYieldLog – cân tỷ lệ chín cuối mẻ (điểm cân E):
--   mẻ, món, nguyên liệu (dạng Đã sơ chế), kg sơ chế vào, kg sau nấu, người cân, giờ cân.
--   Tỷ lệ chín = OutputQuantity / InputQuantity – tính khi đọc (TB 30 ngày theo nguyên liệu), không lưu cột riêng.
-- Ngoài mục trên không thêm bảng / cột. Không đổi dữ liệu cũ. Chạy lại được. Cú pháp SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.KitchenYieldLog', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[KitchenYieldLog] (
        [Id]                [uniqueidentifier] NOT NULL,
        [ProductionBatchId] [uniqueidentifier] NOT NULL,   -- mẻ nấu (ProductionBatche)
        [DishId]            [uniqueidentifier] NULL,       -- món (Dishe)
        [IngredientId]      [uniqueidentifier] NOT NULL,   -- nguyên liệu dạng Đã sơ chế (PREPPED) vào nồi
        [InputQuantity]     [decimal](18, 4)   NOT NULL,   -- kg sơ chế vào
        [OutputQuantity]    [decimal](18, 4)   NOT NULL,   -- kg sau nấu
        [MeasuredBy]        [uniqueidentifier] NULL,       -- người cân (User)
        [MeasuredAt]        [datetime2](0)     NOT NULL,   -- giờ cân (giờ Việt Nam)
        [Note]              [nvarchar](500)    NULL,
        [CreatedDate]       [datetime2](0)     NOT NULL,
        [CreatedBy]         [uniqueidentifier] NULL,
        [ModifiedDate]      [datetime2](0)     NULL,
        [ModifiedBy]        [uniqueidentifier] NULL,
        [IsDeleted]         [bit]              NOT NULL CONSTRAINT [DF_KitchenYieldLog_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_KitchenYieldLog] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_KitchenYieldLog_Quantity')
    ALTER TABLE [dbo].[KitchenYieldLog] WITH CHECK ADD CONSTRAINT [CK_KitchenYieldLog_Quantity] CHECK ([InputQuantity] > 0 AND [OutputQuantity] >= 0);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_KitchenYieldLog_ProductionBatch')
    ALTER TABLE [dbo].[KitchenYieldLog] WITH CHECK ADD CONSTRAINT [FK_KitchenYieldLog_ProductionBatch] FOREIGN KEY ([ProductionBatchId]) REFERENCES [dbo].[ProductionBatche] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_KitchenYieldLog_Dish')
    ALTER TABLE [dbo].[KitchenYieldLog] WITH CHECK ADD CONSTRAINT [FK_KitchenYieldLog_Dish] FOREIGN KEY ([DishId]) REFERENCES [dbo].[Dishe] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_KitchenYieldLog_Ingredient')
    ALTER TABLE [dbo].[KitchenYieldLog] WITH CHECK ADD CONSTRAINT [FK_KitchenYieldLog_Ingredient] FOREIGN KEY ([IngredientId]) REFERENCES [dbo].[Ingredient] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KitchenYieldLog_Ingredient_Date' AND object_id = OBJECT_ID(N'dbo.KitchenYieldLog'))
    CREATE NONCLUSTERED INDEX [IX_KitchenYieldLog_Ingredient_Date] ON [dbo].[KitchenYieldLog] ([IngredientId], [MeasuredAt]) INCLUDE ([InputQuantity], [OutputQuantity]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_KitchenYieldLog_Batch' AND object_id = OBJECT_ID(N'dbo.KitchenYieldLog'))
    CREATE NONCLUSTERED INDEX [IX_KitchenYieldLog_Batch] ON [dbo].[KitchenYieldLog] ([ProductionBatchId]) WHERE [IsDeleted] = 0;
GO
