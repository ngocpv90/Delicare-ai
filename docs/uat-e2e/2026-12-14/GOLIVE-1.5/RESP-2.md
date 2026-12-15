# RESP_AUDIT – quét giao diện điện thoại / máy tính bảng (D-156, RESP-1)

> Sinh tự động bởi `node tools/ui-check/responsive-audit.mjs` – **không sửa tay** (chạy lại để cập nhật).

- Lúc chạy: 2026-12-14 13:25 (giờ VN) · commit `36b42aa1` · FE http://localhost:4211 · 26 phút
- Tài khoản: uat.sal-sales, uat.fin-acc, uat.fin-it (mỗi màn quét với vai trò đầu tiên có màn đó)
- Cỡ: điện thoại 390 (390×844, cảm ứng) · máy tính bảng dọc 768 (768×1024, cảm ứng) · iPad dọc 820 (820×1180, cảm ứng) · máy tính bảng ngang 1024 (1024×768, cảm ứng) · iPad ngang 1180 (1180×820, cảm ứng) · máy tính 1366 (1366×768) · máy tính 1440 (1440×900)
- Số màn: 73 · số lượt đo (màn × biến thể × cỡ): 952 · lượt có lỗi: 7

## Tổng hợp theo loại lỗi × cỡ (số lượt đo có lỗi)

| Loại lỗi | 390 | 768 | 820 | 1024 | 1180 | 1366 | 1440 | Tổng |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Lỗi JS | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| API 4xx/5xx | 1 | 1 | 1 | 1 | 1 | 1 | 1 | 7 |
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
| Việc của tôi `hr-my` | màn | 390 | đạt |  |
| Việc của tôi `hr-my` | màn | 768 | đạt |  |
| Việc của tôi `hr-my` | màn | 820 | đạt |  |
| Việc của tôi `hr-my` | màn | 1024 | đạt |  |
| Việc của tôi `hr-my` | màn | 1180 | đạt |  |
| Việc của tôi `hr-my` | màn | 1366 | đạt |  |
| Việc của tôi `hr-my` | màn | 1440 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 390 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 768 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 820 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1024 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1180 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1366 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1440 | đạt |  |
| Khay hộp theo khách `log-packaging-ledger` | màn | 390 | đạt |  |
| Khay hộp theo khách `log-packaging-ledger` | màn | 768 | đạt |  |
| Khay hộp theo khách `log-packaging-ledger` | màn | 820 | đạt |  |
| Khay hộp theo khách `log-packaging-ledger` | màn | 1024 | đạt |  |
| Khay hộp theo khách `log-packaging-ledger` | màn | 1180 | đạt |  |
| Khay hộp theo khách `log-packaging-ledger` | màn | 1366 | đạt |  |
| Khay hộp theo khách `log-packaging-ledger` | màn | 1440 | đạt |  |
| Loại hộp / khay `log-packaging-type` | màn | 390 | đạt |  |
| Loại hộp / khay `log-packaging-type` | màn | 768 | đạt |  |
| Loại hộp / khay `log-packaging-type` | màn | 820 | đạt |  |
| Loại hộp / khay `log-packaging-type` | màn | 1024 | đạt |  |
| Loại hộp / khay `log-packaging-type` | màn | 1180 | đạt |  |
| Loại hộp / khay `log-packaging-type` | màn | 1366 | đạt |  |
| Loại hộp / khay `log-packaging-type` | màn | 1440 | đạt |  |
| Định mức bao bì `log-packaging-norm` | màn | 390 | đạt |  |
| Định mức bao bì `log-packaging-norm` | màn | 768 | đạt |  |
| Định mức bao bì `log-packaging-norm` | màn | 820 | đạt |  |
| Định mức bao bì `log-packaging-norm` | màn | 1024 | đạt |  |
| Định mức bao bì `log-packaging-norm` | màn | 1180 | đạt |  |
| Định mức bao bì `log-packaging-norm` | màn | 1366 | đạt |  |
| Định mức bao bì `log-packaging-norm` | màn | 1440 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 390 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 768 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 820 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1024 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1180 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1366 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1440 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 390 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 768 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 820 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 1024 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 1180 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 1366 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 1440 | đạt |  |
| Sổ sản xuất `prod-book` | chi tiết dòng đầu | 390 | **API 4xx/5xx** 1: 403 ProductionBatch/GetOverview | [ảnh](img2/prod-book-chi-tiet-390.png) |
| Sổ sản xuất `prod-book` | chi tiết dòng đầu | 768 | **API 4xx/5xx** 1: 403 ProductionBatch/GetOverview | [ảnh](img2/prod-book-chi-tiet-768.png) |
| Sổ sản xuất `prod-book` | chi tiết dòng đầu | 820 | **API 4xx/5xx** 1: 403 ProductionBatch/GetOverview | [ảnh](img2/prod-book-chi-tiet-820.png) |
| Sổ sản xuất `prod-book` | chi tiết dòng đầu | 1024 | **API 4xx/5xx** 1: 403 ProductionBatch/GetOverview | [ảnh](img2/prod-book-chi-tiet-1024.png) |
| Sổ sản xuất `prod-book` | chi tiết dòng đầu | 1180 | **API 4xx/5xx** 1: 403 ProductionBatch/GetOverview | [ảnh](img2/prod-book-chi-tiet-1180.png) |
| Sổ sản xuất `prod-book` | chi tiết dòng đầu | 1366 | **API 4xx/5xx** 1: 403 ProductionBatch/GetOverview | [ảnh](img2/prod-book-chi-tiet-1366.png) |
| Sổ sản xuất `prod-book` | chi tiết dòng đầu | 1440 | **API 4xx/5xx** 1: 403 ProductionBatch/GetOverview | [ảnh](img2/prod-book-chi-tiet-1440.png) |
| Chấm công `hr-attendance` | màn | 390 | đạt |  |
| Chấm công `hr-attendance` | màn | 768 | đạt |  |
| Chấm công `hr-attendance` | màn | 820 | đạt |  |
| Chấm công `hr-attendance` | màn | 1024 | đạt |  |
| Chấm công `hr-attendance` | màn | 1180 | đạt |  |
| Chấm công `hr-attendance` | màn | 1366 | đạt |  |
| Chấm công `hr-attendance` | màn | 1440 | đạt |  |
| Trợ lý nổi (mở khung) `tro-ly-noi` | màn | 390 | đạt |  |
| Trợ lý nổi (mở khung) `tro-ly-noi` | màn | 768 | đạt |  |
| Trợ lý nổi (mở khung) `tro-ly-noi` | màn | 820 | đạt |  |
| Trợ lý nổi (mở khung) `tro-ly-noi` | màn | 1024 | đạt |  |
| Trợ lý nổi (mở khung) `tro-ly-noi` | màn | 1180 | đạt |  |
| Trợ lý nổi (mở khung) `tro-ly-noi` | màn | 1366 | đạt |  |
| Trợ lý nổi (mở khung) `tro-ly-noi` | màn | 1440 | đạt |  |
| Dây chuyền & trạm bếp `prod-line` | màn | 390 | đạt |  |
| Dây chuyền & trạm bếp `prod-line` | màn | 768 | đạt |  |
| Dây chuyền & trạm bếp `prod-line` | màn | 820 | đạt |  |
| Dây chuyền & trạm bếp `prod-line` | màn | 1024 | đạt |  |
| Dây chuyền & trạm bếp `prod-line` | màn | 1180 | đạt |  |
| Dây chuyền & trạm bếp `prod-line` | màn | 1366 | đạt |  |
| Dây chuyền & trạm bếp `prod-line` | màn | 1440 | đạt |  |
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
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 390 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 768 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 820 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 1024 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 1180 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 1366 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 1440 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | chi tiết dòng đầu | 390 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | chi tiết dòng đầu | 768 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | chi tiết dòng đầu | 820 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | chi tiết dòng đầu | 1024 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | chi tiết dòng đầu | 1180 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | chi tiết dòng đầu | 1366 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | chi tiết dòng đầu | 1440 | đạt |  |
| Sổ ATTP `qc-book` | màn | 390 | đạt |  |
| Sổ ATTP `qc-book` | màn | 768 | đạt |  |
| Sổ ATTP `qc-book` | màn | 820 | đạt |  |
| Sổ ATTP `qc-book` | màn | 1024 | đạt |  |
| Sổ ATTP `qc-book` | màn | 1180 | đạt |  |
| Sổ ATTP `qc-book` | màn | 1366 | đạt |  |
| Sổ ATTP `qc-book` | màn | 1440 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 390 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 768 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 820 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 1024 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 1180 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 1366 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 1440 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 390 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 768 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 820 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1024 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1180 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1366 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1440 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 390 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 768 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 820 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 1024 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 1180 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 1366 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 1440 | đạt |  |

