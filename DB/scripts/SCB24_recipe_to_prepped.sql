/*
  SCB-2.4 (D-161 b): chuyển dòng công thức đang trỏ mã THÔ "Cần sơ chế" (Ingredient.RequiresPrep = 1) sang mã dạng Đã sơ chế (ProcessState = PREPPED,
  SourceIngredientId = mã thô) – KHÔNG đổi định lượng, đơn vị, % hao hụt của dòng (% sơ chế cũ giữ làm số dự phòng khi chưa có số cân phiếu sơ chế; bếp trưởng rà sau).
  Phạm vi: công thức chưa bị thay (Status <> Obsolete, chưa xóa). Công thức đã khóa: sửa cả RecipeLine và ảnh chụp Recipe.SnapshotJson (MRP đọc ảnh chụp) – thay mã nguyên liệu
  trong JSON. Lệnh SX đã phát hành giữ ảnh chụp cũ (không đổi).
  Chỉ chuyển khi mã sơ chế ĐÃ CÓ (tạo bằng nút "Tạo mã sơ chế" – Ingredient/CreatePreppedForms – khi bản cài bật sơ chế). Mã thô chưa có dạng sơ chế: liệt kê, không đổi.
  Chạy lại: chỉ chọn dòng còn trỏ mã thô → lần 2 = 0 dòng; tạo thêm mã sơ chế sau đó thì chạy lại để chuyển phần mới.
  Không tạo / sửa bảng, cột; không DELETE. Ghi ModifiedDate / ModifiedBy (system) + AuditChange.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/SCB24_recipe_to_prepped.sql -W   (liệt kê, không đổi)
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/SCB24_recipe_to_prepped.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @DryRun BIT = $(DryRun);
IF COL_LENGTH(N'dbo.Ingredient', N'RequiresPrep') IS NULL OR COL_LENGTH(N'dbo.Ingredient', N'SourceIngredientId') IS NULL
    THROW 50101, N'Thiếu cột Ingredient.RequiresPrep / SourceIngredientId – chạy migration 20261206_01_scb_prep.sql trước.', 1;
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());

CREATE TABLE #Map (RawId UNIQUEIDENTIFIER PRIMARY KEY, PreppedId UNIQUEIDENTIFIER NOT NULL, RawCode NVARCHAR(50), RawName NVARCHAR(255), PreppedCode NVARCHAR(50));
CREATE TABLE #Line (LineId UNIQUEIDENTIFIER PRIMARY KEY, RecipeId UNIQUEIDENTIFIER, RawId UNIQUEIDENTIFIER, PreppedId UNIQUEIDENTIFIER);
EXEC sp_executesql N'
INSERT INTO #Map (RawId, PreppedId, RawCode, RawName, PreppedCode)
SELECT r.Id, p.Id, r.Code, r.Name, p.Code
FROM dbo.Ingredient r
CROSS APPLY (SELECT TOP 1 x.Id, x.Code FROM dbo.Ingredient x
             WHERE x.SourceIngredientId = r.Id AND x.ProcessState = ''PREPPED'' AND ISNULL(x.IsDeleted, 0) = 0 AND ISNULL(x.Status, N''Active'') <> N''Inactive''
             ORDER BY x.CreatedDate) p
WHERE ISNULL(r.IsDeleted, 0) = 0 AND r.RequiresPrep = 1 AND r.ProcessState = ''RAW'';
INSERT INTO #Line (LineId, RecipeId, RawId, PreppedId)
SELECT l.Id, l.RecipeId, m.RawId, m.PreppedId
FROM dbo.RecipeLine l
JOIN dbo.Recipe rc ON rc.Id = l.RecipeId AND ISNULL(rc.IsDeleted, 0) = 0 AND ISNULL(rc.Status, N'''') <> N''Obsolete''
JOIN #Map m ON m.RawId = l.IngredientId
WHERE ISNULL(l.IsDeleted, 0) = 0
  AND NOT EXISTS (SELECT 1 FROM dbo.RecipeLine d WHERE d.RecipeId = l.RecipeId AND d.IngredientId = m.PreppedId AND ISNULL(d.IsDeleted, 0) = 0);';

SELECT d.Name AS [Món], ISNULL(rc.VersionCode, N'V' + CAST(rc.VersionNo AS NVARCHAR(10))) AS [Phiên bản], rc.Status AS [Trạng thái],
       m.RawCode + N' ' + m.RawName AS [Mã thô], m.PreppedCode AS [-> Mã sơ chế], l.Quantity AS [Định lượng (giữ nguyên)]
FROM #Line x JOIN dbo.RecipeLine l ON l.Id = x.LineId JOIN dbo.Recipe rc ON rc.Id = x.RecipeId LEFT JOIN dbo.Dishe d ON d.Id = rc.DishId JOIN #Map m ON m.RawId = x.RawId
ORDER BY d.Name, rc.VersionNo, m.RawName;
SELECT COUNT(*) AS [Dòng công thức trỏ mã thô cần sơ chế CHƯA có mã sơ chế (không đổi)]
FROM dbo.RecipeLine l JOIN dbo.Recipe rc ON rc.Id = l.RecipeId AND ISNULL(rc.IsDeleted, 0) = 0 AND ISNULL(rc.Status, N'') <> N'Obsolete'
JOIN dbo.Ingredient i ON i.Id = l.IngredientId
WHERE ISNULL(l.IsDeleted, 0) = 0 AND i.RequiresPrep = 1 AND i.ProcessState = 'RAW' AND NOT EXISTS (SELECT 1 FROM #Map m WHERE m.RawId = i.Id);
IF @DryRun = 1
BEGIN
    SELECT COUNT(*) AS [Dòng sẽ chuyển (DryRun=1 – không đổi dữ liệu)] FROM #Line;
    RETURN;
END

BEGIN TRANSACTION;
UPDATE l SET l.IngredientId = x.PreppedId, l.ModifiedDate = @Now, l.ModifiedBy = @By
FROM dbo.RecipeLine l JOIN #Line x ON x.LineId = l.Id;
-- Ảnh chụp công thức đã khóa (JSON Newtonsoft – GUID chữ thường): thay mã thô → mã sơ chế của các dòng vừa chuyển.
DECLARE @rid UNIQUEIDENTIFIER, @raw UNIQUEIDENTIFIER, @pre UNIQUEIDENTIFIER;
DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT DISTINCT RecipeId, RawId, PreppedId FROM #Line;
OPEN c;
FETCH NEXT FROM c INTO @rid, @raw, @pre;
WHILE @@FETCH_STATUS = 0
BEGIN
    UPDATE dbo.Recipe SET SnapshotJson = REPLACE(REPLACE(SnapshotJson, LOWER(CONVERT(NVARCHAR(36), @raw)), LOWER(CONVERT(NVARCHAR(36), @pre))), UPPER(CONVERT(NVARCHAR(36), @raw)), LOWER(CONVERT(NVARCHAR(36), @pre)))
    WHERE Id = @rid AND SnapshotJson IS NOT NULL AND (SnapshotJson LIKE N'%' + CONVERT(NVARCHAR(36), @raw) + N'%');
    FETCH NEXT FROM c INTO @rid, @raw, @pre;
END
CLOSE c; DEALLOCATE c;
INSERT INTO dbo.AuditChange (Id, IdChange, EntityName, Action, Changes, CreatedDate, CreatedBy, IsDeleted)
SELECT NEWID(), x.LineId, N'RecipeLine', N'SCB24_ToPrepped', N'- Nguyên liệu: ' + ISNULL(m.RawCode, N'') + N' → ' + ISNULL(m.PreppedCode, N'') + N' (dạng sơ chế, D-161 b)', @Now, @By, 0
FROM #Line x JOIN #Map m ON m.RawId = x.RawId;
COMMIT TRANSACTION;
SELECT COUNT(*) AS [Dòng công thức đã chuyển sang mã sơ chế (SCB-2.4)] FROM #Line;
DROP TABLE #Line;
DROP TABLE #Map;
