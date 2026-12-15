# UAT-FULL-3 – FIN-HR (uat.fin-hr) – 14/12/2026

**Kết luận vai:** Đạt – quét màn + quyền âm đạt; Việc của tôi 16,6 s (G3-HN-1)

## Quét màn (3.Z)

- Đăng nhập form thật: 2029 ms
- Menu: 14 màn; mở chậm > 3 s: hr-my 16551 ms; bị chặn dù có trên menu: không có; chữ kỹ thuật (bộ lọc nhanh): không có.
- Trang đầu / Việc của tôi (1366 · 820 · 390): [001-fin-hr-viec-cua-toi-1366](img/fin-hr/001-fin-hr-viec-cua-toi-1366.png), [002-fin-hr-viec-cua-toi-820](img/fin-hr/002-fin-hr-viec-cua-toi-820.png), [003-fin-hr-viec-cua-toi-390](img/fin-hr/003-fin-hr-viec-cua-toi-390.png) – chuông 1.

| Màn | Giờ mở (ms) | Ảnh |
|---|---|---|
| Việc của tôi (hr-my) | 16551 | [004-fin-hr-hr-my-1366](img/fin-hr/004-fin-hr-hr-my-1366.png) |
| Phê duyệt (wf-inbox) | 1348 | [005-fin-hr-wf-inbox-1366](img/fin-hr/005-fin-hr-wf-inbox-1366.png) |
| Trung tâm Agent (ai-agents) | 1850 | [006-fin-hr-ai-agents-1366](img/fin-hr/006-fin-hr-ai-agents-1366.png) |
| Nhân viên (adm-employee) | 1528 | [007-fin-hr-adm-employee-1366](img/fin-hr/007-fin-hr-adm-employee-1366.png) |
| Phân ca (hr-shift-assign) | 1708 | [008-fin-hr-hr-shift-assign-1366](img/fin-hr/008-fin-hr-hr-shift-assign-1366.png) |
| Chấm công (hr-attendance) | 1290 | [009-fin-hr-hr-attendance-1366](img/fin-hr/009-fin-hr-hr-attendance-1366.png) |
| Nghỉ & đổi ca (hr-leave) | 1221 | [010-fin-hr-hr-leave-1366](img/fin-hr/010-fin-hr-hr-leave-1366.png) |
| Tổng quan danh mục (sys-catalog) | 1225 | [011-fin-hr-sys-catalog-1366](img/fin-hr/011-fin-hr-sys-catalog-1366.png) |
| Công ty & đơn vị (adm-orgunit) | 1177 | [012-fin-hr-adm-orgunit-1366](img/fin-hr/012-fin-hr-adm-orgunit-1366.png) |
| Chức vụ (adm-position) | 1377 | [013-fin-hr-adm-position-1366](img/fin-hr/013-fin-hr-adm-position-1366.png) |
| Ca làm việc (hr-shift) | 1085 | [014-fin-hr-hr-shift-1366](img/fin-hr/014-fin-hr-hr-shift-1366.png) |
| Kho tri thức (knowledge) | 1162 | [015-fin-hr-knowledge-1366](img/fin-hr/015-fin-hr-knowledge-1366.png) |
| Hướng dẫn sử dụng (user-guide) | 1142 | [016-fin-hr-user-guide-1366](img/fin-hr/016-fin-hr-user-guide-1366.png) |
| Liên kết tài khoản chat (int-identity) | 1257 | [017-fin-hr-int-identity-1366](img/fin-hr/017-fin-hr-int-identity-1366.png) |

## Các bước đã chạy

