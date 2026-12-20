<!-- auto-generated: tools/AppDelicare.CodeGen (--layers security) từ Seeds.Menu5.cs – không sửa tay. -->
# MENU-5 – Ma trận quyền theo từng màn (D-79)

Nguồn duy nhất: `tools/AppDelicare.CodeGen/Seeds.Menu5.cs` (ScreenMatrix + Approvers5) → `DB/seed/UserRole_seed.sql` (chỉ thêm dòng thiếu) và `DB/scripts/D79_permission_matrix.sql` (DB đang chạy). Thay bảng theo nhóm màn của ORG_STRUCTURE §2 (GAP-PERM-02).

**Ký hiệu:** Q = Xem + Thêm + Sửa + Xóa + Nhập · S = Xem + Thêm + Sửa · X = Xem · (IX) = có In + Xuất · Duyệt = Xem + Sửa trên mục "Phê duyệt › …" · — = không có. Mục "Việc của tôi" mọi nhóm Xem. Mục quyền vào bot (`#/bot-van-hanh`, `#/bot-dieu-hanh` – D-62) không thuộc ma trận này.

| Menu › Mục | screen-id | CEO | CEO-PMO | COO | OPS-PLAN | OPS-SCM | OPS-WH | OPS-KSTORE | OPS-SCM-HEAD | OPS-KIT | OPS-KIT-HEAD | OPS-LOG | OPS-DRV | OPS-POS | OPS-MNT | SAL-SALES | SAL-CON | SAL-HEAD | SAL-CS | FIN-ACC | FIN-ACC-HEAD | FIN-HR | FIN-HR-HEAD | FIN-IT | QA | SEC-HEAD | SEC |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Trang chủ › Trang chủ | `home` | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X |
| Trang chủ › Giao việc | `wf-task` | X + Thêm | X + Thêm | X + Thêm | X | X | X | X | X + Thêm | X | X + Thêm | X + Thêm | X | X | X | X | X | X + Thêm | X | X | X + Thêm | X | X + Thêm | X | X | X + Thêm | X |
| Phê duyệt › Tất cả yêu cầu duyệt | `wf-inbox?type=wf-inbox` | X | X | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Hợp đồng | `wf-inbox?type=crm-contract` | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Chính sách giá | `wf-inbox?type=crm-price-policy` | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Đơn đặt suất (sửa sau chốt) | `wf-inbox?type=crm-order` | — | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | Duyệt | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Công thức chế biến | `wf-inbox?type=menu-recipe` | — | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Công thức – cấp 1 | `wf-inbox?type=menu-recipe-l1` | — | — | — | — | — | — | — | — | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Thực đơn tuần | `wf-inbox?type=menu-menu` | — | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Yêu cầu đổi món | `wf-inbox?type=menu-change-request` | — | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Phiếu mua | `wf-inbox?type=scm-pm` | Duyệt | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Phiếu kiểm kê – cấp 1 | `wf-inbox?type=scm-stockcount` | — | — | Duyệt | — | — | — | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Phiếu kiểm kê – cấp 2 | `wf-inbox?type=scm-stockcount-l2` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Duyệt | — | — | — | — | — | — |
| Phê duyệt › Phiếu điều chỉnh tồn | `wf-inbox?type=scm-adjustment` | — | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Kế hoạch sản xuất | `wf-inbox?type=prod-plan` | — | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Nghỉ & đổi ca | `wf-inbox?type=hr-leave` | — | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Duyệt | — | — | — | — |
| Phê duyệt › Tài khoản | `wf-inbox?type=adm-user` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Duyệt | — | — | — |
| Phê duyệt › Xếp xe chưa đủ hàng | `wf-inbox?type=log-load-short` | — | — | Duyệt | — | — | — | — | Duyệt | — | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Mở lại đối soát | `wf-inbox?type=crm-recon-reopen` | — | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Mở khóa kỳ | `wf-inbox?type=acc-period-unlock` | — | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Đề xuất hủy hàng | `wf-inbox?type=scm-disposal` | — | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Chuẩn hao hụt | `wf-inbox?type=dash-waste-std` | Duyệt | — | Duyệt | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Phê duyệt › Lệnh của agent | `wf-inbox?type=ai-agent-cmd` | — | — | Duyệt | — | — | Duyệt | — | Duyệt | Duyệt | — | Duyệt | — | — | — | Duyệt | — | Duyệt | — | — | — | Duyệt | — | — | Duyệt | — | — |
| Phê duyệt › Duyệt SOP | `wf-inbox?type=kb-sop` | Duyệt | — | Duyệt | — | — | — | — | Duyệt | — | Duyệt | Duyệt | — | — | — | — | — | Duyệt | — | — | Duyệt | — | Duyệt | — | Duyệt | — | — |
| Điều hành › Bảng điều hành | `dash-exec` | X (IX) | X (IX) | X (IX) | X | — | — | — | X | — | — | — | — | — | — | X | — | X | — | X | — | — | — | X | X | — | — |
| Điều hành › Chỉ số kinh doanh | `kpi-daily` | X (IX) | X (IX) | X (IX) | X | — | — | — | X | — | — | — | — | — | — | X | — | X | — | X (IX) | — | — | — | X | X | — | — |
| Điều hành › Giá vốn & lãi gộp | `cost-meal` | X (IX) | X | X | X (IX) | — | — | — | — | — | — | — | — | — | — | X (IX) | — | X (IX) | — | X (IX) | — | — | — | X | — | — | — |
| Điều hành › Hao hụt & nhà cung cấp | `dash-waste` | X (IX) | X | X | X | X + Thêm (IX) | X | X | X + Thêm (IX) | X | — | — | — | — | — | X + Thêm (IX) | — | X + Thêm (IX) | — | X (IX) | — | — | — | X | X | — | — |
| Điều hành › Kết quả kinh doanh | `dash-pl` | X (IX) | — | X (IX) | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Sửa (IX) | — | — | — | X (IX) | — | — | — |
| Điều hành › Trung tâm Agent | `ai-agents` | S | — | S | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S | — | — | — |
| Điều hành › Nhật ký agent | `ai-agent-log` | X | — | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | X | — | — | — |
| Điều hành › Luồng liên phòng | `ai-flow` | X | — | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | X | — | — | — |
| Điều hành › Giao việc | `ai-tasks` | S | — | S | — | S | S | — | S | S | — | S | — | — | — | S | — | S | — | — | — | S | — | S | S | — | — |
| Điều hành › Lịch chạy | `ai-schedule` | S | — | S | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S | — | — | — |
| Điều hành › Sử dụng & chi phí | `ai-cost` | S | — | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S | — | — | — |
| Điều hành › Bản tin sáng – Ban GĐ | `ai-ban-tin-sang` | X | X | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Điều hành › Báo cáo cuối ngày – Ban GĐ | `ai-ban-tin-chieu` | X | X | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Điều hành › Bản tin kho buổi sáng | `ai-ban-tin-kho` | — | — | — | X | — | X | — | — | — | — | — | — | — | — | X | — | X | — | — | — | — | — | — | — | — | — |
| Điều hành › Bản tin bếp đầu ca | `ai-ban-tin-bep` | — | — | — | — | — | — | — | — | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Điều hành › Nhắc chốt suất | `ai-ban-tin-kd` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | X | — | X | — | — | — | — | — | — | — | — | — |
| Điều hành › Dùng bot Trợ lý | `ai-bot-tro-ly` | X | X | X | X | — | — | — | X | X | — | X | — | — | — | X | — | X | — | X | — | X | — | X | X | — | — |
| Kinh doanh › Khách hàng | `crm-customer` | X | X | X | X | — | — | — | — | — | — | X | — | X | — | Q (IX) | Q (IX) | Q (IX) | X | X (IX) | — | — | — | X | — | — | — |
| Kinh doanh › Hợp đồng | `crm-contract` | X | X | X | — | — | — | — | — | — | — | — | — | — | — | Q (IX) | Q (IX) | Q (IX) | — | X (IX) | — | — | — | X | — | — | — |
| Kinh doanh › Đăng ký suất tuần | `crm-order-week` | X | X | X | X | — | — | — | — | — | — | X | — | X | — | Q (IX) | Q (IX) | Q (IX) | — | — | — | — | — | X | — | — | — |
| Kinh doanh › Đơn hàng theo ngày | `crm-order` | X | X | X | X | — | — | — | — | — | — | X | — | X | — | Q (IX) | Q (IX) | Q (IX) | X | X (IX) | — | — | — | X | — | — | — |
| Kinh doanh › Đối soát suất ăn | `crm-reconciliation` | X | X | X | — | — | — | — | — | — | — | X | — | S | — | S | X | S | X | S (IX) | — | — | — | X | — | — | — |
| Kinh doanh › Phản ánh khách hàng | `log-complaint` | X | X | X | — | — | — | — | — | — | — | S | — | S | — | S | X | S | S | X | — | — | — | X | S (IX) | — | — |
| Kế toán › Chứng từ kế toán | `acc-voucher` | X (IX) | X | X (IX) | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Q (IX) | — | — | — | X | — | — | — |
| Kế toán › Bảng kê thanh toán | `crm-billing` | X (IX) | X | X (IX) | — | — | — | — | — | — | — | — | — | — | — | X (IX) | X (IX) | Q (IX) | — | Q (IX) | — | — | — | X | — | — | — |
| Kế toán › Khớp mã AMIS | `acc-amis-code` | X (IX) | X | X (IX) | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Q (IX) | — | — | — | X | — | — | — |
| Kế toán › Đối chiếu với AMIS (tab của Chốt sổ tháng, không lên menu) | `acc-amis-recon` | X (IX) | X | X (IX) | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Q (IX) | — | — | — | X | — | — | — |
| Kế toán › Chốt sổ tháng | `acc-period` | X (IX) | X | X (IX) | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | X (IX) | Q (IX) | — | — | X | — | — | — |
| Thực đơn & Món ăn › Thực đơn tuần | `menu-menu` | X | X | X | Q | X | — | — | X | X | — | X | — | X | — | Q | X | Q | X | — | — | — | — | X | X | — | — |
| Thực đơn & Món ăn › Danh sách menu | `menu-set` | X | X | X | — | — | — | — | — | — | X | — | — | — | — | S (Xuất) | — | S (Xuất) | — | — | — | — | — | X | X | — | — |
| Thực đơn & Món ăn › Công thức chế biến | `menu-recipe` | X | X | X | X | X | — | — | X | S | — | — | — | — | — | X | — | X | — | — | — | — | — | X | X | — | — |
| Thực đơn & Món ăn › Món ăn | `menu-dish` | X | X | X | Q | X | — | — | X | X | Q | — | — | — | — | X | X | X | X | — | — | — | — | X | X | — | — |
| Mua hàng › Kế hoạch & phiếu mua | `scm-purchase` | X | X | X | X | S (IX) | — | — | X (IX) | — | — | — | — | — | — | S (IX) | — | S (IX) | — | — | — | — | — | X | — | — | — |
| Mua hàng › Đơn mua hàng | `scm-po` | X | X | X | — | X (IX) | X | — | X (IX) | — | — | — | — | — | — | X (IX) | — | X (IX) | — | X (IX) | — | — | — | X | — | — | — |
| Mua hàng › Nhà cung cấp | `scm-supplier` | X | X | X | — | Q | X | — | X | — | — | — | — | — | — | Q | — | Q | — | X | — | — | — | X | X | — | — |
| Mua hàng › Bảng giá nhà cung cấp (tab của Nhà cung cấp, không lên menu) | `scm-supplier-material` | X | X | X | — | Q | — | — | X | — | — | — | — | — | — | Q | — | Q | — | X | — | — | — | X | — | — | — |
| Mua hàng › Nguyên liệu | `scm-ingredient` | X | X | X | S | Q | X | X | Q | — | — | — | — | — | — | Q | — | Q | — | — | — | — | — | X | X | — | — |
| Quản lý Kho › Việc kho hôm nay | `scm-today` | X | X | X | — | X | S (In) | X | S (In) | X | — | — | — | — | — | X | — | X | — | — | — | — | — | X | X | — | — |
| Quản lý Kho › Kho bảo quản hôm nay (tab của Việc kho hôm nay, không lên menu) | `scm-kstore` | X | X | X | — | — | S | S | S | X | — | — | — | — | — | — | — | — | — | — | — | — | — | X | — | — | — |
| Quản lý Kho › Sơ chế hôm nay (tab của Việc kho hôm nay, không lên menu) | `scm-prep` | X | X | X | — | X | X | — | X | S (In) | — | — | — | — | — | X | — | X | — | — | — | — | — | X | X | — | — |
| Quản lý Kho › Tình trạng kho | `scm-inv-balance` | X | X | X | X | X (IX) | Q (IX) | X (IX) | Q (IX) | X | — | — | — | — | — | X (IX) | — | X (IX) | — | X (IX) | — | — | — | X | X | — | — |
| Quản lý Kho › Chứng từ kho | `scm-docs` | X | X | X | — | X | X (IX) | X (IX) | X (IX) | X | — | — | — | — | — | X | — | X | — | X (IX) | — | — | — | X | X | — | — |
| Quản lý Kho › Tổng quan kho (Trưởng kho) (tab của Việc kho hôm nay, không lên menu) | `scm-wh-status` | X | X | X | — | — | — | — | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | X | — | — | — |
| Quản lý Kho › Nhận hàng (tab của Chứng từ kho, không lên menu) | `scm-gr` | X | X | X | — | X | S (IX) | — | S (IX) | — | — | — | — | — | — | X | — | X | — | X (IX) | — | — | — | X | X | — | — |
| Quản lý Kho › Xuất kho (tab của Chứng từ kho, không lên menu) | `scm-issue` | X | X | X | — | X | S (IX) | S (IX) | S (IX) | X | — | — | — | — | — | X | — | X | — | X (IX) | — | — | — | X | — | — | — |
| Quản lý Kho › Chuyển kho (tab của Chứng từ kho, không lên menu) | `scm-transfer` | X | X | X | — | — | S (IX) | S | S (IX) | — | — | — | — | — | — | — | — | — | — | X (IX) | — | — | — | X | — | — | — |
| Quản lý Kho › Kiểm kê (tab của Chứng từ kho, không lên menu) | `scm-stockcount` | X | X | X | — | — | S (IX) | S (IX) | S (IX) | — | — | — | — | — | — | — | — | — | — | X (IX) | — | — | — | X | — | — | — |
| Quản lý Kho › Trả hàng NCC (tab của Chứng từ kho, không lên menu) | `scm-supplier-return` | X | X | X | — | Sửa | S (IX) | — | S (IX) | — | — | — | — | — | — | Sửa | — | Sửa | — | X (IX) | — | — | — | X | X | — | — |
| Quản lý Kho › Hủy hàng (tab của Chứng từ kho, không lên menu) | `scm-disposal` | X | X | X | — | — | S | S | S | — | — | — | — | — | — | — | — | — | — | — | — | — | — | X | — | — | — |
| Sản xuất › Bếp hôm nay | `prod-kitchen-today` | X | X | X | X | — | — | — | — | S | — | — | — | — | — | X | — | X | — | — | — | — | — | X | — | — | — |
| Sản xuất › Chia suất & đóng gói | `log-packing-order` | X | X | X | — | — | — | — | — | S | — | X | — | — | — | — | — | — | — | — | — | — | — | X | — | — | — |
| Sản xuất › Kế hoạch sản xuất | `prod-plan` | X | X | X | S | X | X | X | X | X | — | X | — | — | — | S | — | S | — | X | — | — | — | X | X | — | — |
| Sản xuất › Sổ sản xuất | `prod-book` | X (IX) | X (IX) | X (IX) | X (IX) | — | X (IX) | X (IX) | X (IX) | X (IX) | X (IX) | — | — | — | X (IX) | X (IX) | — | X (IX) | — | X (IX) | — | — | — | X (IX) | X (IX) | — | — |
| Chất lượng & ATTP › Ghi ATTP hôm nay | `qc-record` | X | X | X | X | — | S | — | — | S | S | S | — | — | S | X | — | X | — | — | — | — | — | X | S | — | — |
| Chất lượng & ATTP › Hậu kiểm QA | `qc-review` | X | X | X | X | X | — | — | X | — | — | — | — | — | — | X | — | X | — | — | — | — | — | X | S (IX) | — | — |
| Chất lượng & ATTP › Sự cố nhà cung cấp | `qc-supplier-issue` | X | X | X | X | X | — | — | X | — | — | — | — | — | — | X | — | X | — | — | — | — | — | X | Q | — | — |
| Chất lượng & ATTP › Sổ ATTP | `qc-book` | X (IX) | X (IX) | X (IX) | X (IX) | X (IX) | X (IX) | — | X (IX) | X (IX) | X (IX) | X (IX) | — | — | X (IX) | X (IX) | — | X (IX) | — | — | — | — | — | X (IX) | X (IX) | — | — |
| Chất lượng & ATTP › Bộ kiểm tra ATTP | `qc-checklist` | X | X | X | X | — | — | — | — | X | — | — | — | — | — | X | — | X | — | — | — | — | — | X | Q | — | — |
| Chất lượng & ATTP › Sổ kiểm tra hàng nhập (tab của Sổ ATTP, không lên menu) | `qc-inspection` | X | X | X | X | X | — | — | X | — | — | — | — | — | — | X | — | X | — | — | — | — | — | X | S (IX) | — | — |
| Chất lượng & ATTP › Kiểm tra theo ca / mẻ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-checklist-result` | X | X | X | X | — | S | — | — | S | — | S | — | — | — | X | — | X | — | — | — | — | — | X | S (IX) | — | — |
| Chất lượng & ATTP › Nhật ký nhiệt độ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-temperature` | X | X | X | X | — | S | — | — | S | S | S | — | — | S | X | — | X | — | — | — | — | — | X | S (IX) | — | — |
| Chất lượng & ATTP › Vệ sinh khay hộp (tab của Ghi ATTP hôm nay, không lên menu) | `qc-cleaning` | X | X | X | X | — | — | — | — | S | — | — | — | — | — | X | — | X | — | — | — | — | — | X | S (IX) | — | — |
| Giao hàng › Giao hàng hôm nay | `log-route` | X | X | X | — | — | — | — | — | — | — | S | — | — | — | X | X | X | — | — | — | — | — | X | X | — | — |
| Giao hàng › Chuyến của tôi | `log-my-trip` | X | X | X | — | — | — | — | — | — | — | Sửa | S | — | — | — | — | — | — | — | — | — | — | X | — | — | — |
| Giao hàng › Sổ giao hàng | `log-execution` | X | X | X | — | — | — | — | — | — | — | S | — | S | — | X | X | X | X | X (IX) | — | — | — | X | X | — | — |
| Giao hàng › Khay hộp theo khách (tab của Sổ giao hàng, không lên menu) | `log-packaging-ledger` | X | X | X | — | — | — | — | — | — | — | S | — | S | — | X | X | X | — | X + Thêm (IX) | — | — | — | X | — | — | — |
| Nhân sự › Nhân viên | `adm-employee` | X | X | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | X | — | — | — |
| Nhân sự › Phân ca | `hr-shift-assign` | X | X | X | — | — | — | — | — | X | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | X | — | — | — |
| Nhân sự › Chấm công | `hr-attendance` | X | X | X | — | — | — | — | — | X | — | — | — | — | — | — | — | — | — | X (IX) | — | S (IX) | — | X | — | — | — |
| Nhân sự › Nghỉ & đổi ca | `hr-leave` | X | X | X | — | — | — | — | — | X | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | X | — | — | — |
| Nhân sự › Hộp phê duyệt | `wf-inbox` | X | X | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | X | — | — | — |
| Danh mục hệ thống › Danh mục | `sys-catalog` | X | X | X | X | X | X | — | X | X | X | X | — | X | X | X | X | X | — | X | — | X | — | X | — | — | — |
| Danh mục hệ thống › Công ty & đơn vị | `adm-orgunit` | X | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | X | — | Q (IX) | — | — | — |
| Danh mục hệ thống › Chức vụ | `adm-position` | X | X | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Q | — | X | — | — | — |
| Danh mục hệ thống › Ca làm việc | `hr-shift` | X | X | X | — | — | — | — | — | X | — | — | — | — | — | — | — | — | — | — | — | Q | — | X | — | — | — |
| Danh mục hệ thống › Đơn vị tính | `scm-uom` | X | X | X | — | Q | — | — | Q | — | — | — | — | — | — | Q | — | Q | — | — | — | — | — | X | — | — | — |
| Danh mục hệ thống › Kho & vị trí | `scm-warehouse` | X | X | X | — | X | Q | — | Q | — | — | — | — | — | — | X | — | X | — | — | — | — | — | X | — | — | — |
| Danh mục hệ thống › Dây chuyền & trạm bếp | `prod-line` | X | X | X | Q | — | — | — | — | X | Q | — | — | — | S | — | — | — | — | — | — | — | — | X | — | — | — |
| Danh mục hệ thống › Xe giao hàng | `log-vehicle` | X | X | X | — | — | — | — | — | — | — | Q | — | — | — | — | — | — | — | — | — | — | — | X | — | — | — |
| Danh mục hệ thống › Loại hộp / khay | `log-packaging-type` | X | X | X | — | — | — | — | — | X | — | S | — | X | — | X | X | X | — | Sửa (Xuất) | — | — | — | X | — | — | — |
| Danh mục hệ thống › Định mức bao bì | `log-packaging-norm` | X | X | X | S | X | X | — | X | X | S | X | — | — | — | X | — | X | — | X (IX) | — | — | — | X | — | — | — |
| Danh mục hệ thống › Danh mục dùng chung | `adm-reference` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Q (IX) | — | — | — |
| Danh mục hệ thống › Địa giới hành chính | `adm-admin-unit` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Q (IX) | — | — | — |
| Danh mục hệ thống › Danh mục chỉ số | `kpi-definition` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | — | — |
| Tài liệu & Tri thức › Kho tri thức | `knowledge` | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X |
| Tài liệu & Tri thức › Hướng dẫn sử dụng | `user-guide` | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X |
| Tài liệu & Tri thức › 10 Ban GĐ | `knowledge?folder=10` | S | X | S | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Tài liệu & Tri thức › 20 Kinh doanh & Hợp đồng | `knowledge?folder=20` | X | X | X | — | — | — | — | — | — | — | X | — | — | — | X | X | S | X | X | — | — | — | — | — | — | — |
| Tài liệu & Tri thức › 30 Thực đơn & Công thức | `knowledge?folder=30` | X | X | X | X | X | — | — | X | S | — | — | — | — | — | X | — | X | — | — | — | — | — | — | X | — | — |
| Tài liệu & Tri thức › 40 Kho & Truy xuất | `knowledge?folder=40` | X | X | X | X | X | S | — | S | — | — | — | — | — | — | X | — | X | — | X | — | — | — | — | X | — | — |
| Tài liệu & Tri thức › 45 ATTP | `knowledge?folder=45` | X | X | X | — | — | X | — | — | X | — | X | — | — | — | — | — | — | — | — | — | — | — | — | S | — | — |
| Tài liệu & Tri thức › 50 Sản xuất | `knowledge?folder=50` | X | X | X | X | — | — | — | — | S | — | — | — | — | — | X | — | X | — | — | — | — | — | — | X | — | — |
| Tài liệu & Tri thức › 55 Giao vận | `knowledge?folder=55` | X | X | X | — | — | — | — | — | — | — | S | — | — | — | X | — | X | X | — | — | — | — | — | X | — | — |
| Tài liệu & Tri thức › 60 Kế toán | `knowledge?folder=60` | X | X | X | — | — | — | — | X | — | — | — | — | — | — | — | — | — | — | S | — | — | — | — | — | — | — |
| Tài liệu & Tri thức › 70 Nhân sự | `knowledge?folder=70` | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | S | X | X | X | X | X |
| Tài liệu & Tri thức › 80 Đào tạo | `knowledge?folder=80` | X | X | S | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X |
| Tài liệu & Tri thức › 95 Nguồn BOT | `knowledge?folder=95` | X | X | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S | — | — | — |
| Tài liệu & Tri thức › 96 Nhật ký | `knowledge?folder=96` | X | X | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | X | — | — | — |
| Tài liệu & Tri thức › 97 Tương tác | `knowledge?folder=97` | X | X | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | X | — | — | — |
| Tài liệu & Tri thức › 98 Công việc | `knowledge?folder=98` | X | X | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | X | — | — | — |
| Tài liệu & Tri thức › 99 Mẫu | `knowledge?folder=99` | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | S | X | X | X |
| Tài liệu & Tri thức › BOD Bảo mật | `knowledge?folder=bod` | S | X | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Tài liệu & Tri thức › 05 Công văn đến / đi | `knowledge?folder=05` | X (IX) | S (IX) | X (IX) | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Tài liệu & Tri thức › 15 Họp & giao ban | `knowledge?folder=15` | S (IX) | X (IX) | S (IX) | — | — | X (IX) | — | S (IX) | S (IX) | — | X (IX) | — | — | — | — | — | S (IX) | — | S (IX) | — | S (IX) | — | — | S (IX) | — | — |
| Tài liệu & Tri thức › 20 › Hợp đồng khách hàng | `knowledge?folder=20-hd` | X (IX) | X (IX) | X (IX) | — | — | — | — | — | — | — | — | — | — | — | S (IX) | S (IX) | S (IX) | — | X (IX) | — | — | — | — | — | — | — |
| Tài liệu & Tri thức › 40 › Hợp đồng nhà cung cấp | `knowledge?folder=40-hd` | X (IX) | X (IX) | X (IX) | — | X (IX) | — | — | S (IX) | — | — | — | — | — | — | X (IX) | — | X (IX) | — | X (IX) | — | — | — | — | — | — | — |
| Tài liệu & Tri thức › 60 › Chứng từ gốc | `knowledge?folder=60-ct` | X (IX) | X (IX) | X (IX) | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | — | — | — | — | — | — |
| Tài liệu & Tri thức › 70 › Hồ sơ cá nhân | `knowledge?folder=70-hs` | X (IX) | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | — | — | — | — |
| Tài liệu & Tri thức › 80 › Hướng dẫn sử dụng | `knowledge?folder=80-hdsd` | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X | X |
| Quản trị hệ thống › Tài khoản | `adm-user` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Q (IX) | — | — | — |
| Quản trị hệ thống › Nhóm quyền | `adm-usergroup` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Q (IX) | — | — | — |
| Quản trị hệ thống › Cấu hình menu | `adm-objectmenu` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Q (IX) | — | — | — |
| Quản trị hệ thống › Nhập dữ liệu gốc (Excel) | `sys-import` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Q (IX) | — | — | — |
| Quản trị hệ thống › Tài liệu đính kèm | `adm-document` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Q (IX) | — | — | — |
| Quản trị hệ thống › Job tự động | `adm-job` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Q (IX) | — | — | — |
| Quản trị hệ thống › Nhật ký hệ thống | `adm-audit` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | — | — |
| Quản trị hệ thống › Nhật ký truy cập (tab của Nhật ký hệ thống, không lên menu) | `adm-access-log` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | Q (IX) | — | — | — |
| Quản trị hệ thống › Nhật ký tích hợp (tab của Nhật ký hệ thống, không lên menu) | `int-log` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | — | — |
| Quản trị hệ thống › Nhật ký tính chỉ số (tab của Nhật ký hệ thống, không lên menu) | `kpi-refresh` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | — | — |
| Quản trị hệ thống › Dữ liệu trùng cần gộp | `adm-merge-conflict` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | — | — |
| Quản trị hệ thống › Tin nhắn & bot | `int-outbound` | X | — | X | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | — | — |
| Quản trị hệ thống › Tin nhắn đến (tab của Tin nhắn & bot, không lên menu) | `int-inbound` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | — | — |
| Quản trị hệ thống › Kênh nhắn tin (tab của Tin nhắn & bot, không lên menu) | `int-channel` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | — | — |
| Quản trị hệ thống › Bot (tab của Tin nhắn & bot, không lên menu) | `int-bot` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | S (IX) | — | — | — |
| Quản trị hệ thống › Liên kết tài khoản chat (tab của Tin nhắn & bot, không lên menu) | `int-identity` | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | X | — | S (IX) | — | — | — |

