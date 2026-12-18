# ACC-UI-1 – Kế toán 3 màn (D-204) · biên bản kiểm tra 18/12/2026

Nhánh `feat/ACC-UI-1-ke-toan-3-man` (từ main `22dc9197`, đã gộp main `310275b1` – ROLE-2) · DB dev `AppDelicare` (localdb) · API `:5199` + FE `ng serve :4209` · tài khoản `admin`, `uat.fin-acc` (Nhân viên kế toán), `uat.fin-acc-head` (Kế toán trưởng – ROLE-2), `uat.sal-sales`, `uat.coo` (mật khẩu không ghi ở đây).
Mockup đối chiếu: `docs/frontend-handoff/assets/ke-toan-3-man/index.html` bản 2 (bảng A ① → ⑰, bảng B). Ảnh: thư mục `ACC-UI-1/` (1366 + 390).

## 1. UAT E23 – Kế toán (chạy lại bằng API theo vai, kỳ 12/2026)

| Bước | Vai | Kết quả | Bằng chứng |
|---|---|---|---|
| E23.1 Chứng từ › Cần xử lý theo nguyên nhân (1 nguyên nhân = 1 dòng, không trùng mã) | uat.fin-acc | **Đạt** – Chưa nhận danh mục AMIS 1.315 (Kế toán) · Bảng kê chưa được khách xác nhận 9 (Kế toán) · Còn đơn chờ đối soát 3 (NV kinh doanh) · Phiếu xuất không gắn ca 5 (NV kho) | [v-need-1366](ACC-UI-1/v-need-1366.png) · [390](ACC-UI-1/v-need-390.png) |
| E23.2 Bấm số của 1 nguyên nhân → danh sách đúng nguyên nhân | uat.fin-acc | **Đạt** (`cause=NO_CATALOG`) | API `GetMonth?cause=` |
| E23.3 Lịch sử tải / gửi AMIS | uat.fin-acc | **Đạt** – 0 lượt trên DB dev (chưa có chứng từ Sẵn sàng vì chưa nhận danh mục AMIS) | test `AccUi1Tests.Vouchers_group_by_cause_page_and_mark_a_whole_download_batch` (tải → 1 lượt → Đánh dấu cả lượt) |
| E23.4 Bảng kê theo trạng thái | uat.fin-acc | **Đạt** – 25 khách phát sinh: chờ đối soát 16 · sẵn sàng 9 | [b-list-1366](ACC-UI-1/b-list-1366.png) · [b-pending](ACC-UI-1/b-pending-1366.png) |
| E23.5 Đánh dấu **đã gửi tay** 2 khách | uat.fin-acc | **Đạt** – "Đã đánh dấu đã gửi 2 khách – hệ thống nhắc sau 3 ngày…" | [b-send-dialog](ACC-UI-1/b-send-dialog-1366.png) |
| E23.6 Ghi nhận khách xác nhận (kênh Điện thoại) | uat.fin-acc | **Đạt** – khách chuyển Đã xác nhận, phiếu bán tháng Sẵn sàng | API |
| E23.7 Phản hồi lệch thiếu nội dung | uat.fin-acc | **Đạt** – bị chặn "Nhập nội dung khách phản hồi lệch" | API |
| E23.8 Trạng thái sau thao tác | uat.fin-acc | **Đạt** – khách A Đã xác nhận (Điện thoại), khách B Chờ khách xác nhận · chờ 0 ngày | [b-sent](ACC-UI-1/b-sent-1366.png) · [390](ACC-UI-1/b-sent-390.png) |
| E23.9 NV kinh doanh gửi bảng kê | uat.sal-sales | **Đạt** – HTTP 403 | API |
| E23.10 Chốt sổ: 6 điều kiện có người làm | uat.fin-acc | **Đạt** – RECON (NV kinh doanh) · BILLING · STOCKCOUNT (Quản lý kho) · ERRORS · SENT · AMIS_RECON (cảnh báo) | [p-cond-fin-acc](ACC-UI-1/p-cond-fin-acc-1366.png) · [390](ACC-UI-1/p-cond-fin-acc-390.png) |
| E23.11 Nhân viên kế toán khóa kỳ | uat.fin-acc | **Đạt** – HTTP 403; giao diện không có nút Khóa, hiện "Kế toán trưởng khóa kỳ" | như trên |
| E23.12 Kế toán trưởng thấy nút Khóa kỳ (mờ khi còn điều kiện chặn) + Giao việc | uat.fin-acc-head | **Đạt** | [p-cond-ktt-1366](ACC-UI-1/p-cond-ktt-1366.png) · [390](ACC-UI-1/p-cond-ktt-390.png) |
| E23.13 COO xem Chốt sổ tháng | uat.coo | **Đạt** – HTTP 200 | API |
| E23.14 Nhắc sau 3 ngày (job `BillingConfirmReminder` 09:00) | hệ thống | **Đạt** (test – DB dev chưa có khách gửi quá 3 ngày) | test `AccUi1Tests.Billing_stage_mark_sent_by_hand_reminds_after_days_and_confirm_records_channel` |
| E23.15 Khóa kỳ khi đủ điều kiện, cảnh báo bắt buộc lý do, quyền Xem không khóa được | hệ thống | **Đạt** (test) | `AccUi1Tests.Period_has_six_conditions_warn_needs_reason_and_view_only_cannot_lock` |

