/* PREP-2 (D-194 gói 4 – UAT 13/12 KIT-E12-4, WH-E11-1, WH-E13-1/2): tự kiểm toàn vẹn sơ chế & số lẻ khi nhận. CHỈ ĐỌC.
   Kỳ vọng sau chuyển đổi (PrepOrder/RepairLines + PurchaseOrder/SettleRemainders):
     1) TRUNG_DONG_NHAP = 0 (một dòng phiếu nhận chỉ nằm ở 1 dòng phiếu sơ chế chưa hủy);
     2) DONG_SO_LE      = 0 (dòng nhập ≤ 0,001 ở phiếu sơ chế Nháp);
     3) PO_SO_LE        = 0 (đơn mua "Nhận một phần" mà mọi dòng chỉ còn thiếu ≤ max(0,001; 0,1 % số đặt) – ngưỡng mặc định Receiving:Rounding*).
   Chạy: sqlcmd -S <server> -d AppDelicare -E -I -f 65001 -i DB/scripts/CHECK_prep_integrity.sql */
SET NOCOUNT ON;
DECLARE @RoundQty decimal(18, 4) = 0.001, @RoundPct decimal(18, 4) = 0.1;

SELECT N'TRUNG_DONG_NHAP' AS Kiem, COUNT(*) AS SoNhom
FROM (SELECT l.GoodsReceiptLineId
      FROM dbo.PrepOrderLine l JOIN dbo.PrepOrder p ON p.Id = l.PrepOrderId
      WHERE l.IsDeleted = 0 AND p.IsDeleted = 0 AND p.Status <> N'Cancelled' AND l.GoodsReceiptLineId IS NOT NULL
      GROUP BY l.GoodsReceiptLineId HAVING COUNT(*) > 1) d
UNION ALL
SELECT N'DONG_SO_LE', COUNT(*)
FROM dbo.PrepOrderLine l JOIN dbo.PrepOrder p ON p.Id = l.PrepOrderId
WHERE l.IsDeleted = 0 AND p.IsDeleted = 0 AND p.Status = N'Draft' AND l.InputQuantity <= @RoundQty
UNION ALL
SELECT N'PO_SO_LE', COUNT(*)
FROM dbo.PurchaseOrder po
WHERE po.IsDeleted = 0 AND po.Status = N'PartiallyReceived'
  AND NOT EXISTS (
      SELECT 1 FROM dbo.PurchaseOrderLine pl
      OUTER APPLY (SELECT SUM(gl.AcceptedQuantity) AS Got
                   FROM dbo.GoodsReceipt r JOIN dbo.GoodsReceiptLine gl ON gl.GoodsReceiptId = r.Id
                   WHERE r.PurchaseOrderId = po.Id AND r.IsDeleted = 0 AND gl.IsDeleted = 0 AND r.Status = N'Posted' AND gl.IngredientId = pl.IngredientId) t
      WHERE pl.PurchaseOrderId = po.Id AND pl.IsDeleted = 0
        AND ISNULL(t.Got, 0) < pl.Quantity - (CASE WHEN ABS(pl.Quantity) * @RoundPct / 100 > @RoundQty THEN ABS(pl.Quantity) * @RoundPct / 100 ELSE @RoundQty END))
  AND EXISTS (SELECT 1 FROM dbo.PurchaseOrderLine pl WHERE pl.PurchaseOrderId = po.Id AND pl.IsDeleted = 0);
