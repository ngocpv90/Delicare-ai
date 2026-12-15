# Biên bản nghiệm thu XK-1 – Kho tách nhập / xuất, mọi lần xuất có phiếu (14/12/2026)

Nhánh `feat/XK-1-nhap-xuat-kho` · D-195 (mockup anh duyệt 09:20 14/12) · DB dev `AppDelicare` (localdb) · API thử http://localhost:5135 (Prep:Mode FULL, KitchenStore + Leftover bật) · FE http://localhost:4210.
Chạy bằng Chrome có giao diện (Playwright), tài khoản không phải admin: `uat.ops-kit` (bếp), `uat.ops-wh` (nhân viên kho), `uat.ops-kstore` (NV kho bảo quản), `uat.coo` (chỉ xem).
Dữ liệu tạo trong lượt thử có lý do gắn `[UAT XK-1]`.

## 1. Luồng theo vai

| # | Vai | Thao tác | Kết quả | Ảnh |
|---|---|---|---|---|
| 1 | uat.ops-kit | Bếp hôm nay › mẻ ME-261214-TRUA-03 (Cá rô phi) › **Xin xuất thêm** 1,5 kg, lý do | **Đạt** – "Đã gửi … Kho đông"; bảng *Yêu cầu xin xuất thêm của tôi* hiện **Chờ kho** | [1440](XK-1/img/flow/001-ops-kit-bep-hom-nay-nau-1440.png) · [form](XK-1/img/flow/003-ops-kit-xin-xuat-them-form-1440.png) · [390](XK-1/img/flow/004-ops-kit-xin-xuat-them-form-390.png) · [của tôi](XK-1/img/flow/005-ops-kit-xin-xuat-them-cua-toi-1440.png) |
| 2 | uat.ops-wh | Việc của tôi có thẻ **Bếp xin xuất thêm**; Việc kho hôm nay › Xuất cho bếp có khối yêu cầu | **Đạt** | [thẻ](XK-1/img/flow/006-ops-wh-viec-cua-toi-1440.png) · [khối 1440](XK-1/img/flow/007-ops-wh-xuat-cho-bep-yeu-cau-1440.png) · [390](XK-1/img/flow/008-ops-wh-xuat-cho-bep-yeu-cau-390.png) |
| 3 | uat.ops-wh | Mở từ thẻ (`?req=`) → form điền sẵn mẻ / kho / dòng, lô gợi ý → **Lưu & ghi sổ** | **Đạt** – **PX-261214-0004** Đã xuất, lô 449ED267…, sổ kho xuất 1,5 | [form](XK-1/img/flow/009-ops-wh-lap-phieu-xuat-yeu-cau-1440.png) · [390](XK-1/img/flow/010-ops-wh-lap-phieu-xuat-yeu-cau-390.png) · [sau ghi sổ](XK-1/img/flow/013-ops-wh-sau-ghi-so-1440.png) |
| 4 | uat.ops-kit → uat.ops-wh | Yêu cầu thứ 2 (PX-261214-0005) → kho **Không xuất** có lý do | **Đạt** – bếp thấy **Kho không xuất** + lý do, tin ở Việc của tôi | [không xuất](XK-1/img/flow/019-ops-wh-khong-xuat-1440.png) · [bếp 1440](XK-1/img/flow/020-ops-kit-cua-toi-sau-kho-1440.png) · [390](XK-1/img/flow/021-ops-kit-cua-toi-sau-kho-390.png) |
| 5 | uat.ops-wh | **+ Lập phiếu xuất** loại Bổ sung (mẻ) → Lưu nháp | **Đạt** – PX-261214-0006 Nháp, gợi ý lô LO-261209-TDK-23 (tính phần giữ chỗ của lệnh) | [1440](XK-1/img/flow/026-ops-wh-lap-phieu-bo-sung-1440.png) · [390](XK-1/img/flow/027-ops-wh-lap-phieu-bo-sung-390.png) |
| 6 | uat.ops-wh | Phiếu **Khác** thiếu lý do / nguyên liệu đã giữ chỗ hết | **Đạt** – bị chặn đúng ("bắt buộc lý do"; "còn 0") | [form](XK-1/img/flow/028-ops-wh-lap-phieu-khac-1440.png) |
| 7 | uat.ops-wh | Tình trạng kho › chọn dòng → **Xuất kho 1** → phiếu Khác → ghi sổ | **Đạt** – PX-261214-0007 (Gạo DEMO 0,1 Kho khô) | [chọn](XK-1/img/flow/029-ops-wh-ton-kho-chon-1440.png) · [form](XK-1/img/flow/030-ops-wh-ton-kho-xuat-khac-1440.png) · [390](XK-1/img/flow/031-ops-wh-ton-kho-xuat-khac-390.png) |
| 8 | uat.ops-kit | Xin thêm nguyên liệu ngoài công thức (Cá rô phi lê sơ chế) | **Đạt** – bắt ghi lý do vượt định mức | [1440](XK-1/img/flow/016-ops-kit-xin-xuat-them-form-b2-1440.png) · [390](XK-1/img/flow/017-ops-kit-xin-xuat-them-form-b2-390.png) |
| 9 | uat.coo | Chứng từ kho › **Nhập kho** (nguồn NCC 12 · Sau sơ chế 7 · Trả về kho 1) và **Xuất kho** (Khác 1 · Bổ sung 3 · Theo ca 16); không có nút lập phiếu | **Đạt** (đúng quyền chỉ xem) | [nhập](XK-1/img/flow/032-coo-chung-tu-nhap-kho-1440.png) · [390](XK-1/img/flow/033-coo-chung-tu-nhap-kho-390.png) · [xuất](XK-1/img/flow/034-coo-chung-tu-xuat-kho-1440.png) · [390](XK-1/img/flow/035-coo-chung-tu-xuat-kho-390.png) |
| 10 | uat.ops-kstore | Việc kho hôm nay: nhóm tab **NHẬP / XUẤT**, nút **Lập phiếu xuất** (quyền mới), kho mặc định = kho bảo quản của mình | **Đạt** | [1440](XK-1/img/flow/039-ops-kstore-kstore-xuat-cho-bep-1440.png) · [390](XK-1/img/flow/040-ops-kstore-kstore-xuat-cho-bep-390.png) · [form](XK-1/img/flow/041-ops-kstore-kstore-lap-phieu-1440.png) · [tab](XK-1/img/flow/042-ops-wh-tab-nhap-xuat-1440.png) |
| 11 | uat.ops-wh | Việc kho hôm nay › **Nhập kho**: dòng Đã nhập kho có nút **Xuất cho bếp…** → hộp điền sẵn Kho mát · Bí xanh (sơ chế) · lô LO-261214-SC-04 · 99,6 kg | **Đạt** | [1440](XK-1/img/flow/046-ops-wh-nhap-kho-xuat-cho-bep-1440.png) · [390](XK-1/img/flow/047-ops-wh-nhap-kho-xuat-cho-bep-390.png) |