Dữ liệu để lại trên DB dev: kỳ 12/2026 – `[DEMO] Khách toàn luồng DEMODEMOGH2C` Đã xác nhận (Điện thoại, ghi chú `[UAT]`), `[DEMO] Khách toàn luồng DEMODMTC1` Đã gửi tay (ghi chú `[UAT]`) – AuditChange `BillingStatement` (sổ chỉ ghi thêm).

## 2. Link cũ / agent

| Link | Kết quả |
|---|---|
| `#/acc-amis-recon` | → Chốt sổ tháng, tab Đối chiếu AMIS ([ảnh](ACC-UI-1/link-acc-amis-recon-1366.png)) |
| `#/sys-catalog?card=amis` | → `acc-amis-code` (Khớp mã AMIS) |
| `#/acc-voucher?tab=sale` (tab cũ) | → tab Tất cả |
| `#/acc-period?tab=lock` | → tab Điều kiện khóa |
| Agent ACC (`AgentTools.Wave3` – chứng từ / khóa kỳ) | test Agent* xanh (cùng lượt dotnet test) |

## 3. Thời gian mở màn (trình duyệt headless, DB dev dùng chung, admin / uat.fin-acc-head)

| Màn | Mở lần đầu (sau khung) | Mở lại trong app | Ngưỡng |
|---|---|---|---|
| Chứng từ kế toán | 317 – 569 ms | 58 – 90 ms (đệm 60 s) | ≤ 1.500 ms ✓ |
| Bảng kê thanh toán | 688 – 1.215 ms | 9 – 899 ms | ≤ 1.500 ms ✓ |
| Chốt sổ tháng | 124 – 797 ms | 124 – 136 ms | ≤ 1.500 ms ✓ |

Lưu ý: lúc máy đang chạy kiểm tra giao diện song song, API Bảng kê có lần 1,6 – 8 s (DB dev dùng chung bị tải); đo lại khi máy rảnh 740 – 800 ms.

## 4. Kiểm tra giao diện (responsive-audit, 7 cỡ 390 / 768 / 820 / 900 / 1024 / 1180 / 1366, có quét tab)

| Tài khoản | Lượt | Lỗi |
|---|---|---|
| admin | 91 | **0** |
| uat.fin-acc · uat.sal-sales · uat.coo | 217 | **0** |
| uat.fin-acc-head · uat.fin-acc (sau gộp ROLE-2) | 182 | **0** |

## 5. Ghi chú

- Ảnh mockup đặt cạnh: mở `docs/frontend-handoff/assets/ke-toan-3-man/index.html` (bảng A) – ảnh thật cùng tên màn trong `ACC-UI-1/`.
- Chứng từ Sẵn sàng = 0 trên DB dev vì chưa nhận danh mục AMIS (nguyên nhân NO_CATALOG chặn 1.315 chứng từ) → luồng Tải Excel → lượt → Đánh dấu cả lượt chỉ kiểm bằng test DB thử.