## Nhóm 2 – quản lý trên máy tính bảng

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Đăng ký suất tuần `crm-order-week` | màn | 390 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 768 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 820 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 1024 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 1180 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 1366 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 1440 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 390 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 768 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 820 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1024 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1180 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1366 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1440 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 390 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 768 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 820 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 1024 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 1180 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 1366 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 1440 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 390 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 768 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 820 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 1024 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 1180 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 1366 | đạt |  |
| Bảng điều hành `dash-exec` | màn | 1440 | đạt |  |
| Bảng điều hành `dash-exec` | tab overview | 390 | đạt |  |
| Bảng điều hành `dash-exec` | tab overview | 768 | đạt |  |
| Bảng điều hành `dash-exec` | tab overview | 820 | đạt |  |
| Bảng điều hành `dash-exec` | tab overview | 1024 | đạt |  |
| Bảng điều hành `dash-exec` | tab overview | 1180 | đạt |  |
| Bảng điều hành `dash-exec` | tab overview | 1366 | đạt |  |
| Bảng điều hành `dash-exec` | tab overview | 1440 | đạt |  |
| Bảng điều hành `dash-exec` | tab kpi | 390 | đạt |  |
| Bảng điều hành `dash-exec` | tab kpi | 768 | đạt |  |
| Bảng điều hành `dash-exec` | tab kpi | 820 | đạt |  |
| Bảng điều hành `dash-exec` | tab kpi | 1024 | đạt |  |
| Bảng điều hành `dash-exec` | tab kpi | 1180 | đạt |  |
| Bảng điều hành `dash-exec` | tab kpi | 1366 | đạt |  |
| Bảng điều hành `dash-exec` | tab kpi | 1440 | đạt |  |
| Bảng điều hành `dash-exec` | tab cost | 390 | đạt |  |
| Bảng điều hành `dash-exec` | tab cost | 768 | đạt |  |
| Bảng điều hành `dash-exec` | tab cost | 820 | đạt |  |
| Bảng điều hành `dash-exec` | tab cost | 1024 | đạt |  |
| Bảng điều hành `dash-exec` | tab cost | 1180 | đạt |  |
| Bảng điều hành `dash-exec` | tab cost | 1366 | đạt |  |
| Bảng điều hành `dash-exec` | tab cost | 1440 | đạt |  |
| Bảng điều hành `dash-exec` | tab pl | 390 | đạt |  |
| Bảng điều hành `dash-exec` | tab pl | 768 | đạt |  |
| Bảng điều hành `dash-exec` | tab pl | 820 | đạt |  |
| Bảng điều hành `dash-exec` | tab pl | 1024 | đạt |  |
| Bảng điều hành `dash-exec` | tab pl | 1180 | đạt |  |
| Bảng điều hành `dash-exec` | tab pl | 1366 | đạt |  |
| Bảng điều hành `dash-exec` | tab pl | 1440 | đạt |  |
| Bảng điều hành `dash-exec` | chi tiết dòng đầu | 390 | đạt |  |
| Bảng điều hành `dash-exec` | chi tiết dòng đầu | 768 | đạt |  |
| Bảng điều hành `dash-exec` | chi tiết dòng đầu | 820 | đạt |  |
| Bảng điều hành `dash-exec` | chi tiết dòng đầu | 1024 | đạt |  |
| Bảng điều hành `dash-exec` | chi tiết dòng đầu | 1180 | đạt |  |
| Bảng điều hành `dash-exec` | chi tiết dòng đầu | 1366 | đạt |  |
| Bảng điều hành `dash-exec` | chi tiết dòng đầu | 1440 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 390 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 768 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 820 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 1024 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 1180 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 1366 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 768 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 1024 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 1366 | đạt |  |
| Trung tâm Agent `ai-agents` | màn | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab overview | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab overview | 768 | đạt |  |
| Trung tâm Agent `ai-agents` | tab overview | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab overview | 1024 | đạt |  |
| Trung tâm Agent `ai-agents` | tab overview | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab overview | 1366 | đạt |  |
| Trung tâm Agent `ai-agents` | tab overview | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab chat | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab chat | 768 | đạt |  |
| Trung tâm Agent `ai-agents` | tab chat | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab chat | 1024 | đạt |  |
| Trung tâm Agent `ai-agents` | tab chat | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab chat | 1366 | đạt |  |
| Trung tâm Agent `ai-agents` | tab chat | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab tasks | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab tasks | 768 | đạt |  |
| Trung tâm Agent `ai-agents` | tab tasks | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab tasks | 1024 | đạt |  |
| Trung tâm Agent `ai-agents` | tab tasks | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab tasks | 1366 | đạt |  |
| Trung tâm Agent `ai-agents` | tab tasks | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab flow | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab flow | 768 | đạt |  |
| Trung tâm Agent `ai-agents` | tab flow | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab flow | 1024 | đạt |  |
| Trung tâm Agent `ai-agents` | tab flow | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab flow | 1366 | đạt |  |
| Trung tâm Agent `ai-agents` | tab flow | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab schedule | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab schedule | 768 | đạt |  |
| Trung tâm Agent `ai-agents` | tab schedule | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab schedule | 1024 | đạt |  |
| Trung tâm Agent `ai-agents` | tab schedule | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab schedule | 1366 | đạt |  |
| Trung tâm Agent `ai-agents` | tab schedule | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab log | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab log | 768 | đạt |  |
| Trung tâm Agent `ai-agents` | tab log | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab log | 1024 | đạt |  |
| Trung tâm Agent `ai-agents` | tab log | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab log | 1366 | đạt |  |
| Trung tâm Agent `ai-agents` | tab log | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab usage | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab usage | 768 | đạt |  |
| Trung tâm Agent `ai-agents` | tab usage | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab usage | 1024 | đạt |  |
| Trung tâm Agent `ai-agents` | tab usage | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab usage | 1366 | đạt |  |
| Trung tâm Agent `ai-agents` | tab usage | 1440 | đạt |  |
| Trung tâm Agent `ai-agents` | tab bot | 390 | đạt |  |
| Trung tâm Agent `ai-agents` | tab bot | 768 | đạt |  |
| Trung tâm Agent `ai-agents` | tab bot | 820 | đạt |  |
| Trung tâm Agent `ai-agents` | tab bot | 1024 | đạt |  |
| Trung tâm Agent `ai-agents` | tab bot | 1180 | đạt |  |
| Trung tâm Agent `ai-agents` | tab bot | 1366 | đạt |  |
| Trung tâm Agent `ai-agents` | tab bot | 1440 | đạt |  |
| Danh mục chỉ số `kpi-definition` | màn | 390 | đạt |  |
| Danh mục chỉ số `kpi-definition` | màn | 768 | đạt |  |
| Danh mục chỉ số `kpi-definition` | màn | 820 | đạt |  |
| Danh mục chỉ số `kpi-definition` | màn | 1024 | đạt |  |
| Danh mục chỉ số `kpi-definition` | màn | 1180 | đạt |  |
| Danh mục chỉ số `kpi-definition` | màn | 1366 | đạt |  |
| Danh mục chỉ số `kpi-definition` | màn | 1440 | đạt |  |
| Danh mục chỉ số `kpi-definition` | chi tiết dòng đầu | 390 | đạt |  |
| Danh mục chỉ số `kpi-definition` | chi tiết dòng đầu | 768 | đạt |  |
| Danh mục chỉ số `kpi-definition` | chi tiết dòng đầu | 820 | đạt |  |
| Danh mục chỉ số `kpi-definition` | chi tiết dòng đầu | 1024 | đạt |  |
| Danh mục chỉ số `kpi-definition` | chi tiết dòng đầu | 1180 | đạt |  |
| Danh mục chỉ số `kpi-definition` | chi tiết dòng đầu | 1366 | đạt |  |
| Danh mục chỉ số `kpi-definition` | chi tiết dòng đầu | 1440 | đạt |  |
| Danh mục chỉ số `kpi-definition` | hộp thoại Thêm | 390 | đạt |  |
| Danh mục chỉ số `kpi-definition` | hộp thoại Thêm | 768 | đạt |  |
| Danh mục chỉ số `kpi-definition` | hộp thoại Thêm | 820 | đạt |  |
| Danh mục chỉ số `kpi-definition` | hộp thoại Thêm | 1024 | đạt |  |
| Danh mục chỉ số `kpi-definition` | hộp thoại Thêm | 1180 | đạt |  |
| Danh mục chỉ số `kpi-definition` | hộp thoại Thêm | 1366 | đạt |  |
| Danh mục chỉ số `kpi-definition` | hộp thoại Thêm | 1440 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | màn | 390 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | màn | 768 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | màn | 820 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | màn | 1024 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | màn | 1180 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | màn | 1366 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | màn | 1440 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | chi tiết dòng đầu | 390 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | chi tiết dòng đầu | 768 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | chi tiết dòng đầu | 820 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | chi tiết dòng đầu | 1024 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | chi tiết dòng đầu | 1366 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | hộp thoại Thêm | 390 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | hộp thoại Thêm | 768 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | hộp thoại Thêm | 820 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | hộp thoại Thêm | 1024 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | hộp thoại Thêm | 1180 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | hộp thoại Thêm | 1366 | đạt |  |
| Nhật ký tính chỉ số `kpi-refresh` | hộp thoại Thêm | 1440 | đạt |  |

