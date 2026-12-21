-- delicare-migration: normal
-- MENU-SET-1 (D-207 i – anh duyệt mockup "thuc-don-theo-menu" bản 2 ngày 20/12/2026 21:26): Danh sách menu + thực đơn tuần theo menu.
--   Không tạo bảng mới, thêm ĐÚNG 2 cột:
--     Menu.MealTypes          bữa gắn của menu thuộc Danh sách menu (MenuType = 'SET'), mã bữa ngăn cách dấu phẩy: S (Sáng), T (Trưa), O (Tối), D (Đêm) – VD "S,D"
--     MenuLine.SourceMenuId   lựa chọn (SequenceNo) của thực đơn tuần được chép từ menu nào của Danh sách menu (xoay vòng, giá / FC đúng menu)
--   Cột NULL, không FK vật lý (luật 3.1.2 – quan hệ kiểm ở tầng Service), chạy lại an toàn (COL_LENGTH). Cú pháp SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.Menu', N'MealTypes') IS NULL
    ALTER TABLE [dbo].[Menu] ADD [MealTypes] [nvarchar](50) NULL;
GO
IF COL_LENGTH(N'dbo.MenuLine', N'SourceMenuId') IS NULL
    ALTER TABLE [dbo].[MenuLine] ADD [SourceMenuId] [uniqueidentifier] NULL;
GO
