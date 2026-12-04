# RESP_AUDIT – quét giao diện điện thoại / máy tính bảng (D-156, RESP-1)

> Sinh tự động bởi `node tools/ui-check/responsive-audit.mjs` – **không sửa tay** (chạy lại để cập nhật).

- Lúc chạy: 2026-12-04 21:29 (giờ VN) · commit `aa2ceebd` · FE http://localhost:4200 · 17 phút
- Tài khoản: uat.ceo, uat.ceo-pmo, uat.coo, uat.ops-plan, uat.ops-scm, uat.ops-wh, uat.ops-scm-head, uat.ops-kit, uat.ops-log, uat.ops-pos, uat.ops-mnt, uat.sal-sales, uat.sal-con, uat.sal-head, uat.sal-cs, uat.fin-acc, uat.fin-hr, uat.fin-it, uat.qa, uat.khachle (mỗi màn quét với vai trò đầu tiên có màn đó)
- Cỡ: điện thoại 390 (390×844, cảm ứng) · iPad dọc 820 (820×1180, cảm ứng) · iPad ngang 1180 (1180×820, cảm ứng) · máy tính 1440 (1440×900)
- Số màn: 90 · số lượt đo (màn × biến thể × cỡ): 588 · lượt có lỗi: 6

## Tổng hợp theo loại lỗi × cỡ (số lượt đo có lỗi)

| Loại lỗi | 390 | 820 | 1180 | 1440 | Tổng |
|---|---:|---:|---:|---:|---:|
| Lỗi JS | 0 | 0 | 0 | 0 | 0 |
| API 4xx/5xx | 0 | 0 | 0 | 0 | 0 |
| Tràn ngang trang | 0 | 0 | 0 | 0 | 0 |
| Ra ngoài màn | 0 | 0 | 0 | 0 | 0 |
| Chữ bị cắt | 0 | 0 | 0 | 0 | 0 |
| Chồng nhau | 0 | 0 | 0 | 0 | 0 |
| Vùng chạm < 44 | 0 | 0 | 0 | 0 | 0 |
| Ô nhập < 16 px | 0 | 0 | 0 | 0 | 0 |
| Chỉ khi rê chuột | 0 | 0 | 0 | 0 | 0 |
| Hộp thoại vượt màn | 0 | 0 | 0 | 0 | 0 |
| Lớp nổi che nút | 0 | 0 | 0 | 0 | 0 |
| Tab xuống dòng | 0 | 0 | 0 | 0 | 0 |
| Chữ tiếng Anh / mã (D-88) | 1 | 1 | 2 | 2 | 6 |
| Thẻ chỉ số (UI-6.10) | 0 | 0 | 0 | 0 | 0 |

