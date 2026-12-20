/*
  MENU-SET-1 (D-207 m – anh duyệt 2026-12-20): gom các set món của thực đơn tuần cũ thành Danh sách menu ban đầu + gán ngược MenuLine.SourceMenuId.
    - Nguồn: thực đơn chung (MenuType = 'COMMON') chưa xóa, có ≥ 28 dòng món (một tuần thật – bỏ thực đơn thử 1–3 dòng do test sinh) – PROPOSED – BA/PO CONFIRM.
    - Một set = các món của một (thực đơn, thứ, bữa, lựa chọn SequenceNo – trống = 1). Set trùng món (cùng bộ món, không kể thứ tự) → 1 menu;
      bữa gắn (Menu.MealTypes) = mọi bữa set đó từng xuất hiện (SANG / TRUA / TOI / DEM).
    - Tên menu = món chính (nhóm "Món chính" / "Món ăn sáng" / "Món ăn đêm", thứ tự nhỏ nhất; không có → món đầu); trùng tên → thêm " (2)", " (3)"…
    - Mã MS-NNNNN (danh mục G1 – DocumentKind.MenuSet, tiếp số lớn nhất đang có). MenuType = 'SET', VersionNo = 1.
    - Trạng thái: mọi món có công thức khóa → Active (Đang dùng; vượt trần do máy chủ tính khi có giá suất chuẩn); còn món chưa khóa công thức → Inactive (Ngừng) + Note.
    - Set đã có trong Danh sách menu (cùng bộ món) → không tạo lại, chỉ gán SourceMenuId. Gán SourceMenuId cho dòng thực đơn tuần nguồn còn trống.
    - Không DELETE. Người thao tác "system". Chuyển đổi 1 lần (deploy/db/once.order); chạy lại lần 2 = 0 thay đổi.
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/MENUSET_gather_sets.sql -W
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/MENUSET_gather_sets.sql -W
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @DryRun BIT = $(DryRun);
DECLARE @By UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.[User] WHERE UserName = N'system' AND ISNULL(IsDeleted, 0) = 0);
IF @By IS NULL
    THROW 50101, N'Không có tài khoản "system" (seed T23) – không ghi được người thao tác.', 1;
DECLARE @Now DATETIME = DATEADD(HOUR, 7, SYSUTCDATETIME());
DECLARE @MinLines INT = 28;

-- 1. Thực đơn tuần nguồn.
DECLARE @Week TABLE (Id UNIQUEIDENTIFIER PRIMARY KEY);
INSERT INTO @Week (Id)
SELECT m.Id FROM dbo.Menu m
WHERE ISNULL(m.IsDeleted, 0) = 0 AND m.MenuType = N'COMMON'
  AND (SELECT COUNT(*) FROM dbo.MenuLine l WHERE l.MenuId = m.Id AND ISNULL(l.IsDeleted, 0) = 0) >= @MinLines;

-- 2. Các ô (thực đơn, thứ, bữa, lựa chọn) + chữ ký bộ món.
DECLARE @Cell TABLE (MenuId UNIQUEIDENTIFIER, DayOfWeek INT, MealType NVARCHAR(100), OptionNo INT, Sig NVARCHAR(MAX));
INSERT INTO @Cell (MenuId, DayOfWeek, MealType, OptionNo, Sig)
SELECT x.MenuId, x.DayOfWeek, x.MealType, x.OptionNo,
       STRING_AGG(CONVERT(NVARCHAR(MAX), CONVERT(NVARCHAR(36), x.DishId)), N',') WITHIN GROUP (ORDER BY x.DishId)
FROM (
    SELECT DISTINCT l.MenuId, l.DayOfWeek, UPPER(l.MealType) AS MealType, ISNULL(NULLIF(l.SequenceNo, 0), 1) AS OptionNo, l.DishId
    FROM dbo.MenuLine l JOIN @Week w ON w.Id = l.MenuId
    WHERE ISNULL(l.IsDeleted, 0) = 0 AND l.DayOfWeek BETWEEN 1 AND 7 AND UPPER(l.MealType) IN (N'SANG', N'TRUA', N'TOI', N'DEM')
) x
GROUP BY x.MenuId, x.DayOfWeek, x.MealType, x.OptionNo;

-- 3. Chữ ký bộ món của menu SET đã có.
DECLARE @Have TABLE (SetId UNIQUEIDENTIFIER, Sig NVARCHAR(MAX));
INSERT INTO @Have (SetId, Sig)
SELECT s.Id, STRING_AGG(CONVERT(NVARCHAR(MAX), CONVERT(NVARCHAR(36), d.DishId)), N',') WITHIN GROUP (ORDER BY d.DishId)
FROM dbo.Menu s
CROSS APPLY (SELECT DISTINCT l.DishId FROM dbo.MenuLine l WHERE l.MenuId = s.Id AND ISNULL(l.IsDeleted, 0) = 0) d
WHERE ISNULL(s.IsDeleted, 0) = 0 AND s.MenuType = N'SET'
GROUP BY s.Id;

-- 4. Bộ món mới (chưa có trong Danh sách menu).
DECLARE @New TABLE (Sig NVARCHAR(450) PRIMARY KEY, SigFull NVARCHAR(MAX), SetId UNIQUEIDENTIFIER, Meals NVARCHAR(50), Name NVARCHAR(500), Locked BIT, Seq INT);
;WITH sigs AS (
    SELECT c.Sig, MIN(CONVERT(NVARCHAR(36), c.MenuId) + N'|' + CONVERT(NVARCHAR(2), c.DayOfWeek) + N'|' + c.MealType + N'|' + CONVERT(NVARCHAR(4), c.OptionNo)) AS AnyCell
    FROM @Cell c WHERE NOT EXISTS (SELECT 1 FROM @Have h WHERE h.Sig = c.Sig)
    GROUP BY c.Sig
)
INSERT INTO @New (Sig, SigFull, SetId, Meals, Name, Locked, Seq)
SELECT CONVERT(NVARCHAR(450), HASHBYTES('SHA2_256', s.Sig), 2), s.Sig, NEWID(),
       CONCAT_WS(N',',
           CASE WHEN EXISTS (SELECT 1 FROM @Cell c WHERE c.Sig = s.Sig AND c.MealType = N'SANG') THEN N'SANG' END,
           CASE WHEN EXISTS (SELECT 1 FROM @Cell c WHERE c.Sig = s.Sig AND c.MealType = N'TRUA') THEN N'TRUA' END,
           CASE WHEN EXISTS (SELECT 1 FROM @Cell c WHERE c.Sig = s.Sig AND c.MealType = N'TOI') THEN N'TOI' END,
           CASE WHEN EXISTS (SELECT 1 FROM @Cell c WHERE c.Sig = s.Sig AND c.MealType = N'DEM') THEN N'DEM' END),
       NULL, 1, 0
FROM sigs s;

-- Tên = món chính của một ô mẫu; công thức khóa đủ hay không.
DECLARE @Line TABLE (Sig NVARCHAR(450), DishId UNIQUEIDENTIFIER, SortOrder INT, PortionQty DECIMAL(18, 6), IsMain BIT, DishName NVARCHAR(MAX), Locked BIT);
INSERT INTO @Line (Sig, DishId, SortOrder, PortionQty, IsMain, DishName, Locked)
SELECT n.Sig, l.DishId, MIN(l.SortOrder), MAX(ISNULL(NULLIF(l.PortionQty, 0), 1)),
       MAX(CASE WHEN dc.Name IN (N'Món chính', N'Món ăn sáng', N'Món ăn đêm') THEN 1 ELSE 0 END), MAX(d.Name),
       MAX(CASE WHEN lk.DishId IS NOT NULL THEN 1 ELSE 0 END)
FROM @New n
CROSS APPLY (SELECT TOP 1 c.MenuId, c.DayOfWeek, c.MealType, c.OptionNo FROM @Cell c WHERE c.Sig = n.SigFull ORDER BY c.MenuId, c.DayOfWeek) c1
JOIN dbo.MenuLine l ON l.MenuId = c1.MenuId AND l.DayOfWeek = c1.DayOfWeek AND UPPER(l.MealType) = c1.MealType AND ISNULL(NULLIF(l.SequenceNo, 0), 1) = c1.OptionNo AND ISNULL(l.IsDeleted, 0) = 0
JOIN dbo.Dishe d ON d.Id = l.DishId
LEFT JOIN dbo.DishCategorie dc ON dc.Id = ISNULL(d.DishCategoryId, d.CategoryId)
LEFT JOIN (SELECT DISTINCT r.DishId FROM dbo.Recipe r WHERE ISNULL(r.IsDeleted, 0) = 0 AND r.IsActive = 1 AND r.Status = N'Locked') lk ON lk.DishId = l.DishId
GROUP BY n.Sig, l.DishId;

UPDATE n SET
    Name = (SELECT TOP 1 x.DishName FROM @Line x WHERE x.Sig = n.Sig ORDER BY x.IsMain DESC, x.SortOrder, x.DishName),
    Locked = CASE WHEN EXISTS (SELECT 1 FROM @Line x WHERE x.Sig = n.Sig AND x.Locked = 0) THEN 0 ELSE 1 END
FROM @New n;

-- Trùng tên (kể cả tên menu SET đã có) → " (2)", " (3)"…
;WITH nm AS (
    SELECT n.Sig, n.Name,
           ROW_NUMBER() OVER (PARTITION BY n.Name ORDER BY n.Meals, n.Sig)
             + (SELECT COUNT(*) FROM dbo.Menu s WHERE ISNULL(s.IsDeleted, 0) = 0 AND s.MenuType = N'SET' AND (s.Name = n.Name OR s.Name LIKE n.Name + N' (%)')) AS Rn
    FROM @New n
)
UPDATE n SET Name = CASE WHEN nm.Rn = 1 THEN n.Name ELSE CONCAT(n.Name, N' (', nm.Rn, N')') END
FROM @New n JOIN nm ON nm.Sig = n.Sig;

-- Mã MS-NNNNN tiếp số.
DECLARE @MaxNo INT = ISNULL((SELECT MAX(TRY_CONVERT(INT, SUBSTRING(Code, 4, 10))) FROM dbo.Menu WHERE Code LIKE N'MS-[0-9][0-9][0-9][0-9][0-9]'), 0);
;WITH o AS (SELECT Sig, ROW_NUMBER() OVER (ORDER BY CASE WHEN Meals LIKE N'SANG%' THEN 1 WHEN Meals LIKE N'TRUA%' THEN 2 WHEN Meals LIKE N'TOI%' THEN 3 ELSE 4 END, Name) AS Rn FROM @New)
UPDATE n SET Seq = @MaxNo + o.Rn FROM @New n JOIN o ON o.Sig = n.Sig;

-- 5. Dòng thực đơn tuần cần gán SourceMenuId.
DECLARE @Assign TABLE (LineId UNIQUEIDENTIFIER PRIMARY KEY, SetId UNIQUEIDENTIFIER);
INSERT INTO @Assign (LineId, SetId)
SELECT l.Id, COALESCE(n.SetId, (SELECT TOP 1 h.SetId FROM @Have h WHERE h.Sig = c.Sig))
FROM @Cell c
LEFT JOIN @New n ON n.SigFull = c.Sig
JOIN dbo.MenuLine l ON l.MenuId = c.MenuId AND l.DayOfWeek = c.DayOfWeek AND UPPER(l.MealType) = c.MealType AND ISNULL(NULLIF(l.SequenceNo, 0), 1) = c.OptionNo AND ISNULL(l.IsDeleted, 0) = 0
WHERE l.SourceMenuId IS NULL;

SELECT CASE WHEN @DryRun = 1 THEN N'XEM TRƯỚC' ELSE N'CHẠY THẬT' END AS [Chế độ],
       (SELECT COUNT(*) FROM @Week) AS [Tuần nguồn],
       (SELECT COUNT(*) FROM @Cell) AS [Ô (ngày × bữa × lựa chọn)],
       (SELECT COUNT(DISTINCT Sig) FROM @Cell) AS [Bộ món khác nhau],
       (SELECT COUNT(*) FROM @New) AS [Menu tạo mới],
       (SELECT COUNT(*) FROM @New WHERE Locked = 0) AS [Trong đó Ngừng (món chưa khóa công thức)],
       (SELECT COUNT(*) FROM @Assign) AS [Dòng gán SourceMenuId];
SELECT m.Meal AS [Bữa], COUNT(*) AS [Menu mới gắn bữa]
FROM @New n CROSS APPLY STRING_SPLIT(n.Meals, N',') s CROSS APPLY (SELECT s.value AS Meal) m
GROUP BY m.Meal ORDER BY CASE m.Meal WHEN N'SANG' THEN 1 WHEN N'TRUA' THEN 2 WHEN N'TOI' THEN 3 ELSE 4 END;

IF @DryRun = 1
    RETURN;

BEGIN TRAN;
INSERT INTO dbo.Menu (Id, Code, Name, VersionNo, Status, Note, MenuType, MealTypes, IsDeleted, CreatedBy, CreatedDate)
SELECT n.SetId, CONCAT(N'MS-', RIGHT(CONCAT(N'00000', n.Seq), 5)), n.Name, 1,
       CASE WHEN n.Locked = 1 THEN N'Active' ELSE N'Inactive' END,
       CASE WHEN n.Locked = 1 THEN N'MENU-SET gom từ thực đơn tuần cũ' ELSE N'MENU-SET gom từ thực đơn tuần cũ – có món chưa có công thức khóa, khóa công thức rồi bật Đang dùng' END,
       N'SET', n.Meals, 0, @By, @Now
FROM @New n;

INSERT INTO dbo.MenuLine (Id, MenuId, DishId, PortionQty, IsRequired, SortOrder, IsDeleted, CreatedBy, CreatedDate)
SELECT NEWID(), n.SetId, x.DishId, x.PortionQty, 1, ROW_NUMBER() OVER (PARTITION BY n.SetId ORDER BY x.IsMain DESC, x.SortOrder, x.DishName), 0, @By, @Now
FROM @New n JOIN @Line x ON x.Sig = n.Sig;

UPDATE l SET l.SourceMenuId = a.SetId, l.ModifiedBy = @By, l.ModifiedDate = @Now
FROM dbo.MenuLine l JOIN @Assign a ON a.LineId = l.Id
WHERE a.SetId IS NOT NULL;
COMMIT;
