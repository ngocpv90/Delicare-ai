-- delicare-migration: normal
-- PORTAL-BV-1 (D-234, anh Phạm duyệt 3 bảng ngày 2026-12-30): bài viết trang khách /tin-tuc – soạn tự do, tệp đính kèm có quyền xem / tải, duyệt rồi mới hiện.
--   + PortalArticleCategory: chuyên mục (Status Active / Inactive – Inactive: không chọn được cho bài mới, không hiện ở bộ lọc trang khách).
--   + PortalArticle: 1 bài = 1 đường dẫn. Slug không đổi sau lần đăng đầu. PublishedVersionId = phiên bản khách đang thấy (NULL = chưa đăng lần nào).
--   + PortalArticleVersion: từng phiên bản nội dung. Status: DRAFT Nháp → PENDING Chờ duyệt → PUBLISHED Đang hiện | RETURNED Trả lại; bản bị thay → SUPERSEDED Bản cũ.
--     Mỗi bài tối đa 1 bản đang làm (DRAFT / PENDING / RETURNED) – kiểm ở Service (khóa theo bài).
--     FilesJson: [{ fileId, displayName, mode }] theo thứ tự hiện, mode = VIEW (chỉ cho xem) / DOWNLOAD (cho xem và tải về); fileId = DocumentFile.Id.
-- KHÔNG khóa ngoại vật lý (D-30). Chỉ mục KHÔNG unique (Slug không trùng – kiểm ở Service). Chạy lại được. SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.PortalArticleCategory', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[PortalArticleCategory] (
        [Id]           [uniqueidentifier] NOT NULL,
        [Name]         [nvarchar](100)    NOT NULL,
        [Slug]         [nvarchar](120)    NOT NULL,   -- a-z 0-9 '-' : /tin-tuc?chuyen-muc=<slug>
        [SortOrder]    [int]              NOT NULL CONSTRAINT [DF_PortalArticleCategory_SortOrder] DEFAULT (0),
        [Status]       [nvarchar](30)     NOT NULL,   -- Active / Inactive
        [CreatedDate]  [datetime2](0)     NOT NULL,
        [CreatedBy]    [uniqueidentifier] NULL,
        [ModifiedDate] [datetime2](0)     NULL,
        [ModifiedBy]   [uniqueidentifier] NULL,
        [IsDeleted]    [bit]              NOT NULL CONSTRAINT [DF_PortalArticleCategory_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_PortalArticleCategory] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO

IF OBJECT_ID(N'dbo.PortalArticle', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[PortalArticle] (
        [Id]                 [uniqueidentifier] NOT NULL,
        [Slug]               [nvarchar](160)    NULL,       -- cấp lúc đăng lần đầu, không đổi về sau
        [PublishedVersionId] [uniqueidentifier] NULL,       -- PortalArticleVersion.Id đang hiện
        [IsHidden]           [bit]              NOT NULL CONSTRAINT [DF_PortalArticle_IsHidden] DEFAULT (0),
        [CreatedDate]        [datetime2](0)     NOT NULL,
        [CreatedBy]          [uniqueidentifier] NULL,
        [ModifiedDate]       [datetime2](0)     NULL,
        [ModifiedBy]         [uniqueidentifier] NULL,
        [IsDeleted]          [bit]              NOT NULL CONSTRAINT [DF_PortalArticle_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_PortalArticle] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO

IF OBJECT_ID(N'dbo.PortalArticleVersion', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[PortalArticleVersion] (
        [Id]           [uniqueidentifier] NOT NULL,
        [ArticleId]    [uniqueidentifier] NOT NULL,   -- PortalArticle.Id
        [VersionNo]    [int]              NOT NULL,   -- 1, 2, 3… trong 1 bài
        [CategoryId]   [uniqueidentifier] NULL,       -- PortalArticleCategory.Id (bắt buộc khi gửi duyệt)
        [Title]        [nvarchar](200)    NULL,       -- bắt buộc khi gửi duyệt
        [Summary]      [nvarchar](500)    NULL,
        [BodyHtml]     [nvarchar](max)    NULL,       -- đã lọc theo danh sách cho phép ở máy chủ (PortalArticleHtml)
        [CoverFileId]  [uniqueidentifier] NULL,       -- DocumentFile.Id (ảnh đại diện)
        [PublishDate]  [date]             NULL,       -- ngày HIỂN THỊ trên bài (không hẹn giờ đăng)
        [FilesJson]    [nvarchar](max)    NULL,
        [Status]       [nvarchar](30)     NOT NULL,   -- DRAFT / PENDING / PUBLISHED / RETURNED / SUPERSEDED
        [SubmittedAt]  [datetime2](0)     NULL,
        [SubmittedBy]  [uniqueidentifier] NULL,
        [ApprovedAt]   [datetime2](0)     NULL,
        [ApprovedBy]   [uniqueidentifier] NULL,
        [ReturnNote]   [nvarchar](1000)   NULL,       -- lý do trả lại
        [CreatedDate]  [datetime2](0)     NOT NULL,
        [CreatedBy]    [uniqueidentifier] NULL,
        [ModifiedDate] [datetime2](0)     NULL,
        [ModifiedBy]   [uniqueidentifier] NULL,
        [IsDeleted]    [bit]              NOT NULL CONSTRAINT [DF_PortalArticleVersion_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_PortalArticleVersion] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PortalArticle_Slug' AND object_id = OBJECT_ID(N'dbo.PortalArticle'))
    CREATE NONCLUSTERED INDEX [IX_PortalArticle_Slug] ON [dbo].[PortalArticle] ([Slug]) WHERE [IsDeleted] = 0;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PortalArticleVersion_Article' AND object_id = OBJECT_ID(N'dbo.PortalArticleVersion'))
    CREATE NONCLUSTERED INDEX [IX_PortalArticleVersion_Article] ON [dbo].[PortalArticleVersion] ([ArticleId], [VersionNo]) WHERE [IsDeleted] = 0;
GO
