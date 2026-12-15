# CT-1 – Công thức: tab Công thức dạng cây, Áp dụng ngay, COO hậu kiểm – đóng vai (10/12/2026)

UAT (API :5125, FE :4200, DB dev), tài khoản `uat.*` (không phải admin). Ngày sớm nhất áp dụng trên DB dev: 11/12/2026 (10/12 đã có kế hoạch SX hoàn thành). Món thử: `[DEMO] Cơm trắng DEMOKFJRABCOM` (MA-00413), ghi chú `[DEMO] CT-1.5`.

## Luồng 3 vai qua API · 18 / 18 bước đạt

| # | Vai trò | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|---|
| 1 | uat.ops-kit | Tạo bản chép từ V1 + thêm 1 nguyên liệu | Bản Nháp V2 | Lưu thành công | Đạt |
| 2 | uat.ops-kit | `CheckApply` mặc định | Sớm nhất 11/12, cần hậu kiểm, bắt lý do | earliest 11/12 · needsReview · reasonRequired | Đạt |
| 3 | uat.ops-kit | `CheckApply` ngày hôm qua | Bị chặn | "Không áp dụng công thức cho ngày đã qua. Sớm nhất áp dụng từ 11/12/2026." | Đạt |
| 4 | uat.ops-kit | Áp dụng ngay **không lý do** | Bị chặn | "Ghi lý do áp dụng ngay …" | Đạt |
| 5 | uat.ops-kit | Áp dụng ngay có lý do | V2 khóa, báo COO | "Đã áp dụng MA-00413-V2 từ 11/12/2026 – đã báo COO hậu kiểm." | Đạt |
| 6 | uat.ops-scm | Xem tab Công thức | Xem được | V2 Đã khóa · V1 Hết hiệu lực | Đạt |
| 7 | uat.ops-scm | Áp dụng ngay | Không có quyền | 403 | Đạt |
| 8 | uat.ops-scm | Việc của tôi | Thẻ công thức đổi | "Công thức món … đổi từ 11/12 – 1 nguyên liệu" → `#/scm-purchase?tab=plan` | Đạt |
| 9 | uat.coo | Hộp duyệt `menu-recipe` | Có hậu kiểm | "Hậu kiểm công thức MA-00413-V2 – … (Bếp trưởng áp dụng ngay)" | Đạt |
| 10 | uat.ops-kit | Việc của tôi | Không có thẻ hậu kiểm của chính mình | không có | Đạt |
| 11 | uat.coo | **Hoàn tác** (từ chối có lý do) | V1 dùng lại | V2 Hết hiệu lực · V1 Đã khóa, đang dùng từ 11/12 | Đạt |
| 12 | uat.ops-kit | Áp dụng ngay lần 2 (bản giống V1) | V3 khóa, báo COO | Đạt | Đạt |
| 13 | uat.coo | **Đồng ý** hậu kiểm | V3 giữ | V3 Đã khóa, đang dùng | Đạt |
| 14 | uat.ops-kit | Tạo V4 + Áp dụng ngay (để chụp ảnh COO) | Chờ COO hậu kiểm | Đạt; sau đó COO Đồng ý | Đạt |
| 15 | uat.coo | Tab Công thức | Nút Hoàn tác về V3 / Đồng ý trên dòng V4 | Đúng (6 cỡ, nút luôn trong khung) | Đạt |
| 16 | uat.ops-kit | Tab Công thức | + Phiên bản mới, Chép thành bản mới; không có Đồng ý / Hoàn tác | Đúng | Đạt |
| 17 | uat.ops-scm | Tab Công thức | Chỉ Mở tất cả / Thu gọn | Đúng | Đạt |
| 18 | uat.coo | `CheckApply` các bản cũ trên dữ liệu dev (chỉ đọc) | Bảng lệch theo đơn mua đã duyệt / đã gửi | Quýt 11–13/12: 13.510 suất, +3.002.192 đ, 113,62 kg giao muộn; Bún chả nướng 12/12: +4,85 kg thịt nạc vai, +353.662 đ, muộn 4,85 kg | Đạt |

## Giao diện (Chrome headless)

- `#/menu-recipe?id=<công thức>` → trang món, tab Công thức (8 / 8 lần ổn định sau khi sửa lượt vẽ lại không còn `?id=`).
- 1440 / 1366 / 1180 / 1024 / 820 / 390: không tràn trang, không lỗi JS / API (ngoài lượt dò quyền `GetById?id=000…` có sẵn); nút trên dòng phiên bản luôn trong khung từ 700 px (cột nút ghim phải); 390 cuộn ngang trong khung.
- Hộp **Phiên bản mới** (Chép từ · Nháp / Áp dụng ngay) và hộp **Áp dụng** (ngày sớm nhất, bảng lệch 4 cột Nguyên liệu · Lệch · Thành tiền · Giao muộn, lý do bắt buộc) ở 1440 + 390.
- `responsive-audit.mjs`: `menu-dish` (gồm trang chi tiết – tab Công thức mặc định) × uat.ops-kit / uat.coo / uat.ops-scm = 3 × 8 lượt, **0 lỗi**; `wf-inbox` + `wf-inbox?type=menu-recipe` + `hr-my` (uat.coo) 12 lượt **0 lỗi**; `hr-my` + `scm-purchase` (uat.ops-scm) 20 lượt **0 lỗi**.
