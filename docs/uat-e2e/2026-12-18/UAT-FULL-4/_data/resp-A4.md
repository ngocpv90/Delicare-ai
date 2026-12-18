# RESP_AUDIT – quét giao diện điện thoại / máy tính bảng (D-156, RESP-1)

> Sinh tự động bởi `node tools/ui-check/responsive-audit.mjs` – **không sửa tay** (chạy lại để cập nhật).

- Lúc chạy: 2026-12-18 15:17 (giờ VN) · commit `1294e363` · FE http://127.0.0.1:4204 · 4 phút
- Tài khoản: uat.ceo, uat.ceo-pmo, uat.coo, uat.fin-hr-head, uat.fin-hr, uat.fin-acc-head, uat.fin-acc, uat.sal-head, uat.sal-sales, uat.qa, uat.ops-kit-head, uat.ops-kit, uat.ops-scm-head, uat.ops-wh, uat.ops-log, uat.ops-drv, uat.sec-head, uat.sec, uat.fin-it, uat.khachle (mỗi màn quét với vai trò đầu tiên có màn đó)
- Cỡ: điện thoại 390 (390×844, cảm ứng) · máy tính bảng dọc 768 (768×1024, cảm ứng) · iPad dọc 820 (820×1180, cảm ứng) · máy tính bảng 900 (900×1200, cảm ứng) · máy tính bảng ngang 1024 (1024×768, cảm ứng) · iPad ngang 1180 (1180×820, cảm ứng) · máy tính 1366 (1366×768)
- Số màn: 14 · số lượt đo (màn × biến thể × cỡ): 92 · lượt có lỗi: 1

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
| Giao việc `wf-task` | màn | 390 | đạt |  |
| Giao việc `wf-task` | màn | 768 | đạt |  |
| Giao việc `wf-task` | màn | 820 | đạt |  |
| Giao việc `wf-task` | màn | 900 | đạt |  |
| Giao việc `wf-task` | màn | 1024 | đạt |  |
| Giao việc `wf-task` | màn | 1180 | đạt |  |
| Giao việc `wf-task` | màn | 1366 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 390 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 768 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 820 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 900 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 1024 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 1180 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 1366 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 390 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 768 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 820 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 900 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 1024 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 1180 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 1366 | đạt |  |
| Sổ ATTP `qc-book` | màn | 390 | đạt |  |
| Sổ ATTP `qc-book` | màn | 768 | đạt |  |
| Sổ ATTP `qc-book` | màn | 820 | đạt |  |
| Sổ ATTP `qc-book` | màn | 900 | đạt |  |
| Sổ ATTP `qc-book` | màn | 1024 | đạt |  |
| Sổ ATTP `qc-book` | màn | 1180 | đạt |  |
| Sổ ATTP `qc-book` | màn | 1366 | đạt |  |
| Chấm công `hr-attendance` | màn | 390 | đạt |  |
| Chấm công `hr-attendance` | màn | 768 | đạt |  |
| Chấm công `hr-attendance` | màn | 820 | đạt |  |
| Chấm công `hr-attendance` | màn | 900 | đạt |  |
| Chấm công `hr-attendance` | màn | 1024 | đạt |  |
| Chấm công `hr-attendance` | màn | 1180 | đạt |  |
| Chấm công `hr-attendance` | màn | 1366 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 390 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 768 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 820 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 900 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1024 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1180 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1366 | đạt |  |

## Nhóm 3 – còn lại

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Giao hàng hôm nay `log-route` | màn | 390 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 768 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 820 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 900 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 1024 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 1180 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 1366 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 390 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 768 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 820 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 900 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 1024 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 1180 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 1366 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 390 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 768 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 820 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 900 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 1024 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 1180 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 1366 | đạt |  |
| Nhân viên `adm-employee` | màn | 390 | đạt |  |
| Nhân viên `adm-employee` | màn | 768 | đạt |  |
| Nhân viên `adm-employee` | màn | 820 | đạt |  |
| Nhân viên `adm-employee` | màn | 900 | đạt |  |
| Nhân viên `adm-employee` | màn | 1024 | đạt |  |
| Nhân viên `adm-employee` | màn | 1180 | đạt |  |
| Nhân viên `adm-employee` | màn | 1366 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 390 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 768 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 820 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 900 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 1024 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 1180 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 1366 | đạt |  |
| Danh mục hệ thống `sys-catalog` | màn | 390 | đạt |  |
| Danh mục hệ thống `sys-catalog` | màn | 768 | đạt |  |
| Danh mục hệ thống `sys-catalog` | màn | 820 | đạt |  |
| Danh mục hệ thống `sys-catalog` | màn | 900 | đạt |  |
| Danh mục hệ thống `sys-catalog` | màn | 1024 | đạt |  |
| Danh mục hệ thống `sys-catalog` | màn | 1180 | đạt |  |
| Danh mục hệ thống `sys-catalog` | màn | 1366 | đạt |  |
| Tài liệu & Tri thức `knowledge` | màn | 390 | đạt |  |
| Tài liệu & Tri thức `knowledge` | màn | 768 | đạt |  |
| Tài liệu & Tri thức `knowledge` | màn | 820 | đạt |  |
| Tài liệu & Tri thức `knowledge` | màn | 900 | đạt |  |
| Tài liệu & Tri thức `knowledge` | màn | 1024 | đạt |  |
| Tài liệu & Tri thức `knowledge` | màn | 1180 | đạt |  |
| Tài liệu & Tri thức `knowledge` | màn | 1366 | đạt |  |
| Đăng nhập `(đăng nhập)` |  |  | **Lỗi JS** 1: đăng nhập không được |  |
