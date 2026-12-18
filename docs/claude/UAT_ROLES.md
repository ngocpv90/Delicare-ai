# UAT_ROLES – bộ tài khoản UAT theo vai trò (UAT-ROLE-1, D-146)

> Sinh bởi `node tools/uat/check-roles.mjs --doc` ngày 2026-12-11 trên DB dev (dữ liệu thật của lần chạy – chạy lại để cập nhật). **Không có mật khẩu** – anh gửi riêng ngoài repo.
> Tạo / sửa bộ tài khoản: `tools/uat/setup-roles.mjs`; chứng từ chờ sẵn: `tools/uat/seed-pending.mjs` (cả hai: thử mặc định, `--yes` chạy thật, chạy lại = 0 thay đổi, tự chặn Production).

Kết quả kiểm tra: **25/25 tài khoản đạt** (đăng nhập được, không bắt đổi mật khẩu, đúng 1 nhóm, đã gắn nhân viên, không thấy yêu cầu do chính mình gửi).

## Menu thật sau MENU-6 (quét 18/12/2026 – D-201; nguồn: tài khoản uat.* trên DB dev)

> Phần bên dưới (theo MENU-5) giữ làm lịch sử. Bảng này lấy từ thanh bên thật (tools quét CDP), đối chiếu tab "Tổng hợp 25 vai" của mockup docs/frontend-handoff/assets/gom-menu/. Lệch ghi ở cột cuối.