Không có lỗi JS / API trong các lượt (một lượt gặp 500 lúc API thử đang khởi động lại – log API không có lỗi, chạy lại đạt).

## 2. Kiểm tra tự động

| Mục | Kết quả |
|---|---|
| Migration `20261214_01_material_issue_kind_extra.sql` | lần 1: 1 việc · lần 2: 0 việc |
| Quyền `D79_permission_matrix.sql` | DryRun=1: chỉ OPS-KSTORE × `#/scm-issue`; DryRun=0: cấp 1 dòng (1110110) · lần 2: 0 · `CHECK_menu_permission.sql` = 0 dòng lệch · `UserRole_seed.sql` 2 lần không thêm dòng |
| `dotnet test` | `IssueExtraXk1Tests` 5 + nhóm liên quan 21/21; cả bộ chạy theo 33 nhóm: **1200/1200** (chạy một lần cả bộ bị hết giờ 100 s do máy bận – main cũng vậy) |
| `full-flow.http` (mục 11b mới, Prep FULL) | **250/250** đạt |
| `responsive-audit` (390 / 820 / 1180 / 1440) | scm-today (ops-wh, ops-kstore) · prod-kitchen-today (ops-kit) · scm-docs (ops-wh, coo) · scm-inv-balance (ops-wh): **0 lượt lỗi** |
| `ng build` | đạt |
