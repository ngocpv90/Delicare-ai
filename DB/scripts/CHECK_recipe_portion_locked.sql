/* MUA-01.3: danh sách công thức ĐÃ KHÓA có định lượng / suất vượt ngưỡng (vd "Sa tế 100 lọ / 100 suất" = 1 lọ / suất).
   CHỈ ĐỌC – chỉ SELECT vào bảng thật (có dùng biến bảng), không sửa dữ liệu. Danh sách gửi Bếp trưởng chốt lại định lượng; sửa bằng phiên bản công thức mới trên màn Công thức.
   Đọc định lượng ĐÚNG NGUỒN tính nhu cầu mua dùng: Recipe.SnapshotJson (bản đã khóa); không có / không đọc được thì dòng định lượng RecipeLine.
   Bỏ qua định mức bao bì (món mã BB-…) như RecipeService.CountUnitPortionWarningsAsync.
   Ngưỡng dưới đây = giá trị trong appsettings "BusinessRules" (RecipePackUnitPerPortionMax, RecipePackUnitCodes, RecipeCountUnitPerPortionMin / Max,
   RecipeMeasureUnitPerPortionMax, RecipePortionBlockFactor, RecipeStandardServings). Máy chủ có đặt giá trị khác thì sửa ở khối DECLARE trước khi chạy.
   MucDo: CHAN = vượt ngưỡng × hệ số chặn (hệ thống không cho gửi duyệt nữa); CANH_BAO = vượt ngưỡng trên; QUA_IT = dưới ngưỡng dưới (không gây mua thừa).
   DangDung = 1: bản có hiệu lực hôm nay (bản khóa mới nhất đã tới ngày áp dụng của món) – ưu tiên xem trước.
   Chạy: sqlcmd -S <máy chủ> -d <db> -E -b -I -f 65001 -W -s "|" -i DB/scripts/CHECK_recipe_portion_locked.sql */
SET NOCOUNT ON;
DECLARE @PackMax DECIMAL(18, 6) = 0.2, @CountMin DECIMAL(18, 6) = 0.1, @CountMax DECIMAL(18, 6) = 10, @Factor DECIMAL(18, 6) = 3, @Std DECIMAL(18, 6) = 100;
DECLARE @Pack TABLE (Code NVARCHAR(50) COLLATE DATABASE_DEFAULT PRIMARY KEY);
DECLARE @Measure TABLE (Code NVARCHAR(50) COLLATE DATABASE_DEFAULT PRIMARY KEY, MaxPer DECIMAL(18, 6));
INSERT INTO @Pack VALUES (N'LO'), (N'CHAI'), (N'GOI'), (N'HOP'), (N'HU'), (N'BICH'), (N'TUI'), (N'THUNG'), (N'CAN'), (N'BINH'), (N'BAO');
INSERT INTO @Measure VALUES (N'KG', 1.5), (N'G', 1500), (N'LIT', 1.5), (N'L', 1.5), (N'ML', 1500);

