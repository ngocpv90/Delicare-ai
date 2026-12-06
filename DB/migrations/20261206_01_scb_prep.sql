-- delicare-migration: normal
-- SCB-1.1 (D-161 a, c, h, l – anh duyệt 2026-12-06): GAP-SCB-01, 02, 03, 07.
--   GAP-SCB-01 Ingredient.ProcessState (RAW / PREPPED / COOKED, mặc định RAW) + Ingredient.SourceIngredientId (mã gốc của dạng sơ chế / đã nấu).
--   GAP-SCB-02 Ingredient.RequiresPrep (cần sơ chế) + Ingredient.KitchenHoldHours (giờ giữ tối đa ở kho bảo quản bếp).
--   GAP-SCB-03 bảng PrepOrder (phiếu sơ chế SC-YYMMDD-NNNN) + PrepOrderLine (dòng vào theo lô / NCC – kg trước; phần chia kg sau, hao hụt).
--   GAP-SCB-07 GoodsReceiptLine.SupplierDeclaredQuantity (số trên phiếu giao NCC – điểm cân A).
-- Ngoài các mục trên không thêm bảng / cột. Không xóa / đổi dữ liệu cũ. Chạy lại được. Cú pháp SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- ---------- GAP-SCB-01 ----------
IF COL_LENGTH(N'dbo.Ingredient', N'ProcessState') IS NULL
    ALTER TABLE [dbo].[Ingredient] ADD [ProcessState] [varchar](20) NOT NULL CONSTRAINT [DF_Ingredient_ProcessState] DEFAULT ('RAW');
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Ingredient_ProcessState')
    ALTER TABLE [dbo].[Ingredient] WITH CHECK ADD CONSTRAINT [CK_Ingredient_ProcessState] CHECK ([ProcessState] IN ('RAW', 'PREPPED', 'COOKED'));
GO
IF COL_LENGTH(N'dbo.Ingredient', N'SourceIngredientId') IS NULL
    ALTER TABLE [dbo].[Ingredient] ADD [SourceIngredientId] [uniqueidentifier] NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Ingredient_SourceIngredient')
    ALTER TABLE [dbo].[Ingredient] WITH CHECK ADD CONSTRAINT [FK_Ingredient_SourceIngredient] FOREIGN KEY ([SourceIngredientId]) REFERENCES [dbo].[Ingredient] ([Id]);
GO
-- Mỗi mã gốc có tối đa 1 mã con cho mỗi dạng (đang dùng).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Ingredient_Source_State' AND object_id = OBJECT_ID(N'dbo.Ingredient'))
    CREATE UNIQUE NONCLUSTERED INDEX [UX_Ingredient_Source_State] ON [dbo].[Ingredient] ([SourceIngredientId], [ProcessState]) WHERE [SourceIngredientId] IS NOT NULL AND [IsDeleted] = 0;
GO

-- ---------- GAP-SCB-02 ----------
IF COL_LENGTH(N'dbo.Ingredient', N'RequiresPrep') IS NULL
    ALTER TABLE [dbo].[Ingredient] ADD [RequiresPrep] [bit] NOT NULL CONSTRAINT [DF_Ingredient_RequiresPrep] DEFAULT (0);
GO
IF COL_LENGTH(N'dbo.Ingredient', N'KitchenHoldHours') IS NULL
    ALTER TABLE [dbo].[Ingredient] ADD [KitchenHoldHours] [int] NULL;
GO

-- ---------- GAP-SCB-07 ----------
IF COL_LENGTH(N'dbo.GoodsReceiptLine', N'SupplierDeclaredQuantity') IS NULL
    ALTER TABLE [dbo].[GoodsReceiptLine] ADD [SupplierDeclaredQuantity] [decimal](18, 4) NULL;
GO

