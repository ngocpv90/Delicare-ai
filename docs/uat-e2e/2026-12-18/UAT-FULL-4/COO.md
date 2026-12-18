# UAT-FULL-4 – COO (uat.coo) – 18/12/2026

**Kết luận vai:** Một phần – E09 duyệt / từ chối một phần đạt; hạn duyệt và thứ tự sai (COO4-E09-1); E24 Hao hụt khâu Nấu −62,4 % (HHN4-E24-1).

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **42** mục / mong đợi 42 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Giao việc · Bảng điều hành · Hao hụt & nhà cung cấp · Phê duyệt5 · Trung tâm Agent · Khách hàng · Hợp đồng · Đăng ký suất tuần · Đơn hàng theo ngày · Đối soát suất ăn · Phản ánh khách hàng · Chứng từ kế toán · Bảng kê thanh toán · Chốt sổ tháng · Thực đơn tuần · Món ăn · Kế hoạch & phiếu mua · Đơn mua hàng · Nhà cung cấp · Nguyên liệu · Việc kho hôm nay · Tình trạng kho · Chứng từ kho · Bếp hôm nay · Chia suất & đóng gói · Kế hoạch sản xuất · Sổ sản xuất · Ghi ATTP hôm nay · Hậu kiểm QA · Sự cố nhà cung cấp · Sổ ATTP · Giao hàng hôm nay · Chuyến của tôi · Sổ giao hàng · Nhân viên · Phân ca · Chấm công · Nghỉ & đổi ca · Danh mục · Kho tri thức · Tin nhắn & bot
- Trang đầu: [079-coo-trang-dau-1366.png](img/flow/079-coo-trang-dau-1366.png), [079-coo-trang-dau-390.png](img/flow/079-coo-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/task-board` | Không có màn này (mã màn không tồn tại) → về Trang chủ |

## Các bước luồng đã chạy

| # | Bước | Thao tác | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|---|
| 16 | E09 | Trang chủ › Việc tôi cần làm | Thẻ gộp "Duyệt 4 Phiếu mua – 1 NCC · giao 12/12, 1 NCC · giao 17/12, 3 NCC · giao 14/12… và 1 yêu cầu" – phiếu giao ngày mai PM-261218-0020 nằm trong "và 1 yêu cầu" | Có vấn đề | [017-coo-e09-trang-chu-1366](img/flow/017-coo-e09-trang-chu-1366.png) |
| 17 | E09 | Phê duyệt › PM-261218-0020 › Xem chi tiết | 7 NCC × 19/12, 71.765.232 đ; nhãn "Còn 48 giờ" dù hạn gửi NCC 20:00 hôm nay; đứng cuối sau 3 phiếu cũ quá hạn 4–6 ngày | Có vấn đề | [018-coo-e09-pm-chi-tiet-1366](img/flow/018-coo-e09-pm-chi-tiet-1366.png) |
| 18 | E09 | Mở chứng từ › bỏ chọn HTX Đông Cao → Duyệt phần đã chọn; HTX → Từ chối phần đã chọn (lý do bắt buộc) | "Đã duyệt 6 phần … còn 1 phần" → PO-261218-0020…0025 Đã duyệt; HTX Từ chối (PO-261218-0026 Hủy); phiếu "Duyệt một phần" | Đạt | [019-coo-e09-duyet-6-phan-1366](img/flow/019-coo-e09-duyet-6-phan-1366.png), [020-coo-e09-tu-choi-1-phan-1366](img/flow/020-coo-e09-tu-choi-1-phan-1366.png) |
| 48 | E24 | Bảng điều hành 18/12 (2,0 s) + Hao hụt & nhà cung cấp (3,7 s, HHN-1) | Mở được, số khớp màn nghiệp vụ ở các ô đối chiếu được: Phản ánh đang mở 100 (= log-complaint Mới 100), Duyệt chờ 5 (4 quá hạn), Chờ QA hậu kiểm 428/380 quá hạn (≈ màn Hậu kiểm 424/378 + phát sinh trong ngày). Vấn đề: Hao hụt khâu 3. Nấu hiện “-62,4 % · chuẩn 3 %” kèm “✓ không có hao hụt” (số âm vô nghĩa – thực xuất < định mức vì mẻ đóng gói chưa xuất NL); khâu 5. Kho 3,31 tỷ = 44,3 % (hủy 221 mặt hàng, phần lớn lô [DEMO] hết hạn) làm tổng hao hụt 44,5 % giá trị nhập; bảng Định mức vs thực xuất toàn dòng [DEMO]. “Việc của tôi: 4 (3 gấp)” khác “Cảnh báo & công việc 10 việc” | Có vấn đề | [073-coo-e24-dash-exec-1366](img/flow/073-coo-e24-dash-exec-1366.png), [074-coo-e24-dash-waste-1366](img/flow/074-coo-e24-dash-waste-1366.png), [075-coo-e24-waste-nau-1366](img/flow/075-coo-e24-waste-nau-1366.png) |

## Vấn đề của vai

| Mã | Mức | Màn | Mô tả | Nghi nguyên nhân | Mã cũ |
|---|---|---|---|---|---|
| COO4-E09-1 | 🟡 | Trang chủ / Phê duyệt | PM-261218-0020 (giao ngày mai, hạn gửi NCC 20:00 hôm nay) nhãn "Còn 48 giờ", đứng cuối sau 3 phiếu cũ; thẻ Trang chủ gộp vào "… và 1 yêu cầu". | Hạn duyệt tính theo SLA chung, không theo hạn gửi NCC; sắp xếp theo ngày tạo. | COO3-E09-1 |
| COO4-E09-2 | ⚪ | Phê duyệt | PM-261210-0012 (giao 12/12) và phiếu 12/12 vẫn Chờ duyệt ở COO / CEO, quá hạn 4–6 ngày. | Không tự hết hạn yêu cầu duyệt khi ngày giao đã qua. | COO3-E09-2 |
| HHN4-E24-1 | 🟡 | Hao hụt & nhà cung cấp | Khâu 3. Nấu hiện "-62,4 % · chuẩn 3 %" kèm "✓ không có hao hụt" (tỷ lệ âm vô nghĩa – thực xuất < định mức vì mẻ đóng gói chưa xuất NL); khâu 5. Kho 3,31 tỷ = 44,3 % (hủy 221 mặt hàng, phần lớn lô [DEMO] hết hạn) → tổng hao hụt 44,5 % giá trị nhập; bảng Định mức vs thực xuất toàn [DEMO]. | Tỷ lệ khâu Nấu không chặn dưới 0 / không loại mẻ chưa xuất; [DEMO] full-flow. | CEO3-E24-4 (khác gốc) |
| CEO4-E24-2 | 🟡 | Bảng điều hành | "Khay sạch thiếu cho ngày mai – Khay inox thiếu 8.839"; "Việc của tôi: 4 (3 gấp)" khác "Cảnh báo & công việc 10 việc" cùng màn. | Số khay tính theo toàn bộ suất kế hoạch; hai bộ đếm khác nguồn. | CEO3-E24-2 |

