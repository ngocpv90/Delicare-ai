# PM-1 – Mua hàng: phiếu mua, một điểm duyệt, gửi NCC gộp – đóng vai (10/12/2026)

UAT (API :5125, FE :4200, DB dev), tài khoản `uat.*` (không phải admin). Ngày giao thử: 13/12/2026 (T+3, không vướng giờ chốt 20:00). NCC chính: HỘ KINH DOANH VŨ THỊ HIỀN 92; NCC đổi: HTX DV TỔNG HỢP ĐÔNG CAO, TRÁNG VIỆT. Dữ liệu ghi chú `[DEMO] PM-1.9`.

## Luồng 3 vai · 20 / 20 bước đạt

| # | Vai trò | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|---|
| 1 | uat.ops-scm | Lập phiếu A (Cà rốt 5 kg, NCC chính) | Chờ duyệt, số PM- | PM-261210-0008 Chờ duyệt, gửi người có quyền duyệt | Đạt |
| 2 | uat.ops-scm | Lập phiếu B: Chuối xanh (NCC chính) + Khoai sọ **đổi sang NCC khác** | 2 nhóm NCC × ngày | PM-261210-0009, 2 nhóm | Đạt |
| 3 | uat.ops-scm | Tự duyệt phiếu A | Bị chặn | "Bạn không có quyền duyệt loại yêu cầu này"; `canDecide = false` | Đạt |
| 4 | uat.coo | Danh sách Phiếu mua chờ duyệt | Có A, B | 2 phiếu (có B) | Đạt |
| 5 | uat.coo | Duyệt cả phiếu A | Đã duyệt | Đã duyệt | Đạt |
| 6 | uat.coo | Từ chối nhóm NCC đổi **không lý do** | Bị chặn | "Từ chối phải ghi lý do" | Đạt |
| 7 | uat.coo | Từ chối nhóm NCC đổi có lý do | Còn 1 phần chờ | "Đã từ chối 1 phần … – còn 1 phần chờ duyệt" | Đạt |
| 8 | uat.coo | Duyệt phần NCC chính | Duyệt một phần | B = Duyệt một phần; nhóm từ chối hiện lý do | Đạt |
| 9 | uat.ops-scm → uat.coo | Lập phiếu C → duyệt qua đường bot (`ApprovalRequest/Decide`, hộp `scm-pm`) | Cả phiếu Đã duyệt | Hộp duyệt có C; C = Đã duyệt | Đạt |
| 10 | uat.ops-scm | Tab Gửi NCC | 1 dòng NCC chính × 13/12 gộp A, B, C | "Đơn mới" gộp PM-…0008, 0009, 0010 → 1 đơn PO-261210-0032 | Đạt |
| 11 | uat.ops-scm | ⬇ XLSX | Tệp Excel mẫu | `Dat_hang_HO_KINH_DOANH_VU_THI_HIEN_92_13122026.xlsx` (xlsx hợp lệ) | Đạt |
| 12 | uat.ops-scm | ✉ Tin nhắn | Tin soạn sẵn | "Kính gửi … DELI-CARE đặt hàng theo đơn PO-261210-0032 – giao Chủ nhật 13/12/2026" | Đạt |
| 13 | uat.ops-scm | Ghi đã gửi kênh Email | Chuyển Đã gửi, ghi kênh | Đã gửi · Email · 22:19 | Đạt |
| 14 | uat.ops-scm | Lập phiếu D sau khi đã gửi | Nhóm "đã gửi" | `sentAlready = true` | Đạt |
| 15 | uat.coo | Duyệt D | Thành **Đơn bổ sung** | "Đơn bổ sung" PO-261210-0036 từ PM-…0011 | Đạt |
| 16 | uat.ops-scm | Gửi đơn bổ sung (Zalo) | Đã gửi | Đạt | Đạt |
| 17 | uat.ops-wh | Nhận đơn gộp (2 dòng) | Phiếu nhận | Tạo được | Đạt |
| 18 | uat.qa | Kết luận QC đơn gộp | Tự ghi sổ | Phiếu nhận Posted · PO Received | Đạt |
| 19 | uat.ops-wh | Nhận đơn bổ sung | Phiếu nhận | Tạo được | Đạt |
| 20 | uat.qa | Kết luận QC đơn bổ sung | Tự ghi sổ | Posted · PO Received | Đạt |

Phần nhận hàng / QC / nhập kho **không đổi** – chỉ chạy lại.

## Giao diện

- Thanh công cụ + hàng tab **một hàng** ở 1366 / 1180 / 1024 / 900 / 820 / 768 px (D-179 a): `scm-purchase` (3 tab + trang Lập phiếu), `scm-po`, `wf-inbox?type=scm-pm` – không tràn ngang, 0 lỗi JS.
- responsive-audit `scm-purchase` (màn, 3 tab, `?view=new`, `?pm=`), `scm-po` (+ chi tiết), `wf-inbox` (+ `type=scm-pm`), `scm-gr` × `uat.ops-scm`, `uat.coo`, `uat.ops-wh` × 390 / 820 / 1180: **42 lượt, 0 lỗi**; `scm-today` (đổi chữ "Yêu cầu mua") × `uat.ops-scm`, `uat.ops-wh`: 3 lượt, 0 lỗi.
- `full-flow.http` (mục 4, 6 viết lại theo phiếu mua): **226 / 226 đạt**.
