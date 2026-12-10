# DSX-1 – Đối soát suất ăn thành bảng điều khiển đối soát (D-176)

Màn `crm-reconciliation` (`modules/sales.js`: `reconBoard`, `rcDraw`, `rcTable`, `rcExport`; giữ `rcConfirm`, `rcResult`, `rcLine`). Mockup duyệt: `assets/reconciliation-mockup.html` (bản 2 – thay bản UI-6.8).

| Phần | Cách làm |
|---|---|
| Dữ liệu | `OrderReconciliation/GetBoard` **không đổi** – listRow đã có `delivered`, `unitAmount`, `tab`, `source`, `confirmed`. Trạng thái hiển thị tính ở trình duyệt: Đã chốt → Đã xác nhận (tab Chờ chốt, kể cả đơn chênh lệch đã xác nhận) → Chênh lệch → Chờ xác nhận. |
| Đầu trang | Kỳ 7 ngày / 30 ngày / Tháng này + ‹ › + Khách hàng (lớp `.rc-ctl` chèn giữa tên màn và nút); nút Bảng kê tháng (quyền xem `crm-billing`), Xuất Excel (CSV các đơn đang lọc). Đoạn giới thiệu cũ chuyển vào HDSD (nút ?). |
| Hàng 1 | Doanh thu đối soát (4 số tiền + thanh chia) + Việc đối soát (①②③, nút chính). Quyền chốt = Sửa đối soát **và** xem Bảng kê tháng (PROPOSED – BA/PO CONFIRM; máy chủ không đổi). Người Sửa khác: Xác nhận N đơn khớp số, khối Việc đứng trước. |
| Biểu đồ | `UI.chart` thêm tùy chọn dùng chung (không đổi biểu đồ khác): `onPick(i)` bấm cột / thanh, `topText(i) → {t, c}` chữ trên cột / cuối thanh, `marks(i)` chấm dưới cột, `gaps[i] → {t, c}` chữ giữa 2 thanh ngang, series `colors` màu từng thanh. |
| Hàng 3 | Điểm giao hụt nhiều nhất (top 6) + Giảm trừ lỗi Delicare theo lý do – tính từ listRow, bấm → lọc. |
| Bảng | Tab trong khung (D-173 b2), ô tìm không dấu, thẻ lọc ✕, thanh thao tác khi chọn, cột Giao, trạng thái + nguồn, dòng tổng, chân bảng D-173 e2 (mặc định 20, nhớ `dl.size.crm-reconciliation`), lớp `no-card` (điện thoại cuộn ngang). Cách nhập UI-6.8 giữ nguyên. |
| Mở màn | Chốt → Có chênh lệch; Sửa → Chờ xác nhận; Xem → Tất cả; nhận `?tab=`; giữ kỳ / khách / tab khi quay lại. |
