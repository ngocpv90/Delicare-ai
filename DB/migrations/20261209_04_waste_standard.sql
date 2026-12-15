-- delicare-migration: normal
-- SCB-4.1 (D-161 j, l – anh duyệt 2026-12-06): GAP-SCB-05 bảng WasteStandard – chuẩn hao hụt ĐÃ DUYỆT theo nguyên liệu × NCC (null = mọi NCC) × khâu.
--   Chỉ ghi khi lãnh đạo duyệt đề xuất (ApprovalRequest WASTE_STANDARD – nội dung đề xuất nằm ở yêu cầu duyệt, không có dòng "chờ duyệt" trong bảng này).
--   Chuẩn mới cùng nguyên liệu × NCC × khâu → chuẩn cũ đóng hiệu lực (EffectiveTo = ngày trước ngày hiệu lực mới).
--   StageCode: PREP (sơ chế – khâu C → D), DELIVERY (giao – khâu A → B).
-- Ngoài mục trên không thêm bảng / cột. Không đổi dữ liệu cũ. Chạy lại được. Cú pháp SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.WasteStandard', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[WasteStandard] (
        [Id]              [uniqueidentifier] NOT NULL,
        [IngredientId]    [uniqueidentifier] NOT NULL,   -- nguyên liệu (mã thô của khâu sơ chế)
        [SupplierId]      [uniqueidentifier] NULL,       -- nhà cung cấp; null = áp mọi NCC
        [StageCode]       [varchar](20)      NOT NULL,   -- khâu: PREP / DELIVERY
        [StandardPercent] [decimal](9, 4)    NOT NULL,   -- hao hụt chuẩn (%)
        [EffectiveFrom]   [date]             NOT NULL,   -- hiệu lực từ ngày
        [EffectiveTo]     [date]             NULL,       -- hiệu lực đến ngày (null = đang áp dụng)
        [ApprovedBy]      [uniqueidentifier] NULL,       -- người duyệt (User)
        [ApprovedAt]      [datetime2](0)     NULL,       -- giờ duyệt (giờ Việt Nam)
        [Note]            [nvarchar](500)    NULL,       -- số yêu cầu duyệt + số liệu lúc đề xuất (số phiếu, TB, trung vị)
        [CreatedDate]     [datetime2](0)     NOT NULL,
        [CreatedBy]       [uniqueidentifier] NULL,
        [ModifiedDate]    [datetime2](0)     NULL,
        [ModifiedBy]      [uniqueidentifier] NULL,
        [IsDeleted]       [bit]              NOT NULL CONSTRAINT [DF_WasteStandard_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_WasteStandard] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_WasteStandard_Stage')
    ALTER TABLE [dbo].[WasteStandard] WITH CHECK ADD CONSTRAINT [CK_WasteStandard_Stage] CHECK ([StageCode] IN ('PREP', 'DELIVERY'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_WasteStandard_Percent')
    ALTER TABLE [dbo].[WasteStandard] WITH CHECK ADD CONSTRAINT [CK_WasteStandard_Percent] CHECK ([StandardPercent] >= 0 AND [StandardPercent] < 100);
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_WasteStandard_Period')
    ALTER TABLE [dbo].[WasteStandard] WITH CHECK ADD CONSTRAINT [CK_WasteStandard_Period] CHECK ([EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_WasteStandard_Ingredient')
    ALTER TABLE [dbo].[WasteStandard] WITH CHECK ADD CONSTRAINT [FK_WasteStandard_Ingredient] FOREIGN KEY ([IngredientId]) REFERENCES [dbo].[Ingredient] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_WasteStandard_Supplier')
    ALTER TABLE [dbo].[WasteStandard] WITH CHECK ADD CONSTRAINT [FK_WasteStandard_Supplier] FOREIGN KEY ([SupplierId]) REFERENCES [dbo].[Supplier] ([Id]);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_WasteStandard_Key' AND object_id = OBJECT_ID(N'dbo.WasteStandard'))
    CREATE NONCLUSTERED INDEX [IX_WasteStandard_Key] ON [dbo].[WasteStandard] ([IngredientId], [StageCode], [SupplierId], [EffectiveFrom]) INCLUDE ([StandardPercent], [EffectiveTo]) WHERE [IsDeleted] = 0;
GO
