-- delicare-migration: normal
-- CUST-1.A (D-205 b – anh duyệt mockup bản 2 ngày 18/12/2026 15:35): form Tạo / Sửa khách hàng mới – nhiều người liên hệ nhiều vai trò + nhiều điểm giao.
--   Dùng lại CustomerContact + CustomerDeliveryLocation (không tạo bảng mới), thêm ĐÚNG 4 cột:
--     CustomerContact.Roles              chuỗi mã vai trò ngăn cách dấu phẩy: LEGAL_REP (Đại diện pháp luật), OWNER (Chủ doanh nghiệp), CONTACT (Người liên hệ)
--     CustomerContact.SortOrder          thứ tự dòng trong form
--     CustomerDeliveryLocation.IsDefault điểm giao mặc định (tối đa 1 / khách – kiểm ở tầng Service, gợi ý khi tạo hợp đồng / đơn)
--     CustomerDeliveryLocation.SortOrder thứ tự dòng trong form
--   Cột NULL hoặc có DEFAULT, không FK vật lý (luật 3.1.2), chạy lại an toàn (COL_LENGTH). Cú pháp SQL Server 2022 (D-61).
--   Dữ liệu cũ (LegalRepresentativeName / ContactPerson* → CustomerContact) chuyển bằng script 1 lần DB/scripts/CUST1_migrate_contacts.sql (once.order);
--   lùi dữ liệu: DB/scripts/CUST1_rollback.sql (chạy tay – scripts.merged). Không xóa cột cũ ở đây (CUST-1-DROP sau UAT).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.CustomerContact', N'Roles') IS NULL
    ALTER TABLE [dbo].[CustomerContact] ADD [Roles] [nvarchar](100) NULL;
GO
IF COL_LENGTH(N'dbo.CustomerContact', N'SortOrder') IS NULL
    ALTER TABLE [dbo].[CustomerContact] ADD [SortOrder] [int] NULL;
GO
IF COL_LENGTH(N'dbo.CustomerDeliveryLocation', N'IsDefault') IS NULL
    ALTER TABLE [dbo].[CustomerDeliveryLocation] ADD [IsDefault] [bit] NOT NULL CONSTRAINT [DF_CustomerDeliveryLocation_IsDefault] DEFAULT ((0));
GO
IF COL_LENGTH(N'dbo.CustomerDeliveryLocation', N'SortOrder') IS NULL
    ALTER TABLE [dbo].[CustomerDeliveryLocation] ADD [SortOrder] [int] NULL;
GO
