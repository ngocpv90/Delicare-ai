/* KH-TEST-1.0 (D-199 d – T7): hợp đồng chưa xóa của khách ĐÃ XÓA (xóa mềm ngoài màn hình – vd REAL1_retire_demo.sql bản cũ).
   CHỈ ĐỌC – lập danh sách dọn dữ liệu thử để anh duyệt; KHÔNG sửa dữ liệu.
   DuocDon: CO   = hợp đồng không có đơn hàng / đối soát / bảng kê → đề xuất xóa mềm (sau khi anh duyệt);
            KHONG = đã có đơn / đối soát / bảng kê → GIỮ (chỉ ẩn khỏi danh sách mặc định – D-199 d).
   Chạy: sqlcmd -S <server> -d <db> -E -I -f 65001 -s "|" -W -i DB/scripts/CHECK_deleted_customer_contracts.sql */
SET NOCOUNT ON;
SELECT CASE WHEN x.SoDon = 0 AND x.SoDoiSoat = 0 AND x.SoBangKe = 0 THEN N'CO' ELSE N'KHONG' END AS DuocDon,
       x.MaKhach, x.TenKhach, CONVERT(char(10), x.KhachXoaLuc, 103) AS KhachXoaNgay,
       x.SoHopDong, x.TrangThai, CONVERT(char(10), x.HieuLucTu, 103) AS HieuLucTu, CONVERT(char(10), x.HieuLucDen, 103) AS HieuLucDen,
       x.SoDon, x.SoDoiSoat, x.SoBangKe
FROM (
    SELECT k.Id AS ContractId, ISNULL(c.Code, c.CIF) AS MaKhach, ISNULL(c.DisplayName, c.Name) AS TenKhach, c.DeletedDate AS KhachXoaLuc,
           ISNULL(k.ContractNumber, k.ContractNo) AS SoHopDong, k.Status AS TrangThai, k.EffectiveFrom AS HieuLucTu, ISNULL(k.EffectiveTo, k.EndDate) AS HieuLucDen,
           (SELECT COUNT(*) FROM dbo.[Order] AS o WHERE o.ContractId = k.Id AND ISNULL(o.IsDeleted, 0) = 0) AS SoDon,
           (SELECT COUNT(*) FROM dbo.OrderReconciliation AS r JOIN dbo.[Order] AS o ON o.Id = r.OrderId
             WHERE o.ContractId = k.Id AND ISNULL(r.IsDeleted, 0) = 0) AS SoDoiSoat,
           /* bảng kê không có bảng riêng – lần in / xuất ghi AuditChange (EntityName BillingStatement, IdChange = khách) */
           (SELECT COUNT(*) FROM dbo.AuditChange AS a WHERE a.EntityName = N'BillingStatement' AND a.IdChange = c.Id AND ISNULL(a.IsDeleted, 0) = 0) AS SoBangKe
    FROM dbo.Contract AS k
    JOIN dbo.Customer AS c ON c.Id = k.CustomerId
    WHERE ISNULL(k.IsDeleted, 0) = 0 AND ISNULL(c.IsDeleted, 0) = 1
) AS x
ORDER BY DuocDon, x.TenKhach, x.SoHopDong;
