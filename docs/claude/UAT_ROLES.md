# UAT_ROLES – bộ tài khoản UAT theo vai trò (UAT-ROLE-1, D-146)

> Sinh bởi `node tools/uat/check-roles.mjs --doc` ngày 2026-12-18 trên DB dev (dữ liệu thật của lần chạy – chạy lại để cập nhật). **Không có mật khẩu** – anh gửi riêng ngoài repo.
> Tạo / sửa bộ tài khoản: `tools/uat/setup-roles.mjs`; chứng từ chờ sẵn: `tools/uat/seed-pending.mjs` (cả hai: thử mặc định, `--yes` chạy thật, chạy lại = 0 thay đổi, tự chặn Production).

Kết quả kiểm tra: **22/22 tài khoản đạt** (đăng nhập được, không bắt đổi mật khẩu, đúng 1 nhóm – tài khoản trưởng đơn vị 2 nhóm: nhóm nhân viên + nhóm trưởng (ROLE-2, D-202), đã gắn nhân viên, không thấy yêu cầu do chính mình gửi).

## Menu thật sau ROLE-2 (quét 18/12/2026 – D-202; nguồn: thanh bên thật của tài khoản uat.* trên DB dev)

> Đối chiếu bảng `R20` của mockup docs/frontend-handoff/assets/vai-thuc-te/. Bản MENU-6 (25 vai) đã thay bằng bảng này; ảnh menu từng vai: `docs/uat-e2e/2026-12-18/ROLE-2/app-<vai>-1366.png` / `-390.png`.

