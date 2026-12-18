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
| Phê duyệt `wf-inbox` | màn | 390 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 768 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 820 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 900 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1024 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1180 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1366 | đạt |  |

## Nhóm 2 – quản lý trên máy tính bảng

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Bảng điều hành `dash-exec` | màn | 390 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 768 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 820 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 900 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 1024 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 1180 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 1366 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 390 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 768 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 820 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 900 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 1024 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 1180 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 1366 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 768 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 900 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 1024 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 1366 | đạt |  |

## Nhóm 3 – còn lại

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Trang chủ `home` | màn | 390 | đạt |  |
| Trang chủ `home` | màn | 768 | đạt |  |
| Trang chủ `home` | màn | 820 | đạt |  |
| Trang chủ `home` | màn | 900 | đạt |  |
| Trang chủ `home` | màn | 1024 | đạt |  |
| Trang chủ `home` | màn | 1180 | đạt |  |
| Trang chủ `home` | màn | 1366 | đạt |  |
| Tài khoản `adm-user` | màn | 390 | đạt |  |
| Tài khoản `adm-user` | màn | 768 | đạt |  |
| Tài khoản `adm-user` | màn | 820 | đạt |  |
| Tài khoản `adm-user` | màn | 900 | đạt |  |
| Tài khoản `adm-user` | màn | 1024 | đạt |  |
| Tài khoản `adm-user` | màn | 1180 | đạt |  |
| Tài khoản `adm-user` | màn | 1366 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 390 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 768 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 820 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 900 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 1024 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 1180 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 1366 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 390 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 768 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 820 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 900 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 1024 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 1180 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 1366 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 390 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 768 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 820 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 900 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 1024 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 1180 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 1366 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 390 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 768 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 820 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 900 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 1024 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 1180 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 1366 | đạt |  |
| Job tự động `adm-job` | màn | 390 | đạt |  |
| Job tự động `adm-job` | màn | 768 | đạt |  |
| Job tự động `adm-job` | màn | 820 | đạt |  |
| Job tự động `adm-job` | màn | 900 | đạt |  |
| Job tự động `adm-job` | màn | 1024 | đạt |  |
| Job tự động `adm-job` | màn | 1180 | đạt |  |
| Job tự động `adm-job` | màn | 1366 | đạt |  |
| Nhật ký hệ thống `adm-audit` | màn | 390 | đạt |  |
| Nhật ký hệ thống `adm-audit` | màn | 768 | đạt |  |
| Nhật ký hệ thống `adm-audit` | màn | 820 | đạt |  |
| Nhật ký hệ thống `adm-audit` | màn | 900 | đạt |  |
| Nhật ký hệ thống `adm-audit` | màn | 1024 | đạt |  |
| Nhật ký hệ thống `adm-audit` | màn | 1180 | đạt |  |
| Nhật ký hệ thống `adm-audit` | màn | 1366 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 390 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 768 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 820 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 900 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 1024 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 1180 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 1366 | đạt |  |
| Đăng nhập `(đăng nhập)` |  |  | **Lỗi JS** 1: đăng nhập không được |  |
