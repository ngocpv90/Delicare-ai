-- delicare-migration: normal
-- XK-1 (D-195 b, anh duyệt 2026-12-14 09:20): phiếu xuất kho thêm 2 loại – chỉ thêm GIÁ TRỊ cho cột có sẵn MaterialIssue.IssueKind
-- (GAP-COL-1 P2 – 20261212_02_note_tag_columns_p2.sql mục 17), không bảng / cột mới:
--   · EXTRA – Bổ sung cho bếp: gắn lệnh + mẻ (số mẻ ghi như phiếu riêng của mẻ), tính vào giá thành mẻ; bếp "Xin xuất thêm" = phiếu EXTRA Nháp.
--   · OTHER – Khác (thử món, nội bộ…): không gắn mẻ, lý do bắt buộc, không tính giá thành mẻ.
-- Chỉ thay ràng buộc CHECK của cột (bỏ rồi tạo lại với danh sách mới). Chạy lại an toàn: đã có đủ giá trị thì bỏ qua.
-- Cú pháp SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MaterialIssue_IssueKind' AND parent_object_id = OBJECT_ID(N'dbo.MaterialIssue')
           AND definition NOT LIKE N'%EXTRA%')
    ALTER TABLE [dbo].[MaterialIssue] DROP CONSTRAINT [CK_MaterialIssue_IssueKind];
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_MaterialIssue_IssueKind' AND parent_object_id = OBJECT_ID(N'dbo.MaterialIssue'))
    ALTER TABLE [dbo].[MaterialIssue] WITH CHECK ADD CONSTRAINT [CK_MaterialIssue_IssueKind] CHECK ([IssueKind] IN ('NORMAL', 'SHIFT', 'PACKAGING', 'EXTRA', 'OTHER'));
GO
