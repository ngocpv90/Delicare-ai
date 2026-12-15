# KHO-4 – Bắt đầu việc từ Tồn kho · Việc khác · Chứng từ kho (D-185) – biên bản đóng vai

Ngày 11/12/2026 · DB dev (LocalDB `AppDelicare`) · API 5125 + FE 4200 · tài khoản `uat.*` (không phải admin) · Chrome headless 1440 + API.

## A. Quyền theo vai (menu `User/GetCurrent` + màn thật)

| Vai | Chứng từ kho – tab thấy | Kết quả |
|---|---|---|
| `uat.ops-wh` Nhân viên kho | Nhận hàng · Xuất kho · Chuyển kho · Kiểm kê · Trả NCC · Hủy hàng | Đạt |
| `uat.ops-kstore` NV kho bảo quản | Chuyển kho · Kiểm kê · Hủy hàng | Đạt (đúng mockup) |
| `uat.coo` | 6 tab; tab Hủy hàng 11 phiếu, hộp chi tiết có Duyệt / Từ chối khi Chờ duyệt | Đạt |
| `uat.fin-acc` Kế toán | Nhận hàng · Xuất kho · Chuyển kho · Kiểm kê · Trả NCC (không Hủy hàng) | Đạt |
| `uat.qa` | Nhận hàng · Trả NCC | Đạt (sau khi thêm Xem `scm-supplier-return` cho QA) |
| `uat.ops-scm-head` Trưởng kho | 6 tab | Đạt |
| `uat.ops-kit` Bếp | Xuất kho | Ghi nhận (mockup: Tổ sơ chế không có màn này – xem PROGRESS rủi ro 2) |

Menu Quản lý Kho của NV kho: Kho hôm nay · Sơ chế hôm nay · Tồn kho · Chứng từ kho (COO thêm Kho bảo quản hôm nay, Tình trạng kho). Link cũ `#/scm-gr` → `scm-docs?tab=gr` – Đạt.

## B. Hủy 1 lô sắp hết hạn (NV kho → COO → NV kho)

| # | Ai | Bước | Kết quả |
|---|---|---|---|
| 1 | `uat.ops-wh` | Tồn kho › Lô & hạn dùng, lọc "Sắp / quá hạn", tích lô LO-261210-NCCTHANHHA-01 (Bánh bao thập cẩm, Kho mát, còn 0 ngày) | Thanh chọn: Chuyển kho 1 · Đề xuất hủy 1 · Kiểm kê 1 · Trả NCC · In tem 1 |
| 2 | `uat.ops-wh` | Đề xuất hủy 0,1 Cái – lý do Quá hạn giữ | XN-261211-064 "chờ lãnh đạo duyệt" |
| 3 | `uat.ops-wh` | Tự duyệt | Chặn: "Bạn không có quyền duyệt loại yêu cầu này" |
| 4 | `uat.coo` | Chứng từ kho › Hủy hàng → Duyệt | Đã duyệt |
| 5 | `uat.ops-wh` | Kho hôm nay › Việc khác: "Chờ hủy XN-261211-064" → Xác nhận đã hủy | Ghi sổ GD-261211-0029; tab Hủy hàng: Đã hủy |

Thao tác của NV kho: tích lô → Đề xuất hủy → (sau duyệt) Việc khác → Xác nhận đã hủy = **4**, không phải tìm lại hàng.

## C. Chuyển kho 2 bước từ Tồn kho

| # | Ai | Bước | Kết quả |
|---|---|---|---|
| 1 | `uat.ops-wh` | Tích 1 lô → Chuyển kho → hộp "Chuyển kho – phiếu 2 bước" (lô, số điền sẵn) → kho đến → Xuất chuyển | CK-261211-0001 Đang chuyển, trừ kho đi |
| 2 | `uat.ops-kstore` | Kho bảo quản hôm nay › Việc khác: Nhận chuyển | "Đã nhận phiếu CK-261211-0001" |
| 3 | `uat.ops-wh` | `InventoryTransaction/Transfer`, `/Adjust` trực tiếp | 403 (chỉ quản trị) |

## D. Khác

- Lô khác NCC / không NCC: nút Trả NCC mờ, chú thích "Chỉ lô cùng 1 NCC, chưa nấu" – Đạt. Lô Đang nhập – sơ chế: ô chọn khóa (0 lô Đang nhập trên DB dev lúc kiểm – kiểm bằng code + giao diện `select.can`).
- Kho hôm nay › Việc khác của NV kho: "Kiểm kê đang đếm KK-261126-0001 – Đếm tiếp" – Đạt.
- Đầu trang Tồn kho: 1 nút "Kiểm kê…" (bỏ link Kiểm kê cũ trùng).
- `responsive-audit` Tồn kho (+ `?tab=lot`), Kho hôm nay (+ `?tab=other`), Kho bảo quản hôm nay, Chứng từ kho (+ 5 tab, chi tiết) × 6 vai × 1366 / 1180 / 1024 / 900 / 820 / 768 / 390: lần 1 504 lượt / 44 lỗi (42 = số 3 chữ số thập phân "122,489 kg" – đã đổi 2 chữ số; 2 = thông báo toàn cục "Có đơn khách lẻ mới" che nút ở 390, có từ trước); lần 2 Tồn kho + Chứng từ kho 210 lượt / **0 lỗi**.
- `check-roles --doc` 25 / 25 đạt (UAT_ROLES sinh lại). full-flow 226 / 226.
