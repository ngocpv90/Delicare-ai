# RESP_AUDIT – quét giao diện điện thoại / máy tính bảng (D-156, RESP-1)

> Sinh tự động bởi `node tools/ui-check/responsive-audit.mjs` – **không sửa tay** (chạy lại để cập nhật).

- Lúc chạy: 2026-12-13 19:36 (giờ VN) · commit `374814cd` · FE http://localhost:4200 · 2 phút
- Tài khoản: uat.coo, uat.ops-wh, uat.ops-kit, uat.qa (mỗi màn quét với vai trò đầu tiên có màn đó)
- Cỡ: điện thoại 390 (390×844, cảm ứng) · máy tính bảng dọc 768 (768×1024, cảm ứng) · iPad dọc 820 (820×1180, cảm ứng) · máy tính bảng ngang 1024 (1024×768, cảm ứng) · iPad ngang 1180 (1180×820, cảm ứng) · máy tính 1366 (1366×768) · máy tính 1440 (1440×900)
- Số màn: 5 · số lượt đo (màn × biến thể × cỡ): 56 · lượt có lỗi: 0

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
| Bếp hôm nay `prod-kitchen-today` | màn | 390 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 768 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 820 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 1024 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 1180 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 1366 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 1440 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | chi tiết dòng đầu | 390 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | chi tiết dòng đầu | 768 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | chi tiết dòng đầu | 820 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | chi tiết dòng đầu | 1024 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | chi tiết dòng đầu | 1180 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | chi tiết dòng đầu | 1366 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | chi tiết dòng đầu | 1440 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 390 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 768 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 820 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 1024 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 1180 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 1366 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 1440 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 390 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 768 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 820 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 1024 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 1180 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 1366 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 1440 | đạt |  |
| Hậu kiểm QA `qc-review` | chi tiết dòng đầu | 390 | đạt |  |
| Hậu kiểm QA `qc-review` | chi tiết dòng đầu | 768 | đạt |  |
| Hậu kiểm QA `qc-review` | chi tiết dòng đầu | 820 | đạt |  |
| Hậu kiểm QA `qc-review` | chi tiết dòng đầu | 1024 | đạt |  |
| Hậu kiểm QA `qc-review` | chi tiết dòng đầu | 1180 | đạt |  |
| Hậu kiểm QA `qc-review` | chi tiết dòng đầu | 1366 | đạt |  |
| Hậu kiểm QA `qc-review` | chi tiết dòng đầu | 1440 | đạt |  |
| Sổ ATTP `qc-book` | màn | 390 | đạt |  |
| Sổ ATTP `qc-book` | màn | 768 | đạt |  |
| Sổ ATTP `qc-book` | màn | 820 | đạt |  |
| Sổ ATTP `qc-book` | màn | 1024 | đạt |  |
| Sổ ATTP `qc-book` | màn | 1180 | đạt |  |
| Sổ ATTP `qc-book` | màn | 1366 | đạt |  |
| Sổ ATTP `qc-book` | màn | 1440 | đạt |  |

## Nhóm 3 – còn lại

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Việc kho hôm nay `scm-today` | màn | 390 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 768 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 820 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 1024 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 1180 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 1366 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 1440 | đạt |  |
| Việc kho hôm nay `scm-today` | chi tiết dòng đầu | 390 | đạt |  |
| Việc kho hôm nay `scm-today` | chi tiết dòng đầu | 768 | đạt |  |
| Việc kho hôm nay `scm-today` | chi tiết dòng đầu | 820 | đạt |  |
| Việc kho hôm nay `scm-today` | chi tiết dòng đầu | 1024 | đạt |  |
| Việc kho hôm nay `scm-today` | chi tiết dòng đầu | 1180 | đạt |  |
| Việc kho hôm nay `scm-today` | chi tiết dòng đầu | 1366 | đạt |  |
| Việc kho hôm nay `scm-today` | chi tiết dòng đầu | 1440 | đạt |  |