## Nhóm 1 – hiện trường

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Việc của tôi `hr-my` | màn | 390 | đạt |  |
| Việc của tôi `hr-my` | màn | 820 | đạt |  |
| Việc của tôi `hr-my` | màn | 1180 | đạt |  |
| Việc của tôi `hr-my` | màn | 1440 | đạt |  |
| Việc của tôi `hr-my` | hộp thoại Thêm | 390 | đạt |  |
| Việc của tôi `hr-my` | hộp thoại Thêm | 820 | đạt |  |
| Việc của tôi `hr-my` | hộp thoại Thêm | 1180 | đạt |  |
| Việc của tôi `hr-my` | hộp thoại Thêm | 1440 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 390 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 820 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1180 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1440 | đạt |  |
| Xuất kho sản xuất `scm-issue` | màn | 390 | đạt |  |
| Xuất kho sản xuất `scm-issue` | màn | 820 | đạt |  |
| Xuất kho sản xuất `scm-issue` | màn | 1180 | đạt |  |
| Xuất kho sản xuất `scm-issue` | màn | 1440 | đạt |  |
| Xuất kho sản xuất `scm-issue` | chi tiết dòng đầu | 1180 | đạt |  |
| Xuất kho sản xuất `scm-issue` | chi tiết dòng đầu | 1440 | đạt |  |
| Xuất kho sản xuất `scm-issue` | hộp thoại Thêm | 1180 | đạt |  |
| Xuất kho sản xuất `scm-issue` | hộp thoại Thêm | 1440 | đạt |  |
| Kiểm kê `scm-stockcount` | màn | 390 | đạt |  |
| Kiểm kê `scm-stockcount` | màn | 820 | đạt |  |
| Kiểm kê `scm-stockcount` | màn | 1180 | đạt |  |
| Kiểm kê `scm-stockcount` | màn | 1440 | đạt |  |
| Kiểm kê `scm-stockcount` | chi tiết dòng đầu | 1180 | đạt |  |
| Kiểm kê `scm-stockcount` | chi tiết dòng đầu | 1440 | đạt |  |
| Kiểm kê `scm-stockcount` | hộp thoại Thêm | 1180 | đạt |  |
| Kiểm kê `scm-stockcount` | hộp thoại Thêm | 1440 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 390 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 820 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1180 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1440 | đạt |  |
| Mẻ nấu `prod-batch` | màn | 390 | đạt |  |
| Mẻ nấu `prod-batch` | màn | 820 | đạt |  |
| Mẻ nấu `prod-batch` | màn | 1180 | đạt |  |
| Mẻ nấu `prod-batch` | màn | 1440 | đạt |  |
| Hao hụt `prod-waste` | màn | 390 | đạt |  |
| Hao hụt `prod-waste` | màn | 820 | đạt |  |
| Hao hụt `prod-waste` | màn | 1180 | đạt |  |
| Hao hụt `prod-waste` | màn | 1440 | đạt |  |
| Hao hụt `prod-waste` | chi tiết dòng đầu | 1180 | đạt |  |
| Hao hụt `prod-waste` | chi tiết dòng đầu | 1440 | đạt |  |
| Hao hụt `prod-waste` | hộp thoại Thêm | 1180 | đạt |  |
| Hao hụt `prod-waste` | hộp thoại Thêm | 1440 | đạt |  |
| Sổ kiểm tra hàng nhập `qc-inspection` | màn | 390 | đạt |  |
| Sổ kiểm tra hàng nhập `qc-inspection` | màn | 820 | đạt |  |
| Sổ kiểm tra hàng nhập `qc-inspection` | màn | 1180 | đạt |  |
| Sổ kiểm tra hàng nhập `qc-inspection` | màn | 1440 | đạt |  |
| Kiểm tra theo ca / mẻ `qc-checklist-result` | màn | 390 | đạt |  |
| Kiểm tra theo ca / mẻ `qc-checklist-result` | màn | 820 | đạt |  |
| Kiểm tra theo ca / mẻ `qc-checklist-result` | màn | 1180 | đạt |  |
| Kiểm tra theo ca / mẻ `qc-checklist-result` | màn | 1440 | đạt |  |
| Nhật ký nhiệt độ `qc-temperature` | màn | 390 | đạt |  |
| Nhật ký nhiệt độ `qc-temperature` | màn | 820 | đạt |  |
| Nhật ký nhiệt độ `qc-temperature` | màn | 1180 | đạt |  |
| Nhật ký nhiệt độ `qc-temperature` | màn | 1440 | đạt |  |
| Vệ sinh khay hộp `qc-cleaning` | màn | 390 | đạt |  |
| Vệ sinh khay hộp `qc-cleaning` | màn | 820 | đạt |  |
| Vệ sinh khay hộp `qc-cleaning` | màn | 1180 | đạt |  |
| Vệ sinh khay hộp `qc-cleaning` | màn | 1440 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 390 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 820 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 1180 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 1440 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 390 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 820 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 1180 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 1440 | đạt |  |
| Khay hộp theo khách `log-packaging-ledger` | màn | 390 | đạt |  |
| Khay hộp theo khách `log-packaging-ledger` | màn | 820 | đạt |  |
| Khay hộp theo khách `log-packaging-ledger` | màn | 1180 | đạt |  |
| Khay hộp theo khách `log-packaging-ledger` | màn | 1440 | đạt |  |
| Loại hộp / khay `log-packaging-type` | màn | 390 | đạt |  |
| Loại hộp / khay `log-packaging-type` | màn | 820 | đạt |  |
| Loại hộp / khay `log-packaging-type` | màn | 1180 | **Chữ tiếng Anh / mã (D-88)** 1: «PackagingType» trong «PKG-FEE seed – từ ReferenceLists:Packagi» | [ảnh](../frontend-handoff/assets/resp-1/log-packaging-type-1180.png) |
| Loại hộp / khay `log-packaging-type` | màn | 1440 | **Chữ tiếng Anh / mã (D-88)** 1: «PackagingType» trong «PKG-FEE seed – từ ReferenceLists:Packagi» | [ảnh](../frontend-handoff/assets/resp-1/log-packaging-type-1440.png) |
| Định mức bao bì `log-packaging-norm` | màn | 390 | đạt |  |
| Định mức bao bì `log-packaging-norm` | màn | 820 | đạt |  |
| Định mức bao bì `log-packaging-norm` | màn | 1180 | đạt |  |
| Định mức bao bì `log-packaging-norm` | màn | 1440 | đạt |  |
| Chấm công `hr-attendance` | màn | 390 | đạt |  |
| Chấm công `hr-attendance` | màn | 820 | đạt |  |
| Chấm công `hr-attendance` | màn | 1180 | đạt |  |
| Chấm công `hr-attendance` | màn | 1440 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 390 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 820 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1180 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1440 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 1180 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 1440 | đạt |  |
| Dây chuyền & trạm bếp `prod-line` | màn | 390 | đạt |  |
| Dây chuyền & trạm bếp `prod-line` | màn | 820 | đạt |  |
| Dây chuyền & trạm bếp `prod-line` | màn | 1180 | đạt |  |
| Dây chuyền & trạm bếp `prod-line` | màn | 1440 | đạt |  |
| Trợ lý nổi (mở khung) `tro-ly-noi` | màn | 390 | đạt |  |
| Trợ lý nổi (mở khung) `tro-ly-noi` | màn | 820 | đạt |  |
| Trợ lý nổi (mở khung) `tro-ly-noi` | màn | 1180 | đạt |  |
| Trợ lý nổi (mở khung) `tro-ly-noi` | màn | 1440 | đạt |  |