| Vai | Tài khoản | Số mục (thật / mockup) | Menu (nhóm › mục) | Lệch |
|---|---|---|---|---|
| CEO – Tổng giám đốc | uat.ceo | 42 / 42 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt, Trung tâm Agent · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Chứng từ kế toán, Bảng kê thanh toán, Chốt sổ tháng · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Bếp hôm nay, Chia suất & đóng gói, Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Giao hàng**: Giao hàng hôm nay, Chuyến của tôi, Sổ giao hàng · **Nhân sự**: Nhân viên, Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức · **Quản trị hệ thống**: Tin nhắn & bot | khớp |
| CEO-PMO – Trợ lý TGĐ | uat.ceo-pmo | 40 / 40 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Chứng từ kế toán, Bảng kê thanh toán, Chốt sổ tháng · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Bếp hôm nay, Chia suất & đóng gói, Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Giao hàng**: Giao hàng hôm nay, Chuyến của tôi, Sổ giao hàng · **Nhân sự**: Nhân viên, Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| COO – Giám đốc vận hành | uat.coo | 42 / 42 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt, Trung tâm Agent · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Chứng từ kế toán, Bảng kê thanh toán, Chốt sổ tháng · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Bếp hôm nay, Chia suất & đóng gói, Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Giao hàng**: Giao hàng hôm nay, Chuyến của tôi, Sổ giao hàng · **Nhân sự**: Nhân viên, Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức · **Quản trị hệ thống**: Tin nhắn & bot | khớp |
| FIN-HR-HEAD – TP nhân sự | uat.fin-hr-head | 9 / 9 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Phê duyệt · **Nhân sự**: Nhân viên, Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| FIN-HR – Nhân sự | uat.fin-hr | 8 / 8 | **Trang chủ**: Trang chủ · **Điều hành**: Phê duyệt · **Nhân sự**: Nhân viên, Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| FIN-ACC-HEAD – Kế toán trưởng | uat.fin-acc-head | 23 / 23 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt · **Kinh doanh**: Khách hàng, Hợp đồng, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Chứng từ kế toán, Bảng kê thanh toán, Chốt sổ tháng · **Mua hàng**: Đơn mua hàng, Nhà cung cấp · **Quản lý Kho**: Tình trạng kho, Chứng từ kho · **Sản xuất**: Kế hoạch sản xuất, Sổ sản xuất · **Giao hàng**: Sổ giao hàng · **Nhân sự**: Chấm công · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| FIN-ACC – Nhân viên kế toán | uat.fin-acc | 21 / 21 | **Trang chủ**: Trang chủ · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp · **Kinh doanh**: Khách hàng, Hợp đồng, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Chứng từ kế toán, Bảng kê thanh toán, Chốt sổ tháng · **Mua hàng**: Đơn mua hàng, Nhà cung cấp · **Quản lý Kho**: Tình trạng kho, Chứng từ kho · **Sản xuất**: Kế hoạch sản xuất, Sổ sản xuất · **Giao hàng**: Sổ giao hàng · **Nhân sự**: Chấm công · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| SAL-HEAD – TP kinh doanh | uat.sal-head | 32 / 32 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Bảng kê thanh toán · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Sản xuất**: Bếp hôm nay, Kế hoạch sản xuất, Sổ sản xuất · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Giao hàng**: Giao hàng hôm nay, Sổ giao hàng · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| SAL-SALES – Nhân viên kinh doanh | uat.sal-sales | 30 / 31 | **Trang chủ**: Trang chủ · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Sản xuất**: Bếp hôm nay, Kế hoạch sản xuất, Sổ sản xuất · **Kế toán**: Bảng kê thanh toán · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Giao hàng**: Giao hàng hôm nay, Sổ giao hàng · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức | −wf-inbox (giữ KD-1.8 / D-165 n – NV kinh doanh không có Phê duyệt) |
| QA – Nhân viên QA | uat.qa | 21 / 21 | **Trang chủ**: Trang chủ · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt · **Kinh doanh**: Phản ánh khách hàng · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Kế hoạch sản xuất, Sổ sản xuất · **Giao hàng**: Giao hàng hôm nay, Sổ giao hàng · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| OPS-KIT-HEAD – Bếp trưởng | uat.ops-kit-head | 20 / 20 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Hao hụt & nhà cung cấp, Phê duyệt · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Bếp hôm nay, Chia suất & đóng gói, Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Sổ ATTP · **Nhân sự**: Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| OPS-KIT – Nhân viên bếp | uat.ops-kit | 19 / 19 | **Trang chủ**: Trang chủ · **Điều hành**: Hao hụt & nhà cung cấp, Phê duyệt · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Bếp hôm nay, Chia suất & đóng gói, Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Sổ ATTP · **Nhân sự**: Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| OPS-SCM-HEAD – Quản lý kho | uat.ops-scm-head | 21 / 21 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Sản xuất**: Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| OPS-WH – Nhân viên kho | uat.ops-wh | 15 / 15 | **Trang chủ**: Trang chủ · **Điều hành**: Hao hụt & nhà cung cấp, Phê duyệt · **Mua hàng**: Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Sổ ATTP · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| OPS-LOG – Quản lý giao vận | uat.ops-log | 18 / 18 | **Trang chủ**: Trang chủ, Giao việc · **Điều hành**: Phê duyệt · **Kinh doanh**: Khách hàng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Thực đơn & Món ăn**: Thực đơn tuần · **Sản xuất**: Chia suất & đóng gói, Kế hoạch sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Sổ ATTP · **Giao hàng**: Giao hàng hôm nay, Chuyến của tôi, Sổ giao hàng · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| OPS-DRV – Nhân viên giao vận | uat.ops-drv | 3 / 3 | **Trang chủ**: Trang chủ · **Giao hàng**: Chuyến của tôi · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| SEC-HEAD – Quản lý bảo vệ | uat.sec-head | 3 / 3 | **Trang chủ**: Trang chủ, Giao việc · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| SEC – Nhân viên bảo vệ | uat.sec | 2 / 2 | **Trang chủ**: Trang chủ · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |
| FIN-IT – Quản trị hệ thống (admin) | uat.fin-it | 49 / 49 | **Trang chủ**: Trang chủ · **Điều hành**: Bảng điều hành, Hao hụt & nhà cung cấp, Phê duyệt, Trung tâm Agent · **Quản trị hệ thống**: Tài khoản, Nhóm quyền, Cấu hình menu, Nhập dữ liệu gốc (Excel), Tài liệu đính kèm, Job tự động, Nhật ký hệ thống, Dữ liệu trùng cần gộp, Tin nhắn & bot · **Kinh doanh**: Khách hàng, Hợp đồng, Đăng ký suất tuần, Đơn hàng theo ngày, Đối soát suất ăn, Phản ánh khách hàng · **Kế toán**: Chứng từ kế toán, Bảng kê thanh toán, Chốt sổ tháng · **Thực đơn & Món ăn**: Thực đơn tuần, Món ăn · **Mua hàng**: Kế hoạch & phiếu mua, Đơn mua hàng, Nhà cung cấp, Nguyên liệu · **Quản lý Kho**: Việc kho hôm nay, Tình trạng kho, Chứng từ kho · **Sản xuất**: Bếp hôm nay, Chia suất & đóng gói, Kế hoạch sản xuất, Sổ sản xuất · **Chất lượng & ATTP**: Ghi ATTP hôm nay, Hậu kiểm QA, Sự cố nhà cung cấp, Sổ ATTP · **Giao hàng**: Giao hàng hôm nay, Chuyến của tôi, Sổ giao hàng · **Nhân sự**: Nhân viên, Phân ca, Chấm công, Nghỉ & đổi ca · **Danh mục hệ thống**: Danh mục hệ thống · **Tài liệu & Tri thức**: Tài liệu & Tri thức | khớp |

