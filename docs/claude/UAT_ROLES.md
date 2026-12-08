# UAT_ROLES – bộ tài khoản UAT theo vai trò (UAT-ROLE-1, D-146)

> Sinh bởi `node tools/uat/check-roles.mjs --doc` ngày 2026-11-29 trên DB dev (dữ liệu thật của lần chạy – chạy lại để cập nhật). **Không có mật khẩu** – anh gửi riêng ngoài repo.
> Tạo / sửa bộ tài khoản: `tools/uat/setup-roles.mjs`; chứng từ chờ sẵn: `tools/uat/seed-pending.mjs` (cả hai: thử mặc định, `--yes` chạy thật, chạy lại = 0 thay đổi, tự chặn Production).

Kết quả kiểm tra: **20/20 tài khoản đạt** (đăng nhập được, không bắt đổi mật khẩu, đúng 1 nhóm, đã gắn nhân viên, không thấy yêu cầu do chính mình gửi).

## Bảng tài khoản

| Vai trò (nhóm) | Tài khoản | Nhân viên | Đơn vị | Số màn | Kiểm |
|---|---|---|---|---|---|
| CEO – Tổng giám đốc | `uat.ceo` | NV-00156 [UAT] Nguyễn Văn An | CEO | 74 | Đạt |
| CEO-PMO – Trợ lý TGĐ / PMO | `uat.ceo-pmo` | NV-00157 [UAT] Trần Thị Bình | CEO-PMO | 66 | Đạt |
| COO – Giám đốc vận hành | `uat.coo` | NV-00158 [UAT] Lê Văn Cường | OPS | 73 | Đạt |
| OPS-PLAN – Kế hoạch vận hành | `uat.ops-plan` | NV-00159 [UAT] Phạm Thị Dung | OPS-PLAN | 32 | Đạt |
| OPS-SCM – Mua hàng | `uat.ops-scm` | NV-00160 [UAT] Hoàng Văn Em | OPS-SCM | 23 | Đạt |
| OPS-WH – Nhân viên kho | `uat.ops-wh` | NV-00161 [UAT] Vũ Thị Giang | OPS-SCM | 16 | Đạt |
| OPS-SCM-HEAD – Trưởng mua hàng & kho | `uat.ops-scm-head` | NV-00162 [UAT] Đặng Văn Hải | OPS-SCM | 26 | Đạt |
| OPS-KIT – Bếp | `uat.ops-kit` | NV-00163 [UAT] Bùi Thị Hoa | OPS-KIT | 28 | Đạt |
| OPS-LOG – Điều phối giao hàng | `uat.ops-log` | NV-00164 [UAT] Đỗ Văn Khánh | OPS-LOG | 18 | Đạt |
| OPS-POS – Điểm phát suất | `uat.ops-pos` | NV-00165 [UAT] Ngô Thị Lan | OPS-POS | 15 | Đạt |
| OPS-MNT – Bảo trì | `uat.ops-mnt` | NV-00166 [UAT] Dương Văn Minh | OPS-MNT | 7 | Đạt |
| SAL-SALES – Kinh doanh | `uat.sal-sales` | NV-00167 [UAT] Lý Thị Ngọc | SAL-SALES | 21 | Đạt |
| SAL-CON – Hợp đồng & đơn hàng | `uat.sal-con` | NV-00168 [UAT] Trịnh Văn Phúc | SAL-CON | 18 | Đạt |
| SAL-HEAD – Trưởng kinh doanh | `uat.sal-head` | NV-00169 [UAT] Mai Thị Quỳnh | SAL | 25 | Đạt |
| SAL-CS – Chăm sóc khách hàng | `uat.sal-cs` | NV-00170 [UAT] Phan Văn Sơn | SAL-CS | 13 | Đạt |
| FIN-ACC – Kế toán | `uat.fin-acc` | NV-00171 [UAT] Cao Thị Thảo | FIN-ACC | 35 | Đạt |
| FIN-HR – Nhân sự | `uat.fin-hr` | NV-00172 [UAT] Hồ Văn Tuấn | FIN-HR | 14 | Đạt |
| FIN-IT – Quản trị hệ thống | `uat.fin-it` | NV-00173 [UAT] Tạ Thị Uyên | FIN-IT | 89 | Đạt |
| QA – QA / ATTP | `uat.qa` | NV-00174 [UAT] Lương Văn Việt | QA-PROC | 26 | Đạt |
| Khách lẻ | `uat.khachle` (đăng nhập cổng khách lẻ bằng SĐT 0899000020) | – | – | – | Đạt |

