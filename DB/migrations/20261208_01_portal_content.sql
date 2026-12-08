-- delicare-migration: normal
-- PORTAL-CONTENT-1 (2026-12-08, anh duyệt: "được hay làm đi"): nội dung trang khách lẻ sửa trên màn quản trị #/sal-portal-content
-- (trước đây chỉ nằm trong file app-delicare-client/src/assets/portal/portal-data.json – sửa phải build lại web).
--   + Bảng PortalContent: mỗi dòng = 1 phần nội dung của trang khách.
--     SectionKey: COMPANY (thông tin công ty) · HERO (đầu trang chủ) · HIGHLIGHTS (điểm nổi bật) · STEPS (các bước đặt hàng)
--                 · ABOUT (giới thiệu) · MENU_NOTE (ghi chú thực đơn tuần) · POLICY (1 dòng / 1 chính sách, Slug = đường dẫn /chinh-sach/<slug>).
--     ContentJson: nội dung có cấu trúc đúng khuôn PortalData của trang khách (Service kiểm tra từng loại trước khi lưu).
--     Status: Active (Đang hiển thị) / Inactive (Đang ẩn). Chưa có dòng của 1 phần → trang khách dùng file portal-data.json (dự phòng).
-- KHÔNG FK vật lý (D-30). Chỉ mục KHÔNG unique (1 dòng / SectionKey, Slug chính sách không trùng – kiểm ở Service). Chạy lại được. SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.PortalContent', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[PortalContent] (
        [Id]           [uniqueidentifier] NOT NULL,
        [SectionKey]   [nvarchar](30)     NOT NULL,   -- COMPANY / HERO / HIGHLIGHTS / STEPS / ABOUT / MENU_NOTE / POLICY
        [Slug]         [nvarchar](100)    NULL,       -- chỉ POLICY: a-z 0-9 '-' (đường dẫn trang chính sách)
        [Title]        [nvarchar](255)    NULL,       -- tên hiển thị (POLICY: tên chính sách)
        [ContentJson]  [nvarchar](max)    NOT NULL,   -- nội dung có cấu trúc (khuôn PortalData)
        [SortOrder]    [int]              NOT NULL CONSTRAINT [DF_PortalContent_SortOrder] DEFAULT (0),
        [Status]       [nvarchar](30)     NOT NULL,   -- Active (Đang hiển thị) / Inactive (Đang ẩn)
        [CreatedDate]  [datetime2](0)     NOT NULL,
        [CreatedBy]    [uniqueidentifier] NULL,
        [ModifiedDate] [datetime2](0)     NULL,
        [ModifiedBy]   [uniqueidentifier] NULL,
        [IsDeleted]    [bit]              NOT NULL CONSTRAINT [DF_PortalContent_IsDeleted] DEFAULT (0),
        CONSTRAINT [PK_PortalContent] PRIMARY KEY CLUSTERED ([Id] ASC)
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PortalContent_Section' AND object_id = OBJECT_ID(N'dbo.PortalContent'))
    CREATE NONCLUSTERED INDEX [IX_PortalContent_Section] ON [dbo].[PortalContent] ([SectionKey], [SortOrder]) WHERE [IsDeleted] = 0;
GO
