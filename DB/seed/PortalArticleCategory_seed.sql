-- PORTAL-BV-1 (D-234 g): 3 chuyên mục tạo sẵn của trang Tin tức và công bố. CHỈ chèn khi bảng chưa từng có dòng nào
-- (kể cả dòng đã xóa) – đổi tên / ẩn / xóa trên màn quản trị không bị ghi đè. Chạy lại 0 dòng.
SET NOCOUNT ON;
IF NOT EXISTS (SELECT 1 FROM [dbo].[PortalArticleCategory])
    INSERT INTO [dbo].[PortalArticleCategory] ([Id], [Name], [Slug], [SortOrder], [Status], [CreatedDate], [IsDeleted])
    VALUES (NEWID(), N'Công bố sản phẩm',   N'cong-bo-san-pham',   1, N'Active', SYSDATETIME(), 0),
           (NEWID(), N'An toàn thực phẩm',  N'an-toan-thuc-pham',  2, N'Active', SYSDATETIME(), 0),
           (NEWID(), N'Tin tức',            N'tin-tuc',            3, N'Active', SYSDATETIME(), 0);
PRINT CONCAT(N'PortalArticleCategory: thêm ', @@ROWCOUNT, N' chuyên mục');
GO
