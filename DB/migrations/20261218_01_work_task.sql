-- delicare-migration: normal
-- HOME-1.1 (D-200 e, k – anh duyệt 2026-12-17 22:48): bảng việc chung WorkTask – một bảng cho việc Agent sinh (AGENT),
--   việc lãnh đạo giao (MANUAL) và "Giao xử lý" câu hỏi Trợ lý (QA_ASK – D-153 c). Thay sổ việc kho tri thức thư mục 98 (D-138 d).
--   Người nhận: AssigneeUserId (đích danh) hoặc AssigneeGroupId (vai = UserGroup) – ít nhất một. AssignedByUserId null = Agent.
--   Trạng thái: NEW → DOING → DONE · AUTO_CLOSED (agent tự đóng khi hết điều kiện) · CANCELLED (người giao hủy).
--   Đính kèm qua DocumentFile (ReferenceType = 'WorkTask'), lịch sử qua AuditChange – có sẵn.
-- Không khóa ngoại vật lý (CLAUDE.md 3.1.2 – quan hệ kiểm ở Service). Ngoài bảng này không thêm bảng / cột. Chạy lại được. SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.WorkTask', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[WorkTask] (
        [Id]                 [uniqueidentifier] NOT NULL,
        [TaskNo]             [nvarchar](30)     NULL,       -- số việc CV-yyMMdd-NNNN (G1 – DocumentNumberService)
        [SourceType]         [varchar](20)      NOT NULL,   -- AGENT / MANUAL / QA_ASK
        [SourceKey]          [nvarchar](300)    NULL,       -- khóa nguồn chống trùng: ALERT:{mã}:{yyyyMMdd} · FLOW:{yyyyMMdd}:{NN} · NOTE:{đường dẫn}
        [SourceRoute]        [nvarchar](500)    NULL,       -- đường dẫn màn / chứng từ nguồn (#/…)
        [Title]              [nvarchar](500)    NOT NULL,   -- việc
        [Description]        [nvarchar](max)    NULL,       -- mô tả / yêu cầu kết quả
        [TodoText]           [nvarchar](max)    NULL,       -- việc nên làm (agent – mỗi dòng một việc)
        [Severity]           [varchar](10)      NOT NULL,   -- HOT / WARN / NORMAL
        [AssigneeUserId]     [uniqueidentifier] NULL,       -- người nhận đích danh (User)
        [AssigneeGroupId]    [uniqueidentifier] NULL,       -- vai nhận (UserGroup)
        [AssignedByUserId]   [uniqueidentifier] NULL,       -- người giao (User); null = Agent
        [OrganizationUnitId] [uniqueidentifier] NULL,       -- bộ phận (xem theo bộ phận)
        [DueAt]              [datetime2](0)     NULL,       -- hạn (giờ Việt Nam)
        [Status]             [varchar](20)      NOT NULL,   -- NEW / DOING / DONE / AUTO_CLOSED / CANCELLED
        [CloseCondition]     [nvarchar](500)    NULL,       -- điều kiện tự đóng (agent)
        [AcceptedAt]         [datetime2](0)     NULL,       -- nhận làm
        [DoneAt]             [datetime2](0)     NULL,       -- báo xong / tự đóng / hủy
        [DoneByUserId]       [uniqueidentifier] NULL,       -- người báo xong / hủy (null = Agent tự đóng)
        [ResultNote]         [nvarchar](max)    NULL,       -- kết quả (bắt buộc khi MANUAL báo xong) / lý do hủy
        [CorrelationId]      [nvarchar](100)    NULL,       -- chuỗi xử lý liên phòng (AI-11)
        [CreatedDate]        [datetime2](0)     NOT NULL,
        [CreatedBy]          [uniqueidentifier] NULL,
        [ModifiedDate]       [datetime2](0)     NULL,
        [ModifiedBy]         [uniqueidentifier] NULL,
        [IsDeleted]          [bit]              NOT NULL CONSTRAINT [DF_WorkTask_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_WorkTask] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_WorkTask_SourceType')
    ALTER TABLE [dbo].[WorkTask] WITH CHECK ADD CONSTRAINT [CK_WorkTask_SourceType] CHECK ([SourceType] IN ('AGENT', 'MANUAL', 'QA_ASK'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_WorkTask_Severity')
    ALTER TABLE [dbo].[WorkTask] WITH CHECK ADD CONSTRAINT [CK_WorkTask_Severity] CHECK ([Severity] IN ('HOT', 'WARN', 'NORMAL'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_WorkTask_Status')
    ALTER TABLE [dbo].[WorkTask] WITH CHECK ADD CONSTRAINT [CK_WorkTask_Status] CHECK ([Status] IN ('NEW', 'DOING', 'DONE', 'AUTO_CLOSED', 'CANCELLED'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_WorkTask_Open' AND object_id = OBJECT_ID(N'dbo.WorkTask'))
    CREATE NONCLUSTERED INDEX [IX_WorkTask_Open] ON [dbo].[WorkTask] ([Status], [DueAt]) INCLUDE ([AssigneeUserId], [AssigneeGroupId], [AssignedByUserId], [OrganizationUnitId], [SourceType]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_WorkTask_SourceKey' AND object_id = OBJECT_ID(N'dbo.WorkTask'))
    CREATE NONCLUSTERED INDEX [IX_WorkTask_SourceKey] ON [dbo].[WorkTask] ([SourceKey]) INCLUDE ([Status]) WHERE [IsDeleted] = 0 AND [SourceKey] IS NOT NULL;
GO