## Nhóm 2 – quản lý trên máy tính bảng

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Bảng điều hành `dash-exec` | màn | 390 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 820 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 1180 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 1440 | đạt |  |
| Bảng điều hành `dash-exec` | tab overview | 390 | đạt |  |
| Bảng điều hành `dash-exec` | tab overview | 820 | đạt |  |
| Bảng điều hành `dash-exec` | tab overview | 1180 | đạt |  |
| Bảng điều hành `dash-exec` | tab overview | 1440 | đạt |  |
| Bảng điều hành `dash-exec` | tab kpi | 390 | đạt |  |
| Bảng điều hành `dash-exec` | tab kpi | 820 | đạt |  |
| Bảng điều hành `dash-exec` | tab kpi | 1180 | đạt |  |
| Bảng điều hành `dash-exec` | tab kpi | 1440 | đạt |  |
| Bảng điều hành `dash-exec` | tab cost | 390 | đạt |  |
| Bảng điều hành `dash-exec` | tab cost | 820 | đạt |  |
| Bảng điều hành `dash-exec` | tab cost | 1180 | đạt |  |
| Bảng điều hành `dash-exec` | tab cost | 1440 | đạt |  |
| Bảng điều hành `dash-exec` | tab pl | 390 | đạt |  |
| Bảng điều hành `dash-exec` | tab pl | 820 | đạt |  |
| Bảng điều hành `dash-exec` | tab pl | 1180 | đạt |  |
| Bảng điều hành `dash-exec` | tab pl | 1440 | đạt |  |
| Bảng điều hành `dash-exec` | chi tiết dòng đầu | 390 | đạt |  |
| Bảng điều hành `dash-exec` | chi tiết dòng đầu | 820 | đạt |  |
| Bảng điều hành `dash-exec` | chi tiết dòng đầu | 1180 | đạt |  |
| Bảng điều hành `dash-exec` | chi tiết dòng đầu | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab overview | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab overview | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab overview | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab overview | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab chat | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab chat | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab chat | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab chat | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab tasks | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab tasks | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab tasks | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab tasks | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab flow | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab flow | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab flow | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab flow | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab schedule | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab schedule | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab schedule | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab schedule | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab log | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab log | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab log | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab log | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab usage | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab usage | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab usage | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab usage | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab bot | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab bot | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab bot | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab bot | 1440 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 390 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 820 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 1180 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 1440 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 390 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 820 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1180 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1440 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 390 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 820 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 1180 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 1440 | đạt |  |
| Kế hoạch mua `scm-requirement` | màn | 390 | đạt |  |
| Kế hoạch mua `scm-requirement` | màn | 820 | đạt |  |
| Kế hoạch mua `scm-requirement` | màn | 1180 | đạt |  |
| Kế hoạch mua `scm-requirement` | màn | 1440 | đạt |  |
| Danh mục chỉ số `kpi-definition` | màn | 390 | đạt |  |
| Danh mục chỉ số `kpi-definition` | màn | 820 | đạt |  |
| Danh mục chỉ số `kpi-definition` | màn | 1180 | đạt |  |
| Danh mục chỉ số `kpi-definition` | màn | 1440 | đạt |  |
| Danh mục chỉ số `kpi-definition` | chi tiết dòng đầu | 390 | đạt |  |
| Danh mục chỉ số `kpi-definition` | chi tiết dòng đầu | 820 | đạt |  |
| Danh mục chỉ số `kpi-definition` | chi tiết dòng đầu | 1180 | đạt |  |
| Danh mục chỉ số `kpi-definition` | chi tiết dòng đầu | 1440 | đạt |  |
| Danh mục chỉ số `kpi-definition` | hộp thoại Thêm | 390 | đạt |  |
| Danh mục chỉ số `kpi-definition` | hộp thoại Thêm | 820 | đạt |  |
| Danh mục chỉ số `kpi-definition` | hộp thoại Thêm | 1180 | đạt |  |
| Danh mục chỉ số `kpi-definition` | hộp thoại Thêm | 1440 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | màn | 390 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | màn | 820 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | màn | 1180 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | màn | 1440 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | chi tiết dòng đầu | 390 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | chi tiết dòng đầu | 820 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | hộp thoại Thêm | 390 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | hộp thoại Thêm | 820 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | hộp thoại Thêm | 1180 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | hộp thoại Thêm | 1440 | đạt |  |

