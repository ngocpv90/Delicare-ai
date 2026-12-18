# HOME-1c – Trang chủ: chuỗi khâu theo đúng mockup (18/12/2026)

Anh báo (ảnh 18/12 14:55): khối "Tổng quan hoạt động hôm nay" không đúng thiết kế `docs/frontend-handoff/assets/trang-chu` bản 4.

| Chỗ lệch | Trước | Sau (theo mockup `.chain / .ch`, `.vbig`) |
|---|---|---|
| Ô khâu | thẻ trắng viền + vạch màu trên đầu, biểu tượng nằm ngang | ô **nền màu không viền**, vòng biểu tượng tròn 28 px ở trên, tên khâu ở dưới, căn giữa |
| Tên khâu | cắt "…" (Đổi món chờ kh…) | xuống dòng, đủ chữ |
| Bố cục | 2 hàng ở 1366 (ô tối thiểu 150 px) | **12 khâu một hàng** ở 1366 (ô tối thiểu 76 px – vùng nội dung có menu trái hẹp hơn mockup); điện thoại 3 cột như mockup |
| Khâu của tôi | viền nét đứt cả ô | viền ngoài nét đứt (outline) như mockup |
| Kết luận | chữ 16 px, vòng 30 px | chữ 22 px, vòng 40 px như mockup |

Sửa một chỗ: `app-delicare-client/src/assets/delicare/css/app.css` (`.hm-chain`, `.hm-ch*`, `.hm-verdict*`) – không đổi máy chủ / dữ liệu.

**Kiểm:** ảnh 1366 (admin, `uat.coo`) + 390 (`uat.ops-wh`) cạnh ảnh mockup trong `HOME-1c/`; `responsive-audit` màn `home` 7 cỡ × admin / `uat.coo` / `uat.ops-wh` = 21 lượt, **0 lỗi**; 0 lỗi JS; `ng build` xanh.
