-- delicare-migration: normal
-- ROLE-MULTI-1.1 (D-163 l – GAP-ROLE-01, anh duyệt 2026-12-07): User.PrimaryGroupId – vai trò chính khi một tài khoản thuộc nhiều nhóm
--   (null = nhóm đầu tiên theo thứ tự gán). Trang đầu theo vai trò chính. Ngoài cột này không thêm bảng / cột.
-- Không đổi dữ liệu cũ (mọi tài khoản = null). Chạy lại được. Cú pháp SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
IF COL_LENGTH(N'dbo.[User]', N'PrimaryGroupId') IS NULL
    ALTER TABLE [dbo].[User] ADD [PrimaryGroupId] [uniqueidentifier] NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_User_PrimaryGroup')
    ALTER TABLE [dbo].[User] WITH CHECK ADD CONSTRAINT [FK_User_PrimaryGroup] FOREIGN KEY ([PrimaryGroupId]) REFERENCES [dbo].[UserGroup] ([Id]);
GO
