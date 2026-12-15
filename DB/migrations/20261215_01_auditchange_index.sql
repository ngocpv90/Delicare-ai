-- delicare-migration: normal
-- UAT-FULL-3-FIX (G3-HN-1 🟠): chuông cảnh báo (Common/GetAlerts – mọi màn) đếm việc hậu kiểm QA bằng dấu AuditChange
-- (CreatedDate trong N ngày + Action QaReview / QaHold…) và nhiều nơi khác tra AuditChange theo IdChange (lịch sử bản ghi, dấu theo mẻ / phiếu).
-- Bảng chỉ có khóa chính (178.000 dòng, 351 MB trên DB dev, phần lớn là cột Changes) → mỗi lần đếm quét toàn bảng;
-- 24 phiên cùng mở → quá 30 s → 500.
-- Chỉ thêm CHỈ MỤC KHÔNG UNIQUE (luật CLAUDE.md 3.1-11 cho phép) – không bảng / cột mới, không đổi dữ liệu.
-- Action / EntityName là nvarchar(max) (DDL gốc, không đổi kiểu) → không làm khóa được, chỉ đưa vào INCLUDE.
-- Không INCLUDE cột Changes để chỉ mục nhỏ (dòng khớp ít → tra ngược khóa chính rẻ).
-- Chạy lại an toàn: đã có chỉ mục thì bỏ qua. Cú pháp SQL Server 2022 (D-61).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Dấu nghiệp vụ trong khoảng thời gian (hậu kiểm QA, giữ hàng QA, lần chạy kế hoạch mua…): lọc theo ngày, đọc Action / EntityName ngay trên chỉ mục.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditChange_CreatedDate' AND object_id = OBJECT_ID(N'dbo.AuditChange'))
    CREATE NONCLUSTERED INDEX [IX_AuditChange_CreatedDate] ON [dbo].[AuditChange] ([CreatedDate])
        INCLUDE ([Action], [EntityName], [IdChange], [IsDeleted], [CreatedBy]);
GO

-- 2. Lịch sử 1 bản ghi / dấu của danh sách bản ghi (tab Lịch sử, kiểm tham chiếu, dấu theo mẻ / phiếu / chấm công).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditChange_IdChange' AND object_id = OBJECT_ID(N'dbo.AuditChange'))
    CREATE NONCLUSTERED INDEX [IX_AuditChange_IdChange] ON [dbo].[AuditChange] ([IdChange])
        INCLUDE ([Action], [EntityName], [CreatedDate], [IsDeleted]);
GO
