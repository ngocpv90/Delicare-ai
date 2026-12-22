# RESP_AUDIT – quét giao diện điện thoại / máy tính bảng (D-156, RESP-1)

> Sinh tự động bởi `node tools/ui-check/responsive-audit.mjs` – **không sửa tay** (chạy lại để cập nhật).

- Lúc chạy: 2026-12-22 08:13 (giờ VN) · commit `945ca0fd` · FE http://localhost:4200 · 13 phút
- Tài khoản: uat.ceo, uat.ceo-pmo, uat.coo, uat.fin-hr-head, uat.fin-hr, uat.fin-acc-head, uat.fin-acc, uat.sal-head, uat.sal-sales, uat.qa, uat.ops-kit-head, uat.ops-kit, uat.ops-scm-head, uat.ops-wh, uat.ops-log, uat.ops-drv, uat.sec-head, uat.sec, uat.fin-it, uat.khachle (mỗi màn quét với vai trò đầu tiên có màn đó)
- Cỡ: điện thoại 390 (390×844, cảm ứng) · iPad dọc 820 (820×1180, cảm ứng) · iPad ngang 1180 (1180×820, cảm ứng) · máy tính 1440 (1440×900)
- Số màn: 62 · số lượt đo (màn × biến thể × cỡ): 432 · lượt có lỗi: 0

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
| Chữ tiếng Anh / mã (D-88) | 0 | 0 | 0 | 0 | 0 |
| Chữ kỹ thuật (D-163 g) | 0 | 0 | 0 | 0 | 0 |
| Thẻ chỉ số (UI-6.10) | 0 | 0 | 0 | 0 | 0 |
| Lớp trùng giao diện nền (D-189) | 0 | 0 | 0 | 0 | 0 |
| Hàng nút trong thân trang (UI-HEAD-1) | 0 | 0 | 0 | 0 | 0 |

## Nhóm 1 – hiện trường

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Giao việc `wf-task` | màn | 390 | đạt |  |
| Giao việc `wf-task` | màn | 820 | đạt |  |
| Giao việc `wf-task` | màn | 1180 | đạt |  |
| Giao việc `wf-task` | màn | 1440 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 390 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 820 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1180 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1440 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 390 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 820 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 1180 | đạt |  |
| Bếp hôm nay `prod-kitchen-today` | màn | 1440 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 390 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 820 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 1180 | đạt |  |
| Chia suất & đóng gói `log-packing-order` | màn | 1440 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 390 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 820 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1180 | đạt |  |
| Kế hoạch sản xuất `prod-plan` | màn | 1440 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 390 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 820 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 1180 | đạt |  |
| Sổ sản xuất `prod-book` | màn | 1440 | đạt |  |
| Sổ sản xuất `prod-book` | chi tiết dòng đầu | 390 | đạt |  |
| Sổ sản xuất `prod-book` | chi tiết dòng đầu | 820 | đạt |  |
| Sổ sản xuất `prod-book` | chi tiết dòng đầu | 1180 | đạt |  |
| Sổ sản xuất `prod-book` | chi tiết dòng đầu | 1440 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 390 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 820 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 1180 | đạt |  |
| Ghi ATTP hôm nay `qc-record` | màn | 1440 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 390 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 820 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 1180 | đạt |  |
| Hậu kiểm QA `qc-review` | màn | 1440 | đạt |  |
| Hậu kiểm QA `qc-review` | chi tiết dòng đầu | 390 | đạt |  |
| Hậu kiểm QA `qc-review` | chi tiết dòng đầu | 820 | đạt |  |
| Hậu kiểm QA `qc-review` | chi tiết dòng đầu | 1180 | đạt |  |
| Hậu kiểm QA `qc-review` | chi tiết dòng đầu | 1440 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 390 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 820 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 1180 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | màn | 1440 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | chi tiết dòng đầu | 390 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | chi tiết dòng đầu | 820 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | chi tiết dòng đầu | 1180 | đạt |  |
| Sự cố nhà cung cấp `qc-supplier-issue` | chi tiết dòng đầu | 1440 | đạt |  |
| Sổ ATTP `qc-book` | màn | 390 | đạt |  |
| Sổ ATTP `qc-book` | màn | 820 | đạt |  |
| Sổ ATTP `qc-book` | màn | 1180 | đạt |  |
| Sổ ATTP `qc-book` | màn | 1440 | đạt |  |
| Chấm công `hr-attendance` | màn | 390 | đạt |  |
| Chấm công `hr-attendance` | màn | 820 | đạt |  |
| Chấm công `hr-attendance` | màn | 1180 | đạt |  |
| Chấm công `hr-attendance` | màn | 1440 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 390 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 820 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1180 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1440 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 390 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 820 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 1180 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 1440 | đạt |  |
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
| Hao hụt & nhà cung cấp `dash-waste` | màn | 390 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 820 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 1180 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | màn | 1440 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab ov | 390 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab ov | 820 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab ov | 1180 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab ov | 1440 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab sup | 390 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab sup | 820 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab sup | 1180 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab sup | 1440 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab ing | 390 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab ing | 820 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab ing | 1180 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab ing | 1440 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab iv | 390 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab iv | 820 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab iv | 1180 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab iv | 1440 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab loss | 390 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab loss | 820 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab loss | 1180 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab loss | 1440 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab std | 390 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab std | 820 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab std | 1180 | đạt |  |
| Hao hụt & nhà cung cấp `dash-waste` | tab std | 1440 | đạt |  |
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
| Đăng ký suất tuần `crm-order-week` | màn | 390 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 820 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 1180 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 1440 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | chi tiết dòng đầu | 390 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | chi tiết dòng đầu | 820 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | chi tiết dòng đầu | 1180 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | chi tiết dòng đầu | 1440 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 390 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 820 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1180 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1440 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 390 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 820 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 1180 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 1440 | đạt |  |

