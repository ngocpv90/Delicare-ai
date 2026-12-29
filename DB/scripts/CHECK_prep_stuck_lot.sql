/* KHO-FIX-1.4 (D-220 – lỗi KHO-01 trên product): phiếu sơ chế Nháp (FULL) đang KẸT vì lô thô thiếu / hết tồn, kèm bút toán đã trừ lô. CHỈ ĐỌC.
   Một dòng kết quả = một dòng phiếu sơ chế kẹt × một bút toán xuất lô (ngoài chính phiếu sơ chế) kể từ 1 ngày trước lúc giao sơ chế.
   Cột Truong_hop gợi ý cách gỡ (xem docs/claude/PROGRESS.md mục KHO-FIX-1.4):
     HUY_LO_HET_HAN  – job 00:15 (hoặc nút Xử lý lô hết hạn) hủy tồn lô đang sơ chế → QA kết luận (Hậu kiểm › Sự cố):
                       Không dùng → bỏ lô khỏi phiếu / hủy phiếu, KHÔNG hủy lần 2;
                       Dùng được → InventoryTransaction/Reverse bút toán hủy + hạn mới + Kho nhập kho.
     HUY_HANG / DIEU_CHINH / CHUYEN_KHO / TRA_NCC / KHAC – đường trừ khác (trước KHO-FIX-1.1) → xem chứng từ rồi quyết đảo bút toán hay hủy phiếu sơ chế.
   Kỳ vọng sau khi gỡ: 0 dòng.
   Chạy: sqlcmd -S <server> -d AppDelicare -E -I -f 65001 -i DB/scripts/CHECK_prep_stuck_lot.sql */
SET NOCOUNT ON;
DECLARE @Round decimal(18, 4) = 0.0005;

WITH L AS (
    SELECT po.Id AS PrepOrderId, po.PrepOrderNumber, po.PrepDate, po.WarehouseId, po.OutputQuantity,
           pl.Id AS PrepLineId, pl.LotId, pl.InputQuantity, pl.CreatedDate AS GivenAt
    FROM dbo.PrepOrder po
    JOIN dbo.PrepOrderLine pl ON pl.PrepOrderId = po.Id
    WHERE po.IsDeleted = 0 AND pl.IsDeleted = 0 AND po.Status = N'Draft' AND (po.Mode IS NULL OR po.Mode = N'FULL') AND pl.LotId IS NOT NULL
), S AS (
    SELECT L.*, ISNULL(b.OnHand, 0) AS OnHand
    FROM L
    OUTER APPLY (SELECT SUM(x.OnHandQuantity) AS OnHand FROM dbo.InventoryBalance x
                 WHERE x.IsDeleted = 0 AND x.WarehouseId = L.WarehouseId AND x.MaterialLotId = L.LotId) b
)
SELECT S.PrepOrderNumber AS Phieu_so_che, S.PrepDate AS Ngay, w.Name AS Kho, m.LotNumber AS Lo, i.Name AS Nguyen_lieu,
       m.ExpiryDate AS Han_lo, m.Status AS Trang_thai_lo, S.InputQuantity AS Giao_so_che, S.OnHand AS Ton_lo, S.OutputQuantity AS Da_can_sau,
       t.TransactionNumber AS But_toan, t.TransactionType AS Loai, t.ReferenceType AS Nguon, t.TransactionDate AS Luc, t.QuantityOut AS So_tru,
       u.UserName AS Nguoi_ghi, t.Id AS TransactionId,
       CASE WHEN t.Id IS NULL THEN N'KHONG_TIM_THAY_BUT_TOAN'
            WHEN t.ReferenceType = N'LotExpiry' THEN N'HUY_LO_HET_HAN'
            WHEN t.ReferenceType = N'StockDisposal' THEN N'HUY_HANG'
            WHEN t.ReferenceType = N'REVERSAL' THEN N'BUT_TOAN_DAO'
            WHEN t.TransactionType = N'TRANSFER_OUT' THEN N'CHUYEN_KHO'
            WHEN t.TransactionType = N'RETURN' THEN N'TRA_NCC'
            WHEN t.TransactionType IN (N'ADJUST', N'ADJUSTMENT') THEN N'DIEU_CHINH'
            ELSE N'KHAC' END AS Truong_hop
FROM S
JOIN dbo.MaterialLot m ON m.Id = S.LotId
LEFT JOIN dbo.Ingredient i ON i.Id = m.IngredientId
LEFT JOIN dbo.Warehouse w ON w.Id = S.WarehouseId
OUTER APPLY (SELECT tx.Id, tx.TransactionNumber, tx.TransactionType, tx.ReferenceType, tx.TransactionDate, tx.QuantityOut, tx.CreatedBy
             FROM dbo.InventoryTransaction tx
             WHERE tx.MaterialLotId = S.LotId AND tx.WarehouseId = S.WarehouseId AND tx.QuantityOut > 0
               AND (tx.ReferenceId IS NULL OR tx.ReferenceId <> S.PrepOrderId) AND tx.TransactionDate >= DATEADD(day, -1, S.GivenAt)) t
LEFT JOIN dbo.[User] u ON u.Id = t.CreatedBy
WHERE S.OnHand + @Round < S.InputQuantity
ORDER BY S.PrepDate, S.PrepOrderNumber, t.TransactionDate;
