/* KBEP-1 (D-194 gói 1 – UAT 13/12 WH-E15-1, KIT-E18-1): rà định mức công thức ở ĐƠN VỊ ĐẾM ĐƯỢC (UnitMeasure.DecimalPrecision = 0 – cái, hộp, hũ, quả…).
   CHỈ ĐỌC – danh sách gửi Bếp trưởng chốt lại định mức (không tự sửa: số thật do Bếp trưởng quyết).
   Đánh dấu:  SO_LE   = định lượng (theo suất chuẩn) có số lẻ – máy chủ từ KBEP-1 không nhận lưu lại dòng này;
              QUA_IT  = < 0,2 đơn vị / suất (vd Nem rán 5 Cái / 100 suất = 0,05 cái / suất);
              QUA_NHIEU = > 5 đơn vị / suất (vd Thạch 10.000 Hũ / 100 suất = 100 hũ / suất).
   Chạy: sqlcmd -S <server> -d AppDelicare -E -f 65001 -i DB/scripts/CHECK_count_unit_recipe.sql */
SET NOCOUNT ON;
SELECT d.Name AS Mon, r.VersionCode, r.VersionNo, r.Status AS TrangThaiCongThuc, i.Name AS NguyenLieu,
       rl.Quantity AS DinhLuong, u.Name AS DonVi, ISNULL(NULLIF(r.StandardOutputQty, 0), 100) AS SuatChuan,
       CAST(rl.Quantity / ISNULL(NULLIF(r.StandardOutputQty, 0), 100) AS decimal(18, 4)) AS MotSuat,
       CASE WHEN rl.Quantity <> FLOOR(rl.Quantity) THEN N'SO_LE'
            WHEN rl.Quantity / ISNULL(NULLIF(r.StandardOutputQty, 0), 100) < 0.2 THEN N'QUA_IT'
            WHEN rl.Quantity / ISNULL(NULLIF(r.StandardOutputQty, 0), 100) > 5 THEN N'QUA_NHIEU' END AS CanXem
FROM dbo.RecipeLine rl
JOIN dbo.Recipe r ON r.Id = rl.RecipeId AND r.IsDeleted = 0
JOIN dbo.Dishe d ON d.Id = r.DishId
JOIN dbo.Ingredient i ON i.Id = rl.IngredientId
JOIN dbo.UnitMeasure u ON u.Id = rl.UnitId AND u.DecimalPrecision = 0
WHERE rl.IsDeleted = 0 AND rl.Quantity > 0
  AND (rl.Quantity <> FLOOR(rl.Quantity)
       OR rl.Quantity / ISNULL(NULLIF(r.StandardOutputQty, 0), 100) < 0.2
       OR rl.Quantity / ISNULL(NULLIF(r.StandardOutputQty, 0), 100) > 5)
ORDER BY CanXem, d.Name, i.Name;