## Nhóm 3 – còn lại

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Trang chủ `home` | màn | 390 | đạt |  |
| Trang chủ `home` | màn | 820 | đạt |  |
| Trang chủ `home` | màn | 1180 | đạt |  |
| Trang chủ `home` | màn | 1440 | đạt |  |
| Khách hàng `crm-customer` | màn | 390 | đạt |  |
| Khách hàng `crm-customer` | màn | 820 | đạt |  |
| Khách hàng `crm-customer` | màn | 1180 | đạt |  |
| Khách hàng `crm-customer` | màn | 1440 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 390 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 820 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 1180 | đạt |  |
| Khách hàng `crm-customer` | chi tiết dòng đầu | 1440 | đạt |  |
| Hợp đồng `crm-contract` | màn | 390 | đạt |  |
| Hợp đồng `crm-contract` | màn | 820 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1180 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1440 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 390 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 820 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 1180 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 1440 | đạt |  |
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
| Chốt sổ tháng `acc-period` | màn | 390 | đạt |  |
| Chốt sổ tháng `acc-period` | màn | 820 | đạt |  |
| Chốt sổ tháng `acc-period` | màn | 1180 | đạt |  |
| Chốt sổ tháng `acc-period` | màn | 1440 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 390 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 820 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 1180 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 1440 | đạt |  |
| Thực đơn tuần `menu-menu` | chi tiết dòng đầu | 390 | đạt |  |
| Thực đơn tuần `menu-menu` | chi tiết dòng đầu | 820 | đạt |  |
| Thực đơn tuần `menu-menu` | chi tiết dòng đầu | 1180 | đạt |  |
| Thực đơn tuần `menu-menu` | chi tiết dòng đầu | 1440 | đạt |  |
| Menu món ăn `menu-set` | màn | 390 | đạt |  |
| Menu món ăn `menu-set` | màn | 820 | đạt |  |
| Menu món ăn `menu-set` | màn | 1180 | đạt |  |
| Menu món ăn `menu-set` | màn | 1440 | đạt |  |
| Món ăn `menu-dish` | màn | 390 | đạt |  |
| Món ăn `menu-dish` | màn | 820 | đạt |  |
| Món ăn `menu-dish` | màn | 1180 | đạt |  |
| Món ăn `menu-dish` | màn | 1440 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 390 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 820 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 1180 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 1440 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | màn | 390 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | màn | 820 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | màn | 1180 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | màn | 1440 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | tab plan | 390 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | tab plan | 820 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | tab plan | 1180 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | tab plan | 1440 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | tab slips | 390 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | tab slips | 820 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | tab slips | 1180 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | tab slips | 1440 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | tab send | 390 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | tab send | 820 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | tab send | 1180 | đạt |  |
| Kế hoạch & phiếu mua `scm-purchase` | tab send | 1440 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 390 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 820 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 1180 | đạt |  |
| Đơn mua hàng `scm-po` | màn | 1440 | đạt |  |
| Đơn mua hàng `scm-po` | chi tiết dòng đầu | 390 | đạt |  |
| Đơn mua hàng `scm-po` | chi tiết dòng đầu | 820 | đạt |  |
| Đơn mua hàng `scm-po` | chi tiết dòng đầu | 1180 | đạt |  |
| Đơn mua hàng `scm-po` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 390 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 820 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 1180 | đạt |  |
| Nhà cung cấp `scm-supplier` | màn | 1440 | đạt |  |
| Nhà cung cấp `scm-supplier` | chi tiết dòng đầu | 390 | đạt |  |
| Nhà cung cấp `scm-supplier` | chi tiết dòng đầu | 820 | đạt |  |
| Nhà cung cấp `scm-supplier` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhà cung cấp `scm-supplier` | chi tiết dòng đầu | 1440 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 390 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 820 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 1180 | đạt |  |
| Nguyên liệu `scm-ingredient` | màn | 1440 | đạt |  |
| Nguyên liệu `scm-ingredient` | chi tiết dòng đầu | 390 | đạt |  |
| Nguyên liệu `scm-ingredient` | chi tiết dòng đầu | 820 | đạt |  |
| Nguyên liệu `scm-ingredient` | chi tiết dòng đầu | 1180 | đạt |  |
| Nguyên liệu `scm-ingredient` | chi tiết dòng đầu | 1440 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 390 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 820 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 1180 | đạt |  |
| Việc kho hôm nay `scm-today` | màn | 1440 | đạt |  |
| Việc kho hôm nay `scm-today` | chi tiết dòng đầu | 390 | đạt |  |
| Việc kho hôm nay `scm-today` | chi tiết dòng đầu | 820 | đạt |  |
| Việc kho hôm nay `scm-today` | chi tiết dòng đầu | 1180 | đạt |  |
| Việc kho hôm nay `scm-today` | chi tiết dòng đầu | 1440 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 390 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 820 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 1180 | đạt |  |
| Tình trạng kho `scm-inv-balance` | màn | 1440 | đạt |  |
| Tình trạng kho `scm-inv-balance` | chi tiết dòng đầu | 390 | đạt |  |
| Tình trạng kho `scm-inv-balance` | chi tiết dòng đầu | 820 | đạt |  |
| Tình trạng kho `scm-inv-balance` | chi tiết dòng đầu | 1180 | đạt |  |
| Tình trạng kho `scm-inv-balance` | chi tiết dòng đầu | 1440 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 390 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 820 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 1180 | đạt |  |
| Chứng từ kho `scm-docs` | màn | 1440 | đạt |  |
| Chứng từ kho `scm-docs` | chi tiết dòng đầu | 390 | đạt |  |
| Chứng từ kho `scm-docs` | chi tiết dòng đầu | 820 | đạt |  |
| Chứng từ kho `scm-docs` | chi tiết dòng đầu | 1180 | đạt |  |
| Chứng từ kho `scm-docs` | chi tiết dòng đầu | 1440 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 390 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 820 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 1180 | đạt |  |
| Giao hàng hôm nay `log-route` | màn | 1440 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 390 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 820 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 1180 | đạt |  |
| Chuyến của tôi `log-my-trip` | màn | 1440 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 390 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 820 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 1180 | đạt |  |
| Sổ giao hàng `log-execution` | màn | 1440 | đạt |  |
| Sổ giao hàng `log-execution` | chi tiết dòng đầu | 390 | đạt |  |
| Sổ giao hàng `log-execution` | chi tiết dòng đầu | 820 | đạt |  |
| Sổ giao hàng `log-execution` | chi tiết dòng đầu | 1180 | đạt |  |
| Sổ giao hàng `log-execution` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhân viên `adm-employee` | màn | 390 | đạt |  |
| Nhân viên `adm-employee` | màn | 820 | đạt |  |
| Nhân viên `adm-employee` | màn | 1180 | đạt |  |
| Nhân viên `adm-employee` | màn | 1440 | đạt |  |
| Nhân viên `adm-employee` | chi tiết dòng đầu | 390 | đạt |  |
| Nhân viên `adm-employee` | chi tiết dòng đầu | 820 | đạt |  |
| Nhân viên `adm-employee` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhân viên `adm-employee` | chi tiết dòng đầu | 1440 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 390 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 820 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 1180 | đạt |  |
| Phân ca `hr-shift-assign` | màn | 1440 | đạt |  |
| Danh mục hệ thống `sys-catalog` | màn | 390 | đạt |  |
| Danh mục hệ thống `sys-catalog` | màn | 820 | đạt |  |
| Danh mục hệ thống `sys-catalog` | màn | 1180 | đạt |  |
| Danh mục hệ thống `sys-catalog` | màn | 1440 | đạt |  |
| Tài liệu & Tri thức `knowledge` | màn | 390 | đạt |  |
| Tài liệu & Tri thức `knowledge` | màn | 820 | đạt |  |
| Tài liệu & Tri thức `knowledge` | màn | 1180 | đạt |  |
| Tài liệu & Tri thức `knowledge` | màn | 1440 | đạt |  |
| Kênh tin nhắn `int-outbound` | màn | 390 | đạt |  |
| Kênh tin nhắn `int-outbound` | màn | 820 | đạt |  |
| Kênh tin nhắn `int-outbound` | màn | 1180 | đạt |  |
| Kênh tin nhắn `int-outbound` | màn | 1440 | đạt |  |
| Kênh tin nhắn `int-outbound` | chi tiết dòng đầu | 390 | đạt |  |
| Kênh tin nhắn `int-outbound` | chi tiết dòng đầu | 820 | đạt |  |
| Kênh tin nhắn `int-outbound` | chi tiết dòng đầu | 1180 | đạt |  |
| Kênh tin nhắn `int-outbound` | chi tiết dòng đầu | 1440 | đạt |  |
| Tài khoản `adm-user` | màn | 390 | đạt |  |
| Tài khoản `adm-user` | màn | 820 | đạt |  |
| Tài khoản `adm-user` | màn | 1180 | đạt |  |
| Tài khoản `adm-user` | màn | 1440 | đạt |  |
| Tài khoản `adm-user` | chi tiết dòng đầu | 390 | đạt |  |
| Tài khoản `adm-user` | chi tiết dòng đầu | 820 | đạt |  |
| Tài khoản `adm-user` | chi tiết dòng đầu | 1180 | đạt |  |
| Tài khoản `adm-user` | chi tiết dòng đầu | 1440 | đạt |  |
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
| Nhật ký hệ thống `adm-audit` | màn | 390 | đạt |  |
| Nhật ký hệ thống `adm-audit` | màn | 820 | đạt |  |
| Nhật ký hệ thống `adm-audit` | màn | 1180 | đạt |  |
| Nhật ký hệ thống `adm-audit` | màn | 1440 | đạt |  |
| Nhật ký hệ thống `adm-audit` | chi tiết dòng đầu | 390 | đạt |  |
| Nhật ký hệ thống `adm-audit` | chi tiết dòng đầu | 820 | đạt |  |
| Nhật ký hệ thống `adm-audit` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhật ký hệ thống `adm-audit` | chi tiết dòng đầu | 1440 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 390 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 820 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 1180 | đạt |  |
| Dữ liệu trùng cần gộp `adm-merge-conflict` | màn | 1440 | đạt |  |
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