| Vai | Tài khoản | Số mục (thật / mockup) | Menu (nhóm › mục) | Lệch |
|---|---|---|---|---|
| CEO | uat.ceo | 42 / 42 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt, Trung tâm Agent · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Chứng từ kế toán, Bảng kê thanh toán, Chốt sổ tháng · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Bếp hôm nay, Chia suất & đóng gói, Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Giao hàng**: Giao hàng hôm nay, Chuyến của tôi, Sổ giao hàng · **Nhân sự**: Nhân viên, Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống** · **Tài liệu & Tri thức** · **Quản trị hệ thống**: Tin nhắn & bot | khớp |
| CEO-PMO | uat.ceo-pmo | 39 / 40 | **Trang chủ**: Trang chủ · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Chứng từ kế toán, Bảng kê thanh toán, Chốt sổ tháng · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Bếp hôm nay, Chia suất & đóng gói, Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Giao hàng**: Giao hàng hôm nay, Chuyến của tôi, Sổ giao hàng · **Nhân sự**: Nhân viên, Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống** · **Tài liệu & Tri thức** | −wf-task |
| COO | uat.coo | 42 / 42 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt, Trung tâm Agent · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Chứng từ kế toán, Bảng kê thanh toán, Chốt sổ tháng · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Bếp hôm nay, Chia suất & đóng gói, Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Giao hàng**: Giao hàng hôm nay, Chuyến của tôi, Sổ giao hàng · **Nhân sự**: Nhân viên, Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống** · **Tài liệu & Tri thức** · **Quản trị hệ thống**: Tin nhắn & bot | khớp |
| CEO+COO | uat.ceo-coo | 42 / 42 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt, Trung tâm Agent · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Chứng từ kế toán, Bảng kê thanh toán, Chốt sổ tháng · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Bếp hôm nay, Chia suất & đóng gói, Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Giao hàng**: Giao hàng hôm nay, Chuyến của tôi, Sổ giao hàng · **Nhân sự**: Nhân viên, Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống** · **Tài liệu & Tri thức** · **Quản trị hệ thống**: Tin nhắn & bot | khớp |
| OPS-PLAN | uat.ops-plan | 22 / 21 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Nguyên liệu · **Sản xuất**: Bếp hôm nay, Kế hoạch sản xuất, Sổ sản xuất · **Kinh doanh**: Khách hàng, Đăng ký suất tuần, Đơn hàng theo ngày · **Quản lý Kho**: Tình trạng kho · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Danh mục hệ thống** · **Tài liệu & Tri thức** | +wf-task |
| OPS-SCM | uat.ops-scm | 18 / 18 | **Trang chủ**: Trang chủ · **Điều hành**: Hao hụt & nhà cung cấp, Phê duyệt · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Kế hoạch sản xuất · **Chất lượng & ATTP**: Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Danh mục hệ thống** · **Tài liệu & Tri thức** | khớp |
| OPS-WH | uat.ops-wh | 14 / 14 | **Trang chủ**: Trang chủ · **Điều hành**: Hao hụt & nhà cung cấp, Phê duyệt · **Mua hàng**: Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Kế hoạch sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Sổ ATTP · **Danh mục hệ thống** · **Tài liệu & Tri thức** | khớp |
| OPS-KSTORE | uat.ops-kstore | 9 / 9 | **Trang chủ**: Trang chủ · **Điều hành**: Hao hụt & nhà cung cấp · **Mua hàng**: Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Kế hoạch sản xuất, Sổ sản xuất · **Tài liệu & Tri thức** | khớp |
| OPS-SCM-HEAD | uat.ops-scm-head | 20 / 20 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Sản xuất**: Kế hoạch sản xuất · **Chất lượng & ATTP**: Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Danh mục hệ thống** · **Tài liệu & Tri thức** | khớp |
| OPS-SCM+OPS-WH | uat.wh-scm | 19 / 19 | **Trang chủ**: Trang chủ · **Điều hành**: Hao hụt & nhà cung cấp, Phê duyệt · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Kế hoạch sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Danh mục hệ thống** · **Tài liệu & Tri thức** | khớp |
| OPS-KIT | uat.ops-kit | 21 / 20 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Hao hụt & nhà cung cấp, Phê duyệt · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Bếp hôm nay, Chia suất & đóng gói, Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Sổ ATTP · **Giao hàng**: Sổ giao hàng · **Nhân sự**: Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống** · **Tài liệu & Tri thức** | +log-execution |
| OPS-KIT+OPS-PLAN | uat.kit-plan | 29 / 28 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Nguyên liệu · **Sản xuất**: Bếp hôm nay, Chia suất & đóng gói, Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Kinh doanh**: Khách hàng, Đăng ký suất tuần, Đơn hàng theo ngày · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Giao hàng**: Sổ giao hàng · **Nhân sự**: Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống** · **Tài liệu & Tri thức** | +log-execution |
| OPS-LOG | uat.ops-log | 14 / 13 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Phê duyệt · **Kinh doanh**: Khách hàng, Đơn hàng theo ngày · **Sản xuất**: Chia suất & đóng gói, Kế hoạch sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Sổ ATTP · **Giao hàng**: Giao hàng hôm nay, Chuyến của tôi, Sổ giao hàng · **Danh mục hệ thống** · **Tài liệu & Tri thức** | +wf-task |
| OPS-DRV | uat.ops-drv | 3 / 3 | **Trang chủ**: Trang chủ · **Giao hàng**: Chuyến của tôi · **Tài liệu & Tri thức** | khớp |
| OPS-POS | uat.ops-pos | 12 / 11 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Phê duyệt · **Kinh doanh**: Khách hàng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Thực đơn & Món ăn**: Thực đơn tuần · **Giao hàng**: Sổ giao hàng · **Danh mục hệ thống** · **Tài liệu & Tri thức** | +wf-task |
| OPS-MNT | uat.ops-mnt | 7 / 6 | **Trang chủ**: Trang chủ, Giao việc · **Sản xuất**: Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Sổ ATTP · **Danh mục hệ thống** · **Tài liệu & Tri thức** | +wf-task |
| SAL-SALES | uat.sal-sales | 10 / 10 | **Trang chủ**: Trang chủ · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Bảng kê thanh toán · **Thực đơn & Món ăn**: Thực đơn tuần · **Tài liệu & Tri thức** | khớp |
| SAL-CON | uat.sal-con | 14 / 14 | **Trang chủ**: Trang chủ · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Bảng kê thanh toán · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Giao hàng**: Giao hàng hôm nay, Sổ giao hàng · **Danh mục hệ thống** · **Tài liệu & Tri thức** | khớp |
| SAL-HEAD | uat.sal-head | 17 / 17 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Phê duyệt · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Bảng kê thanh toán · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Giao hàng**: Giao hàng hôm nay, Sổ giao hàng · **Danh mục hệ thống** · **Tài liệu & Tri thức** | khớp |
| SAL-CS | uat.sal-cs | 10 / 10 | **Trang chủ**: Trang chủ · **Điều hành**: Phê duyệt · **Kinh doanh**: Khách hàng, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Giao hàng**: Sổ giao hàng · **Tài liệu & Tri thức** | khớp |
| FIN-ACC | uat.fin-acc | 23 / 22 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt · **Kinh doanh**: Khách hàng, Hợp đồng, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Chứng từ kế toán, Bảng kê thanh toán, Chốt sổ tháng · **Mua hàng**: Đơn mua hàng, Nhà cung cấp · **Quản lý Kho**: Tình trạng kho, Chứng từ kho · **Sản xuất**: Kế hoạch sản xuất, Sổ sản xuất · **Giao hàng**: Sổ giao hàng · **Nhân sự**: Chấm công · **Danh mục hệ thống** · **Tài liệu & Tri thức** | +wf-task |
| FIN-HR | uat.fin-hr | 9 / 8 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Phê duyệt · **Nhân sự**: Nhân viên, Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống** · **Tài liệu & Tri thức** | +wf-task |
| FIN-ACC+FIN-HR | uat.acc-hr | 26 / 25 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt · **Kinh doanh**: Khách hàng, Hợp đồng, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Chứng từ kế toán, Bảng kê thanh toán, Chốt sổ tháng · **Nhân sự**: Nhân viên, Phân ca, Chấm công, Nghỉ & đổi ca · **Mua hàng**: Đơn mua hàng, Nhà cung cấp · **Quản lý Kho**: Tình trạng kho, Chứng từ kho · **Sản xuất**: Kế hoạch sản xuất, Sổ sản xuất · **Giao hàng**: Sổ giao hàng · **Danh mục hệ thống** · **Tài liệu & Tri thức** | +wf-task |
| FIN-IT | uat.fin-it | 49 / 49 | **Trang chủ**: Trang chủ · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt, Trung tâm Agent · **Quản trị hệ thống**: Tài khoản, Nhóm quyền, Cấu hình menu, Nhập dữ liệu gốc (Excel), Tài liệu đính kèm, Job tự động, Nhật ký hệ thống, Dữ liệu trùng cần gộp, Tin nhắn & bot · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Chứng từ kế toán, Bảng kê thanh toán, Chốt sổ tháng · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Bếp hôm nay, Chia suất & đóng gói, Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Giao hàng**: Giao hàng hôm nay, Chuyến của tôi, Sổ giao hàng · **Nhân sự**: Nhân viên, Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống** · **Tài liệu & Tri thức** | khớp |
| QA | uat.qa | 22 / 21 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt · **Kinh doanh**: Phản ánh khách hàng · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Kế hoạch sản xuất, Sổ sản xuất · **Giao hàng**: Giao hàng hôm nay, Sổ giao hàng · **Tài liệu & Tri thức** | +wf-task |

