-- delicare-migration: normal
-- GV-2 (D-213 b → d; GAP-GV-01 – anh duyệt 2026-12-22): kế hoạch giao vận theo tuần (chi tiết ngày × ca) + tuyến cố định – 5 bảng.
--   DeliveryPlan          1 kế hoạch / tuần: DRAFT → PENDING → (RETURNED) / APPROVED → PUBLISHED; HasUnapplied = có sửa sau công bố chưa áp dụng / chưa duyệt lại
--   DeliveryPlanTrip      chuyến kế hoạch: ngày × ca × xe (xe nhà hoặc xe ngoài Vehicle.VehicleType = EXTERNAL), tài xế, giờ xuất bến, vòng (LoopNo 1, 2…),
--                         tuyến cố định gốc, chuyến thật đã sinh (DeliveryRouteId)
--   DeliveryPlanStop      điểm giao của chuyến kế hoạch + số suất lúc lập + thứ tự gợi ý
--   DeliveryTemplate      tuyến cố định: nhóm điểm giao gần nhau, xe / tài xế thường dùng, ca áp dụng (trống = mọi ca)
--   DeliveryTemplateStop  điểm giao của tuyến cố định + thứ tự gợi ý
-- D-213 p3 (anh chốt): kế hoạch KHÔNG chặn luồng – ngày chưa có kế hoạch công bố vẫn tự lập chuyến như cũ.
-- Không khóa ngoại vật lý (CLAUDE.md 3.1.2 – quan hệ kiểm ở Service). Ngoài 5 bảng này không thêm bảng / cột. Chạy lại được. SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.DeliveryPlan', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DeliveryPlan] (
        [Id]           [uniqueidentifier] NOT NULL,
        [WeekStart]    [date]             NOT NULL,   -- Thứ Hai đầu tuần
        [Status]       [varchar](20)      NOT NULL,   -- DRAFT / PENDING / RETURNED / APPROVED / PUBLISHED
        [SubmittedAt]  [datetime2](0)     NULL,
        [SubmittedBy]  [uniqueidentifier] NULL,
        [ApprovedAt]   [datetime2](0)     NULL,
        [ApprovedBy]   [uniqueidentifier] NULL,
        [PublishedAt]  [datetime2](0)     NULL,
        [PublishedBy]  [uniqueidentifier] NULL,
        [HasUnapplied] [bit]              NOT NULL CONSTRAINT [DF_DeliveryPlan_HasUnapplied] DEFAULT (0),
        [Note]         [nvarchar](2000)   NULL,       -- ghi chú gửi duyệt / lý do trả lại gần nhất
        [CreatedDate]  [datetime2](0)     NOT NULL,
        [CreatedBy]    [uniqueidentifier] NULL,
        [ModifiedDate] [datetime2](0)     NULL,
        [ModifiedBy]   [uniqueidentifier] NULL,
        [IsDeleted]    [bit]              NOT NULL CONSTRAINT [DF_DeliveryPlan_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_DeliveryPlan] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_DeliveryPlan_Status')
    ALTER TABLE [dbo].[DeliveryPlan] WITH CHECK ADD CONSTRAINT [CK_DeliveryPlan_Status] CHECK ([Status] IN ('DRAFT', 'PENDING', 'RETURNED', 'APPROVED', 'PUBLISHED'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DeliveryPlan_Week' AND object_id = OBJECT_ID(N'dbo.DeliveryPlan'))
    CREATE NONCLUSTERED INDEX [IX_DeliveryPlan_Week] ON [dbo].[DeliveryPlan] ([WeekStart]) INCLUDE ([Status]) WHERE [IsDeleted] = 0;
GO

IF OBJECT_ID(N'dbo.DeliveryPlanTrip', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DeliveryPlanTrip] (
        [Id]                 [uniqueidentifier] NOT NULL,
        [DeliveryPlanId]     [uniqueidentifier] NOT NULL,
        [DeliveryDate]       [date]             NOT NULL,
        [ShiftId]            [uniqueidentifier] NULL,
        [VehicleId]          [uniqueidentifier] NULL,
        [DriverEmployeeId]   [uniqueidentifier] NULL,
        [ExternalDriverName] [nvarchar](200)    NULL,   -- tài xế xe ngoài (không có hồ sơ nhân viên)
        [DepartTime]         [time](0)          NULL,   -- giờ xuất bến kế hoạch
        [LoopNo]             [int]              NOT NULL CONSTRAINT [DF_DeliveryPlanTrip_LoopNo] DEFAULT (1),
        [DeliveryTemplateId] [uniqueidentifier] NULL,
        [DeliveryRouteId]    [uniqueidentifier] NULL,   -- chuyến thật đã sinh từ kế hoạch
        [CreatedDate]        [datetime2](0)     NOT NULL,
        [CreatedBy]          [uniqueidentifier] NULL,
        [ModifiedDate]       [datetime2](0)     NULL,
        [ModifiedBy]         [uniqueidentifier] NULL,
        [IsDeleted]          [bit]              NOT NULL CONSTRAINT [DF_DeliveryPlanTrip_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_DeliveryPlanTrip] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DeliveryPlanTrip_Plan' AND object_id = OBJECT_ID(N'dbo.DeliveryPlanTrip'))
    CREATE NONCLUSTERED INDEX [IX_DeliveryPlanTrip_Plan] ON [dbo].[DeliveryPlanTrip] ([DeliveryPlanId], [DeliveryDate]) INCLUDE ([ShiftId], [VehicleId], [DeliveryRouteId]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DeliveryPlanTrip_Date' AND object_id = OBJECT_ID(N'dbo.DeliveryPlanTrip'))
    CREATE NONCLUSTERED INDEX [IX_DeliveryPlanTrip_Date] ON [dbo].[DeliveryPlanTrip] ([DeliveryDate]) INCLUDE ([DeliveryPlanId], [DriverEmployeeId]) WHERE [IsDeleted] = 0;
GO

IF OBJECT_ID(N'dbo.DeliveryPlanStop', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DeliveryPlanStop] (
        [Id]                 [uniqueidentifier] NOT NULL,
        [DeliveryPlanTripId] [uniqueidentifier] NOT NULL,
        [DeliveryLocationId] [uniqueidentifier] NOT NULL,   -- CustomerDeliveryLocation
        [PlannedMealQty]     [decimal](18, 3)   NOT NULL CONSTRAINT [DF_DeliveryPlanStop_PlannedMealQty] DEFAULT (0),
        [SequenceNo]         [int]              NOT NULL CONSTRAINT [DF_DeliveryPlanStop_SequenceNo] DEFAULT (0),
        [CreatedDate]        [datetime2](0)     NOT NULL,
        [CreatedBy]          [uniqueidentifier] NULL,
        [ModifiedDate]       [datetime2](0)     NULL,
        [ModifiedBy]         [uniqueidentifier] NULL,
        [IsDeleted]          [bit]              NOT NULL CONSTRAINT [DF_DeliveryPlanStop_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_DeliveryPlanStop] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DeliveryPlanStop_Trip' AND object_id = OBJECT_ID(N'dbo.DeliveryPlanStop'))
    CREATE NONCLUSTERED INDEX [IX_DeliveryPlanStop_Trip] ON [dbo].[DeliveryPlanStop] ([DeliveryPlanTripId]) INCLUDE ([DeliveryLocationId], [PlannedMealQty], [SequenceNo]) WHERE [IsDeleted] = 0;
GO

IF OBJECT_ID(N'dbo.DeliveryTemplate', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DeliveryTemplate] (
        [Id]                      [uniqueidentifier] NOT NULL,
        [Name]                    [nvarchar](200)    NOT NULL,
        [ShiftId]                 [uniqueidentifier] NULL,   -- trống = áp dụng mọi ca
        [DefaultVehicleId]        [uniqueidentifier] NULL,
        [DefaultDriverEmployeeId] [uniqueidentifier] NULL,
        [Status]                  [varchar](20)      NOT NULL CONSTRAINT [DF_DeliveryTemplate_Status] DEFAULT ('Active'),   -- Active / Inactive
        [CreatedDate]             [datetime2](0)     NOT NULL,
        [CreatedBy]               [uniqueidentifier] NULL,
        [ModifiedDate]            [datetime2](0)     NULL,
        [ModifiedBy]              [uniqueidentifier] NULL,
        [IsDeleted]               [bit]              NOT NULL CONSTRAINT [DF_DeliveryTemplate_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_DeliveryTemplate] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO

IF OBJECT_ID(N'dbo.DeliveryTemplateStop', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DeliveryTemplateStop] (
        [Id]                 [uniqueidentifier] NOT NULL,
        [DeliveryTemplateId] [uniqueidentifier] NOT NULL,
        [DeliveryLocationId] [uniqueidentifier] NOT NULL,   -- CustomerDeliveryLocation
        [SequenceNo]         [int]              NOT NULL CONSTRAINT [DF_DeliveryTemplateStop_SequenceNo] DEFAULT (0),
        [CreatedDate]        [datetime2](0)     NOT NULL,
        [CreatedBy]          [uniqueidentifier] NULL,
        [ModifiedDate]       [datetime2](0)     NULL,
        [ModifiedBy]         [uniqueidentifier] NULL,
        [IsDeleted]          [bit]              NOT NULL CONSTRAINT [DF_DeliveryTemplateStop_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_DeliveryTemplateStop] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_DeliveryTemplateStop_Template' AND object_id = OBJECT_ID(N'dbo.DeliveryTemplateStop'))
    CREATE NONCLUSTERED INDEX [IX_DeliveryTemplateStop_Template] ON [dbo].[DeliveryTemplateStop] ([DeliveryTemplateId]) INCLUDE ([DeliveryLocationId], [SequenceNo]) WHERE [IsDeleted] = 0;
GO