| # | Bước | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|
| 1 | 3.Z quyền âm: dán URL 13 màn nhạy cảm không có trong menu | Tất cả bị chặn (adm-user:chặn, adm-usergroup:chặn, acc-voucher:chặn, crm-billing:chặn, scm-po:chặn, scm-purchase:chặn, scm-today:chặn, prod-kitchen-today:chặn, dash-exec:chặn, crm-contract:chặn, qc-inspection:chặn, log-route:chặn, int-outbound:chặn) | Đạt |  |
| 2 | FIN-HR 3.18 A Việc của tôi (hr-my) | 16512 ms · nút: ? / Vào ca / Xin đổi ca / Tạo đơn nghỉ / Tạo mã liên kết · Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. CỦA RIÊNG TÔI Chấm công hôm nay Vào ca / ra ca bằng vị trí hiện tại của thiết bị [UAT] Hồ Văn Tuấn NV-00172 Vào ca Ngày Ca Giờ kế hoạch Vào ca Ra ca Trạng thái 14/12/2026 HC Hành chính 08:00–17:00 – – Kế hoạch Ca c | Đạt | [235-fin-hr-fin-hr-hr-my-1366](img/flow/235-fin-hr-fin-hr-hr-my-1366.png) |
| 3 | FIN-HR 3.18 B1 Nghỉ & đổi ca (hr-leave) | 1427 ms · nút: ? / Tạo đơn / Đơn / Lịch nghỉ / Chờ duyệt / Đã duyệt / Từ chối / hủy / Tất cả / Mọi loại / Xin nghỉ / Đổi ca / Nhường ca · Trang chủ › Nhân sự › Nghỉ & đổi ca Nghỉ & đổi ca? Nghỉ & đổi ca Tạo đơn Chờ duyệt 0 0 nghỉ · 0 đổi ca Nghỉ hôm nay 0 Nghỉ 7 ngày tới 1 người 2 ngày công Ca trống do nghỉ 2 Đơn Lịch nghỉ Chờ duyệt Đã duyệt Từ chối / hủy Tất cả · Mọi loại Xin nghỉ Đổi ca Nhường ca Không có đơn. | Đạt | [236-fin-hr-fin-hr-hr-leave-1366](img/flow/236-fin-hr-fin-hr-hr-leave-1366.png) |
| 4 | FIN-HR 3.18 B2 Phân ca (hr-shift-assign) | 1500 ms · nút: ? / Sao chép tuần trước / Phân ca hàng loạt / Chốt & gửi lịch / ◀ / ▶ / Tuần sau / SANG_6H 06:00–09:00 / HC 08:00–17:00 / TRUA 10:30–13:30 / TOI 16:30–19:30 / DEM_23H 23:00–01:00 / Bỏ ca · Trang chủ › Nhân sự › Phân ca Phân ca? Phân ca Sao chép tuần trước Phân ca hàng loạt Chốt & gửi lịch ◀ Tuần 14/12 – 20/12/2026 ▶ Tuần sau Nháp · 189 ca chưa chốt Ca đã phân (tuần) 203 Ca thiếu người 140 bấm để xem Người chưa có ca 143 từ hôm nay Ca chưa chốt 189 Mọi chức vụ Giám đốc Quản lý Dữ liệu Hệ thống Trợ lý & phiên dịch Trưởng phòng Nhân sự HCNS Tổng hợp HCNS (Remote) Kế toán Trưởng Kế  | Đạt | [237-fin-hr-fin-hr-hr-shift-assign-1366](img/flow/237-fin-hr-fin-hr-hr-shift-assign-1366.png) |
| 5 | FIN-HR 3.18 B3 Chấm công (hr-attendance) | 1547 ms · nút: ? / Xuất bảng công / Hôm nay / Bảng công / Sổ chấm công / SANG_6H 06:00–09:00 · đã xong · 0/5 / TRUA 07:59–17:33 · đang diễn ra · 14/14 / HC 08:00–17:00 · đang diễn ra · 0/26 / Bổ sung giờ · Trang chủ › Nhân sự › Chấm công Chấm công? Chấm công Xuất bảng công Hôm nay Bảng công Sổ chấm công SANG_6H 06:00–09:00 · đã xong · 0/5 TRUA 07:59–17:33 · đang diễn ra · 14/14 HC 08:00–17:00 · đang diễn ra · 0/26 Có mặt 14 / 14 Chưa vào ca (quá giờ) 0 Đi muộn 140 phút Cần xử lý 52 3 ngày gần nhất Chưa vào ca 0 Không có Đã vào ca 14 [DEMO] Nguyễn Văn Bếp DEMOKKVA13-NV1 08:09 NV-00277 · 0914080 | Đạt | [238-fin-hr-fin-hr-hr-attendance-1366](img/flow/238-fin-hr-fin-hr-hr-attendance-1366.png) |
| 6 | FIN-HR 3.18 B4 Nhân viên (adm-employee) | 1859 ms · nút: ? / Đối chiếu tài khoản · 157 / Thêm nhân viên / Tất cả 188 / Chưa có tài khoản 157 / Chưa liên kết bot 188 / Mới vào (≤ 30 ngày) 30 / Trạng thái 1 ▾ / Đơn vị ▾ / Chức vụ ▾ / Tài khoản ▾ / ✕ / Xóa tất cả / Yêu cầu cấp tài khoản / ‹ / 1 / 2 / 10 / › · Trang chủ › Nhân sự › Nhân viên Nhân viên? Đối chiếu tài khoản · 157 Thêm nhân viên Tất cả 188 Chưa có tài khoản 157 Chưa liên kết bot 188 Mới vào (≤ 30 ngày) 30 Trạng thái 1 ▾ Đơn vị ▾ Chức vụ ▾ Tài khoản ▾ 188 / 272 nhân viên Trạng thái: Đang làm việc ✕ Xóa tất cả Mã Họ tên Chức vụ Đơn vị ▲ Tài khoản Trạng thái Bot Ngày vào làm NV | Đạt | [239-fin-hr-fin-hr-adm-employee-1366](img/flow/239-fin-hr-fin-hr-adm-employee-1366.png) |

## Vấn đề của vai (0)

Không có.