Giao việc (wf-task) nằm ở nhóm **Trang chủ** theo bố cục HOME-1 (mockup đặt ở Điều hành) – cùng mục, chỉ khác nhóm hiển thị.

## Bảng tài khoản

| Vai trò (nhóm) | Tài khoản | Nhân viên | Đơn vị | Số màn | Kiểm |
|---|---|---|---|---|---|
| CEO – Tổng giám đốc | `uat.ceo` | NV-00156 [UAT] Nguyễn Văn An | CEO | 84 | Đạt |
| CEO-PMO – Trợ lý TGĐ | `uat.ceo-pmo` | NV-00157 [UAT] Trần Thị Bình | CEO | 76 | Đạt |
| COO – Giám đốc vận hành | `uat.coo` | NV-00158 [UAT] Lê Văn Cường | CEO | 83 | Đạt |
| FIN-HR-HEAD – Nhân sự, TP nhân sự | `uat.fin-hr-head` | NV-00301 [UAT] Đinh Thị Hằng | FIN-HR | 16 | Đạt |
| FIN-HR – Nhân sự | `uat.fin-hr` | NV-00172 [UAT] Hồ Văn Tuấn | FIN-HR | 16 | Đạt |
| FIN-ACC-HEAD – Kế toán trưởng, Nhân viên kế toán | `uat.fin-acc-head` | NV-00302 [UAT] Khúc Văn Lâm | FIN-ACC | 40 | Đạt |
| FIN-ACC – Nhân viên kế toán | `uat.fin-acc` | NV-00171 [UAT] Cao Thị Thảo | FIN-ACC | 40 | Đạt |
| SAL-HEAD – TP kinh doanh | `uat.sal-head` | NV-00169 [UAT] Mai Thị Quỳnh | SAL | 55 | Đạt |
| SAL-SALES – Nhân viên kinh doanh | `uat.sal-sales` | NV-00167 [UAT] Lý Thị Ngọc | SAL | 55 | Đạt |
| QA – Nhân viên QA | `uat.qa` | NV-00174 [UAT] Lương Văn Việt | QA | 35 | Đạt |
| OPS-KIT-HEAD – Bếp trưởng, Nhân viên bếp | `uat.ops-kit-head` | NV-00303 [UAT] Văn Thị Mai | OPS-KIT | 36 | Đạt |
| OPS-KIT – Nhân viên bếp | `uat.ops-kit` | NV-00163 [UAT] Bùi Thị Hoa | OPS-KIT | 36 | Đạt |
| OPS-SCM-HEAD – Quản lý kho | `uat.ops-scm-head` | NV-00162 [UAT] Đặng Văn Hải | OPS-SCM | 40 | Đạt |
| OPS-WH – Nhân viên kho | `uat.ops-wh` | NV-00161 [UAT] Vũ Thị Giang | OPS-SCM | 31 | Đạt |
| OPS-LOG – Quản lý giao vận | `uat.ops-log` | NV-00164 [UAT] Đỗ Văn Khánh | OPS-LOG | 27 | Đạt |
| OPS-DRV – Nhân viên giao vận | `uat.ops-drv` | NV-00292 [UAT] Tô Văn Yên | OPS-LOG | 6 | Đạt |
| SEC-HEAD – Quản lý bảo vệ | `uat.sec-head` | NV-00304 [UAT] Lã Văn Phong | SEC | 5 | Đạt |
| SEC – Nhân viên bảo vệ | `uat.sec` | NV-00305 [UAT] Âu Văn Thắng | SEC | 5 | Đạt |
| FIN-IT – Quản trị hệ thống | `uat.fin-it` | NV-00173 [UAT] Tạ Thị Uyên | FIN-IT | 99 | Đạt |
| Khách lẻ | `uat.khachle` (đăng nhập cổng khách lẻ bằng SĐT 0899000020) | – | – | – | Đạt |

