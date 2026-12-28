-- delicare-migration: normal
-- DLM-1 (D-230 y – anh duyệt 2026-12-27): thêm ĐÚNG một cột và một bảng.
--   Recipe.PortionSize      định lượng thành phẩm 1 suất ĐÃ NẤU CHÍN của bản công thức, theo đơn vị mặc định của món (món chưa khai đơn vị = gam; món theo cái = số cái).
--                           Bản cũ để trống = chưa khai, cách tính giữ nguyên.
--   MealSpecialRequest      yêu cầu đặc biệt theo tuần của một điểm giao × ngày × bữa × món: PORTION (tăng / giảm định lượng) hoặc MENU (đổi menu – phiên 1 thực hiện ở YCD-1).
-- Số lượng, trạng thái là cột thật (D-182). Không khóa ngoại vật lý (CLAUDE.md 3.1.2). Chạy lại được. SQL Server 2022 (D-61). Quay lui: DB/scripts/DLM1_portion_size_rollback.sql.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.Recipe', N'PortionSize') IS NULL
    ALTER TABLE [dbo].[Recipe] ADD [PortionSize] [decimal](18, 4) NULL;
GO

IF OBJECT_ID(N'dbo.MealSpecialRequest', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[MealSpecialRequest] (
        [Id]                 [uniqueidentifier] NOT NULL,
        [RequestType]        [varchar](20)      NOT NULL,   -- PORTION (định lượng) / MENU (đổi menu)
        [SubmissionId]       [uniqueidentifier] NOT NULL,   -- mã đợt gửi: các dòng gửi cùng một lần (gộp một thẻ duyệt theo khách)
        [WeekStart]          [date]             NOT NULL,   -- thứ Hai của tuần – chỉ có hiệu lực trong tuần này
        [MealDate]           [date]             NOT NULL,   -- ngày ăn
        [MealType]           [nvarchar](50)     NOT NULL,   -- bữa: SANG / TRUA / TOI / DEM (như OrderLine.MealType)
        [CustomerId]         [uniqueidentifier] NOT NULL,   -- khách
        [DeliveryLocationId] [uniqueidentifier] NULL,       -- điểm giao (trống = đơn không ghi điểm giao)
        [DishId]             [uniqueidentifier] NULL,       -- món (PORTION bắt buộc)
        [StandardSize]       [decimal](18, 4)   NULL,       -- định lượng chuẩn 1 suất lúc gửi (PORTION)
        [RequestedSize]      [decimal](18, 4)   NULL,       -- định lượng yêu cầu 1 suất (PORTION)
        [UnitId]             [uniqueidentifier] NULL,       -- đơn vị của hai số trên (trống = gam)
        [TargetMenuId]       [uniqueidentifier] NULL,       -- menu đích (MENU)
        [TargetOptionNo]     [int]              NULL,       -- lựa chọn đích trong thực đơn (MENU)
        [Portions]           [decimal](18, 4)   NULL,       -- số suất áp (trống = toàn bộ suất của điểm giao trong bữa)
        [Reason]             [nvarchar](500)    NOT NULL,   -- lý do (bắt buộc)
        [Status]             [varchar](20)      NOT NULL,   -- PENDING / APPROVED / REJECTED / WITHDRAWN / EXPIRED / SUPERSEDED
        [DecisionNote]       [nvarchar](1000)   NULL,       -- câu trả lời khi quyết (không duyệt thì bắt buộc)
        [DecidedBy]          [uniqueidentifier] NULL,       -- người quyết (User); trống khi hệ thống cho hết hạn
        [DecidedAt]          [datetime2](0)     NULL,       -- giờ quyết / giờ hết hạn (giờ Việt Nam)
        [CreatedDate]        [datetime2](0)     NOT NULL,
        [CreatedBy]          [uniqueidentifier] NULL,       -- người gửi
        [ModifiedDate]       [datetime2](0)     NULL,
        [ModifiedBy]         [uniqueidentifier] NULL,
        [IsDeleted]          [bit]              NOT NULL CONSTRAINT [DF_MealSpecialRequest_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_MealSpecialRequest] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MealSpecialRequest_RequestType')
    ALTER TABLE [dbo].[MealSpecialRequest] WITH CHECK ADD CONSTRAINT [CK_MealSpecialRequest_RequestType] CHECK ([RequestType] IN ('PORTION', 'MENU'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MealSpecialRequest_Status')
    ALTER TABLE [dbo].[MealSpecialRequest] WITH CHECK ADD CONSTRAINT [CK_MealSpecialRequest_Status] CHECK ([Status] IN ('PENDING', 'APPROVED', 'REJECTED', 'WITHDRAWN', 'EXPIRED', 'SUPERSEDED'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MealSpecialRequest_Day' AND object_id = OBJECT_ID(N'dbo.MealSpecialRequest'))
    CREATE NONCLUSTERED INDEX [IX_MealSpecialRequest_Day] ON [dbo].[MealSpecialRequest] ([MealDate], [Status]) INCLUDE ([RequestType], [CustomerId], [DeliveryLocationId], [MealType], [DishId], [RequestedSize], [Portions]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MealSpecialRequest_Customer' AND object_id = OBJECT_ID(N'dbo.MealSpecialRequest'))
    CREATE NONCLUSTERED INDEX [IX_MealSpecialRequest_Customer] ON [dbo].[MealSpecialRequest] ([CustomerId], [WeekStart]) INCLUDE ([Status], [RequestType], [SubmissionId]) WHERE [IsDeleted] = 0;
GO
