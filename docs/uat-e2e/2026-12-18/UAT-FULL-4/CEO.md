# UAT-FULL-4 – CEO (uat.ceo) – 18/12/2026

**Kết luận vai:** Đạt – E02 duyệt hợp đồng từ Trang chủ / Phê duyệt; E24 Giá vốn & lãi gộp mở được (số bị [DEMO] chi phối – CEO4-E24-1). Còn 3 phiếu mua quá hạn chờ duyệt (COO4-E09-2).

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **42** mục / mong đợi 42 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Giao việc · Bảng điều hành · Hao hụt & nhà cung cấp · Phê duyệt3 · Trung tâm Agent · Khách hàng · Hợp đồng · Đăng ký suất tuần · Đơn hàng theo ngày · Đối soát suất ăn · Phản ánh khách hàng · Chứng từ kế toán · Bảng kê thanh toán · Chốt sổ tháng · Thực đơn tuần · Món ăn · Kế hoạch & phiếu mua · Đơn mua hàng · Nhà cung cấp · Nguyên liệu · Việc kho hôm nay · Tình trạng kho · Chứng từ kho · Bếp hôm nay · Chia suất & đóng gói · Kế hoạch sản xuất · Sổ sản xuất · Ghi ATTP hôm nay · Hậu kiểm QA · Sự cố nhà cung cấp · Sổ ATTP · Giao hàng hôm nay · Chuyến của tôi · Sổ giao hàng · Nhân viên · Phân ca · Chấm công · Nghỉ & đổi ca · Danh mục · Kho tri thức · Tin nhắn & bot
- Trang đầu: [077-ceo-trang-dau-1366.png](img/flow/077-ceo-trang-dau-1366.png), [077-ceo-trang-dau-390.png](img/flow/077-ceo-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/task-board` | Không có màn này (mã màn không tồn tại) → về Trang chủ |

## Các bước luồng đã chạy

| # | Bước | Thao tác | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|---|
| 5 | E02 | Đăng nhập → Trang chủ (HOME-1) | Trang chủ 4,0 s; Việc tôi cần làm có thẻ "Duyệt Hợp đồng: Công ty TNHH [UAT-E2E] Thử Luồng 4 · 2 loại suất" với nút Từ chối / Duyệt; Việc được giao toàn công ty 14 việc – có việc giao cho vai ngừng (Chăm sóc khách hàng, Mua hàng) | Đạt | [006-ceo-e02-trang-chu-1366](img/flow/006-ceo-e02-trang-chu-1366.png) |
| 6 | E02 | Phê duyệt (2,0 s) › Hợp đồng HD-261218-007 › Xem chi tiết | Có Giá vốn chuẩn BQ 27.287 đ / suất, so từng loại suất (+4.713 / +7.713), tiến trình; còn 3 phiếu mua cũ quá hạn 4–6 ngày (PM-261210-0012 giao 12/12) | Đạt | [007-ceo-e02-hd-chi-tiet-1366](img/flow/007-ceo-e02-hd-chi-tiet-1366.png) |
| 7 | E02 | Bấm Duyệt | "Đã duyệt HD-261218-007"; còn 3 chờ | Đạt | [008-ceo-e02-da-duyet-1366](img/flow/008-ceo-e02-da-duyet-1366.png) |
| 49 | E24 | CEO 42 mục menu; Trang chủ cả chuỗi 12 khâu; Bảng điều hành › Giá vốn & lãi gộp tháng 12 | Giá vốn NL / suất 62.234 ₫, tỷ lệ NL / DT 176,4 %, lãi sau NL -244,76 tr – do khách [DEMO] (NL/suất 63.047 ₫ > giá bán 35.283 ₫) chi phối. CEO còn 3 phiếu mua chờ duyệt từ 12/12 (quá hạn, COO3-E09-2 cùng gốc). Thẻ tạm giữ “Quýt … Cảm quan: thịt có mùi lạ” (dữ liệu lượt cũ) | Có vấn đề | [076-ceo-e24-gia-von-1366](img/flow/076-ceo-e24-gia-von-1366.png) |

## Vấn đề của vai

| Mã | Mức | Màn | Mô tả | Nghi nguyên nhân | Mã cũ |
|---|---|---|---|---|---|
| CEO4-E24-1 | ⚪ | Bảng điều hành › Giá vốn & lãi gộp | NL / DT 176,4 %, lãi sau NL −244,76 tr do HĐ [DEMO] (NL 63.047 ₫ > giá 35.283 ₫). | [DEMO] full-flow. | ACC3-E23-4 |

