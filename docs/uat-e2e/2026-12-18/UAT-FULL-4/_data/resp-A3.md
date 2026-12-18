# RESP_AUDIT – quét giao diện điện thoại / máy tính bảng (D-156, RESP-1)

> Sinh tự động bởi `node tools/ui-check/responsive-audit.mjs` – **không sửa tay** (chạy lại để cập nhật).

- Lúc chạy: 2026-12-18 15:17 (giờ VN) · commit `1294e363` · FE http://127.0.0.1:4204 · 3 phút
- Tài khoản: uat.ceo, uat.ceo-pmo, uat.coo, uat.fin-hr-head, uat.fin-hr, uat.fin-acc-head, uat.fin-acc, uat.sal-head, uat.sal-sales, uat.qa, uat.ops-kit-head, uat.ops-kit, uat.ops-scm-head, uat.ops-wh, uat.ops-log, uat.ops-drv, uat.sec-head, uat.sec, uat.fin-it, uat.khachle (mỗi màn quét với vai trò đầu tiên có màn đó)
- Cỡ: điện thoại 390 (390×844, cảm ứng) · máy tính bảng dọc 768 (768×1024, cảm ứng) · iPad dọc 820 (820×1180, cảm ứng) · máy tính bảng 900 (900×1200, cảm ứng) · máy tính bảng ngang 1024 (1024×768, cảm ứng) · iPad ngang 1180 (1180×820, cảm ứng) · máy tính 1366 (1366×768)
- Số màn: 13 · số lượt đo (màn × biến thể × cỡ): 85 · lượt có lỗi: 1

## Tổng hợp theo loại lỗi × cỡ (số lượt đo có lỗi)

| Loại lỗi | 390 | 768 | 820 | 900 | 1024 | 1180 | 1366 | Tổng |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Lỗi JS | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 1 |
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
| Bếp hôm nay `prod-kitchen-today` | màn | 390 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 768 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 820 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 900 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 1024 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 1180 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 1366 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 390 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 768 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 820 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 900 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 1024 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 1180 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 1366 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 390 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 768 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 820 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 900 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1024 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1180 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1366 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 390 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 768 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 820 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 900 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 1024 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 1180 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 1366 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 390 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 768 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 820 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 900 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 1024 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 1180 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 1366 | đạt |  |

## Nhóm 3 – còn lại

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Kế hoạch & phiếu mua `scm-purchase` | màn | 390 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | màn | 768 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | màn | 820 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | màn | 900 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | màn | 1024 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | màn | 1180 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | màn | 1366 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 390 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 768 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 820 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 900 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 1024 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 1180 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 1366 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 390 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 768 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 820 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 900 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 1024 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 1180 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 1366 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 390 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 768 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 820 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 900 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 1024 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 1180 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 1366 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 390 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 768 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 820 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 900 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 1024 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 1180 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 1366 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 390 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 768 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 820 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 900 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 1024 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 1180 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 1366 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 390 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 768 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 820 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 900 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 1024 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 1180 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 1366 | đạt |  |
| Đăng nhập `(đăng nhập)` |  |  | **Lỗi JS** 1: đăng nhập không được |  |