Trưởng đơn vị gán khi đơn vị chưa có trưởng: DLC = uat.ceo · OPS = uat.coo · SAL = uat.sal-head · OPS-SCM = uat.ops-scm-head · FIN-ACC = uat.fin-acc · FIN-HR = uat.fin-hr · QA = uat.qa.
Ca: hôm nay → hết tuần sau – văn phòng ca HC (Hành chính 08:00–17:00, thứ 2–7), OPS-KIT / OPS-WH / OPS-LOG / QA ca bếp SANG_6H mọi ngày.

## Từng vai trò

### CEO · `uat.ceo`

- **Nhân viên:** NV-00156 [UAT] Nguyễn Văn An · đơn vị CEO · Tổng giám đốc
- **Menu thấy (16 nhóm, 74 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Quản trị hệ thống
- **Việc duyệt:** Hợp đồng · Chính sách giá · PO ≥ 50 triệu (Giám đốc) · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** PO PO-261129-0019 – HỘ KINH DOANH NGUYỄN THU QUYÊN – 60,000,650 đ (≥ 50,000,000 đ: Giám đốc duyệt – D-11)
- **Luồng cần thử:** Duyệt PO ≥ 50 tr [UAT-L3POGD] (Phê duyệt › Đơn mua – Giám đốc) · Bảng điều hành, Trung tâm Agent – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### CEO-PMO · `uat.ceo-pmo`

- **Nhân viên:** NV-00157 [UAT] Trần Thị Bình · đơn vị CEO-PMO · Trợ lý TGĐ / PMO
- **Menu thấy (16 nhóm, 66 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Quản trị hệ thống
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Xem Bảng điều hành / báo cáo (chỉ xem) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### COO · `uat.coo`

- **Nhân viên:** NV-00158 [UAT] Lê Văn Cường · đơn vị OPS · Giám đốc vận hành
- **Menu thấy (16 nhóm, 73 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Quản trị hệ thống
- **Việc duyệt:** Đơn sửa sau chốt · Công thức · Thực đơn · Đổi món · Kế hoạch SX · Điều chỉnh tồn · PO < 50 triệu · Đề nghị mua cấp 2 · Kiểm kê cấp 1 · Nghỉ / đổi ca · Mở lại đối soát · Mở khóa kỳ · Xếp xe thiếu thực đơn · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Đề nghị mua MH-261124-0009 – cần ngày 27/11/2026 – 1 dòng – ước tính 0 đ · Đổi món DM-261124-0001: Bò hầm cà rốt khoai tây → Cá bạc má kho tiêu – ngày ăn 02/12/2026 – 5500 suất · Đổi món DM-261124-0002: Canh bắp cải → Canh bắp cải cà chua – ngày ăn 30/11/2026 – 4500 suất – đơn DH-261122-0001 · Đổi món DM-261124-0003: Bánh cuốn thịt mộc nhĩ → Mỳ xào thịt – ngày ăn 01/12/2026 – 1500 suất · Đề nghị mua MH-261129-0013 – cần ngày 30/11/2026 – 25 dòng – ước tính 235,678,687.25 đ · Đơn nghỉ DN-261129-0001: [UAT] Bùi Thị Hoa – Việc riêng (có lương) – 04/12/2026 → 04/12/2026 (1 ngày) – bỏ 1 ca đã phân · PO PO-261129-0017 – HỘ KINH DOANH NGUYỄN THU QUYÊN – 19,999,650 đ · Thêm đơn sau giờ chốt DH-261129-0009 – CÔNG TY SGC – Cơ điện – ngày ăn 29/11/2026 … (+1)
- **Luồng cần thử:** Duyệt kế hoạch SX bị giữ lại (D+3) · Duyệt PO < 50 tr [UAT-L3PO] · Duyệt đơn sửa sau chốt [UAT-L1] (cùng Trưởng KD) · Duyệt / từ chối đơn nghỉ (cùng Nhân sự) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-PLAN · `uat.ops-plan`

- **Nhân viên:** NV-00159 [UAT] Phạm Thị Dung · đơn vị OPS-PLAN · Kế hoạch vận hành
- **Menu thấy (14 nhóm, 32 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Kế toán · Nhân sự · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Kế hoạch sản xuất 7 ngày, phát hành kế hoạch đã duyệt – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-SCM · `uat.ops-scm`

- **Nhân viên:** NV-00160 [UAT] Hoàng Văn Em · đơn vị OPS-SCM · Mua hàng
- **Menu thấy (12 nhóm, 23 màn):** Việc của tôi · Phê duyệt · Điều hành · Thực đơn & Món ăn · Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Kinh doanh · Kế toán · Bán lẻ · Nhân sự · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Lập đề nghị mua / PO (người gửi – không tự duyệt) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-WH · `uat.ops-wh`

- **Nhân viên:** NV-00161 [UAT] Vũ Thị Giang · đơn vị OPS-SCM · Nhân viên kho
- **Menu thấy (9 nhóm, 16 màn):** Việc của tôi · Phê duyệt · Điều hành · Mua hàng · Kho · Sản xuất · Đóng gói & Giao hàng · Danh mục hệ thống · Tài liệu & Tri thức
- **Không thấy nhóm:** Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Chất lượng & ATTP · Nhân sự · Nhật ký & Tích hợp · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** PO chờ nhận PO-261117-0016 (quá hạn) · PO chờ nhận PO-261117-0022 (quá hạn) · PO chờ nhận PO-261117-0019 (quá hạn) · PO chờ nhận PO-261117-0025 (quá hạn) · PO chờ nhận PO-261117-0037 (quá hạn) · PO chờ nhận PO-261129-0018 (quá hạn)
- **Luồng cần thử:** Nhận hàng PO [UAT-L4NHAN] (đã gửi NCC) · Xuất kho sản xuất, tồn kho, lô – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-SCM-HEAD · `uat.ops-scm-head`

- **Nhân viên:** NV-00162 [UAT] Đặng Văn Hải · đơn vị OPS-SCM · Trưởng mua hàng & kho
- **Menu thấy (11 nhóm, 26 màn):** Việc của tôi · Phê duyệt · Điều hành · Thực đơn & Món ăn · Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Danh mục hệ thống · Tài liệu & Tri thức
- **Không thấy nhóm:** Kinh doanh · Kế toán · Bán lẻ · Nhân sự · Nhật ký & Tích hợp · Quản trị hệ thống
- **Việc duyệt:** Đề nghị mua cấp 1 · Kiểm kê cấp 1 · Xếp xe thiếu thực đơn · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Đề nghị mua MH-261124-0008 – cần ngày 27/11/2026 – 1 dòng – ước tính 0 đ · Đề nghị mua MH-261129-0018 – cần ngày 02/12/2026 – 1 dòng – ước tính 8,500 đ
- **Luồng cần thử:** Duyệt đề nghị mua cấp 1 [UAT-L3PR] – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-KIT · `uat.ops-kit`

- **Nhân viên:** NV-00163 [UAT] Bùi Thị Hoa · đơn vị OPS-KIT · Bếp
- **Menu thấy (13 nhóm, 28 màn):** Việc của tôi · Phê duyệt · Điều hành · Bán lẻ · Thực đơn & Món ăn · Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Kinh doanh · Kế toán · Mua hàng · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Mẻ nấu, công đoạn, nhiệt độ lõi, lưu mẫu · Đơn nghỉ của mình đang chờ Nhân sự – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-LOG · `uat.ops-log`

- **Nhân viên:** NV-00164 [UAT] Đỗ Văn Khánh · đơn vị OPS-LOG · Điều phối giao hàng
- **Menu thấy (11 nhóm, 18 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Bán lẻ · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Kế toán · Thực đơn & Món ăn · Mua hàng · Kho · Nhân sự · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Chuyến CX-261130-XE00111-01 (2026-11-30)
- **Luồng cần thử:** Chuyến giao D+1 đang Kế hoạch – xếp xe, xuất phát – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-POS · `uat.ops-pos`

- **Nhân viên:** NV-00165 [UAT] Ngô Thị Lan · đơn vị OPS-POS · Điểm phát suất
- **Menu thấy (8 nhóm, 15 màn):** Việc của tôi · Phê duyệt · Kinh doanh · Bán lẻ · Thực đơn & Món ăn · Đóng gói & Giao hàng · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Điều hành · Kế toán · Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục hệ thống · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Điểm phát: nhận hàng, đối soát suất, phản ánh – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-MNT · `uat.ops-mnt`

- **Nhân viên:** NV-00166 [UAT] Dương Văn Minh · đơn vị OPS-MNT · Bảo trì
- **Menu thấy (6 nhóm, 7 màn):** Việc của tôi · Sản xuất · Chất lượng & ATTP · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Kho · Đóng gói & Giao hàng · Nhân sự · Quản trị hệ thống
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Thiết bị / bảo trì (chỉ màn được cấp) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SAL-SALES · `uat.sal-sales`

- **Nhân viên:** NV-00167 [UAT] Lý Thị Ngọc · đơn vị SAL-SALES · Kinh doanh
- **Menu thấy (10 nhóm, 21 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Đóng gói & Giao hàng · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục hệ thống · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** Đơn khách lẻ BL-261129-0001 chờ xác nhận
- **Luồng cần thử:** Đơn hàng (người gửi đơn sau chốt [UAT-L1]) · Đơn khách lẻ [UAT] chờ xác nhận – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SAL-CON · `uat.sal-con`

- **Nhân viên:** NV-00168 [UAT] Trịnh Văn Phúc · đơn vị SAL-CON · Hợp đồng & đơn hàng
- **Menu thấy (8 nhóm, 18 màn):** Việc của tôi · Phê duyệt · Kinh doanh · Kế toán · Thực đơn & Món ăn · Đóng gói & Giao hàng · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Điều hành · Bán lẻ · Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục hệ thống · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Hợp đồng, đơn hàng tuần – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SAL-HEAD · `uat.sal-head`

- **Nhân viên:** NV-00169 [UAT] Mai Thị Quỳnh · đơn vị SAL · Trưởng kinh doanh
- **Menu thấy (9 nhóm, 25 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Đóng gói & Giao hàng · Tài liệu & Tri thức
- **Không thấy nhóm:** Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục hệ thống · Nhật ký & Tích hợp · Quản trị hệ thống
- **Việc duyệt:** Đơn sửa sau chốt · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Thêm đơn sau giờ chốt DH-261129-0009 – CÔNG TY SGC – Cơ điện – ngày ăn 29/11/2026
- **Luồng cần thử:** Duyệt đơn sửa sau chốt [UAT-L1] – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SAL-CS · `uat.sal-cs`

- **Nhân viên:** NV-00170 [UAT] Phan Văn Sơn · đơn vị SAL-CS · Chăm sóc khách hàng
- **Menu thấy (8 nhóm, 13 màn):** Việc của tôi · Phê duyệt · Kinh doanh · Bán lẻ · Thực đơn & Món ăn · Đóng gói & Giao hàng · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Điều hành · Kế toán · Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục hệ thống · Quản trị hệ thống
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** Đơn khách lẻ BL-261129-0001 chờ xác nhận
- **Luồng cần thử:** Phản ánh khách, đơn khách lẻ – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-ACC · `uat.fin-acc`

- **Nhân viên:** NV-00171 [UAT] Cao Thị Thảo · đơn vị FIN-ACC · Kế toán
- **Menu thấy (13 nhóm, 35 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Mua hàng · Kho · Sản xuất · Đóng gói & Giao hàng · Nhân sự · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Thực đơn & Món ăn · Chất lượng & ATTP · Danh mục hệ thống · Quản trị hệ thống
- **Việc duyệt:** Kiểm kê cấp 2 · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Chứng từ kế toán, đối soát, khóa kỳ – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-HR · `uat.fin-hr`

- **Nhân viên:** NV-00172 [UAT] Hồ Văn Tuấn · đơn vị FIN-HR · Nhân sự
- **Menu thấy (7 nhóm, 14 màn):** Việc của tôi · Phê duyệt · Điều hành · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Quản trị hệ thống
- **Việc duyệt:** Nghỉ / đổi ca · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Đơn nghỉ DN-261129-0001: [UAT] Bùi Thị Hoa – Việc riêng (có lương) – 04/12/2026 → 04/12/2026 (1 ngày) – bỏ 1 ca đã phân
- **Luồng cần thử:** Duyệt đơn nghỉ của uat.ops-kit · Nhân viên, phân ca, chấm công – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-IT · `uat.fin-it`

- **Nhân viên:** NV-00173 [UAT] Tạ Thị Uyên · đơn vị FIN-IT · Quản trị hệ thống
- **Menu thấy (17 nhóm, 89 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Kế toán · Bán lẻ · Thực đơn & Món ăn · Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Danh mục hệ thống · Tài liệu & Tri thức · Quản trị hệ thống · Nhật ký & Tích hợp
- **Không thấy nhóm:** –
- **Việc duyệt:** Tài khoản (tạo / mở lại / đổi nhóm)
- **Chứng từ đang chờ (lúc sinh tài liệu):** Cấp tài khoản – NV-00017 [DEMO] Nguyễn Văn Bếp DEMOSTEF4-NV1 · Cấp tài khoản – NV-00152 Nguyễn Văn A · Cấp tài khoản – NV-00175 [UAT] Ứng viên chờ tài khoản
- **Luồng cần thử:** Duyệt yêu cầu tài khoản "[UAT] Ứng viên chờ tài khoản" · Tài khoản, nhóm quyền, cấu hình menu – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### QA · `uat.qa`

- **Nhân viên:** NV-00174 [UAT] Lương Văn Việt · đơn vị QA-PROC · QA / ATTP
- **Menu thấy (12 nhóm, 26 màn):** Việc của tôi · Phê duyệt · Điều hành · Kinh doanh · Thực đơn & Món ăn · Mua hàng · Kho · Sản xuất · Chất lượng & ATTP · Đóng gói & Giao hàng · Tài liệu & Tri thức · Nhật ký & Tích hợp
- **Không thấy nhóm:** Kế toán · Bán lẻ · Nhân sự · Danh mục hệ thống · Quản trị hệ thống
- **Việc duyệt:** Kiểm tra hàng nhập · Mẻ nấu (QC) · Lô nguyên liệu · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Phiếu nhận chờ kiểm tra PN-261129-0017
- **Luồng cần thử:** Kiểm tra hàng nhập (phiếu nhận [UAT-L4QC]) · QC mẻ, nhiệt độ, vệ sinh khay – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

## Luồng liên phòng có sẵn chứng từ chờ

| Luồng | Người gửi | Đang chờ | Nhãn |
|---|---|---|---|
| L1 đơn sau giờ chốt | uat.sal-sales | SAL-HEAD / COO (Phê duyệt › Đơn hàng) | [UAT-L1] |
| L2 kế hoạch SX bị giữ lại (D+3) | hệ thống (chốt đơn + tính kế hoạch) | COO (Phê duyệt › Kế hoạch sản xuất) | – |
| L3 đề nghị mua · PO < 50 tr · PO ≥ 50 tr | uat.ops-scm | OPS-SCM-HEAD · COO · CEO | [UAT-L3PR] · [UAT-L3PO] · [UAT-L3POGD] |
| L4 PO đã gửi NCC · phiếu nhận | uat.ops-scm → uat.coo duyệt · uat.ops-wh nhận | nhân viên kho nhận · QA kiểm tra hàng nhập | [UAT-L4NHAN] · [UAT-L4QC] |
| L5 kế hoạch D+1 phát hành → chuyến | uat.coo duyệt · uat.ops-plan phát hành | OPS-LOG xếp xe / xuất phát | – |
| Đơn nghỉ | uat.ops-kit | FIN-HR / COO | [UAT] |
| Yêu cầu tài khoản | uat.fin-hr | FIN-IT | [UAT] Ứng viên chờ tài khoản |
| Đơn khách lẻ (web) | uat.khachle | bán hàng / CSKH xác nhận | [UAT] |

