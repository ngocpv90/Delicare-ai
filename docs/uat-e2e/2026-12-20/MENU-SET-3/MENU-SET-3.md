# UAT-E2E – MENU-SET-3 + 4 (thêm menu theo điểm giao · nhu cầu theo menu mặc định)

Ngày chạy: 20–21/12/2026 · DB dev `AppDelicare` · nhánh `feat/MENU-SET-thuc-don-theo-menu` · API + FE cục bộ (`tools/uat/start-uat.ps1`).

## Dữ liệu thử
- Tuần thử **01/02/2027** – thực đơn tuần `NU-270201-001` (lập bằng `uat.sal-sales` ở MENU-SET-2), `uat.coo` **Duyệt & công bố** (API `Menu/ApprovePublish`).
- Điểm giao `[DEMO] Căng tin DEMODEMOGH2CCT` (khách `[DEMO] Khách toàn luồng DEMODEMOGH2C`), Trưa T2 01/02: nhập 60 suất mặc định (đơn `DH-261220-0003` Nháp).

## Kịch bản theo vai trò

| # | Vai trò | Bước | Kết quả | Bằng chứng |
|---|---|---|---|---|
| 1 | NV kinh doanh `uat.sal-sales` | Đăng ký suất tuần → bấm điểm giao → tab **Số theo menu** | Dòng **Mặc định** "Thịt kho củ cải" FC 66 % (đỏ, > 55 %), 60 suất | A-…-1366 / 390 |
| 2 | NV kinh doanh | **+ Thêm menu** → T2 → chọn menu → 10 suất | 15 menu Đang dùng của bữa Trưa (FC theo giá khách 35.000 ₫); lưu: "Đã lưu: Cá chiên vừng – 10 suất (mặc định còn 50)" | B-…; API `SaveWeekSet` 200 |
| 3 | NV kinh doanh | Sửa ô Menu thêm 10 → 4 | Mặc định tự bù → 56 | API 200 "… 4 suất (mặc định còn 56)" |
| 4 | NV kinh doanh | Danh sách tuần | Nhãn **+1 menu** (rê chuột "T2 Trưa: Cá chiên vừng 4"), lọc **Menu** | C-… |
| 5 | NV kinh doanh | Đơn hàng theo ngày 01/02 → ▸ Menu | "Trưa: Thịt kho củ cải 56 · Cá chiên vừng 4"; bảng theo menu + FC; nút **+ Thêm / đổi menu**; nhãn Có menu thêm / Vượt FC | D-… |
| 6 | COO `uat.coo` | Thực đơn tuần 01/02 → tab **Giá vốn & biên** | 60 suất · doanh thu 2.100.000 · giá vốn NL 1.357.517 · biên 35,4 % (FC 64,6 %); theo menu 2 dòng, theo khách | E-… |
| 7 | Bếp trưởng `uat.ops-kit-head` | Mở link Đăng ký suất tuần | "Tài khoản chưa được cấp quyền truy cập màn hình này" (đúng – bếp xem Thực đơn tuần) | F-… |
| 8 | (test tự động) | Sau giờ chốt D-1 thêm menu | Chặn: "… – thêm / đổi menu sau giờ chốt dùng Đổi món" | `MenuSetOrderTests` |
| 9 | (test tự động) | Bữa đã 3 menu thêm menu thứ 4 | Chặn "tối đa 3" | `MenuSetOrderTests` |
| 10 | (test tự động) | D-91 tự duyệt đổi món vượt trần giá bữa | Không tự duyệt (ListBlock) | `MenuSetOrderTests` |

Menu thêm "Cá chiên vừng 4" **giữ lại** trên DB dev để MENU-SET-5 chụp tiếp.

## Responsive-audit (7 cỡ 390 · 768 · 900 · 1024 · 1180 · 1366 · 1440 × uat.sal-sales, uat.coo, uat.ops-kit-head)
- `crm-order-week` (danh sách + chi tiết điểm giao) 42 lượt · `crm-order` 42 lượt · `menu-menu` (lịch tuần + Giá vốn & biên) 63 lượt → **0 lỗi** (`audit-*.md`). Lỗi gặp và đã sửa: chữ món bị cắt 3 dòng (bỏ giới hạn), thanh công cụ tràn 768 px (cho xuống hàng), dòng Menu không xuống dòng ở 390 px.
- Ảnh thô của audit không lưu trong nhánh (chỉ giữ 12 ảnh A–F theo tình huống).