## Nhóm 3 – còn lại

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Khách hàng `crm-customer` | màn | 390 | đạt |  |
| Khách hàng `crm-customer` | màn | 768 | đạt |  |
| Khách hàng `crm-customer` | màn | 820 | đạt |  |
| Khách hàng `crm-customer` | màn | 1024 | đạt |  |
| Khách hàng `crm-customer` | màn | 1180 | đạt |  |
| Khách hàng `crm-customer` | màn | 1366 | đạt |  |
| Khách hàng `crm-customer` | màn | 1440 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 390 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 768 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 820 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 1024 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 1180 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 1366 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 1440 | đạt |  |
| Khách hàng `crm-customer` | hộp thoại Thêm | 390 | đạt |  |
| Khách hàng `crm-customer` | hộp thoại Thêm | 768 | đạt |  |
| Khách hàng `crm-customer` | hộp thoại Thêm | 820 | đạt |  |
| Khách hàng `crm-customer` | hộp thoại Thêm | 1024 | đạt |  |
| Khách hàng `crm-customer` | hộp thoại Thêm | 1180 | đạt |  |
| Khách hàng `crm-customer` | hộp thoại Thêm | 1366 | đạt |  |
| Khách hàng `crm-customer` | hộp thoại Thêm | 1440 | đạt |  |
| Hợp đồng `crm-contract` | màn | 390 | đạt |  |
| Hợp đồng `crm-contract` | màn | 768 | đạt |  |
| Hợp đồng `crm-contract` | màn | 820 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1024 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1180 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1366 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1440 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 390 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 768 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 820 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 1024 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 1180 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 1366 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 1440 | đạt |  |
| Hợp đồng `crm-contract` | hộp thoại Thêm | 390 | đạt |  |
| Hợp đồng `crm-contract` | hộp thoại Thêm | 768 | đạt |  |
| Hợp đồng `crm-contract` | hộp thoại Thêm | 820 | đạt |  |
| Hợp đồng `crm-contract` | hộp thoại Thêm | 1024 | đạt |  |
| Hợp đồng `crm-contract` | hộp thoại Thêm | 1180 | đạt |  |
| Hợp đồng `crm-contract` | hộp thoại Thêm | 1366 | đạt |  |
| Hợp đồng `crm-contract` | hộp thoại Thêm | 1440 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 390 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 768 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 820 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 1024 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 1180 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 1366 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 1440 | đạt |  |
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
| Phản ánh khách hàng `log-complaint` | hộp thoại Thêm | 390 | đạt |  |
| Phản ánh khách hàng `log-complaint` | hộp thoại Thêm | 768 | đạt |  |
| Phản ánh khách hàng `log-complaint` | hộp thoại Thêm | 820 | đạt |  |
| Phản ánh khách hàng `log-complaint` | hộp thoại Thêm | 1024 | đạt |  |
| Phản ánh khách hàng `log-complaint` | hộp thoại Thêm | 1180 | đạt |  |
| Phản ánh khách hàng `log-complaint` | hộp thoại Thêm | 1366 | đạt |  |
| Phản ánh khách hàng `log-complaint` | hộp thoại Thêm | 1440 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 390 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 768 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 820 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 1024 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 1180 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 1366 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 1440 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 390 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 768 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 820 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 1024 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 1180 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 1366 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 1440 | đạt |  |
| Kho tri thức `knowledge` | màn | 390 | đạt |  |
| Kho tri thức `knowledge` | màn | 768 | đạt |  |
| Kho tri thức `knowledge` | màn | 820 | đạt |  |
| Kho tri thức `knowledge` | màn | 1024 | đạt |  |
| Kho tri thức `knowledge` | màn | 1180 | đạt |  |
| Kho tri thức `knowledge` | màn | 1366 | đạt |  |
| Kho tri thức `knowledge` | màn | 1440 | đạt |  |
| Hướng dẫn sử dụng `user-guide` | màn | 390 | đạt |  |
| Hướng dẫn sử dụng `user-guide` | màn | 768 | đạt |  |
| Hướng dẫn sử dụng `user-guide` | màn | 820 | đạt |  |
| Hướng dẫn sử dụng `user-guide` | màn | 1024 | đạt |  |
| Hướng dẫn sử dụng `user-guide` | màn | 1180 | đạt |  |
| Hướng dẫn sử dụng `user-guide` | màn | 1366 | đạt |  |
| Hướng dẫn sử dụng `user-guide` | màn | 1440 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 390 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 768 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 820 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 1024 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 1180 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 1366 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 1440 | đạt |  |
| Khớp mã AMIS `acc-amis-code` | màn | 390 | đạt |  |
| Khớp mã AMIS `acc-amis-code` | màn | 768 | đạt |  |
| Khớp mã AMIS `acc-amis-code` | màn | 820 | đạt |  |
| Khớp mã AMIS `acc-amis-code` | màn | 1024 | đạt |  |
| Khớp mã AMIS `acc-amis-code` | màn | 1180 | đạt |  |
| Khớp mã AMIS `acc-amis-code` | màn | 1366 | đạt |  |
| Khớp mã AMIS `acc-amis-code` | màn | 1440 | đạt |  |
| Đối chiếu với AMIS `acc-amis-recon` | màn | 390 | đạt |  |
| Đối chiếu với AMIS `acc-amis-recon` | màn | 768 | đạt |  |
| Đối chiếu với AMIS `acc-amis-recon` | màn | 820 | đạt |  |
| Đối chiếu với AMIS `acc-amis-recon` | màn | 1024 | đạt |  |
| Đối chiếu với AMIS `acc-amis-recon` | màn | 1180 | đạt |  |
| Đối chiếu với AMIS `acc-amis-recon` | màn | 1366 | đạt |  |
| Đối chiếu với AMIS `acc-amis-recon` | màn | 1440 | đạt |  |
| Khóa kỳ `acc-period` | màn | 390 | đạt |  |
| Khóa kỳ `acc-period` | màn | 768 | đạt |  |
| Khóa kỳ `acc-period` | màn | 820 | đạt |  |
| Khóa kỳ `acc-period` | màn | 1024 | đạt |  |
| Khóa kỳ `acc-period` | màn | 1180 | đạt |  |
| Khóa kỳ `acc-period` | màn | 1366 | đạt |  |
| Khóa kỳ `acc-period` | màn | 1440 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 390 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 768 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 820 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 1024 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 1180 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 1366 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 1440 | đạt |  |
| Sổ giao hàng `log-execution` | chi tiết dòng đầu | 390 | đạt |  |
| Sổ giao hàng `log-execution` | chi tiết dòng đầu | 768 | đạt |  |
| Sổ giao hàng `log-execution` | chi tiết dòng đầu | 820 | đạt |  |
| Sổ giao hàng `log-execution` | chi tiết dòng đầu | 1024 | đạt |  |
| Sổ giao hàng `log-execution` | chi tiết dòng đầu | 1180 | đạt |  |
| Sổ giao hàng `log-execution` | chi tiết dòng đầu | 1366 | đạt |  |
| Sổ giao hàng `log-execution` | chi tiết dòng đầu | 1440 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 390 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 768 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 820 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 1024 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 1180 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 1366 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 1440 | đạt |  |
| Đơn mua hàng `scm-po` | chi tiết dòng đầu | 390 | đạt |  |
| Đơn mua hàng `scm-po` | chi tiết dòng đầu | 768 | đạt |  |
| Đơn mua hàng `scm-po` | chi tiết dòng đầu | 820 | đạt |  |
| Đơn mua hàng `scm-po` | chi tiết dòng đầu | 1024 | đạt |  |
| Đơn mua hàng `scm-po` | chi tiết dòng đầu | 1180 | đạt |  |
| Đơn mua hàng `scm-po` | chi tiết dòng đầu | 1366 | đạt |  |
| Đơn mua hàng `scm-po` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 390 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 768 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 820 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 1024 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 1180 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 1366 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 1440 | đạt |  |
| Nhà cung cấp `scm-supplier` | chi tiết dòng đầu | 390 | đạt |  |
| Nhà cung cấp `scm-supplier` | chi tiết dòng đầu | 768 | đạt |  |
| Nhà cung cấp `scm-supplier` | chi tiết dòng đầu | 820 | đạt |  |
| Nhà cung cấp `scm-supplier` | chi tiết dòng đầu | 1024 | đạt |  |
| Nhà cung cấp `scm-supplier` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhà cung cấp `scm-supplier` | chi tiết dòng đầu | 1366 | đạt |  |
| Nhà cung cấp `scm-supplier` | chi tiết dòng đầu | 1440 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 390 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 768 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 820 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 1024 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 1180 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 1366 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 1440 | đạt |  |
| Tình trạng kho `scm-inv-balance` | chi tiết dòng đầu | 390 | đạt |  |
| Tình trạng kho `scm-inv-balance` | chi tiết dòng đầu | 768 | đạt |  |
| Tình trạng kho `scm-inv-balance` | chi tiết dòng đầu | 820 | đạt |  |
| Tình trạng kho `scm-inv-balance` | chi tiết dòng đầu | 1024 | đạt |  |
| Tình trạng kho `scm-inv-balance` | chi tiết dòng đầu | 1180 | đạt |  |
| Tình trạng kho `scm-inv-balance` | chi tiết dòng đầu | 1366 | đạt |  |
| Tình trạng kho `scm-inv-balance` | chi tiết dòng đầu | 1440 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 390 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 768 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 820 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 1024 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 1180 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 1366 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 1440 | đạt |  |
| Chứng từ kho `scm-docs` | chi tiết dòng đầu | 390 | đạt |  |
| Chứng từ kho `scm-docs` | chi tiết dòng đầu | 768 | đạt |  |
| Chứng từ kho `scm-docs` | chi tiết dòng đầu | 820 | đạt |  |
| Chứng từ kho `scm-docs` | chi tiết dòng đầu | 1024 | đạt |  |
| Chứng từ kho `scm-docs` | chi tiết dòng đầu | 1180 | đạt |  |
| Chứng từ kho `scm-docs` | chi tiết dòng đầu | 1366 | đạt |  |
| Chứng từ kho `scm-docs` | chi tiết dòng đầu | 1440 | đạt |  |
| Tổng quan danh mục `sys-catalog` | màn | 390 | đạt |  |
| Tổng quan danh mục `sys-catalog` | màn | 768 | đạt |  |
| Tổng quan danh mục `sys-catalog` | màn | 820 | đạt |  |
| Tổng quan danh mục `sys-catalog` | màn | 1024 | đạt |  |
| Tổng quan danh mục `sys-catalog` | màn | 1180 | đạt |  |
| Tổng quan danh mục `sys-catalog` | màn | 1366 | đạt |  |
| Tổng quan danh mục `sys-catalog` | màn | 1440 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 390 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 768 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 820 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 1024 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 1180 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 1366 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 1440 | đạt |  |
| Chức vụ `adm-position` | màn | 390 | đạt |  |
| Chức vụ `adm-position` | màn | 768 | đạt |  |
| Chức vụ `adm-position` | màn | 820 | đạt |  |
| Chức vụ `adm-position` | màn | 1024 | đạt |  |
| Chức vụ `adm-position` | màn | 1180 | đạt |  |
| Chức vụ `adm-position` | màn | 1366 | đạt |  |
| Chức vụ `adm-position` | màn | 1440 | đạt |  |
| Chức vụ `adm-position` | chi tiết dòng đầu | 390 | đạt |  |
| Chức vụ `adm-position` | chi tiết dòng đầu | 768 | đạt |  |
| Chức vụ `adm-position` | chi tiết dòng đầu | 820 | đạt |  |
| Chức vụ `adm-position` | chi tiết dòng đầu | 1024 | đạt |  |
| Chức vụ `adm-position` | chi tiết dòng đầu | 1180 | đạt |  |
| Chức vụ `adm-position` | chi tiết dòng đầu | 1366 | đạt |  |
| Chức vụ `adm-position` | chi tiết dòng đầu | 1440 | đạt |  |
| Ca làm việc `hr-shift` | màn | 390 | đạt |  |
| Ca làm việc `hr-shift` | màn | 768 | đạt |  |
| Ca làm việc `hr-shift` | màn | 820 | đạt |  |
| Ca làm việc `hr-shift` | màn | 1024 | đạt |  |
| Ca làm việc `hr-shift` | màn | 1180 | đạt |  |
| Ca làm việc `hr-shift` | màn | 1366 | đạt |  |
| Ca làm việc `hr-shift` | màn | 1440 | đạt |  |
| Ca làm việc `hr-shift` | chi tiết dòng đầu | 390 | đạt |  |
| Ca làm việc `hr-shift` | chi tiết dòng đầu | 768 | đạt |  |
| Ca làm việc `hr-shift` | chi tiết dòng đầu | 820 | đạt |  |
| Ca làm việc `hr-shift` | chi tiết dòng đầu | 1024 | đạt |  |
| Ca làm việc `hr-shift` | chi tiết dòng đầu | 1180 | đạt |  |
| Ca làm việc `hr-shift` | chi tiết dòng đầu | 1366 | đạt |  |
| Ca làm việc `hr-shift` | chi tiết dòng đầu | 1440 | đạt |  |
| Đơn vị tính `scm-uom` | màn | 390 | đạt |  |
| Đơn vị tính `scm-uom` | màn | 768 | đạt |  |
| Đơn vị tính `scm-uom` | màn | 820 | đạt |  |
| Đơn vị tính `scm-uom` | màn | 1024 | đạt |  |
| Đơn vị tính `scm-uom` | màn | 1180 | đạt |  |
| Đơn vị tính `scm-uom` | màn | 1366 | đạt |  |
| Đơn vị tính `scm-uom` | màn | 1440 | đạt |  |
| Kho & vị trí `scm-warehouse` | màn | 390 | đạt |  |
| Kho & vị trí `scm-warehouse` | màn | 768 | đạt |  |
| Kho & vị trí `scm-warehouse` | màn | 820 | đạt |  |
| Kho & vị trí `scm-warehouse` | màn | 1024 | đạt |  |
| Kho & vị trí `scm-warehouse` | màn | 1180 | đạt |  |
| Kho & vị trí `scm-warehouse` | màn | 1366 | đạt |  |
| Kho & vị trí `scm-warehouse` | màn | 1440 | đạt |  |
| Kho & vị trí `scm-warehouse` | chi tiết dòng đầu | 390 | đạt |  |
| Kho & vị trí `scm-warehouse` | chi tiết dòng đầu | 768 | đạt |  |
| Kho & vị trí `scm-warehouse` | chi tiết dòng đầu | 820 | đạt |  |
| Kho & vị trí `scm-warehouse` | chi tiết dòng đầu | 1024 | đạt |  |
| Kho & vị trí `scm-warehouse` | chi tiết dòng đầu | 1180 | đạt |  |
| Kho & vị trí `scm-warehouse` | chi tiết dòng đầu | 1366 | đạt |  |
| Kho & vị trí `scm-warehouse` | chi tiết dòng đầu | 1440 | đạt |  |
| Xe giao hàng `log-vehicle` | màn | 390 | đạt |  |
| Xe giao hàng `log-vehicle` | màn | 768 | đạt |  |
| Xe giao hàng `log-vehicle` | màn | 820 | đạt |  |
| Xe giao hàng `log-vehicle` | màn | 1024 | đạt |  |
| Xe giao hàng `log-vehicle` | màn | 1180 | đạt |  |
| Xe giao hàng `log-vehicle` | màn | 1366 | đạt |  |
| Xe giao hàng `log-vehicle` | màn | 1440 | đạt |  |
| Xe giao hàng `log-vehicle` | chi tiết dòng đầu | 390 | đạt |  |
| Xe giao hàng `log-vehicle` | chi tiết dòng đầu | 768 | đạt |  |
| Xe giao hàng `log-vehicle` | chi tiết dòng đầu | 820 | đạt |  |
| Xe giao hàng `log-vehicle` | chi tiết dòng đầu | 1024 | đạt |  |
| Xe giao hàng `log-vehicle` | chi tiết dòng đầu | 1180 | đạt |  |
| Xe giao hàng `log-vehicle` | chi tiết dòng đầu | 1366 | đạt |  |
| Xe giao hàng `log-vehicle` | chi tiết dòng đầu | 1440 | đạt |  |
| Danh mục dùng chung `adm-reference` | màn | 390 | đạt |  |
| Danh mục dùng chung `adm-reference` | màn | 768 | đạt |  |
| Danh mục dùng chung `adm-reference` | màn | 820 | đạt |  |
| Danh mục dùng chung `adm-reference` | màn | 1024 | đạt |  |
| Danh mục dùng chung `adm-reference` | màn | 1180 | đạt |  |
| Danh mục dùng chung `adm-reference` | màn | 1366 | đạt |  |
| Danh mục dùng chung `adm-reference` | màn | 1440 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | màn | 390 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | màn | 768 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | màn | 820 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | màn | 1024 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | màn | 1180 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | màn | 1366 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | màn | 1440 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | chi tiết dòng đầu | 390 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | chi tiết dòng đầu | 768 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | chi tiết dòng đầu | 820 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | chi tiết dòng đầu | 1024 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | chi tiết dòng đầu | 1180 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | chi tiết dòng đầu | 1366 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | chi tiết dòng đầu | 1440 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | hộp thoại Thêm | 390 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | hộp thoại Thêm | 768 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | hộp thoại Thêm | 820 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | hộp thoại Thêm | 1024 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | hộp thoại Thêm | 1180 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | hộp thoại Thêm | 1366 | đạt |  |
| Địa giới hành chính `adm-admin-unit` | hộp thoại Thêm | 1440 | đạt |  |
| Tài khoản `adm-user` | màn | 390 | đạt |  |
| Tài khoản `adm-user` | màn | 768 | đạt |  |
| Tài khoản `adm-user` | màn | 820 | đạt |  |
| Tài khoản `adm-user` | màn | 1024 | đạt |  |
| Tài khoản `adm-user` | màn | 1180 | đạt |  |
| Tài khoản `adm-user` | màn | 1366 | đạt |  |
| Tài khoản `adm-user` | màn | 1440 | đạt |  |
| Tài khoản `adm-user` | chi tiết dòng đầu | 390 | đạt |  |
| Tài khoản `adm-user` | chi tiết dòng đầu | 768 | đạt |  |
| Tài khoản `adm-user` | chi tiết dòng đầu | 820 | đạt |  |
| Tài khoản `adm-user` | chi tiết dòng đầu | 1024 | đạt |  |
| Tài khoản `adm-user` | chi tiết dòng đầu | 1180 | đạt |  |
| Tài khoản `adm-user` | chi tiết dòng đầu | 1366 | đạt |  |
| Tài khoản `adm-user` | chi tiết dòng đầu | 1440 | đạt |  |
| Tài khoản `adm-user` | hộp thoại Thêm | 390 | đạt |  |
| Tài khoản `adm-user` | hộp thoại Thêm | 768 | đạt |  |
| Tài khoản `adm-user` | hộp thoại Thêm | 820 | đạt |  |
| Tài khoản `adm-user` | hộp thoại Thêm | 1024 | đạt |  |
| Tài khoản `adm-user` | hộp thoại Thêm | 1180 | đạt |  |
| Tài khoản `adm-user` | hộp thoại Thêm | 1366 | đạt |  |
| Tài khoản `adm-user` | hộp thoại Thêm | 1440 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 390 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 768 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 820 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 1024 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 1180 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 1366 | đạt |  |
| Nhóm quyền `adm-usergroup` | màn | 1440 | đạt |  |
| Nhóm quyền `adm-usergroup` | hộp thoại Thêm | 390 | đạt |  |
| Nhóm quyền `adm-usergroup` | hộp thoại Thêm | 768 | đạt |  |
| Nhóm quyền `adm-usergroup` | hộp thoại Thêm | 820 | đạt |  |
| Nhóm quyền `adm-usergroup` | hộp thoại Thêm | 1024 | đạt |  |
| Nhóm quyền `adm-usergroup` | hộp thoại Thêm | 1180 | đạt |  |
| Nhóm quyền `adm-usergroup` | hộp thoại Thêm | 1366 | đạt |  |
| Nhóm quyền `adm-usergroup` | hộp thoại Thêm | 1440 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 390 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 768 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 820 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 1024 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 1180 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 1366 | đạt |  |
| Cấu hình menu `adm-objectmenu` | màn | 1440 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 390 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 768 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 820 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 1024 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 1180 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 1366 | đạt |  |
| Nhập dữ liệu gốc (Excel) `sys-import` | màn | 1440 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 390 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 768 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 820 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 1024 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 1180 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 1366 | đạt |  |
| Tài liệu đính kèm `adm-document` | màn | 1440 | đạt |  |
| Tài liệu đính kèm `adm-document` | chi tiết dòng đầu | 390 | đạt |  |
| Tài liệu đính kèm `adm-document` | chi tiết dòng đầu | 768 | đạt |  |
| Tài liệu đính kèm `adm-document` | chi tiết dòng đầu | 820 | đạt |  |
| Tài liệu đính kèm `adm-document` | chi tiết dòng đầu | 1024 | đạt |  |
| Tài liệu đính kèm `adm-document` | chi tiết dòng đầu | 1180 | đạt |  |
| Tài liệu đính kèm `adm-document` | chi tiết dòng đầu | 1366 | đạt |  |
| Tài liệu đính kèm `adm-document` | chi tiết dòng đầu | 1440 | đạt |  |
| Job tự động `adm-job` | màn | 390 | đạt |  |
| Job tự động `adm-job` | màn | 768 | đạt |  |
| Job tự động `adm-job` | màn | 820 | đạt |  |
| Job tự động `adm-job` | màn | 1024 | đạt |  |
| Job tự động `adm-job` | màn | 1180 | đạt |  |
| Job tự động `adm-job` | màn | 1366 | đạt |  |
| Job tự động `adm-job` | màn | 1440 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 390 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 768 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 820 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 1024 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 1180 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 1366 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 1440 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 390 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 768 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 820 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 1024 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 1366 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhật ký truy cập `adm-access-log` | màn | 390 | đạt |  |
| Nhật ký truy cập `adm-access-log` | màn | 768 | đạt |  |
| Nhật ký truy cập `adm-access-log` | màn | 820 | đạt |  |
| Nhật ký truy cập `adm-access-log` | màn | 1024 | đạt |  |
| Nhật ký truy cập `adm-access-log` | màn | 1180 | đạt |  |
| Nhật ký truy cập `adm-access-log` | màn | 1366 | đạt |  |
| Nhật ký truy cập `adm-access-log` | màn | 1440 | đạt |  |
| Nhật ký truy cập `adm-access-log` | chi tiết dòng đầu | 390 | đạt |  |
| Nhật ký truy cập `adm-access-log` | chi tiết dòng đầu | 768 | đạt |  |
| Nhật ký truy cập `adm-access-log` | chi tiết dòng đầu | 820 | đạt |  |
| Nhật ký truy cập `adm-access-log` | chi tiết dòng đầu | 1024 | đạt |  |
| Nhật ký truy cập `adm-access-log` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhật ký truy cập `adm-access-log` | chi tiết dòng đầu | 1366 | đạt |  |
| Nhật ký truy cập `adm-access-log` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhật ký truy cập `adm-access-log` | hộp thoại Thêm | 390 | đạt |  |
| Nhật ký truy cập `adm-access-log` | hộp thoại Thêm | 768 | đạt |  |
| Nhật ký truy cập `adm-access-log` | hộp thoại Thêm | 820 | đạt |  |
| Nhật ký truy cập `adm-access-log` | hộp thoại Thêm | 1024 | đạt |  |
| Nhật ký truy cập `adm-access-log` | hộp thoại Thêm | 1180 | đạt |  |
| Nhật ký truy cập `adm-access-log` | hộp thoại Thêm | 1366 | đạt |  |
| Nhật ký truy cập `adm-access-log` | hộp thoại Thêm | 1440 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 390 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 768 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 820 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 1024 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 1180 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 1366 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 1440 | đạt |  |
| Kênh nhắn tin `int-channel` | màn | 390 | đạt |  |
| Kênh nhắn tin `int-channel` | màn | 768 | đạt |  |
| Kênh nhắn tin `int-channel` | màn | 820 | đạt |  |
| Kênh nhắn tin `int-channel` | màn | 1024 | đạt |  |
| Kênh nhắn tin `int-channel` | màn | 1180 | đạt |  |
| Kênh nhắn tin `int-channel` | màn | 1366 | đạt |  |
| Kênh nhắn tin `int-channel` | màn | 1440 | đạt |  |
| Kênh nhắn tin `int-channel` | chi tiết dòng đầu | 390 | đạt |  |
| Kênh nhắn tin `int-channel` | chi tiết dòng đầu | 768 | đạt |  |
| Kênh nhắn tin `int-channel` | chi tiết dòng đầu | 820 | đạt |  |
| Kênh nhắn tin `int-channel` | chi tiết dòng đầu | 1024 | đạt |  |
| Kênh nhắn tin `int-channel` | chi tiết dòng đầu | 1180 | đạt |  |
| Kênh nhắn tin `int-channel` | chi tiết dòng đầu | 1366 | đạt |  |
| Kênh nhắn tin `int-channel` | chi tiết dòng đầu | 1440 | đạt |  |
| Kênh nhắn tin `int-channel` | hộp thoại Thêm | 390 | đạt |  |
| Kênh nhắn tin `int-channel` | hộp thoại Thêm | 768 | đạt |  |
| Kênh nhắn tin `int-channel` | hộp thoại Thêm | 820 | đạt |  |
| Kênh nhắn tin `int-channel` | hộp thoại Thêm | 1024 | đạt |  |
| Kênh nhắn tin `int-channel` | hộp thoại Thêm | 1180 | đạt |  |
| Kênh nhắn tin `int-channel` | hộp thoại Thêm | 1366 | đạt |  |
| Kênh nhắn tin `int-channel` | hộp thoại Thêm | 1440 | đạt |  |
| Bot `int-bot` | màn | 390 | đạt |  |
| Bot `int-bot` | màn | 768 | đạt |  |
| Bot `int-bot` | màn | 820 | đạt |  |
| Bot `int-bot` | màn | 1024 | đạt |  |
| Bot `int-bot` | màn | 1180 | đạt |  |
| Bot `int-bot` | màn | 1366 | đạt |  |
| Bot `int-bot` | màn | 1440 | đạt |  |
| Bot `int-bot` | chi tiết dòng đầu | 390 | đạt |  |
| Bot `int-bot` | chi tiết dòng đầu | 768 | đạt |  |
| Bot `int-bot` | chi tiết dòng đầu | 820 | đạt |  |
| Bot `int-bot` | chi tiết dòng đầu | 1024 | đạt |  |
| Bot `int-bot` | chi tiết dòng đầu | 1180 | đạt |  |
| Bot `int-bot` | chi tiết dòng đầu | 1366 | đạt |  |
| Bot `int-bot` | chi tiết dòng đầu | 1440 | đạt |  |
| Bot `int-bot` | hộp thoại Thêm | 390 | đạt |  |
| Bot `int-bot` | hộp thoại Thêm | 768 | đạt |  |
| Bot `int-bot` | hộp thoại Thêm | 820 | đạt |  |
| Bot `int-bot` | hộp thoại Thêm | 1024 | đạt |  |
| Bot `int-bot` | hộp thoại Thêm | 1180 | đạt |  |
| Bot `int-bot` | hộp thoại Thêm | 1366 | đạt |  |
| Bot `int-bot` | hộp thoại Thêm | 1440 | đạt |  |
| Liên kết tài khoản chat `int-identity` | màn | 390 | đạt |  |
| Liên kết tài khoản chat `int-identity` | màn | 768 | đạt |  |
| Liên kết tài khoản chat `int-identity` | màn | 820 | đạt |  |
| Liên kết tài khoản chat `int-identity` | màn | 1024 | đạt |  |
| Liên kết tài khoản chat `int-identity` | màn | 1180 | đạt |  |
| Liên kết tài khoản chat `int-identity` | màn | 1366 | đạt |  |
| Liên kết tài khoản chat `int-identity` | màn | 1440 | đạt |  |
| Liên kết tài khoản chat `int-identity` | chi tiết dòng đầu | 390 | đạt |  |
| Liên kết tài khoản chat `int-identity` | chi tiết dòng đầu | 768 | đạt |  |
| Liên kết tài khoản chat `int-identity` | chi tiết dòng đầu | 820 | đạt |  |
| Liên kết tài khoản chat `int-identity` | chi tiết dòng đầu | 1024 | đạt |  |
| Liên kết tài khoản chat `int-identity` | chi tiết dòng đầu | 1180 | đạt |  |
| Liên kết tài khoản chat `int-identity` | chi tiết dòng đầu | 1366 | đạt |  |
| Liên kết tài khoản chat `int-identity` | chi tiết dòng đầu | 1440 | đạt |  |
| Tin nhắn đến `int-inbound` | màn | 390 | đạt |  |
| Tin nhắn đến `int-inbound` | màn | 768 | đạt |  |
| Tin nhắn đến `int-inbound` | màn | 820 | đạt |  |
| Tin nhắn đến `int-inbound` | màn | 1024 | đạt |  |
| Tin nhắn đến `int-inbound` | màn | 1180 | đạt |  |
| Tin nhắn đến `int-inbound` | màn | 1366 | đạt |  |
| Tin nhắn đến `int-inbound` | màn | 1440 | đạt |  |
| Tin nhắn đến `int-inbound` | chi tiết dòng đầu | 390 | đạt |  |
| Tin nhắn đến `int-inbound` | chi tiết dòng đầu | 768 | đạt |  |
| Tin nhắn đến `int-inbound` | chi tiết dòng đầu | 820 | đạt |  |
| Tin nhắn đến `int-inbound` | chi tiết dòng đầu | 1024 | đạt |  |
| Tin nhắn đến `int-inbound` | chi tiết dòng đầu | 1180 | đạt |  |
| Tin nhắn đến `int-inbound` | chi tiết dòng đầu | 1366 | đạt |  |
| Tin nhắn đến `int-inbound` | chi tiết dòng đầu | 1440 | đạt |  |
| Tin nhắn đi `int-outbound` | màn | 390 | đạt |  |
| Tin nhắn đi `int-outbound` | màn | 768 | đạt |  |
| Tin nhắn đi `int-outbound` | màn | 820 | đạt |  |
| Tin nhắn đi `int-outbound` | màn | 1024 | đạt |  |
| Tin nhắn đi `int-outbound` | màn | 1180 | đạt |  |
| Tin nhắn đi `int-outbound` | màn | 1366 | đạt |  |
| Tin nhắn đi `int-outbound` | màn | 1440 | đạt |  |
| Tin nhắn đi `int-outbound` | chi tiết dòng đầu | 390 | đạt |  |
| Tin nhắn đi `int-outbound` | chi tiết dòng đầu | 768 | đạt |  |
| Tin nhắn đi `int-outbound` | chi tiết dòng đầu | 820 | đạt |  |
| Tin nhắn đi `int-outbound` | chi tiết dòng đầu | 1024 | đạt |  |
| Tin nhắn đi `int-outbound` | chi tiết dòng đầu | 1180 | đạt |  |
| Tin nhắn đi `int-outbound` | chi tiết dòng đầu | 1366 | đạt |  |
| Tin nhắn đi `int-outbound` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 390 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 768 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 820 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 1024 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 1180 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 1366 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 1440 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 390 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 768 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 820 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 1024 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 1366 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 1440 | đạt |  |
| Món ăn `menu-dish` | màn | 390 | đạt |  |
| Món ăn `menu-dish` | màn | 768 | đạt |  |
| Món ăn `menu-dish` | màn | 820 | đạt |  |
| Món ăn `menu-dish` | màn | 1024 | đạt |  |
| Món ăn `menu-dish` | màn | 1180 | đạt |  |
| Món ăn `menu-dish` | màn | 1366 | đạt |  |
| Món ăn `menu-dish` | màn | 1440 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 390 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 768 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 820 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 1024 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 1180 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 1366 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 1440 | đạt |  |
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
| Nguyên liệu `scm-ingredient` | màn | 390 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 768 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 820 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 1024 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 1180 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 1366 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 1440 | đạt |  |
| Nguyên liệu `scm-ingredient` | chi tiết dòng đầu | 390 | đạt |  |
| Nguyên liệu `scm-ingredient` | chi tiết dòng đầu | 768 | đạt |  |
| Nguyên liệu `scm-ingredient` | chi tiết dòng đầu | 820 | đạt |  |
| Nguyên liệu `scm-ingredient` | chi tiết dòng đầu | 1024 | đạt |  |
| Nguyên liệu `scm-ingredient` | chi tiết dòng đầu | 1180 | đạt |  |
| Nguyên liệu `scm-ingredient` | chi tiết dòng đầu | 1366 | đạt |  |
| Nguyên liệu `scm-ingredient` | chi tiết dòng đầu | 1440 | đạt |  |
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
| Giao hàng hôm nay `log-route` | màn | 390 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 768 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 820 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 1024 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 1180 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 1366 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 1440 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 390 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 768 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 820 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 1024 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 1180 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 1366 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 1440 | đạt |  |
| Nhân viên `adm-employee` | màn | 390 | đạt |  |
| Nhân viên `adm-employee` | màn | 768 | đạt |  |
| Nhân viên `adm-employee` | màn | 820 | đạt |  |
| Nhân viên `adm-employee` | màn | 1024 | đạt |  |
| Nhân viên `adm-employee` | màn | 1180 | đạt |  |
| Nhân viên `adm-employee` | màn | 1366 | đạt |  |
| Nhân viên `adm-employee` | màn | 1440 | đạt |  |
| Nhân viên `adm-employee` | chi tiết dòng đầu | 390 | đạt |  |
| Nhân viên `adm-employee` | chi tiết dòng đầu | 768 | đạt |  |
| Nhân viên `adm-employee` | chi tiết dòng đầu | 820 | đạt |  |
| Nhân viên `adm-employee` | chi tiết dòng đầu | 1024 | đạt |  |
| Nhân viên `adm-employee` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhân viên `adm-employee` | chi tiết dòng đầu | 1366 | đạt |  |
| Nhân viên `adm-employee` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhân viên `adm-employee` | hộp thoại Thêm | 390 | đạt |  |
| Nhân viên `adm-employee` | hộp thoại Thêm | 768 | đạt |  |
| Nhân viên `adm-employee` | hộp thoại Thêm | 820 | đạt |  |
| Nhân viên `adm-employee` | hộp thoại Thêm | 1024 | đạt |  |
| Nhân viên `adm-employee` | hộp thoại Thêm | 1180 | đạt |  |
| Nhân viên `adm-employee` | hộp thoại Thêm | 1366 | đạt |  |
| Nhân viên `adm-employee` | hộp thoại Thêm | 1440 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 390 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 768 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 820 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 1024 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 1180 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 1366 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 1440 | đạt |  |