## Bảng tài khoản

| Vai trò (nhóm) | Tài khoản | Nhân viên | Đơn vị | Số màn | Kiểm |
|---|---|---|---|---|---|
| CEO – Tổng giám đốc | `uat.ceo` | NV-00156 [UAT] Nguyễn Văn An | CEO | 82 | Đạt |
| CEO-PMO – Trợ lý TGĐ / PMO | `uat.ceo-pmo` | NV-00157 [UAT] Trần Thị Bình | CEO-PMO | 73 | Đạt |
| COO – Giám đốc vận hành | `uat.coo` | NV-00158 [UAT] Lê Văn Cường | OPS | 81 | Đạt |
| OPS-PLAN – Kế hoạch vận hành | `uat.ops-plan` | NV-00159 [UAT] Phạm Thị Dung | OPS-PLAN | 31 | Đạt |
| OPS-SCM – Mua hàng | `uat.ops-scm` | NV-00160 [UAT] Hoàng Văn Em | OPS-SCM | 26 | Đạt |
| OPS-WH – Nhân viên kho | `uat.ops-wh` | NV-00161 [UAT] Vũ Thị Giang | OPS-SCM | 22 | Đạt |
| OPS-SCM-HEAD – Trưởng mua hàng & kho | `uat.ops-scm-head` | NV-00162 [UAT] Đặng Văn Hải | OPS-SCM | 34 | Đạt |
| OPS-KIT – Bếp | `uat.ops-kit` | NV-00163 [UAT] Bùi Thị Hoa | OPS-KIT | 33 | Đạt |
| OPS-LOG – Điều phối giao hàng | `uat.ops-log` | NV-00164 [UAT] Đỗ Văn Khánh | OPS-LOG | 18 | Đạt |
| OPS-DRV – Tài xế (GH-2) | `uat.ops-drv` | NV-00292 [UAT] Tô Văn Yên | OPS-LOG | 4 | Đạt |
| OPS-POS – Điểm phát suất | `uat.ops-pos` | NV-00165 [UAT] Ngô Thị Lan | OPS-POS | 15 | Đạt |
| OPS-MNT – Bảo trì | `uat.ops-mnt` | NV-00166 [UAT] Dương Văn Minh | OPS-MNT | 7 | Đạt |
| SAL-SALES – Kinh doanh | `uat.sal-sales` | NV-00167 [UAT] Lý Thị Ngọc | SAL-SALES | 13 | Đạt |
| SAL-CON – Hợp đồng & đơn hàng | `uat.sal-con` | NV-00168 [UAT] Trịnh Văn Phúc | SAL-CON | 17 | Đạt |
| SAL-HEAD – Trưởng kinh doanh | `uat.sal-head` | NV-00169 [UAT] Mai Thị Quỳnh | SAL | 25 | Đạt |
| SAL-CS – Chăm sóc khách hàng | `uat.sal-cs` | NV-00170 [UAT] Phan Văn Sơn | SAL-CS | 14 | Đạt |
| FIN-ACC – Kế toán | `uat.fin-acc` | NV-00171 [UAT] Cao Thị Thảo | FIN-ACC | 38 | Đạt |
| FIN-HR – Nhân sự | `uat.fin-hr` | NV-00172 [UAT] Hồ Văn Tuấn | FIN-HR | 14 | Đạt |
| FIN-IT – Quản trị hệ thống | `uat.fin-it` | NV-00173 [UAT] Tạ Thị Uyên | FIN-IT | 96 | Đạt |
| QA – QA / ATTP | `uat.qa` | NV-00174 [UAT] Lương Văn Việt | QA-PROC | 30 | Đạt |
| OPS-KSTORE – Nhân viên kho bảo quản | `uat.ops-kstore` | NV-00175 [UAT] Kiều Thị Xuân | OPS-KIT | 13 | Đạt |
| Khách lẻ | `uat.khachle` (đăng nhập cổng khách lẻ bằng SĐT 0899000020) | – | – | – | Đạt |

