/*
  TDM-5 (D-224 e, TDM-QĐ17): nhận biết đồ uống theo NHÓM MÓN, không theo tên món.
    - Máy chủ coi món là đồ uống khi nhóm món của chính món có tên chứa "uống" (MenuService.RepeatExempt) → không báo trùng trong tuần.
      Nhóm món 1 cấp (D-102) nên dùng MỘT nhóm "Đồ uống"; lưới kiểu Chọn từng món đặt món nhóm này chung dòng "Món ăn sáng" / "Món ăn đêm"
      (MenuService.DishRows … Also) và gợi ý ở các dòng đó.
    - Script: tạo nhóm "Đồ uống" (nếu chưa có; mã NM-NNNNN tiếp số lớn nhất – danh mục G1; dây chuyền chép từ Món ăn sáng),
      chuyển món đang ở Món ăn sáng (NM-00001) / Món ăn đêm (NM-00008) có tên bắt đầu "Sữa" (trừ "Sữa chua"), "Nước", "Trà", "Cà phê", "Sinh tố"
      sang nhóm này (đổi Dishe.DishCategoryId; ghi thêm dòng "[TDM-5] Nhóm cũ: <mã>" vào Dishe.Note để quay lại).
      Sữa chua ở Món tráng miệng giữ nguyên – là món ăn, vẫn báo trùng.
    - Danh sách món là PROPOSED – BA/PO CONFIRM: trên product anh xem danh sách (DryRun=1) và duyệt trước khi chạy DryRun=0.
    - Không DELETE. Người thao tác "system". Chuyển đổi 1 lần (deploy/db/once.order); chạy lại lần 2 = 0 thay đổi.
    - Quay lại: DB/scripts/TDM5_drink_groups_rollback.sql.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/TDM5_drink_groups.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/TDM5_drink_groups.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());
DECLARE @Group NVARCHAR(100) = N'Đồ uống';

DECLARE @Src TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY, Code NVARCHAR(255), Name NVARCHAR(MAX), ProductionLineId UNIQUEIDENTIFIER);
INSERT INTO @Src SELECT Id, Code, Name, ProductionLineId FROM dbo.DishCategorie
WHERE ISNULL(IsDeleted, 0) = 0 AND Code IN (N'NM-00001', N'NM-00008');

DECLARE @GroupId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.DishCategorie WHERE ISNULL(IsDeleted, 0) = 0 AND Name = @Group);

DECLARE @Move TABLE (DishId UNIQUEIDENTIFIER PRIMARY KEY, Code NVARCHAR(255), Name NVARCHAR(MAX), FromCode NVARCHAR(255), FromName NVARCHAR(MAX));
INSERT INTO @Move
SELECT d.Id, d.Code, d.Name, s.Code, s.Name
FROM dbo.Dishe d JOIN @Src s ON s.Id = d.DishCategoryId
WHERE ISNULL(d.IsDeleted, 0) = 0
  AND (LTRIM(d.Name) LIKE N'Sữa%' OR LTRIM(d.Name) LIKE N'Nước%' OR LTRIM(d.Name) LIKE N'Trà%'
       OR LTRIM(d.Name) LIKE N'Cà phê%' OR LTRIM(d.Name) LIKE N'Sinh tố%')
  AND LTRIM(d.Name) NOT LIKE N'Sữa chua%';

SELECT N'Món chuyển sang nhóm Đồ uống' AS [Việc], Code AS [Mã món], Name AS [Tên món], FromName AS [Nhóm cũ] FROM @Move ORDER BY FromCode, Name;

DECLARE @NewGroup INT = CASE WHEN @GroupId IS NULL AND EXISTS (SELECT 1 FROM @Move) THEN 1 ELSE 0 END;
IF @DryRun = 1
BEGIN
    SELECT N'DryRun' AS [Chế độ], @NewGroup AS [Nhóm sẽ tạo], (SELECT COUNT(*) FROM @Move) AS [Món sẽ chuyển];
    RETURN;
END

BEGIN TRAN;
    IF @NewGroup = 1
    BEGIN
        DECLARE @Next INT = (SELECT ISNULL(MAX(CONVERT(INT, SUBSTRING(Code, 4, 5))), 0) + 1 FROM dbo.DishCategorie WITH (UPDLOCK, HOLDLOCK)
                             WHERE Code LIKE N'NM-[0-9][0-9][0-9][0-9][0-9]');
        SET @GroupId = NEWID();
        INSERT INTO dbo.DishCategorie (Id, Code, Name, Status, Note, CreatedDate, CreatedBy, IsDeleted, ParentId, ProductionLineId)
        VALUES (@GroupId, N'NM-' + RIGHT(N'00000' + CONVERT(NVARCHAR(10), @Next), 5), @Group, N'Active',
                N'[TDM-5] Nhóm đồ uống – không tính trùng món trong tuần', @Now, @By, 0, NULL,
                (SELECT ProductionLineId FROM @Src WHERE Code = N'NM-00001'));
    END
    UPDATE d SET d.DishCategoryId = @GroupId, d.ModifiedDate = @Now, d.ModifiedBy = @By,
           d.Note = CONCAT(NULLIF(d.Note, N'') + NCHAR(10), N'[TDM-5] Nhóm cũ: ', v.FromCode)
    FROM dbo.Dishe d JOIN @Move v ON v.DishId = d.Id;
    DECLARE @Moved INT = @@ROWCOUNT;
COMMIT;
SELECT N'Đã chạy' AS [Chế độ], @NewGroup AS [Nhóm đã tạo], @Moved AS [Món đã chuyển];
