# RESP_AUDIT – quét giao diện điện thoại / máy tính bảng (D-156, RESP-1)

> Sinh tự động bởi `node tools/ui-check/responsive-audit.mjs` – **không sửa tay** (chạy lại để cập nhật).

- Lúc chạy: 2026-12-13 21:01 (giờ VN) · commit `d8dd9af6` · FE http://localhost:4200 · 2 phút
- Tài khoản: uat.coo, uat.sal-head, uat.sal-cs, uat.fin-acc (mỗi màn quét với vai trò đầu tiên có màn đó)
- Cỡ: điện thoại 390 (390×844, cảm ứng) · máy tính bảng dọc 768 (768×1024, cảm ứng) · iPad dọc 820 (820×1180, cảm ứng) · máy tính bảng ngang 1024 (1024×768, cảm ứng) · iPad ngang 1180 (1180×820, cảm ứng) · máy tính 1366 (1366×768) · máy tính 1440 (1440×900)
- Số màn: 5 · số lượt đo (màn × biến thể × cỡ): 63 · lượt có lỗi: 0

## Tổng hợp theo loại lỗi × cỡ (số lượt đo có lỗi)

| Loại lỗi | 390 | 768 | 820 | 1024 | 1180 | 1366 | 1440 | Tổng |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Lỗi JS | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| API 4xx/5xx | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Tràn ngang trang | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Ra ngoài màn | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Chữ bị cắt | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Chồng nhau | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Vùng chạm < 44 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Ô nhập < 16 px | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Chỉ khi rê chuột | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Hộp thoại vượt màn | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Lớp nổi che nút | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Tab xuống dòng | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Chữ tiếng Anh / mã (D-88) | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Chữ kỹ thuật (D-163 g) | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Thẻ chỉ số (UI-6.10) | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Lớp trùng giao diện nền (D-189) | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |

## Nhóm 1 – hiện trường

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Kế hoạch sản xuất `prod-plan` | màn | 390 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 768 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 820 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1024 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1180 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1366 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1440 | đạt |  |

## Nhóm 3 – còn lại

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Phản ánh khách hàng `log-complaint` | màn | 390 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 768 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 820 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 1024 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 1180 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 1366 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 1440 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 390 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 768 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 820 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 1024 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 1180 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 1366 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 1440 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 390 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 768 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 820 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 1024 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 1180 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 1366 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 1440 | đạt |  |
| Khóa kỳ `acc-period` | màn | 390 | đạt |  |
| Khóa kỳ `acc-period` | màn | 768 | đạt |  |
| Khóa kỳ `acc-period` | màn | 820 | đạt |  |
| Khóa kỳ `acc-period` | màn | 1024 | đạt |  |
| Khóa kỳ `acc-period` | màn | 1180 | đạt |  |
| Khóa kỳ `acc-period` | màn | 1366 | đạt |  |
| Khóa kỳ `acc-period` | màn | 1440 | đạt |  |
| Mua hàng `scm-purchase` | màn | 390 | đạt |  |
| Mua hàng `scm-purchase` | màn | 768 | đạt |  |
| Mua hàng `scm-purchase` | màn | 820 | đạt |  |
| Mua hàng `scm-purchase` | màn | 1024 | đạt |  |
| Mua hàng `scm-purchase` | màn | 1180 | đạt |  |
| Mua hàng `scm-purchase` | màn | 1366 | đạt |  |
| Mua hàng `scm-purchase` | màn | 1440 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 390 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 768 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 820 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 1024 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 1180 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 1366 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 1440 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 390 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 768 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 820 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 1024 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 1180 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 1366 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 1440 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 390 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 768 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 820 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 1024 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 1180 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 1366 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 1440 | đạt |  |