WITH Rc AS (
    SELECT r.Id, r.DishId, r.VersionCode, r.VersionNo, r.EffectiveFrom, r.EffectiveTo, r.LockedAt, r.Note,
           COALESCE(NULLIF(CASE WHEN r.StandardOutputQty > 0 THEN r.StandardOutputQty END, 0), @Std) AS Servings,
           CASE WHEN ISJSON(r.SnapshotJson) = 1 AND LEFT(LTRIM(r.SnapshotJson), 1) = N'[' AND LEN(r.SnapshotJson) > 5 THEN r.SnapshotJson END AS Snap,
           ROW_NUMBER() OVER (PARTITION BY r.DishId ORDER BY
               CASE WHEN ISNULL(r.EffectiveFrom, '19000101') <= CAST(GETDATE() AS date) AND ISNULL(r.EffectiveTo, '99991231') >= CAST(GETDATE() AS date) THEN 0 ELSE 1 END,
               r.EffectiveFrom DESC, r.VersionNo DESC) AS Rn
    FROM dbo.Recipe r
    WHERE r.IsDeleted = 0 AND r.Status = N'Locked'
), Ln AS (
    SELECT rc.Id AS RecipeId, N'Bản khóa' AS Nguon, j.IngredientId, j.UnitId, j.Quantity
    FROM Rc rc CROSS APPLY OPENJSON(rc.Snap) WITH (IngredientId UNIQUEIDENTIFIER, UnitId UNIQUEIDENTIFIER, Quantity DECIMAL(18, 6)) j
    WHERE rc.Snap IS NOT NULL AND j.Quantity > 0
    UNION ALL
    SELECT rc.Id, N'Dòng định lượng', l.IngredientId, l.UnitId, l.Quantity
    FROM Rc rc JOIN dbo.RecipeLine l ON l.RecipeId = rc.Id AND l.IsDeleted = 0
    WHERE rc.Snap IS NULL AND l.Quantity > 0
), Per AS (
    SELECT ln.*, ln.Quantity / rc.Servings AS MotSuat, COUNT(*) OVER (PARTITION BY ln.RecipeId) AS SoDong
    FROM Ln ln JOIN Rc rc ON rc.Id = ln.RecipeId
), Lim AS (
    SELECT p.*, u.Name AS DonVi, u.DecimalPrecision, m.MaxPer, CASE WHEN k.Code IS NULL THEN 0 ELSE 1 END AS IsPack,
           CASE WHEN m.MaxPer IS NOT NULL THEN m.MaxPer WHEN k.Code IS NOT NULL AND p.SoDong > 1 AND @PackMax < @CountMax THEN @PackMax ELSE @CountMax END AS NguongTren,
           CASE WHEN m.MaxPer IS NOT NULL THEN m.MaxPer ELSE @CountMax END * @Factor AS NguongChan
    FROM Per p
    JOIN dbo.UnitMeasure u ON u.Id = p.UnitId
    LEFT JOIN @Measure m ON m.Code = UPPER(LTRIM(RTRIM(u.Code))) COLLATE DATABASE_DEFAULT
    LEFT JOIN @Pack k ON k.Code = UPPER(LTRIM(RTRIM(u.Code))) COLLATE DATABASE_DEFAULT
    WHERE m.MaxPer IS NOT NULL OR u.DecimalPrecision = 0
)
SELECT CASE WHEN x.MotSuat > x.NguongChan THEN N'CHAN' WHEN x.MotSuat > x.NguongTren THEN N'CANH_BAO' ELSE N'QUA_IT' END AS MucDo,
       CASE WHEN rc.Rn = 1 THEN 1 ELSE 0 END AS DangDung, d.Code AS MaMon, d.Name AS Mon, COALESCE(rc.VersionCode, CONCAT(N'v', rc.VersionNo)) AS PhienBan,
       i.Code AS MaNguyenLieu, i.Name AS NguyenLieu, CAST(x.Quantity AS DECIMAL(18, 3)) AS DinhLuong, x.DonVi, CAST(rc.Servings AS DECIMAL(18, 0)) AS SuatChuan,
       CAST(x.MotSuat AS DECIMAL(18, 4)) AS MotSuat, CAST(CASE WHEN x.MotSuat > x.NguongTren THEN x.NguongTren ELSE @CountMin END AS DECIMAL(18, 2)) AS Nguong,
       x.Nguon, CONVERT(NVARCHAR(10), rc.EffectiveFrom, 103) AS ApDungTu, CONVERT(NVARCHAR(10), rc.LockedAt, 103) AS KhoaNgay
FROM Lim x
JOIN Rc rc ON rc.Id = x.RecipeId
JOIN dbo.Dishe d ON d.Id = rc.DishId
JOIN dbo.Ingredient i ON i.Id = x.IngredientId
WHERE ISNULL(d.Code, N'') NOT LIKE N'BB-%'
  AND (x.MotSuat > x.NguongTren OR (x.MaxPer IS NULL AND x.IsPack = 0 AND x.MotSuat < @CountMin))
ORDER BY CASE WHEN x.MotSuat > x.NguongChan THEN 0 WHEN x.MotSuat > x.NguongTren THEN 1 ELSE 2 END, DangDung DESC, x.MotSuat / x.NguongTren DESC, d.Name, i.Name;
