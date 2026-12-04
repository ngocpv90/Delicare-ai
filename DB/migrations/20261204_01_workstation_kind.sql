-- delicare-migration: normal
-- GAP-HR-ATTLOC (D-159 f, anh duyệt 2026-12-04): phân loại trạm KitchenWorkstation – COOKING = Bàn nấu · ATTENDANCE = Điểm chấm công.
-- Thêm đúng 1 cột dbo.KitchenWorkstation.WorkstationKind varchar(20) NOT NULL DEFAULT 'COOKING' + CHECK 2 giá trị (dòng cũ nhận COOKING).
-- Chuyển trạm đang có tọa độ / đã in QR sang ATTENDANCE: DB/scripts/ORGLOC1_workstation_kind.sql (deploy/db/once.order).
-- Không thêm bảng / FK / chỉ mục khác. Chạy lại được (kiểm cột / ràng buộc đã có).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
IF COL_LENGTH(N'dbo.KitchenWorkstation', N'WorkstationKind') IS NULL
    ALTER TABLE [dbo].[KitchenWorkstation] ADD [WorkstationKind] [varchar](20) NOT NULL
        CONSTRAINT [DF_KitchenWorkstation_WorkstationKind] DEFAULT ('COOKING');
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_KitchenWorkstation_WorkstationKind' AND parent_object_id = OBJECT_ID(N'dbo.KitchenWorkstation'))
    ALTER TABLE [dbo].[KitchenWorkstation] WITH CHECK ADD CONSTRAINT [CK_KitchenWorkstation_WorkstationKind] CHECK ([WorkstationKind] IN ('COOKING', 'ATTENDANCE'));
GO