## Số mục được vào / số ô quyền

```
  CEO           vào 150 mục · ô quyền  214
  CEO-PMO       vào 133 mục · ô quyền  157
  COO           vào 159 mục · ô quyền  227
  OPS-PLAN      vào  58 mục · ô quyền  105
  OPS-SCM       vào  42 mục · ô quyền   84
  OPS-WH        vào  49 mục · ô quyền  128
  OPS-KSTORE    vào  26 mục · ô quyền   51
  OPS-SCM-HEAD  vào  66 mục · ô quyền  174
  OPS-KIT       vào  55 mục · ô quyền   99
  OPS-KIT-HEAD  vào  23 mục · ô quyền   52
  OPS-LOG       vào  47 mục · ô quyền   92
  OPS-DRV       vào  10 mục · ô quyền   12
  OPS-POS       vào  24 mục · ô quyền   40
  OPS-MNT       vào  17 mục · ô quyền   29
  SAL-SALES     vào  90 mục · ô quyền  211
  SAL-CON       vào  31 mục · ô quyền   76
  SAL-HEAD      vào  93 mục · ô quyền  239
  SAL-CS        vào  24 mục · ô quyền   32
  FIN-ACC       vào  64 mục · ô quyền  177
  FIN-ACC-HEAD  vào  12 mục · ô quyền   21
  FIN-HR        vào  24 mục · ô quyền   67
  FIN-HR-HEAD   vào  12 mục · ô quyền   16
  FIN-IT        vào 145 mục · ô quyền  276
  QA            vào  58 mục · ô quyền  118
  SEC-HEAD      vào   9 mục · ô quyền   10
  SEC           vào   9 mục · ô quyền    9
  Duyệt: crm-contract = CEO; crm-price-policy = CEO; scm-pm = COO, CEO; crm-order = SAL-HEAD, COO; menu-recipe = COO; menu-recipe-l1 = OPS-KIT-HEAD; menu-menu = COO; menu-change-request = COO; prod-plan = COO; scm-adjustment = COO; scm-stockcount = OPS-SCM-HEAD, COO; scm-stockcount-l2 = FIN-ACC-HEAD; hr-leave = FIN-HR-HEAD, COO; hr-swap = FIN-HR-HEAD, COO; qc-inspection = QA; prod-batch = QA; scm-lot = QA; qc-hold = COO, CEO; adm-user = FIN-IT; crm-recon-reopen = COO; acc-period-unlock = COO; scm-disposal = COO; dash-waste-std = COO, CEO; ai-agent-cmd = OPS-WH, OPS-KIT, QA, OPS-SCM-HEAD, SAL-HEAD, OPS-LOG, FIN-HR, COO, SAL-SALES; kb-sop = CEO, COO, OPS-KIT-HEAD, QA, OPS-SCM-HEAD, SAL-HEAD, OPS-LOG, FIN-ACC-HEAD, FIN-HR-HEAD; log-load-short = COO, OPS-SCM-HEAD, OPS-LOG
```