## Tài khoản kiêm nhiệm (ROLE-MULTI-1, D-163 l)

Chỉ tài khoản (không gắn nhân viên, không quản trị). Quyền = hợp 2 nhóm; trang đầu theo **Vai trò chính**.

| Tài khoản | Nhóm | Vai trò chính | Trang đầu | Kiểm |
|---|---|---|---|---|
| `uat.kit-plan` (Bếp kiêm Kế hoạch) | Bếp + Kế hoạch vận hành | Bếp | hr-my | Đạt |
| `uat.wh-scm` (Thủ kho kiêm Thu mua) | Mua hàng + Nhân viên kho | Nhân viên kho | scm-today | Đạt |
| `uat.acc-hr` (Kế toán kiêm Nhân sự) | Kế toán + Nhân sự | Kế toán | dash-exec | Đạt |
| `uat.ceo-coo` (Giám đốc kiêm Giám đốc vận hành) | Giám đốc vận hành + Tổng giám đốc | Tổng giám đốc | dash-exec | Đạt |

Trưởng đơn vị gán khi đơn vị chưa có trưởng: DLC = uat.ceo · OPS = uat.coo · SAL = uat.sal-head · OPS-SCM = uat.ops-scm-head · FIN-ACC = uat.fin-acc · FIN-HR = uat.fin-hr · QA = uat.qa.
Ca: hôm nay → hết tuần sau – văn phòng ca HC (Hành chính 08:00–17:00, thứ 2–7), OPS-KIT / OPS-WH / OPS-LOG / QA ca bếp SANG_6H mọi ngày.