## Tài khoản kiêm nhiệm (ROLE-MULTI-1, D-163 l)

Chỉ tài khoản (không gắn nhân viên, không quản trị). Quyền = hợp 2 nhóm; trang đầu theo **Vai trò chính**.

| Tài khoản | Nhóm | Vai trò chính | Trang đầu | Kiểm |
|---|---|---|---|---|
| `uat.acc-hr` (Kế toán kiêm Nhân sự) | Nhân sự + Nhân viên kế toán | Nhân viên kế toán | home | Đạt |
| `uat.ceo-coo` (Giám đốc kiêm Giám đốc vận hành) | Giám đốc vận hành + Tổng giám đốc | Tổng giám đốc | home | Đạt |

Trưởng đơn vị gán khi đơn vị chưa có trưởng (cây ROLE-2): DLC / CEO = uat.ceo · SAL = uat.sal-head · OPS-SCM = uat.ops-scm-head · OPS-KIT = uat.ops-kit-head · FIN-ACC = uat.fin-acc-head · FIN-HR = uat.fin-hr-head · SEC = uat.sec-head · QA = uat.qa.
Ca: hôm nay → hết tuần sau – văn phòng ca HC (Hành chính 08:00–17:00, thứ 2–7), OPS-KIT / OPS-WH / OPS-LOG / QA ca bếp SANG_6H mọi ngày.

## Từng vai trò

### CEO · `uat.ceo`

- **Nhân viên:** NV-00156 [UAT] Nguyễn Văn An · đơn vị CEO · Tổng giám đốc
- **Menu thấy (15 nhóm, 84 màn):** Trang chủ · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** –
- **Việc duyệt:** Hợp đồng · Chính sách giá · Phiếu mua · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Đề nghị mua PM-261210-0012 – cần ngày 12/12/2026 – 1 dòng – ước tính 0 đ · Đề nghị mua PM-261212-0007 – cần ngày 17/12/2026 – 1 dòng – ước tính 0 đ · Đề nghị mua PM-261212-0022 – cần ngày 14/12/2026 – 4 dòng – ước tính 16.459.846,61 đ
- **Luồng cần thử:** Duyệt / từ chối phiếu mua [UAT-L3PM] (Phê duyệt › Phiếu mua) · Bảng điều hành, Trung tâm Agent – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### CEO-PMO · `uat.ceo-pmo`

- **Nhân viên:** NV-00157 [UAT] Trần Thị Bình · đơn vị CEO · Trợ lý TGĐ
- **Menu thấy (15 nhóm, 76 màn):** Trang chủ · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** –
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Xem Bảng điều hành / báo cáo (chỉ xem) · Giao việc toàn công ty – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### COO · `uat.coo`

- **Nhân viên:** NV-00158 [UAT] Lê Văn Cường · đơn vị CEO · Giám đốc vận hành
- **Menu thấy (15 nhóm, 83 màn):** Trang chủ · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** –
- **Việc duyệt:** Đơn sửa sau chốt · Công thức · Thực đơn · Đổi món · Kế hoạch SX · Điều chỉnh tồn · Phiếu mua · Kiểm kê cấp 1 · Nghỉ / đổi ca · Mở lại đối soát · Mở khóa kỳ · Xếp xe thiếu thực đơn · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Đề nghị mua PM-261210-0012 – cần ngày 12/12/2026 – 1 dòng – ước tính 0 đ · Đề nghị mua PM-261212-0007 – cần ngày 17/12/2026 – 1 dòng – ước tính 0 đ · Đề nghị mua PM-261212-0022 – cần ngày 14/12/2026 – 4 dòng – ước tính 16.459.846,61 đ · Công thức MON-0423-V2 – Chả rim mắm · Đổi món DM-261217-0001: [DEMO] Bò kho DEMOS4W9BOKHO → Bí ngô non xào – ngày ăn 21/12/2026 – 29 suất
- **Luồng cần thử:** Duyệt kế hoạch SX bị giữ lại (D+3) · Duyệt từng phần / từ chối phiếu mua [UAT-L3PM] · Duyệt đơn sửa sau chốt [UAT-L1] (cùng TP kinh doanh) · Duyệt / từ chối đơn nghỉ (cùng TP nhân sự) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-HR-HEAD · `uat.fin-hr-head`

