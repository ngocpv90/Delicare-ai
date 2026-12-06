/*
  SCB-1.2 (D-161 a, GAP-SCB-02 – anh duyệt 2026-12-06): đánh dấu ban đầu "Cần sơ chế" (Ingredient.RequiresPrep = 1) cho nguyên liệu THÔ
  đang dùng thuộc nhóm thịt (Thịt …), gia cầm, thủy hải sản / cá, rau củ (danh sách gợi ý – bếp / anh sửa cờ ở màn Nguyên liệu sau).
  KHÔNG tạo mã dạng Đã sơ chế ở đây: mã sơ chế chỉ tạo khi bản cài bật sơ chế (BusinessRules:Prep:Mode ≠ OFF – R11 tắt thì như cũ)
  qua nút "Tạo mã sơ chế" (Ingredient/CreatePreppedForms) hoặc tự tạo khi lưu nguyên liệu.
  Chuyển đổi 1 lần (deploy/db/once.order): nguyên liệu tạo / sửa sau đó do người dùng chọn cờ – không đánh dấu lại.
  Chạy lại lần 2: 0 dòng (chỉ chọn dòng còn RequiresPrep = 0). Không tạo / sửa bảng, cột; không DELETE. Ghi ModifiedDate / ModifiedBy (system) + AuditChange.
  Cần migration 20261206_01_scb_prep.sql chạy trước. Câu lệnh đụng cột mới chạy qua sp_executesql (script biên dịch được khi chưa có cột – báo lỗi rõ).
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/SCB1_requires_prep.sql -W   (liệt kê, không đổi)
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/SCB1_requires_prep.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @DryRun BIT = $(DryRun);
IF COL_LENGTH(N'dbo.Ingredient', N'RequiresPrep') IS NULL OR COL_LENGTH(N'dbo.Ingredient', N'ProcessState') IS NULL
    THROW 50101, N'Thiếu cột Ingredient.RequiresPrep / ProcessState – chạy migration 20261206_01_scb_prep.sql trước.', 1;
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

CREATE TABLE #Plan (Id UNIQUEIDENTIFIER PRIMARY KEY, Code NVARCHAR(50), Name NVARCHAR(255), CategoryName NVARCHAR(255));
EXEC sp_executesql N'
INSERT INTO #Plan (Id, Code, Name, CategoryName)
SELECT i.Id, i.Code, i.Name, c.Name
FROM dbo.Ingredient i
JOIN dbo.IngredientCategorie c ON c.Id = ISNULL(i.IngredientCategoryId, i.CategoryId) AND ISNULL(c.IsDeleted, 0) = 0
WHERE ISNULL(i.IsDeleted, 0) = 0 AND ISNULL(i.Status, N''Active'') <> N''Inactive''
  AND i.ProcessState = ''RAW'' AND i.SourceIngredientId IS NULL AND i.RequiresPrep = 0
  AND (c.Name LIKE N''Thịt %'' OR c.Name LIKE N''%gia cầm%'' OR c.Name LIKE N''%hải sản%'' OR c.Name LIKE N''Cá%'' OR c.Name LIKE N''Rau%'');';

SELECT p.CategoryName AS [Nhóm], COUNT(*) AS [Số nguyên liệu -> Cần sơ chế] FROM #Plan p GROUP BY p.CategoryName ORDER BY p.CategoryName;
SELECT p.CategoryName AS [Nhóm], p.Code AS [Mã], p.Name AS [Tên] FROM #Plan p ORDER BY p.CategoryName, p.Name;
IF @DryRun = 1
BEGIN
    PRINT N'DryRun=1 – không đổi dữ liệu.';
    RETURN;
END

BEGIN TRANSACTION;
EXEC sp_executesql N'UPDATE i SET i.RequiresPrep = 1, i.ModifiedDate = @Now, i.ModifiedBy = @By
FROM dbo.Ingredient i JOIN #Plan p ON p.Id = i.Id;', N'@Now DATETIME, @By UNIQUEIDENTIFIER', @Now, @By;
INSERT INTO dbo.AuditChange (Id, IdChange, EntityName, Action, Changes, CreatedDate, CreatedBy, IsDeleted)
SELECT NEWID(), p.Id, N'Ingredient', N'SCB1_RequiresPrep',
       N'- Cần sơ chế ' + ISNULL(p.Code, N'') + N': Không → Có (gợi ý theo nhóm ' + ISNULL(p.CategoryName, N'') + N')', @Now, @By, 0
FROM #Plan p;
COMMIT TRANSACTION;
SELECT COUNT(*) AS [Nguyên liệu đánh dấu Cần sơ chế (SCB-1)] FROM #Plan;
DROP TABLE #Plan;
