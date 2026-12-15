/* GOLIVE-1.4 (D-194 gói 8 – UAT 13/12 PLAN-3.6-1): món trong thực đơn có hiệu lực 7 ngày tới mà CHƯA có công thức dùng được
   (Đã duyệt / Đã khóa). CHỈ ĐỌC – danh sách gửi Bếp trưởng lập / duyệt công thức trước go-live (không tự sửa dữ liệu).
   CanXem:  CHUA_CO      = món chưa có phiên bản công thức nào;
            CHUA_DUYET   = có công thức nhưng còn Nháp / Chờ duyệt (chưa sinh nhu cầu nguyên liệu được);
   Chạy: sqlcmd -S <server> -d AppDelicare -E -I -f 65001 -i DB/scripts/CHECK_menu_dish_recipe.sql */
SET NOCOUNT ON;
DECLARE @d0 date = CAST(GETDATE() AS date);
DECLARE @d1 date = DATEADD(DAY, 7, @d0);
WITH m AS (
    SELECT mn.Id, mn.Code, mn.Name, mn.Status
    FROM dbo.Menu mn
    WHERE mn.IsDeleted = 0 AND ISNULL(mn.Status, N'') NOT IN (N'Cancelled', N'Inactive', N'Obsolete')
      AND (mn.EffectiveFrom IS NULL OR CAST(mn.EffectiveFrom AS date) <= @d1)
      AND (mn.EffectiveTo IS NULL OR CAST(mn.EffectiveTo AS date) >= @d0)
), dsh AS (
    SELECT ml.DishId, COUNT(DISTINCT m.Id) AS SoThucDon,
           STRING_AGG(CAST(ISNULL(m.Code, m.Name) AS nvarchar(max)), N', ') AS ThucDon
    FROM dbo.MenuLine ml JOIN m ON m.Id = ml.MenuId
    WHERE ml.IsDeleted = 0
    GROUP BY ml.DishId
)
SELECT CASE WHEN rc.SoPhienBan = 0 THEN N'CHUA_CO' ELSE N'CHUA_DUYET' END AS CanXem,
       d.Code AS MaMon, d.Name AS Mon, dsh.SoThucDon, dsh.ThucDon, rc.SoPhienBan, rc.TrangThai
FROM dsh
JOIN dbo.Dishe d ON d.Id = dsh.DishId AND d.IsDeleted = 0
CROSS APPLY (SELECT COUNT(*) AS SoPhienBan,
                    SUM(CASE WHEN r.Status IN (N'Approved', N'Locked') THEN 1 ELSE 0 END) AS DungDuoc,
                    STRING_AGG(CAST(r.Status AS nvarchar(max)), N', ') AS TrangThai
             FROM dbo.Recipe r WHERE r.DishId = d.Id AND r.IsDeleted = 0) rc
WHERE ISNULL(rc.DungDuoc, 0) = 0
ORDER BY CanXem, dsh.SoThucDon DESC, d.Name;