- **Nhân viên:** NV-00301 [UAT] Đinh Thị Hằng · đơn vị FIN-HR · Nhân sự, TP nhân sự
- **Menu thấy (7 nhóm, 16 màn):** Trang chủ · Phê duyệt · Điều hành · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Kinh doanh · Kế toán · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Giao hàng
- **Việc duyệt:** Nghỉ / đổi ca · Lệnh agent (qua Nhân sự) · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Duyệt đơn nghỉ của uat.ops-kit · Giao việc cho phòng – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-HR · `uat.fin-hr`

- **Nhân viên:** NV-00172 [UAT] Hồ Văn Tuấn · đơn vị FIN-HR · Nhân sự
- **Menu thấy (7 nhóm, 16 màn):** Trang chủ · Phê duyệt · Điều hành · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Kinh doanh · Kế toán · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Giao hàng
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Nhân viên, phân ca, chấm công – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-ACC-HEAD · `uat.fin-acc-head`

- **Nhân viên:** NV-00302 [UAT] Khúc Văn Lâm · đơn vị FIN-ACC · Kế toán trưởng, Nhân viên kế toán
- **Menu thấy (13 nhóm, 40 màn):** Trang chủ · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Mua hàng · Quản lý Kho · Sản xuất · Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Thực đơn & Món ăn · Chất lượng & ATTP
- **Việc duyệt:** Kiểm kê cấp 2 · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Chốt sổ tháng › Khóa kỳ · Duyệt kiểm kê cấp 2 – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-ACC · `uat.fin-acc`

- **Nhân viên:** NV-00171 [UAT] Cao Thị Thảo · đơn vị FIN-ACC · Nhân viên kế toán
- **Menu thấy (12 nhóm, 40 màn):** Trang chủ · Điều hành · Kinh doanh · Kế toán · Mua hàng · Quản lý Kho · Sản xuất · Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Phê duyệt · Thực đơn & Món ăn · Chất lượng & ATTP
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Chứng từ kế toán, đối soát, Khóa kỳ chỉ xem – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SAL-HEAD · `uat.sal-head`

- **Nhân viên:** NV-00169 [UAT] Mai Thị Quỳnh · đơn vị SAL · TP kinh doanh
- **Menu thấy (14 nhóm, 55 màn):** Trang chủ · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Giao hàng · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Nhân sự
- **Việc duyệt:** Đơn sửa sau chốt · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Duyệt đơn sửa sau chốt [UAT-L1] · Mọi việc của Nhân viên kinh doanh – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SAL-SALES · `uat.sal-sales`

- **Nhân viên:** NV-00167 [UAT] Lý Thị Ngọc · đơn vị SAL · Nhân viên kinh doanh
- **Menu thấy (14 nhóm, 55 màn):** Trang chủ · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Giao hàng · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Nhân sự
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Đơn hàng (người gửi đơn sau chốt [UAT-L1]) · Hợp đồng, CSKH, đối soát suất ăn · Kế hoạch: thực đơn tuần, kế hoạch sản xuất · Mua hàng: lập phiếu mua, gửi NCC (không tự duyệt) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### QA · `uat.qa`

- **Nhân viên:** NV-00174 [UAT] Lương Văn Việt · đơn vị QA · Nhân viên QA
- **Menu thấy (12 nhóm, 35 màn):** Trang chủ · Phê duyệt · Điều hành · Kinh doanh · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Giao hàng · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Kế toán · Nhân sự · Danh mục hệ thống
- **Việc duyệt:** Kiểm tra hàng nhập · Mẻ nấu (QC) · Lô nguyên liệu · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Kiểm tra hàng nhập (phiếu nhận [UAT-L4QC]) · QC mẻ, nhiệt độ, vệ sinh khay – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-KIT-HEAD · `uat.ops-kit-head`