## Nhóm 3 – còn lại

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Khách hàng `crm-customer` | màn | 390 | đạt |  |
| Khách hàng `crm-customer` | màn | 820 | đạt |  |
| Khách hàng `crm-customer` | màn | 1180 | đạt |  |
| Khách hàng `crm-customer` | màn | 1440 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 390 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 820 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 1180 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 1440 | đạt |  |
| Khách hàng `crm-customer` | hộp thoại Thêm | 390 | đạt |  |
| Khách hàng `crm-customer` | hộp thoại Thêm | 820 | đạt |  |
| Khách hàng `crm-customer` | hộp thoại Thêm | 1180 | đạt |  |
| Khách hàng `crm-customer` | hộp thoại Thêm | 1440 | đạt |  |
| Hợp đồng `crm-contract` | màn | 390 | đạt |  |
| Hợp đồng `crm-contract` | màn | 820 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1180 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1440 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 390 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 820 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 1180 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 1440 | đạt |  |
| Hợp đồng `crm-contract` | hộp thoại Thêm | 390 | đạt |  |
| Hợp đồng `crm-contract` | hộp thoại Thêm | 820 | đạt |  |
| Hợp đồng `crm-contract` | hộp thoại Thêm | 1180 | đạt |  |
| Hợp đồng `crm-contract` | hộp thoại Thêm | 1440 | đạt |  |
| Dự báo suất ăn `crm-forecast` | màn | 390 | đạt |  |
| Dự báo suất ăn `crm-forecast` | màn | 820 | đạt |  |
| Dự báo suất ăn `crm-forecast` | màn | 1180 | đạt |  |
| Dự báo suất ăn `crm-forecast` | màn | 1440 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 390 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 820 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 1180 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 1440 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 390 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 820 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 1180 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 1440 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 390 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 820 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 1180 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 1440 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 390 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 820 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 1180 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 1440 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 390 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 820 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 1180 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 1440 | đạt |  |
| Khớp mã AMIS `acc-amis-code` | màn | 390 | đạt |  |
| Khớp mã AMIS `acc-amis-code` | màn | 820 | đạt |  |
| Khớp mã AMIS `acc-amis-code` | màn | 1180 | đạt |  |
| Khớp mã AMIS `acc-amis-code` | màn | 1440 | đạt |  |
| Đối chiếu với AMIS `acc-amis-recon` | màn | 390 | đạt |  |
| Đối chiếu với AMIS `acc-amis-recon` | màn | 820 | đạt |  |
| Đối chiếu với AMIS `acc-amis-recon` | màn | 1180 | đạt |  |
| Đối chiếu với AMIS `acc-amis-recon` | màn | 1440 | đạt |  |
| Khóa kỳ `acc-period` | màn | 390 | đạt |  |
| Khóa kỳ `acc-period` | màn | 820 | đạt |  |
| Khóa kỳ `acc-period` | màn | 1180 | đạt |  |
| Khóa kỳ `acc-period` | màn | 1440 | đạt |  |
| Đơn khách lẻ `sal-retail-order` | màn | 390 | đạt |  |
| Đơn khách lẻ `sal-retail-order` | màn | 820 | đạt |  |
| Đơn khách lẻ `sal-retail-order` | màn | 1180 | đạt |  |
| Đơn khách lẻ `sal-retail-order` | màn | 1440 | đạt |  |
| Sản phẩm bán lẻ `sal-retail-product` | màn | 390 | đạt |  |
| Sản phẩm bán lẻ `sal-retail-product` | màn | 820 | đạt |  |
| Sản phẩm bán lẻ `sal-retail-product` | màn | 1180 | đạt |  |
| Sản phẩm bán lẻ `sal-retail-product` | màn | 1440 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 390 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 820 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 1180 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 1440 | đạt |  |
| Công thức chế biến `menu-recipe` | màn | 390 | đạt |  |
| Công thức chế biến `menu-recipe` | màn | 820 | đạt |  |
| Công thức chế biến `menu-recipe` | màn | 1180 | đạt |  |
| Công thức chế biến `menu-recipe` | màn | 1440 | đạt |  |
| Công thức chế biến `menu-recipe` | hộp thoại Thêm | 390 | đạt |  |
| Công thức chế biến `menu-recipe` | hộp thoại Thêm | 820 | đạt |  |
| Công thức chế biến `menu-recipe` | hộp thoại Thêm | 1180 | đạt |  |
| Công thức chế biến `menu-recipe` | hộp thoại Thêm | 1440 | đạt |  |
| Món ăn `menu-dish` | màn | 390 | đạt |  |
| Món ăn `menu-dish` | màn | 820 | đạt |  |
| Món ăn `menu-dish` | màn | 1180 | đạt |  |
| Món ăn `menu-dish` | màn | 1440 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 390 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 820 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 1180 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 1440 | đạt |  |
| Món ăn `menu-dish` | hộp thoại Thêm | 390 | đạt |  |
| Món ăn `menu-dish` | hộp thoại Thêm | 820 | đạt |  |
| Món ăn `menu-dish` | hộp thoại Thêm | 1180 | đạt |  |
| Món ăn `menu-dish` | hộp thoại Thêm | 1440 | đạt |  |
| Đề nghị mua hàng `scm-pr` | màn | 390 | đạt |  |
| Đề nghị mua hàng `scm-pr` | màn | 820 | đạt |  |
| Đề nghị mua hàng `scm-pr` | màn | 1180 | đạt |  |
| Đề nghị mua hàng `scm-pr` | màn | 1440 | đạt |  |
| Đề nghị mua hàng `scm-pr` | chi tiết dòng đầu | 1180 | đạt |  |
| Đề nghị mua hàng `scm-pr` | chi tiết dòng đầu | 1440 | đạt |  |
| Đề nghị mua hàng `scm-pr` | hộp thoại Thêm | 1180 | đạt |  |
| Đề nghị mua hàng `scm-pr` | hộp thoại Thêm | 1440 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 390 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 820 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 1180 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 1440 | đạt |  |
| Đơn mua hàng `scm-po` | chi tiết dòng đầu | 1180 | đạt |  |
| Đơn mua hàng `scm-po` | chi tiết dòng đầu | 1440 | đạt |  |
| Đơn mua hàng `scm-po` | hộp thoại Thêm | 1180 | đạt |  |
| Đơn mua hàng `scm-po` | hộp thoại Thêm | 1440 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 390 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 820 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 1180 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 1440 | đạt |  |
| Nhà cung cấp `scm-supplier` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhà cung cấp `scm-supplier` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhà cung cấp `scm-supplier` | hộp thoại Thêm | 1180 | đạt |  |
| Nhà cung cấp `scm-supplier` | hộp thoại Thêm | 1440 | đạt |  |
| Bảng giá nhà cung cấp `scm-supplier-material` | màn | 390 | đạt |  |
| Bảng giá nhà cung cấp `scm-supplier-material` | màn | 820 | đạt |  |
| Bảng giá nhà cung cấp `scm-supplier-material` | màn | 1180 | đạt |  |
| Bảng giá nhà cung cấp `scm-supplier-material` | màn | 1440 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 390 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 820 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 1180 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 1440 | đạt |  |
| Nguyên liệu `scm-ingredient` | chi tiết dòng đầu | 1180 | đạt |  |
| Nguyên liệu `scm-ingredient` | chi tiết dòng đầu | 1440 | đạt |  |
| Nguyên liệu `scm-ingredient` | hộp thoại Thêm | 1180 | đạt |  |
| Nguyên liệu `scm-ingredient` | hộp thoại Thêm | 1440 | đạt |  |
| Nhận hàng `scm-gr` | màn | 390 | đạt |  |
| Nhận hàng `scm-gr` | màn | 820 | đạt |  |
| Nhận hàng `scm-gr` | màn | 1180 | đạt |  |
| Nhận hàng `scm-gr` | màn | 1440 | đạt |  |
| Nhận hàng `scm-gr` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhận hàng `scm-gr` | chi tiết dòng đầu | 1440 | đạt |  |
| Trả hàng NCC `scm-supplier-return` | màn | 390 | đạt |  |
| Trả hàng NCC `scm-supplier-return` | màn | 820 | đạt |  |
| Trả hàng NCC `scm-supplier-return` | màn | 1180 | đạt |  |
| Trả hàng NCC `scm-supplier-return` | màn | 1440 | đạt |  |
| Tồn kho `scm-inv-balance` | màn | 390 | đạt |  |
| Tồn kho `scm-inv-balance` | màn | 820 | đạt |  |
| Tồn kho `scm-inv-balance` | màn | 1180 | đạt |  |
| Tồn kho `scm-inv-balance` | màn | 1440 | đạt |  |
| Tồn kho `scm-inv-balance` | chi tiết dòng đầu | 1180 | đạt |  |
| Tồn kho `scm-inv-balance` | chi tiết dòng đầu | 1440 | đạt |  |
| Điều phối giao hàng `log-route` | màn | 390 | đạt |  |
| Điều phối giao hàng `log-route` | màn | 820 | đạt |  |
| Điều phối giao hàng `log-route` | màn | 1180 | đạt |  |
| Điều phối giao hàng `log-route` | màn | 1440 | đạt |  |
| Theo dõi giao hàng `log-execution` | màn | 390 | đạt |  |
| Theo dõi giao hàng `log-execution` | màn | 820 | đạt |  |
| Theo dõi giao hàng `log-execution` | màn | 1180 | đạt |  |
| Theo dõi giao hàng `log-execution` | màn | 1440 | đạt |  |
| Nhân viên `adm-employee` | màn | 390 | đạt |  |
| Nhân viên `adm-employee` | màn | 820 | đạt |  |
| Nhân viên `adm-employee` | màn | 1180 | đạt |  |
| Nhân viên `adm-employee` | màn | 1440 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 390 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 820 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 1180 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 1440 | đạt |  |
| Tổng quan danh mục `sys-catalog` | màn | 390 | đạt |  |
| Tổng quan danh mục `sys-catalog` | màn | 820 | đạt |  |
| Tổng quan danh mục `sys-catalog` | màn | 1180 | đạt |  |
| Tổng quan danh mục `sys-catalog` | màn | 1440 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 390 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 820 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 1180 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 1440 | đạt |  |
| Chức vụ `adm-position` | màn | 390 | đạt |  |
| Chức vụ `adm-position` | màn | 820 | đạt |  |
| Chức vụ `adm-position` | màn | 1180 | đạt |  |
| Chức vụ `adm-position` | màn | 1440 | đạt |  |
| Chức vụ `adm-position` | chi tiết dòng đầu | 1180 | đạt |  |
| Chức vụ `adm-position` | chi tiết dòng đầu | 1440 | đạt |  |
| Chức vụ `adm-position` | hộp thoại Thêm | 1180 | đạt |  |
| Chức vụ `adm-position` | hộp thoại Thêm | 1440 | đạt |  |
| Ca làm việc `hr-shift` | màn | 390 | đạt |  |
| Ca làm việc `hr-shift` | màn | 820 | đạt |  |
| Ca làm việc `hr-shift` | màn | 1180 | đạt |  |
| Ca làm việc `hr-shift` | màn | 1440 | đạt |  |
| Ca làm việc `hr-shift` | chi tiết dòng đầu | 1180 | đạt |  |
| Ca làm việc `hr-shift` | chi tiết dòng đầu | 1440 | đạt |  |
| Ca làm việc `hr-shift` | hộp thoại Thêm | 1180 | đạt |  |
| Ca làm việc `hr-shift` | hộp thoại Thêm | 1440 | đạt |  |
| Đơn vị tính `scm-uom` | màn | 390 | đạt |  |
| Đơn vị tính `scm-uom` | màn | 820 | đạt |  |
| Đơn vị tính `scm-uom` | màn | 1180 | đạt |  |
| Đơn vị tính `scm-uom` | màn | 1440 | đạt |  |
| Kho & vị trí `scm-warehouse` | màn | 390 | đạt |  |
| Kho & vị trí `scm-warehouse` | màn | 820 | đạt |  |
| Kho & vị trí `scm-warehouse` | màn | 1180 | đạt |  |
| Kho & vị trí `scm-warehouse` | màn | 1440 | đạt |  |
| Kho & vị trí `scm-warehouse` | chi tiết dòng đầu | 1180 | đạt |  |
| Kho & vị trí `scm-warehouse` | chi tiết dòng đầu | 1440 | đạt |  |
| Kho & vị trí `scm-warehouse` | hộp thoại Thêm | 1180 | đạt |  |
| Kho & vị trí `scm-warehouse` | hộp thoại Thêm | 1440 | đạt |  |
| Xe giao hàng `log-vehicle` | màn | 390 | đạt |  |
| Xe giao hàng `log-vehicle` | màn | 820 | đạt |  |
| Xe giao hàng `log-vehicle` | màn | 1180 | đạt |  |
| Xe giao hàng `log-vehicle` | màn | 1440 | đạt |  |
| Xe giao hàng `log-vehicle` | chi tiết dòng đầu | 1180 | đạt |  |
| Xe giao hàng `log-vehicle` | chi tiết dòng đầu | 1440 | đạt |  |
| Xe giao hàng `log-vehicle` | hộp thoại Thêm | 1180 | đạt |  |
| Xe giao hàng `log-vehicle` | hộp thoại Thêm | 1440 | đạt |  |
| Kho tri thức `knowledge` | màn | 390 | đạt |  |
| Kho tri thức `knowledge` | màn | 820 | đạt |  |
| Kho tri thức `knowledge` | màn | 1180 | đạt |  |
| Kho tri thức `knowledge` | màn | 1440 | đạt |  |
| Hướng dẫn sử dụng `user-guide` | màn | 390 | đạt |  |
| Hướng dẫn sử dụng `user-guide` | màn | 820 | đạt |  |
| Hướng dẫn sử dụng `user-guide` | màn | 1180 | đạt |  |
| Hướng dẫn sử dụng `user-guide` | màn | 1440 | đạt |  |
| Tin nhắn đi `int-outbound` | màn | 390 | đạt |  |
| Tin nhắn đi `int-outbound` | màn | 820 | đạt |  |
| Tin nhắn đi `int-outbound` | màn | 1180 | đạt |  |
| Tin nhắn đi `int-outbound` | màn | 1440 | đạt |  |
| Tin nhắn đi `int-outbound` | chi tiết dòng đầu | 1180 | đạt |  |
| Tin nhắn đi `int-outbound` | chi tiết dòng đầu | 1440 | đạt |  |
| Liên kết tài khoản chat `int-identity` | màn | 390 | đạt |  |
| Liên kết tài khoản chat `int-identity` | màn | 820 | đạt |  |
| Liên kết tài khoản chat `int-identity` | màn | 1180 | đạt |  |
| Liên kết tài khoản chat `int-identity` | màn | 1440 | đạt |  |
| Liên kết tài khoản chat `int-identity` | chi tiết dòng đầu | 390 | đạt |  |
| Liên kết tài khoản chat `int-identity` | chi tiết dòng đầu | 820 | đạt |  |
| Liên kết tài khoản chat `int-identity` | chi tiết dòng đầu | 1180 | đạt |  |
| Liên kết tài khoản chat `int-identity` | chi tiết dòng đầu | 1440 | đạt |  |
| Danh mục dùng chung `adm-reference` | màn | 390 | đạt |  |
| Danh mục dùng chung `adm-reference` | màn | 820 | đạt |  |
| Danh mục dùng chung `adm-reference` | màn | 1180 | đạt |  |
| Danh mục dùng chung `adm-reference` | màn | 1440 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | màn | 390 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | màn | 820 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | màn | 1180 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | màn | 1440 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | chi tiết dòng đầu | 390 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | chi tiết dòng đầu | 820 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | chi tiết dòng đầu | 1180 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | chi tiết dòng đầu | 1440 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | hộp thoại Thêm | 390 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | hộp thoại Thêm | 820 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | hộp thoại Thêm | 1180 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | hộp thoại Thêm | 1440 | đạt |  |
| Tài khoản `adm-user` | màn | 390 | đạt |  |
| Tài khoản `adm-user` | màn | 820 | đạt |  |
| Tài khoản `adm-user` | màn | 1180 | đạt |  |
| Tài khoản `adm-user` | màn | 1440 | đạt |  |
| Tài khoản `adm-user` | hộp thoại Thêm | 390 | đạt |  |
| Tài khoản `adm-user` | hộp thoại Thêm | 820 | đạt |  |
| Tài khoản `adm-user` | hộp thoại Thêm | 1180 | đạt |  |
| Tài khoản `adm-user` | hộp thoại Thêm | 1440 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 390 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 820 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 1180 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 1440 | đạt |  |
| Nhóm quyền `adm-usergroup` | hộp thoại Thêm | 390 | đạt |  |
| Nhóm quyền `adm-usergroup` | hộp thoại Thêm | 820 | đạt |  |
| Nhóm quyền `adm-usergroup` | hộp thoại Thêm | 1180 | đạt |  |
| Nhóm quyền `adm-usergroup` | hộp thoại Thêm | 1440 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 390 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 820 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 1180 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 1440 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 390 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 820 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 1180 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 1440 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 390 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 820 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 1180 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 1440 | đạt |  |
| Tài liệu đính kèm `adm-document` | chi tiết dòng đầu | 390 | đạt |  |
| Tài liệu đính kèm `adm-document` | chi tiết dòng đầu | 820 | đạt |  |
| Tài liệu đính kèm `adm-document` | chi tiết dòng đầu | 1180 | đạt |  |
| Tài liệu đính kèm `adm-document` | chi tiết dòng đầu | 1440 | đạt |  |
| Job tự động `adm-job` | màn | 390 | đạt |  |
| Job tự động `adm-job` | màn | 820 | đạt |  |
| Job tự động `adm-job` | màn | 1180 | đạt |  |
| Job tự động `adm-job` | màn | 1440 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 390 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 820 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 1180 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 1440 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 390 | **Chữ tiếng Anh / mã (D-88)** 1: «CorrelationId» trong «- Actor: SYSTEM:061877ad-396c-4386-8868-» | [ảnh](../frontend-handoff/assets/resp-1/adm-audit-chi-tiet-390.png) |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 820 | **Chữ tiếng Anh / mã (D-88)** 1: «CorrelationId» trong «- Actor: SYSTEM:061877ad-396c-4386-8868-» | [ảnh](../frontend-handoff/assets/resp-1/adm-audit-chi-tiet-820.png) |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 1180 | **Chữ tiếng Anh / mã (D-88)** 1: «CorrelationId» trong «- Actor: SYSTEM:061877ad-396c-4386-8868-» | [ảnh](../frontend-handoff/assets/resp-1/adm-audit-chi-tiet-1180.png) |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 1440 | **Chữ tiếng Anh / mã (D-88)** 1: «CorrelationId» trong «- Actor: SYSTEM:061877ad-396c-4386-8868-» | [ảnh](../frontend-handoff/assets/resp-1/adm-audit-chi-tiet-1440.png) |
| Nhật ký thay đổi dữ liệu `adm-audit` | hộp thoại Thêm | 390 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | hộp thoại Thêm | 820 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | hộp thoại Thêm | 1180 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | hộp thoại Thêm | 1440 | đạt |  |
| Nhật ký truy cập `adm-access-log` | màn | 390 | đạt |  |
| Nhật ký truy cập `adm-access-log` | màn | 820 | đạt |  |
| Nhật ký truy cập `adm-access-log` | màn | 1180 | đạt |  |
| Nhật ký truy cập `adm-access-log` | màn | 1440 | đạt |  |
| Nhật ký truy cập `adm-access-log` | chi tiết dòng đầu | 390 | đạt |  |
| Nhật ký truy cập `adm-access-log` | chi tiết dòng đầu | 820 | đạt |  |
| Nhật ký truy cập `adm-access-log` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhật ký truy cập `adm-access-log` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhật ký truy cập `adm-access-log` | hộp thoại Thêm | 390 | đạt |  |
| Nhật ký truy cập `adm-access-log` | hộp thoại Thêm | 820 | đạt |  |
| Nhật ký truy cập `adm-access-log` | hộp thoại Thêm | 1180 | đạt |  |
| Nhật ký truy cập `adm-access-log` | hộp thoại Thêm | 1440 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 390 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 820 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 1180 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 1440 | đạt |  |
| Kênh nhắn tin `int-channel` | màn | 390 | đạt |  |
| Kênh nhắn tin `int-channel` | màn | 820 | đạt |  |
| Kênh nhắn tin `int-channel` | màn | 1180 | đạt |  |
| Kênh nhắn tin `int-channel` | màn | 1440 | đạt |  |
| Kênh nhắn tin `int-channel` | chi tiết dòng đầu | 390 | đạt |  |
| Kênh nhắn tin `int-channel` | chi tiết dòng đầu | 820 | đạt |  |
| Kênh nhắn tin `int-channel` | chi tiết dòng đầu | 1180 | đạt |  |
| Kênh nhắn tin `int-channel` | chi tiết dòng đầu | 1440 | đạt |  |
| Kênh nhắn tin `int-channel` | hộp thoại Thêm | 390 | đạt |  |
| Kênh nhắn tin `int-channel` | hộp thoại Thêm | 820 | đạt |  |
| Kênh nhắn tin `int-channel` | hộp thoại Thêm | 1180 | đạt |  |
| Kênh nhắn tin `int-channel` | hộp thoại Thêm | 1440 | đạt |  |
| Bot `int-bot` | màn | 390 | đạt |  |
| Bot `int-bot` | màn | 820 | đạt |  |
| Bot `int-bot` | màn | 1180 | đạt |  |
| Bot `int-bot` | màn | 1440 | đạt |  |
| Bot `int-bot` | chi tiết dòng đầu | 390 | đạt |  |
| Bot `int-bot` | chi tiết dòng đầu | 820 | đạt |  |
| Bot `int-bot` | chi tiết dòng đầu | 1180 | đạt |  |
| Bot `int-bot` | chi tiết dòng đầu | 1440 | đạt |  |
| Bot `int-bot` | hộp thoại Thêm | 390 | đạt |  |
| Bot `int-bot` | hộp thoại Thêm | 820 | đạt |  |
| Bot `int-bot` | hộp thoại Thêm | 1180 | đạt |  |
| Bot `int-bot` | hộp thoại Thêm | 1440 | đạt |  |
| Tin nhắn đến `int-inbound` | màn | 390 | đạt |  |
| Tin nhắn đến `int-inbound` | màn | 820 | đạt |  |
| Tin nhắn đến `int-inbound` | màn | 1180 | đạt |  |
| Tin nhắn đến `int-inbound` | màn | 1440 | đạt |  |
| Tin nhắn đến `int-inbound` | chi tiết dòng đầu | 390 | đạt |  |
| Tin nhắn đến `int-inbound` | chi tiết dòng đầu | 820 | đạt |  |
| Tin nhắn đến `int-inbound` | chi tiết dòng đầu | 1180 | đạt |  |
| Tin nhắn đến `int-inbound` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 390 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 820 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 1180 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 1440 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 390 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 820 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhật ký tích hợp `int-log` | hộp thoại Thêm | 390 | đạt |  |
| Nhật ký tích hợp `int-log` | hộp thoại Thêm | 820 | đạt |  |
| Nhật ký tích hợp `int-log` | hộp thoại Thêm | 1180 | đạt |  |
| Nhật ký tích hợp `int-log` | hộp thoại Thêm | 1440 | đạt |  |
| Cổng khách lẻ › Trang chủ `khach-le-trang-chu` | màn | 390 | đạt |  |
| Cổng khách lẻ › Trang chủ `khach-le-trang-chu` | màn | 820 | đạt |  |
| Cổng khách lẻ › Trang chủ `khach-le-trang-chu` | màn | 1180 | đạt |  |
| Cổng khách lẻ › Trang chủ `khach-le-trang-chu` | màn | 1440 | đạt |  |
| Cổng khách lẻ › Thực đơn tuần `khach-le-thuc-don` | màn | 390 | đạt |  |
| Cổng khách lẻ › Thực đơn tuần `khach-le-thuc-don` | màn | 820 | đạt |  |
| Cổng khách lẻ › Thực đơn tuần `khach-le-thuc-don` | màn | 1180 | đạt |  |
| Cổng khách lẻ › Thực đơn tuần `khach-le-thuc-don` | màn | 1440 | đạt |  |
| Cổng khách lẻ › Sản phẩm `khach-le-san-pham` | màn | 390 | đạt |  |
| Cổng khách lẻ › Sản phẩm `khach-le-san-pham` | màn | 820 | đạt |  |
| Cổng khách lẻ › Sản phẩm `khach-le-san-pham` | màn | 1180 | đạt |  |
| Cổng khách lẻ › Sản phẩm `khach-le-san-pham` | màn | 1440 | đạt |  |
| Cổng khách lẻ › Giỏ hàng `khach-le-gio-hang` | màn | 390 | đạt |  |
| Cổng khách lẻ › Giỏ hàng `khach-le-gio-hang` | màn | 820 | đạt |  |
| Cổng khách lẻ › Giỏ hàng `khach-le-gio-hang` | màn | 1180 | đạt |  |
| Cổng khách lẻ › Giỏ hàng `khach-le-gio-hang` | màn | 1440 | đạt |  |
| Cổng khách lẻ › Tài khoản `khach-le-tai-khoan` | màn | 390 | đạt |  |
| Cổng khách lẻ › Tài khoản `khach-le-tai-khoan` | màn | 820 | đạt |  |
| Cổng khách lẻ › Tài khoản `khach-le-tai-khoan` | màn | 1180 | đạt |  |
| Cổng khách lẻ › Tài khoản `khach-le-tai-khoan` | màn | 1440 | đạt |  |
| Cổng khách lẻ › Đơn của tôi `khach-le-don-cua-toi` | màn | 390 | đạt |  |
| Cổng khách lẻ › Đơn của tôi `khach-le-don-cua-toi` | màn | 820 | đạt |  |
| Cổng khách lẻ › Đơn của tôi `khach-le-don-cua-toi` | màn | 1180 | đạt |  |
| Cổng khách lẻ › Đơn của tôi `khach-le-don-cua-toi` | màn | 1440 | đạt |  |
| Cổng khách lẻ › Tra cứu đơn `khach-le-tra-cuu-don` | màn | 390 | đạt |  |
| Cổng khách lẻ › Tra cứu đơn `khach-le-tra-cuu-don` | màn | 820 | đạt |  |
| Cổng khách lẻ › Tra cứu đơn `khach-le-tra-cuu-don` | màn | 1180 | đạt |  |
| Cổng khách lẻ › Tra cứu đơn `khach-le-tra-cuu-don` | màn | 1440 | đạt |  |
| Cổng khách lẻ › Chính sách `khach-le-chinh-sach` | màn | 390 | đạt |  |
| Cổng khách lẻ › Chính sách `khach-le-chinh-sach` | màn | 820 | đạt |  |
| Cổng khách lẻ › Chính sách `khach-le-chinh-sach` | màn | 1180 | đạt |  |
| Cổng khách lẻ › Chính sách `khach-le-chinh-sach` | màn | 1440 | đạt |  |
| Cổng khách lẻ › Giới thiệu `khach-le-gioi-thieu` | màn | 390 | đạt |  |
| Cổng khách lẻ › Giới thiệu `khach-le-gioi-thieu` | màn | 820 | đạt |  |
| Cổng khách lẻ › Giới thiệu `khach-le-gioi-thieu` | màn | 1180 | đạt |  |
| Cổng khách lẻ › Giới thiệu `khach-le-gioi-thieu` | màn | 1440 | đạt |  |
| Cổng khách lẻ › Liên hệ `khach-le-lien-he` | màn | 390 | đạt |  |
| Cổng khách lẻ › Liên hệ `khach-le-lien-he` | màn | 820 | đạt |  |
| Cổng khách lẻ › Liên hệ `khach-le-lien-he` | màn | 1180 | đạt |  |
| Cổng khách lẻ › Liên hệ `khach-le-lien-he` | màn | 1440 | đạt |  |
