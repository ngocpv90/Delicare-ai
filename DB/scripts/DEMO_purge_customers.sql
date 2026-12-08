/*
  XÓA HẲN khách hàng [DEMO] + dữ liệu liên quan – anh Phạm yêu cầu 2026-12-08, chấp nhận NGOẠI LỆ luật CLAUDE.md 3.1 (11) "không DELETE hàng loạt"
  và 3.3 "sổ chỉ ghi thêm" (PackagingLedger, DeliveryEvent, ComplaintHistory, ApprovalDecision, AuditChange của chính các bản ghi bị xóa).
  ⚠ CHẠY TAY, KHÔNG nằm trong quy trình cập nhật (deploy/db/scripts.merged) – KHÔNG BAO GIỜ tự chạy khi deploy.
  ⚠ BACKUP DB TRƯỚC KHI CHẠY THẬT. Không hoàn tác được.

  Phạm vi: khách có Customer.Name bắt đầu bằng "[DEMO]" (kể cả khách đã xóa mềm). Khách khác KHÔNG bị chạm.
  Xóa: khách · điểm giao · liên hệ · hợp đồng + suất hợp đồng · bảng giá · gán thực đơn · dự báo · đơn + dòng đơn · yêu cầu đổi món của đơn ·
       giá vốn suất của đơn · lệnh chia suất + kết quả · lệnh giao + điểm dừng + xếp xe + thực hiện + sự kiện giao + biên bản giao nhận + đối soát ·
       phản ánh + lịch sử · thu hồi khay hộp + kiểm tra hàng trả + mẻ vệ sinh + kết quả vệ sinh · sổ khay hộp · yêu cầu duyệt (bước, dòng, quyết định)
       của các chứng từ trên · AuditChange của các bản ghi bị xóa.
  KHÔNG xóa (giữ tồn kho / sản xuất cân): kế hoạch / lệnh / mẻ sản xuất, phiếu xuất, sổ kho. Dòng kế hoạch sản xuất lập từ dòng đơn [DEMO]
       chỉ GỠ liên kết (ProductionPlanLine.OrderLineId = NULL). Tài khoản người dùng không đổi.
  Chặn: lệnh giao [DEMO] có điểm dừng của khách KHÔNG phải [DEMO] → dừng, không xóa gì.

  Chạy thử (cả quá trình trong transaction rồi ROLLBACK – in số dòng từng bảng, KHÔNG ghi):
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=1 -i DB/scripts/DEMO_purge_customers.sql -W -s "|"
  Chạy thật (sau khi backup):
    sqlcmd -S <server> -d <db> -E -b -I -f 65001 -v DryRun=0 -i DB/scripts/DEMO_purge_customers.sql -W -s "|"
  Chạy lại lần 2 = 0 dòng.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @DryRun BIT = $(DryRun);

CREATE TABLE #c (Id UNIQUEIDENTIFIER PRIMARY KEY);   -- khách
CREATE TABLE #ct (Id UNIQUEIDENTIFIER PRIMARY KEY);  -- hợp đồng
CREATE TABLE #loc (Id UNIQUEIDENTIFIER PRIMARY KEY); -- điểm giao
CREATE TABLE #o (Id UNIQUEIDENTIFIER PRIMARY KEY);   -- đơn
CREATE TABLE #ol (Id UNIQUEIDENTIFIER PRIMARY KEY);  -- dòng đơn
CREATE TABLE #d (Id UNIQUEIDENTIFIER PRIMARY KEY);   -- lệnh giao
CREATE TABLE #st (Id UNIQUEIDENTIFIER PRIMARY KEY);  -- điểm dừng
CREATE TABLE #cp (Id UNIQUEIDENTIFIER PRIMARY KEY);  -- phản ánh
CREATE TABLE #cr (Id UNIQUEIDENTIFIER PRIMARY KEY);  -- thu hồi khay hộp
CREATE TABLE #ri (Id UNIQUEIDENTIFIER PRIMARY KEY);  -- kiểm tra hàng trả
CREATE TABLE #cb (Id UNIQUEIDENTIFIER PRIMARY KEY);  -- mẻ vệ sinh
CREATE TABLE #pk (Id UNIQUEIDENTIFIER PRIMARY KEY);  -- lệnh chia suất
CREATE TABLE #pod (Id UNIQUEIDENTIFIER PRIMARY KEY); -- biên bản giao nhận
CREATE TABLE #mcr (Id UNIQUEIDENTIFIER PRIMARY KEY); -- yêu cầu đổi món
CREATE TABLE #ar (Id UNIQUEIDENTIFIER PRIMARY KEY);  -- yêu cầu duyệt
CREATE TABLE #all (Id UNIQUEIDENTIFIER PRIMARY KEY); -- mọi Id bị xóa (cho AuditChange)
CREATE TABLE #r (Step INT IDENTITY(1, 1), Tbl NVARCHAR(100), Rows INT);

INSERT #c SELECT Id FROM dbo.Customer WHERE Name LIKE N'\[DEMO\]%' ESCAPE N'\';
INSERT #ct SELECT Id FROM dbo.Contract WHERE CustomerId IN (SELECT Id FROM #c);
INSERT #loc SELECT Id FROM dbo.CustomerDeliveryLocation WHERE CustomerId IN (SELECT Id FROM #c);
INSERT #o SELECT Id FROM dbo.[Order] WHERE CustomerId IN (SELECT Id FROM #c) OR ContractId IN (SELECT Id FROM #ct);
INSERT #ol SELECT Id FROM dbo.OrderLine WHERE OrderId IN (SELECT Id FROM #o);
INSERT #d SELECT Id FROM dbo.DeliveryOrder WHERE CustomerId IN (SELECT Id FROM #c) OR OrderId IN (SELECT Id FROM #o);
INSERT #st SELECT Id FROM dbo.DeliveryStop WHERE CustomerId IN (SELECT Id FROM #c) OR DeliveryOrderId IN (SELECT Id FROM #d);
INSERT #cp SELECT Id FROM dbo.CustomerComplaint WHERE CustomerId IN (SELECT Id FROM #c) OR OrderId IN (SELECT Id FROM #o) OR DeliveryOrderId IN (SELECT Id FROM #d);
INSERT #cr SELECT Id FROM dbo.ContainerReturn WHERE CustomerId IN (SELECT Id FROM #c) OR DeliveryOrderId IN (SELECT Id FROM #d);
INSERT #ri SELECT Id FROM dbo.ReturnInspection WHERE ContainerReturnId IN (SELECT Id FROM #cr);
INSERT #cb SELECT Id FROM dbo.CleaningBatche WHERE ReturnInspectionId IN (SELECT Id FROM #ri);
INSERT #pk SELECT Id FROM dbo.PackingOrder WHERE OrderId IN (SELECT Id FROM #o);
INSERT #pod SELECT Id FROM dbo.ProofOfDeliverie WHERE DeliveryOrderId IN (SELECT Id FROM #d);
INSERT #mcr SELECT Id FROM dbo.MenuChangeRequest WHERE OrderId IN (SELECT Id FROM #o);
INSERT #ar SELECT Id FROM dbo.ApprovalRequest
WHERE BusinessId IN (SELECT Id FROM #c UNION SELECT Id FROM #ct UNION SELECT Id FROM #o UNION SELECT Id FROM #d UNION SELECT Id FROM #cp
                     UNION SELECT Id FROM #cr UNION SELECT Id FROM #mcr);

-- Chặn: lệnh giao / điểm dừng dùng chung với khách thật.
IF EXISTS (SELECT 1 FROM dbo.DeliveryStop WHERE Id IN (SELECT Id FROM #st) AND CustomerId IS NOT NULL AND CustomerId NOT IN (SELECT Id FROM #c))
    THROW 50201, N'Có lệnh giao [DEMO] chứa điểm dừng của khách KHÔNG phải [DEMO] – dừng, không xóa gì. Kiểm tra tay trước.', 1;
IF EXISTS (SELECT 1 FROM dbo.[Order] WHERE Id IN (SELECT Id FROM #o) AND CustomerId NOT IN (SELECT Id FROM #c))
    THROW 50202, N'Có đơn của khách KHÔNG phải [DEMO] gắn hợp đồng [DEMO] – dừng, không xóa gì.', 1;

INSERT #all SELECT Id FROM #c UNION SELECT Id FROM #ct UNION SELECT Id FROM #loc UNION SELECT Id FROM #o UNION SELECT Id FROM #ol
    UNION SELECT Id FROM #d UNION SELECT Id FROM #st UNION SELECT Id FROM #cp UNION SELECT Id FROM #cr UNION SELECT Id FROM #ri
    UNION SELECT Id FROM #cb UNION SELECT Id FROM #pk UNION SELECT Id FROM #pod UNION SELECT Id FROM #mcr UNION SELECT Id FROM #ar;

BEGIN TRANSACTION;
-- Yêu cầu duyệt
DELETE FROM dbo.ApprovalDecision WHERE ApprovalRequestId IN (SELECT Id FROM #ar); INSERT #r VALUES (N'ApprovalDecision', @@ROWCOUNT);
DELETE FROM dbo.ApprovalItem WHERE ApprovalRequestId IN (SELECT Id FROM #ar);     INSERT #r VALUES (N'ApprovalItem', @@ROWCOUNT);
DELETE FROM dbo.ApprovalStep WHERE ApprovalRequestId IN (SELECT Id FROM #ar);     INSERT #r VALUES (N'ApprovalStep', @@ROWCOUNT);
DELETE FROM dbo.ApprovalRequest WHERE Id IN (SELECT Id FROM #ar);                 INSERT #r VALUES (N'ApprovalRequest', @@ROWCOUNT);
-- Khay hộp thu hồi → kiểm tra → vệ sinh
-- Sổ khay hộp "Sẵn sàng dùng lại" (AVAILABLE) chỉ gắn số mẻ vệ sinh (ReferenceNo), không có khách → xóa theo số mẻ, TRƯỚC khi xóa mẻ.
DELETE FROM dbo.PackagingLedger WHERE CustomerId IS NULL AND ReferenceNo IN (SELECT CleaningBatchNumber FROM dbo.CleaningBatche WHERE Id IN (SELECT Id FROM #cb)); INSERT #r VALUES (N'PackagingLedger (theo mẻ vệ sinh)', @@ROWCOUNT);
-- Dọn dòng mồ côi bản trước của script để lại: AVAILABLE, không khách, số mẻ VS- không còn mẻ nào (số mẻ có thể bị cấp lại → trùng).
DELETE FROM dbo.PackagingLedger WHERE CustomerId IS NULL AND TransactionType = N'AVAILABLE' AND ReferenceNo LIKE N'VS-%'
    AND NOT EXISTS (SELECT 1 FROM dbo.CleaningBatche b WHERE b.CleaningBatchNumber = PackagingLedger.ReferenceNo); INSERT #r VALUES (N'PackagingLedger (mồ côi)', @@ROWCOUNT);
DELETE FROM dbo.CleaningChecklistResult WHERE CleaningBatchId IN (SELECT Id FROM #cb); INSERT #r VALUES (N'CleaningChecklistResult', @@ROWCOUNT);
DELETE FROM dbo.CleaningBatche WHERE Id IN (SELECT Id FROM #cb);                  INSERT #r VALUES (N'CleaningBatche', @@ROWCOUNT);
DELETE FROM dbo.ReturnInspection WHERE Id IN (SELECT Id FROM #ri);                INSERT #r VALUES (N'ReturnInspection', @@ROWCOUNT);
DELETE FROM dbo.ContainerReturn WHERE Id IN (SELECT Id FROM #cr);                 INSERT #r VALUES (N'ContainerReturn', @@ROWCOUNT);
-- Phản ánh
DELETE FROM dbo.ComplaintHistory WHERE ComplaintId IN (SELECT Id FROM #cp);       INSERT #r VALUES (N'ComplaintHistory', @@ROWCOUNT);
DELETE FROM dbo.CustomerComplaint WHERE Id IN (SELECT Id FROM #cp);               INSERT #r VALUES (N'CustomerComplaint', @@ROWCOUNT);
-- Giao hàng
DELETE FROM dbo.OrderReconciliation WHERE OrderId IN (SELECT Id FROM #o) OR ProofOfDeliveryId IN (SELECT Id FROM #pod); INSERT #r VALUES (N'OrderReconciliation', @@ROWCOUNT);
DELETE FROM dbo.ProofOfDeliverie WHERE Id IN (SELECT Id FROM #pod);               INSERT #r VALUES (N'ProofOfDeliverie', @@ROWCOUNT);
DELETE FROM dbo.DeliveryEvent WHERE DeliveryOrderId IN (SELECT Id FROM #d) OR DeliveryStopId IN (SELECT Id FROM #st); INSERT #r VALUES (N'DeliveryEvent', @@ROWCOUNT);
DELETE FROM dbo.DeliveryExecution WHERE DeliveryOrderId IN (SELECT Id FROM #d);   INSERT #r VALUES (N'DeliveryExecution', @@ROWCOUNT);
DELETE FROM dbo.DeliveryLoading WHERE DeliveryOrderId IN (SELECT Id FROM #d);     INSERT #r VALUES (N'DeliveryLoading', @@ROWCOUNT);
DELETE FROM dbo.DeliveryStop WHERE Id IN (SELECT Id FROM #st);                    INSERT #r VALUES (N'DeliveryStop', @@ROWCOUNT);
DELETE FROM dbo.DeliveryOrder WHERE Id IN (SELECT Id FROM #d);                    INSERT #r VALUES (N'DeliveryOrder', @@ROWCOUNT);
-- Chia suất, sổ khay hộp, giá vốn suất
DELETE FROM dbo.PackingResult WHERE PackingOrderId IN (SELECT Id FROM #pk);       INSERT #r VALUES (N'PackingResult', @@ROWCOUNT);
DELETE FROM dbo.PackingOrder WHERE Id IN (SELECT Id FROM #pk);                    INSERT #r VALUES (N'PackingOrder', @@ROWCOUNT);
DELETE FROM dbo.PackagingLedger WHERE CustomerId IN (SELECT Id FROM #c) OR OrderId IN (SELECT Id FROM #o) OR DeliveryLocationId IN (SELECT Id FROM #loc); INSERT #r VALUES (N'PackagingLedger', @@ROWCOUNT);
DELETE FROM dbo.MealCost WHERE OrderId IN (SELECT Id FROM #o) OR OrderLineId IN (SELECT Id FROM #ol); INSERT #r VALUES (N'MealCost', @@ROWCOUNT);
-- Kế hoạch sản xuất: chỉ gỡ liên kết (giữ sản xuất / tồn kho cân)
UPDATE dbo.ProductionPlanLine SET OrderLineId = NULL WHERE OrderLineId IN (SELECT Id FROM #ol); INSERT #r VALUES (N'ProductionPlanLine (gỡ OrderLineId)', @@ROWCOUNT);
-- Đơn hàng
DELETE FROM dbo.MenuChangeRequest WHERE Id IN (SELECT Id FROM #mcr);              INSERT #r VALUES (N'MenuChangeRequest', @@ROWCOUNT);
DELETE FROM dbo.OrderLine WHERE Id IN (SELECT Id FROM #ol);                       INSERT #r VALUES (N'OrderLine', @@ROWCOUNT);
DELETE FROM dbo.[Order] WHERE Id IN (SELECT Id FROM #o);                          INSERT #r VALUES (N'Order', @@ROWCOUNT);
-- Dự báo, thực đơn, giá, hợp đồng
DELETE FROM dbo.Forecast WHERE CustomerId IN (SELECT Id FROM #c) OR DeliveryLocationId IN (SELECT Id FROM #loc); INSERT #r VALUES (N'Forecast', @@ROWCOUNT);
DELETE FROM dbo.MenuAssignment WHERE CustomerId IN (SELECT Id FROM #c) OR ContractId IN (SELECT Id FROM #ct) OR DeliveryLocationId IN (SELECT Id FROM #loc); INSERT #r VALUES (N'MenuAssignment', @@ROWCOUNT);
DELETE FROM dbo.PricePolicie WHERE CustomerId IN (SELECT Id FROM #c) OR ContractId IN (SELECT Id FROM #ct); INSERT #r VALUES (N'PricePolicie', @@ROWCOUNT);
DELETE FROM dbo.ContractMeal WHERE ContractId IN (SELECT Id FROM #ct);            INSERT #r VALUES (N'ContractMeal', @@ROWCOUNT);
DELETE FROM dbo.Contract WHERE Id IN (SELECT Id FROM #ct);                        INSERT #r VALUES (N'Contract', @@ROWCOUNT);
-- Khách
DELETE FROM dbo.CustomerContact WHERE CustomerId IN (SELECT Id FROM #c);          INSERT #r VALUES (N'CustomerContact', @@ROWCOUNT);
DELETE FROM dbo.CustomerDeliveryLocation WHERE Id IN (SELECT Id FROM #loc);       INSERT #r VALUES (N'CustomerDeliveryLocation', @@ROWCOUNT);
DELETE FROM dbo.Customer WHERE Id IN (SELECT Id FROM #c);                         INSERT #r VALUES (N'Customer', @@ROWCOUNT);
-- Nhật ký thay đổi của các bản ghi đã xóa
DELETE FROM dbo.AuditChange WHERE IdChange IN (SELECT Id FROM #all);              INSERT #r VALUES (N'AuditChange', @@ROWCOUNT);

SELECT Tbl AS [Bảng], Rows AS [Số dòng] FROM #r ORDER BY Step;
SELECT SUM(Rows) AS [Tổng dòng], CASE WHEN @DryRun = 1 THEN N'CHẠY THỬ – đã ROLLBACK, không ghi gì' ELSE N'ĐÃ XÓA THẬT (COMMIT)' END AS [Kết quả] FROM #r;

IF @DryRun = 1 ROLLBACK TRANSACTION; ELSE COMMIT TRANSACTION;