## Từng vai trò

### CEO · `uat.ceo`

- **Nhân viên:** NV-00156 [UAT] Nguyễn Văn An · đơn vị CEO · Tổng giám đốc
- **Menu thấy (16 nhóm, 82 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Quản trị hệ thống
- **Việc duyệt:** Hợp đồng · Chính sách giá · Phiếu mua · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Đề nghị mua PM-261210-0012 – cần ngày 12/12/2026 – 1 dòng – ước tính 200.000 đ
- **Luồng cần thử:** Duyệt / từ chối phiếu mua [UAT-L3PM] (Phê duyệt › Phiếu mua) · Bảng điều hành, Trung tâm Agent – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### CEO-PMO · `uat.ceo-pmo`

- **Nhân viên:** NV-00157 [UAT] Trần Thị Bình · đơn vị CEO-PMO · Trợ lý TGĐ / PMO
- **Menu thấy (16 nhóm, 73 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Quản trị hệ thống
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Xem Bảng điều hành / báo cáo (chỉ xem) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### COO · `uat.coo`

- **Nhân viên:** NV-00158 [UAT] Lê Văn Cường · đơn vị OPS · Giám đốc vận hành
- **Menu thấy (16 nhóm, 81 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Quản trị hệ thống
- **Việc duyệt:** Đơn sửa sau chốt · Công thức · Thực đơn · Đổi món · Kế hoạch SX · Điều chỉnh tồn · Phiếu mua · Kiểm kê cấp 1 · Nghỉ / đổi ca · Mở lại đối soát · Mở khóa kỳ · Xếp xe thiếu thực đơn · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Đơn nghỉ DN-261208-0001: [UAT] Bùi Thị Hoa – Việc riêng (có lương) – 13/12/2026 → 13/12/2026 (1 ngày) – bỏ 1 ca đã phân · Ngày 12/12 · 3.990 phần món · 7 món · Đề nghị mua PM-261210-0012 – cần ngày 12/12/2026 – 1 dòng – ước tính 200.000 đ
- **Luồng cần thử:** Duyệt kế hoạch SX bị giữ lại (D+3) · Duyệt từng phần / từ chối phiếu mua [UAT-L3PM] · Duyệt đơn sửa sau chốt [UAT-L1] (cùng Trưởng KD) · Duyệt / từ chối đơn nghỉ (cùng Nhân sự) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-PLAN · `uat.ops-plan`

- **Nhân viên:** NV-00159 [UAT] Phạm Thị Dung · đơn vị OPS-PLAN · Kế hoạch vận hành
- **Menu thấy (14 nhóm, 31 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Kế toán · Nhân sự · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Kế hoạch sản xuất 7 ngày, phát hành kế hoạch đã duyệt – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-SCM · `uat.ops-scm`

- **Nhân viên:** NV-00160 [UAT] Hoàng Văn Em · đơn vị OPS-SCM · Mua hàng
- **Menu thấy (12 nhóm, 26 màn):** Việc của tôi · Phê duyệt · Điều hành · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Kinh doanh · Kế toán · Bán lẻ · Nhân sự · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Lập phiếu mua, gửi NCC gộp, Excel (người lập – không tự duyệt) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-WH · `uat.ops-wh`

- **Nhân viên:** NV-00161 [UAT] Vũ Thị Giang · đơn vị OPS-SCM · Nhân viên kho
- **Menu thấy (9 nhóm, 22 màn):** Việc của tôi · Phê duyệt · Điều hành · Mua hàng · Quản lý Kho · Sản xuất · Đóng gói & Giao hàng · Danh mục hệ thống · Tài liệu & Tri thức
- **Không thấy nhóm:** Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Chất lượng & ATTP · Nhân sự · Nhật ký & Tích hợp · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** PO chờ nhận PO-261117-0022 (quá hạn) · PO chờ nhận PO-261117-0019 (quá hạn) · PO chờ nhận PO-261129-0028 (quá hạn) · PO chờ nhận PO-261205-0001 (quá hạn) · PO chờ nhận PO-261205-0003 (quá hạn) · PO chờ nhận PO-261207-0002 (quá hạn) · PO chờ nhận PO-261207-0008 (quá hạn) · PO chờ nhận PO-261207-0009 (quá hạn) … (+19)
- **Luồng cần thử:** Nhận hàng PO [UAT-L4NHAN] (đã gửi NCC) · XK-1 (D-195): Việc kho hôm nay › Xuất cho bếp – khối Bếp xin xuất thêm (Lập phiếu xuất / Không xuất), + Lập phiếu xuất (Bổ sung / Khác), Nhập kho › Xuất cho bếp…; Tình trạng kho › Xuất kho n · Xuất kho, tồn kho, lô · KHO-6 (Đầy đủ là chuẩn, D-192): Việc kho hôm nay – nhận (cả Hậu kiểm ưu tiên) → tự giao Tổ sơ chế khi Lưu, để lại rồi giao sau, nhập kho sau sơ chế (khác người cân – thử thêm uat.wh-scm), Hoàn tác 10 giây, Hủy hàng – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-SCM-HEAD · `uat.ops-scm-head`

- **Nhân viên:** NV-00162 [UAT] Đặng Văn Hải · đơn vị OPS-SCM · Trưởng mua hàng & kho
- **Menu thấy (11 nhóm, 34 màn):** Việc của tôi · Phê duyệt · Điều hành · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Danh mục hệ thống · Tài liệu & Tri thức
- **Không thấy nhóm:** Kinh doanh · Kế toán · Bán lẻ · Nhân sự · Nhật ký & Tích hợp · Quản trị hệ thống
- **Việc duyệt:** Kiểm kê cấp 1 · Xếp xe thiếu thực đơn · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Xem phiếu mua, nhận hàng / kiểm kê · KHO-3: Tình trạng kho (4 câu hỏi), cân kiểm hao hụt lệch – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-KIT · `uat.ops-kit`

- **Nhân viên:** NV-00163 [UAT] Bùi Thị Hoa · đơn vị OPS-KIT · Bếp
- **Menu thấy (13 nhóm, 33 màn):** Việc của tôi · Phê duyệt · Điều hành · Bán lẻ · Thực đơn & Món ăn · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Kinh doanh · Kế toán · Mua hàng · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Mẻ nấu, công đoạn, nhiệt độ lõi, lưu mẫu · XK-1 (D-195): Bếp hôm nay › Xin xuất thêm (vượt định mức phải ghi lý do) → xem Chờ kho / Kho đã xuất / Kho không xuất · Đơn nghỉ của mình đang chờ Nhân sự · KHO-6 (Đầy đủ là chuẩn): Việc kho hôm nay › tab Sơ chế – gõ số cân sau, tách hàng lỗi (không có Nhập kho) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-LOG · `uat.ops-log`

- **Nhân viên:** NV-00164 [UAT] Đỗ Văn Khánh · đơn vị OPS-LOG · Điều phối giao hàng
- **Menu thấy (11 nhóm, 18 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Bán lẻ · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Kế toán · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Nhân sự · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Chuyến CX-271007-XE00209-01 (2027-10-07)
- **Luồng cần thử:** Chuyến giao D+1 đang Kế hoạch – xếp xe, xuất phát – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-DRV · `uat.ops-drv`

- **Nhân viên:** NV-00292 [UAT] Tô Văn Yên · đơn vị OPS-LOG · chức vụ Lái xe · ca BEP
- **Menu thấy (4 màn):** Việc của tôi · Đóng gói & Giao hàng › Chuyến của tôi · Tài liệu & Tri thức › Kho tri thức · Hướng dẫn sử dụng
- **Luồng cần thử:** GH-2 (D-198 f): Chuyến của tôi – điểm tiếp theo, bàn giao (ảnh tùy chọn), thu khay kỳ trước. Tài khoản: FIN-IT `User/CreateForEmployee`; mật khẩu UAT + ca: `tools/uat/setup-roles.mjs --yes` (admin).

### OPS-POS · `uat.ops-pos`

- **Nhân viên:** NV-00165 [UAT] Ngô Thị Lan · đơn vị OPS-POS · Điểm phát suất
- **Menu thấy (8 nhóm, 15 màn):** Việc của tôi · Phê duyệt · Kinh doanh · Bán lẻ · Thực đơn & Món ăn · Đóng gói & Giao hàng · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Điều hành · Kế toán · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục hệ thống · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Điểm phát: nhận hàng, đối soát suất, phản ánh – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-MNT · `uat.ops-mnt`

- **Nhân viên:** NV-00166 [UAT] Dương Văn Minh · đơn vị OPS-MNT · Bảo trì
- **Menu thấy (6 nhóm, 7 màn):** Việc của tôi · Sản xuất · Chất lượng & ATTP · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Đóng gói & Giao hàng · Nhân sự · Quản trị hệ thống
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Thiết bị / bảo trì (chỉ màn được cấp) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SAL-SALES · `uat.sal-sales`

- **Nhân viên:** NV-00167 [UAT] Lý Thị Ngọc · đơn vị SAL-SALES · Kinh doanh
- **Menu thấy (8 nhóm, 13 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Thực đơn & Món ăn · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Bán lẻ · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Danh mục hệ thống · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Đơn hàng (người gửi đơn sau chốt [UAT-L1]) · Đơn khách lẻ [UAT] chờ xác nhận – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SAL-CON · `uat.sal-con`

- **Nhân viên:** NV-00168 [UAT] Trịnh Văn Phúc · đơn vị SAL-CON · Hợp đồng & đơn hàng
- **Menu thấy (8 nhóm, 17 màn):** Việc của tôi · Phê duyệt · Kinh doanh · Kế toán · Thực đơn & Món ăn · Đóng gói & Giao hàng · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Điều hành · Bán lẻ · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục hệ thống · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Hợp đồng, đơn hàng tuần – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SAL-HEAD · `uat.sal-head`

- **Nhân viên:** NV-00169 [UAT] Mai Thị Quỳnh · đơn vị SAL · Trưởng kinh doanh
- **Menu thấy (9 nhóm, 25 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Đóng gói & Giao hàng · Tài liệu & Tri thức
- **Không thấy nhóm:** Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục hệ thống · Nhật ký & Tích hợp · Quản trị hệ thống
- **Việc duyệt:** Đơn sửa sau chốt · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Duyệt đơn sửa sau chốt [UAT-L1] – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SAL-CS · `uat.sal-cs`

- **Nhân viên:** NV-00170 [UAT] Phan Văn Sơn · đơn vị SAL-CS · Chăm sóc khách hàng
- **Menu thấy (8 nhóm, 14 màn):** Việc của tôi · Phê duyệt · Kinh doanh · Bán lẻ · Thực đơn & Món ăn · Đóng gói & Giao hàng · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Điều hành · Kế toán · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục hệ thống · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** Đơn khách lẻ BL-261210-0001 chờ xác nhận
- **Luồng cần thử:** Phản ánh khách, đơn khách lẻ – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-ACC · `uat.fin-acc`

- **Nhân viên:** NV-00171 [UAT] Cao Thị Thảo · đơn vị FIN-ACC · Kế toán
- **Menu thấy (13 nhóm, 38 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Mua hàng · Quản lý Kho · Sản xuất · Đóng gói & Giao hàng · Nhân sự · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Thực đơn & Món ăn · Chất lượng & ATTP · Danh mục hệ thống · Quản trị hệ thống
- **Việc duyệt:** Kiểm kê cấp 2 · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Chứng từ kế toán, đối soát, khóa kỳ – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-HR · `uat.fin-hr`

- **Nhân viên:** NV-00172 [UAT] Hồ Văn Tuấn · đơn vị FIN-HR · Nhân sự
- **Menu thấy (7 nhóm, 14 màn):** Việc của tôi · Phê duyệt · Điều hành · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Quản trị hệ thống
- **Việc duyệt:** Nghỉ / đổi ca · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Đơn nghỉ DN-261208-0001: [UAT] Bùi Thị Hoa – Việc riêng (có lương) – 13/12/2026 → 13/12/2026 (1 ngày) – bỏ 1 ca đã phân
- **Luồng cần thử:** Duyệt đơn nghỉ của uat.ops-kit · Nhân viên, phân ca, chấm công – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-IT · `uat.fin-it`

- **Nhân viên:** NV-00173 [UAT] Tạ Thị Uyên · đơn vị FIN-IT · Quản trị hệ thống
- **Menu thấy (17 nhóm, 96 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống · Nhật ký & Tích hợp
- **Không thấy nhóm:** –
- **Việc duyệt:** Tài khoản (tạo / mở lại / đổi nhóm)
- **Chứng từ đang chờ (lúc sinh tài liệu):** Cấp tài khoản – NV-00152 Nguyễn Văn A
- **Luồng cần thử:** Duyệt yêu cầu tài khoản "[UAT] Ứng viên chờ tài khoản" · Tài khoản, nhóm quyền, cấu hình menu – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### QA · `uat.qa`

- **Nhân viên:** NV-00174 [UAT] Lương Văn Việt · đơn vị QA-PROC · QA / ATTP
- **Menu thấy (12 nhóm, 30 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Kế toán · Bán lẻ · Nhân sự · Danh mục hệ thống · Quản trị hệ thống
- **Việc duyệt:** Kiểm tra hàng nhập · Mẻ nấu (QC) · Lô nguyên liệu · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Phiếu nhận chờ kiểm tra PN-261211-0017 · Phiếu nhận chờ kiểm tra PN-261208-0008 · Phiếu nhận chờ kiểm tra PN-261129-0017
- **Luồng cần thử:** Kiểm tra hàng nhập (phiếu nhận [UAT-L4QC]) · QC mẻ, nhiệt độ, vệ sinh khay · KHO-3 (FULL): Đạt → hàng tự sang sơ chế (nếu Kho để tích), Hoàn tác kết luận – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-KSTORE · `uat.ops-kstore`

- **Nhân viên:** NV-00175 [UAT] Kiều Thị Xuân · đơn vị OPS-KIT · Nhân viên kho bảo quản
- **Menu thấy (6 nhóm, 13 màn):** Việc của tôi · Điều hành · Mua hàng · Quản lý Kho · Sản xuất · Tài liệu & Tri thức
- **Không thấy nhóm:** Phê duyệt · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Danh mục hệ thống · Nhật ký & Tích hợp · Quản trị hệ thống
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Kho bảo quản hôm nay – nhận dư, cấp cho mẻ, trả về Kho hàng sơ chế chưa động tới (KHO-3) · Hủy hàng (mục riêng) · XK-1 (D-195): Việc kho hôm nay › Lập phiếu xuất (kho bảo quản mặc định) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

## Luồng liên phòng có sẵn chứng từ chờ

| Luồng | Người gửi | Đang chờ | Nhãn |
|---|---|---|---|
| L1 đơn sau giờ chốt | uat.sal-sales | SAL-HEAD / COO (Phê duyệt › Đơn hàng) | [UAT-L1] |
| L2 kế hoạch SX bị giữ lại (D+3) | hệ thống (chốt đơn + tính kế hoạch) | COO (Phê duyệt › Kế hoạch sản xuất) | – |
| L3 phiếu mua (PM-1) | uat.ops-scm | COO · CEO (Phê duyệt › Phiếu mua) | [UAT-L3PM] |
| L4 PO đã gửi NCC · phiếu nhận | uat.ops-scm lập phiếu → uat.coo duyệt phiếu · uat.ops-wh nhận | nhân viên kho nhận · QA kiểm tra hàng nhập | [UAT-L4NHAN] · [UAT-L4QC] |
| L5 kế hoạch D+1 phát hành → chuyến | uat.coo duyệt · uat.ops-plan phát hành | OPS-LOG xếp xe / xuất phát | – |
| Đơn nghỉ | uat.ops-kit | FIN-HR / COO | [UAT] |
| Yêu cầu tài khoản | uat.fin-hr | FIN-IT | [UAT] Ứng viên chờ tài khoản |
| Đơn khách lẻ (web) | uat.khachle | bán hàng / CSKH xác nhận | [UAT] |