- **Nhân viên:** NV-00303 [UAT] Văn Thị Mai · đơn vị OPS-KIT · Bếp trưởng, Nhân viên bếp
- **Menu thấy (11 nhóm, 36 màn):** Trang chủ · Phê duyệt · Điều hành · Thực đơn & Món ăn · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Kinh doanh · Kế toán · Mua hàng · Giao hàng
- **Việc duyệt:** Công thức cấp 1 · Lệnh agent (qua Nhân viên bếp) · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Duyệt công thức cấp 1 (lập công thức chính mình → bỏ qua cấp 1, chuyển COO – D-202 j) · Món ăn, Định mức bao bì, Dây chuyền & trạm bếp, bảo trì thiết bị · Giao việc cho tổ bếp – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-KIT · `uat.ops-kit`

- **Nhân viên:** NV-00163 [UAT] Bùi Thị Hoa · đơn vị OPS-KIT · Nhân viên bếp
- **Menu thấy (11 nhóm, 36 màn):** Trang chủ · Phê duyệt · Điều hành · Thực đơn & Món ăn · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Kinh doanh · Kế toán · Mua hàng · Giao hàng
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Bếp hôm nay, mẻ nấu, công đoạn, nhiệt độ lõi, lưu mẫu · XK-1 (D-195): Bếp hôm nay › Xin xuất thêm · Đơn nghỉ của mình đang chờ TP nhân sự – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-SCM-HEAD · `uat.ops-scm-head`

- **Nhân viên:** NV-00162 [UAT] Đặng Văn Hải · đơn vị OPS-SCM · Quản lý kho
- **Menu thấy (11 nhóm, 40 màn):** Trang chủ · Phê duyệt · Điều hành · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Kinh doanh · Kế toán · Giao hàng · Nhân sự
- **Việc duyệt:** Kiểm kê cấp 1 · Xếp xe thiếu thực đơn · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Việc kho hôm nay, Tình trạng kho, duyệt kiểm kê cấp 1, thiếu hàng lên xe · Kế hoạch & phiếu mua, NCC chỉ xem (mua hàng sang Nhân viên kinh doanh – D-202 e) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-WH · `uat.ops-wh`

- **Nhân viên:** NV-00161 [UAT] Vũ Thị Giang · đơn vị OPS-SCM · Nhân viên kho
- **Menu thấy (10 nhóm, 31 màn):** Trang chủ · Phê duyệt · Điều hành · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Kinh doanh · Kế toán · Thực đơn & Món ăn · Giao hàng · Nhân sự
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** PO chờ nhận PO-261129-0028 (quá hạn) · PO chờ nhận PO-261205-0001 (quá hạn) · PO chờ nhận PO-261205-0003 (quá hạn) · PO chờ nhận PO-261207-0008 (quá hạn) · PO chờ nhận PO-261207-0009 (quá hạn) · PO chờ nhận PO-261210-0026 (quá hạn) · PO chờ nhận PO-261209-0040 (quá hạn) · PO chờ nhận PO-261209-0043 (quá hạn) … (+16)
- **Luồng cần thử:** Nhận hàng PO [UAT-L4NHAN] (đã gửi NCC) · XK-1 (D-195): Việc kho hôm nay › Xuất cho bếp – khối Bếp xin xuất thêm (Lập phiếu xuất / Không xuất) · Xuất kho, tồn kho, lô · Kho bảo quản hôm nay – nhận dư, cấp cho mẻ (gộp từ Nhân viên kho bảo quản – ROLE-2) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-LOG · `uat.ops-log`

- **Nhân viên:** NV-00164 [UAT] Đỗ Văn Khánh · đơn vị OPS-LOG · Quản lý giao vận
- **Menu thấy (11 nhóm, 27 màn):** Trang chủ · Phê duyệt · Điều hành · Kinh doanh · Thực đơn & Món ăn · Sản xuất · Chất lượng & ATTP · Giao hàng · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Kế toán · Mua hàng · Quản lý Kho · Nhân sự
- **Việc duyệt:** Xếp xe thiếu thực đơn · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Chuyến CX-261218-XE00111-08 (2026-12-18) · Chuyến CX-261218-XE00111-07 (2026-12-18) · Chuyến CX-261218-XE00111-06 (2026-12-18) · Chuyến CX-261218-XE00111-05 (2026-12-18) · Chuyến CX-280702-XE00256-01 (2028-07-02) · Chuyến CX-280618-XE00243-01 (2028-06-18)
- **Luồng cần thử:** Chuyến giao D+1 đang Kế hoạch – xếp xe, xuất phát · Điểm phát (gộp từ Điểm phát suất – ROLE-2), đối soát chỉ xem – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-DRV · `uat.ops-drv`