-- ---------- GAP-SCB-03 ----------
IF OBJECT_ID(N'dbo.PrepOrder', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[PrepOrder] (
        [Id]                  [uniqueidentifier] NOT NULL,
        [PrepOrderNumber]     [nvarchar](50)     NULL,       -- SC-YYMMDD-NNNN (máy chủ tự sinh – G1)
        [PrepDate]            [date]             NOT NULL,   -- ngày sơ chế
        [WarehouseId]         [uniqueidentifier] NULL,       -- kho xuất thô / nhập đã sơ chế
        [OrganizationUnitId]  [uniqueidentifier] NULL,       -- bếp sơ chế
        [IngredientId]        [uniqueidentifier] NOT NULL,   -- mã gốc (RAW)
        [PreppedIngredientId] [uniqueidentifier] NULL,       -- mã dạng Đã sơ chế (PREPPED)
        [Mode]                [varchar](20)      NOT NULL CONSTRAINT [DF_PrepOrder_Mode] DEFAULT ('FULL'),   -- MEASURE (chỉ đo, không đổi tồn) / FULL
        [Status]              [nvarchar](30)     NOT NULL,   -- Draft / Posted / Cancelled
        [InputQuantity]       [decimal](18, 4)   NULL,       -- B: tổng kg trước sơ chế
        [OutputQuantity]      [decimal](18, 4)   NULL,       -- C: kg sau sơ chế
        [WastePercent]        [decimal](18, 6)   NULL,       -- (B − C) / B × 100
        [InputAmount]         [decimal](18, 2)   NULL,       -- tổng tiền hàng thô (giữ nguyên khi nhập đã sơ chế)
        [IsControl]           [bit]              NOT NULL CONSTRAINT [DF_PrepOrder_IsControl] DEFAULT (0),   -- đo đối chứng (sơ chế riêng 1 NCC / lô)
        [ControlNote]         [nvarchar](500)    NULL,       -- lý do bỏ qua đo đối chứng
        [OutputLotId]         [uniqueidentifier] NULL,       -- lô PREPPED nhập kho (FULL)
        [PostedAt]            [datetime2](0)     NULL,
        [PostedBy]            [uniqueidentifier] NULL,
        [Note]                [nvarchar](1000)   NULL,
        [CreatedDate]         [datetime2](0)     NOT NULL,
        [CreatedBy]           [uniqueidentifier] NULL,
        [ModifiedDate]        [datetime2](0)     NULL,
        [ModifiedBy]          [uniqueidentifier] NULL,
        [IsDeleted]           [bit]              NOT NULL CONSTRAINT [DF_PrepOrder_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_PrepOrder] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_PrepOrder_Mode')
    ALTER TABLE [dbo].[PrepOrder] WITH CHECK ADD CONSTRAINT [CK_PrepOrder_Mode] CHECK ([Mode] IN ('MEASURE', 'FULL'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PrepOrder_Date_Ingredient' AND object_id = OBJECT_ID(N'dbo.PrepOrder'))
    CREATE NONCLUSTERED INDEX [IX_PrepOrder_Date_Ingredient] ON [dbo].[PrepOrder] ([PrepDate], [IngredientId]) WHERE [IsDeleted] = 0;
GO

IF OBJECT_ID(N'dbo.PrepOrderLine', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[PrepOrderLine] (
        [Id]                 [uniqueidentifier] NOT NULL,
        [PrepOrderId]        [uniqueidentifier] NOT NULL,
        [GoodsReceiptLineId] [uniqueidentifier] NULL,       -- dòng phiếu nhận nguồn (Giao sơ chế)
        [LotId]              [uniqueidentifier] NULL,       -- lô thô (MaterialLot)
        [SupplierId]         [uniqueidentifier] NULL,       -- NCC của lô
        [InputQuantity]      [decimal](18, 4)   NOT NULL,   -- B: kg trước sơ chế của dòng
        [UnitCost]           [decimal](18, 2)   NULL,       -- đơn giá thô / kg
        [InputAmount]        [decimal](18, 2)   NULL,       -- tiền thô của dòng
        [OutputQuantity]     [decimal](18, 4)   NULL,       -- phần kg sau sơ chế chia theo tỷ lệ khối lượng (R4)
        [WastePercent]       [decimal](18, 6)   NULL,
        [Note]               [nvarchar](500)    NULL,
        [CreatedDate]        [datetime2](0)     NOT NULL,
        [CreatedBy]          [uniqueidentifier] NULL,
        [ModifiedDate]       [datetime2](0)     NULL,
        [ModifiedBy]         [uniqueidentifier] NULL,
        [IsDeleted]          [bit]              NOT NULL CONSTRAINT [DF_PrepOrderLine_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_PrepOrderLine] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_PrepOrderLine_PrepOrder')
    ALTER TABLE [dbo].[PrepOrderLine] WITH CHECK ADD CONSTRAINT [FK_PrepOrderLine_PrepOrder] FOREIGN KEY ([PrepOrderId]) REFERENCES [dbo].[PrepOrder] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PrepOrderLine_PrepOrder' AND object_id = OBJECT_ID(N'dbo.PrepOrderLine'))
    CREATE NONCLUSTERED INDEX [IX_PrepOrderLine_PrepOrder] ON [dbo].[PrepOrderLine] ([PrepOrderId]) WHERE [IsDeleted] = 0;
GO