- **Nhân viên:** NV-00292 [UAT] Tô Văn Yên · đơn vị OPS-LOG · Nhân viên giao vận
- **Menu thấy (4 nhóm, 6 màn):** Trang chủ · Giao hàng · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Phê duyệt · Điều hành · Kinh doanh · Kế toán · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục hệ thống
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** GH-2 (D-198 f): Chuyến của tôi – điểm tiếp theo, bàn giao (ảnh tùy chọn), thu khay kỳ trước – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SEC-HEAD · `uat.sec-head`

- **Nhân viên:** NV-00304 [UAT] Lã Văn Phong · đơn vị SEC · Quản lý bảo vệ
- **Menu thấy (3 nhóm, 5 màn):** Trang chủ · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Phê duyệt · Điều hành · Kinh doanh · Kế toán · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Giao hàng · Nhân sự · Danh mục hệ thống
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Trang chủ: công, nghỉ, việc được giao; Giao việc cho đội bảo vệ · Kho tri thức – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SEC · `uat.sec`

- **Nhân viên:** NV-00305 [UAT] Âu Văn Thắng · đơn vị SEC · Nhân viên bảo vệ
- **Menu thấy (3 nhóm, 5 màn):** Trang chủ · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** Phê duyệt · Điều hành · Kinh doanh · Kế toán · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Giao hàng · Nhân sự · Danh mục hệ thống
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Trang chủ: công, nghỉ, việc được giao · Kho tri thức – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-IT · `uat.fin-it`

- **Nhân viên:** NV-00173 [UAT] Tạ Thị Uyên · đơn vị FIN-IT · Quản trị hệ thống
- **Menu thấy (15 nhóm, 99 màn):** Trang chủ · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Thực đơn & Món ăn · Mua hàng · Quản lý Kho · Sản xuất · Chất lượng & ATTP · Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống
- **Không thấy nhóm:** –
- **Việc duyệt:** Tài khoản (tạo / mở lại / đổi nhóm)
- **Chứng từ đang chờ (lúc sinh tài liệu):** Cấp tài khoản – NV-00152 Nguyễn Văn A · Đổi nhóm quyền – NV-00292 [UAT] Tô Văn Yên
- **Luồng cần thử:** Duyệt yêu cầu tài khoản "[UAT] Ứng viên chờ tài khoản" · Tài khoản, nhóm quyền (khối Bảo vệ / Hệ thống; nhóm ngừng ẩn), cấu hình menu – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

## Luồng liên phòng có sẵn chứng từ chờ

| Luồng | Người gửi | Đang chờ | Nhãn |
|---|---|---|---|
| L1 đơn sau giờ chốt | uat.sal-sales | SAL-HEAD / COO (Phê duyệt › Đơn hàng) | [UAT-L1] |
| L2 kế hoạch SX bị giữ lại (D+3) | hệ thống (chốt đơn + tính kế hoạch) | COO (Phê duyệt › Kế hoạch sản xuất) | – |
| L3 phiếu mua (PM-1) | uat.sal-sales (NV kinh doanh – mua hàng, ROLE-2) | COO · CEO (Phê duyệt › Phiếu mua) | [UAT-L3PM] |
| L4 PO đã gửi NCC · phiếu nhận | uat.sal-sales lập phiếu → uat.coo duyệt phiếu · uat.ops-wh nhận | nhân viên kho nhận · QA kiểm tra hàng nhập | [UAT-L4NHAN] · [UAT-L4QC] |
| L5 kế hoạch D+1 phát hành → chuyến | uat.coo duyệt · uat.sal-sales phát hành | OPS-LOG xếp xe / xuất phát | – |
| Đơn nghỉ | uat.ops-kit | FIN-HR-HEAD / COO | [UAT] |
| Yêu cầu tài khoản | uat.fin-hr | FIN-IT | [UAT] Ứng viên chờ tài khoản |
| Đơn khách lẻ (web) | uat.khachle | bán hàng / CSKH xác nhận | [UAT] |

