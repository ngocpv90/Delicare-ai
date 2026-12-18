# MENU-6 – Gom menu theo vai (D-201) · biên bản kiểm tra 18/12/2026

Nhánh `feat/MENU-6-gom-menu` · DB dev `AppDelicare` (localdb) · API `:5196` + FE `ng serve :4206` · tài khoản `uat.*` (mật khẩu không ghi ở đây).
Mockup đối chiếu: `docs/frontend-handoff/assets/gom-menu/index.html` bản 2 (tab "Tổng hợp 25 vai").

## 1. Số mục menu từng vai (thanh bên thật, quét CDP, 1366)

| Vai | Tài khoản | Thật | Mockup | Lệch | Giải thích |
|---|---|---|---|---|---|
| CEO | uat.ceo | 42 | 42 | – | |
| CEO-PMO | uat.ceo-pmo | 39 | 40 | −Giao việc | HOME-1: Giao việc chỉ hiện khi có quyền **Thêm** `wf-task`; CEO-PMO chỉ có Xem |
| COO | uat.coo | 42 | 42 | – | |
| CEO kiêm COO | uat.ceo-coo | 42 | 42 | – | |
| OPS-PLAN | uat.ops-plan | 22 | 21 | +Giao việc | HOME-1 (anh duyệt 12 nhóm có Thêm `wf-task`) |
| OPS-SCM | uat.ops-scm | 18 | 18 | – | |
| OPS-WH | uat.ops-wh | 14 | 14 | – | |
| OPS-KSTORE | uat.ops-kstore | 9 | 9 | – | |
| OPS-SCM-HEAD | uat.ops-scm-head | 20 | 20 | – | |
| OPS-SCM + OPS-WH | uat.wh-scm | 19 | 19 | – | |
| OPS-KIT | uat.ops-kit | 20 | 20 | – | MENU-6.4: bỏ Xem `log-execution` (anh duyệt 18/12) |
| OPS-KIT + OPS-PLAN | uat.kit-plan | 28 | 28 | – | như trên |
| OPS-LOG | uat.ops-log | 14 | 13 | +Giao việc | HOME-1 |
| OPS-DRV | uat.ops-drv | 3 | 3 | – | |
| OPS-POS | uat.ops-pos | 12 | 11 | +Giao việc | HOME-1 |
| OPS-MNT | uat.ops-mnt | 7 | 6 | +Giao việc | HOME-1 |
| SAL-SALES | uat.sal-sales | 10 | 10 | – | |
| SAL-CON | uat.sal-con | 14 | 14 | – | |
| SAL-HEAD | uat.sal-head | 17 | 17 | – | |
| SAL-CS | uat.sal-cs | 10 | 10 | – | |
| FIN-ACC | uat.fin-acc | 23 | 22 | +Giao việc | HOME-1 |
| FIN-HR | uat.fin-hr | 9 | 8 | +Giao việc | HOME-1 |
| FIN-ACC + FIN-HR | uat.acc-hr | 26 | 25 | +Giao việc | HOME-1 |
| FIN-IT | uat.fin-it | 49 | 49 | – | |
| QA | uat.qa | 22 | 21 | +Giao việc | HOME-1 |

- 25/25 vai: **cùng tập mục** với mockup, chỉ lệch Giao việc theo HOME-1.0 (AC cho phép "± HOME-1.0"). 0 lỗi JS.
- Vị trí: Giao việc nằm ở nhóm **Trang chủ** (HOME-1.4, D-200 a), mockup vẽ ở Điều hành. Nhóm "Danh mục" một số vai đứng cuối (thứ tự nhóm theo vai của MENU-5) – mockup đặt ngay sau nhóm chính. Không đổi.
- Ảnh menu thật cạnh mockup, 1366 + 390, mọi vai: `docs/frontend-handoff/assets/menu-6/app-<vai>-<cỡ>.png` / `mock-<vai>-<cỡ>.png` (100 ảnh).

## 2. Kịch bản theo vai (luồng bị chạm) – ảnh `MENU-6/<tài khoản>-<màn>.png`

| # | Vai | Bước | Kỳ vọng | Thực tế | KQ |
|---|---|---|---|---|---|
| 1 | uat.ops-kit | Mở Chia suất & đóng gói | ở nhóm Sản xuất | Trang chủ › Sản xuất › Chia suất & đóng gói | Đạt |
| 2 | uat.ops-kit | Sổ sản xuất › Chia suất | tab cuối "Chia suất" | Mẻ · Sản lượng · Hao hụt suất · Lệnh SX · Chia suất | Đạt |
| 3 | uat.ops-log | Sổ sản xuất (không có quyền `prod-book`) | chỉ tab Chia suất | chỉ "Chia suất" | Đạt |
| 4 | uat.ops-log | `#/prod-book?tab=chia-suat&dmg=1` | lọc sẵn "Có hỏng / thiếu" | đã lọc (lỗi tải 2 lần làm mất lọc – đã sửa) | Đạt |
| 5 | uat.ops-log | `#/log-execution?tab=pack` (link cũ) | sang Sổ sản xuất › Chia suất | đúng | Đạt |
| 6 | uat.ops-log | Sổ giao hàng | không còn tab Chia suất | Chuyến · Giao nhận · Khay hộp · Bản đồ | Đạt |
| 7 | uat.ops-drv | Chuyến của tôi | nhóm "Giao hàng" | Trang chủ › Giao hàng › Chuyến của tôi (sửa tên nhóm cũ trong breadcrumb) | Đạt |
| 8 | uat.ops-drv | `#/sys-catalog`, `#/adm-audit` | không có quyền | báo chưa được cấp quyền (bỏ `sys-catalog` khỏi màn mở chung) | Đạt |
| 9 | uat.fin-acc | Chốt sổ tháng; `#/acc-amis-recon` | 2 tab; link cũ mở tab Đối chiếu AMIS | Đối chiếu AMIS · Khóa kỳ; `acc-period?tab=recon` | Đạt |
| 10 | uat.fin-acc | Danh mục | thẻ theo quyền | Loại hộp / khay · Định mức bao bì · Khớp mã AMIS | Đạt |
| 11 | uat.fin-acc | Khớp mã AMIS | "‹ Danh mục" ở đường dẫn | Trang chủ › ‹ Danh mục › Khớp mã AMIS | Đạt |
| 12 | uat.fin-hr | `#/int-identity`, `#/int-outbound?tab=in` | chỉ Liên kết chat | mở Tin nhắn & bot, chỉ tab Liên kết chat | Đạt |
| 13 | uat.fin-it | Nhật ký hệ thống, Tin nhắn & bot | đủ tab | 4 tab · 5 tab | Đạt |
| 14 | uat.coo | Tin nhắn & bot | chỉ Tin đi (không thanh tab) | đúng | Đạt |
| 15 | uat.ops-kit | `#/ai-agents?tab=tasks` (không quyền ai-agents) | Trang chủ › Việc được giao | `home?tab=assigned` | Đạt |
| 16 | uat.sal-sales | `#/wf-inbox` (không có mục Phê duyệt, chưa gửi yêu cầu) | không có quyền (G2-QY-3) | báo chưa được cấp quyền | Đạt |
| 17 | uat.qa | Phê duyệt | mở được | "Phê duyệt" | Đạt |
| 18 | uat.ops-scm | Kế hoạch & phiếu mua | tên mới | đúng | Đạt |
| 19 | admin | 9 link mã cũ (`acc-amis-recon`, `adm-access-log`, `int-log`, `kpi-refresh`, `int-inbound`, `int-channel`, `int-bot`, `int-identity`, `log-execution?tab=pack`) | mở đúng màn chủ / tab | đúng cả 9 | Đạt |
| 20 | admin / uat.fin-hr | Tìm "khóa kỳ", "tin đến", "đối chiếu amis", "loại hộp", "truy cập", "liên kết chat" | "Màn chủ › Tab" / "Danh mục › …" theo quyền | đúng; uat.fin-hr chỉ ra "Liên kết chat" | Đạt |
| 21 | admin | Danh mục | 13 thẻ, cảnh báo bấm được | 13 thẻ; "1 bữa chưa có định mức bao bì đang áp dụng" | Đạt |

## 3. Quyền – không vai nào mất ô quyền

- Bộ ô quyền `DB/seed/UserRole_seed.sql` so với `main` (so tập hợp từng dòng): **0 dòng mất**, thêm 21 dòng `#/sys-catalog` (Xem cho 16 vai có Xem ≥ 1 danh mục; 0 cho OPS-DRV, OPS-KSTORE, QA, SAL-CS, SAL-SALES – khớp mockup).
- Mã rời menu giữ `ObjectMenu.IsActive = 1` + `UserRole`; nhóm `#/group/09` tắt (mục chuyển về Quản trị hệ thống).
- Deploy DB dev 2 lần: `CHECK menu / quyền: 0 lệch` cả 2 lần.

## 4. Kiểm tra chung

- `dotnet build` sạch; `dotnet test` **1252/1252** xanh (cập nhật `D79MatrixSqlTests`, `CatalogSummaryUi640Tests`; mới `MenuTabsTests.Menu6_merged_codes_are_tabs_of_their_host_screen`, khoảng ngày `PackingOrder/GetList` trong `FlowGapDeliveryTests`).
- `full-flow` (`tools/seed-demo`): **255/255** đạt.
- `ng build` đạt.
- `responsive-audit.mjs` 7 cỡ (390 / 768 / 820 / 1024 / 1180 / 1366 / 1440): quản trị 84 lượt (home, sys-catalog, acc-period, adm-audit, int-outbound, prod-book, log-execution, log-packing-order) · uat.fin-acc 21 · uat.ops-log 28 · uat.fin-hr 14 → **0 lượt lỗi**.

## 5. Đã chốt (MENU-6.4 – anh duyệt 18/12/2026)

- **Vấn đề:** OPS-KIT (Bếp trưởng) đang có quyền Xem `log-execution` (Sổ giao hàng) nên thanh bên hiện "Sổ giao hàng"; mockup bỏ mục này với OPS-KIT.
- **Đề xuất (em chọn):** bỏ quyền Xem `log-execution` của OPS-KIT. Lý do: tab Chia suất (lý do bếp cần xem) đã sang Sổ sản xuất, OPS-KIT vẫn xem được qua quyền `log-packing-order`. Ảnh hưởng: 1 ô quyền ở `Seeds.Menu5.cs`, chạy lại `--layers security`; bếp không còn xem Chuyến / Giao nhận / Khay hộp.
- **Phương án khác:** giữ quyền như hiện tại (bếp xem được tình trạng giao, menu lệch mockup 1 mục).
- **Đã làm:** `Seeds.Menu5.cs` bỏ `G("OPS-KIT", ViewR, ["log-execution"])` → `--layers security` → deploy DB dev 2 lần (CHECK 0 lệch). Thay đổi quyền duy nhất: OPS-KIT `#/log-execution` 1 → 0 (kéo theo mục ẩn Vị trí xe / Xác nhận đã giao đi theo Sổ giao hàng; agent AGENT_KITCHEN, AGENT_PKG không còn đọc Sổ giao hàng). Màn của Bếp không gọi API cần quyền này; thông báo "khách báo thiếu suất" chỉ gửi người có Thêm – không đổi. Kiểm: uat.ops-kit menu 20 / mockup 20, uat.kit-plan 28 / 28; `#/log-execution` báo không có quyền; Sổ sản xuất › Chia suất vẫn mở; `D79MatrixSqlTests` sửa kỳ vọng; `dotnet test` 1252/1252.

## 6. Chưa làm / còn rủi ro

- `docs/claude/BUSINESS_FLOW_MAP.md` là file anh chưa commit ở repo chính → em không sửa; ảnh hưởng chéo cần ghi: Chia suất (GH-2) đọc ở Sổ sản xuất; nhóm Giao hàng còn 3 mục.
- `UAT_ROLES.md` mục mới lấy từ lần quét này; chạy lại `tools/uat/check-roles.mjs --doc` sẽ ghi đè file (công cụ chưa biết mục MENU-6).
- Chưa kiểm trên SQL Server 2022 thật (máy chưa có Docker) – chỉ test quét cú pháp `SqlServer2022CompatibilityTests` xanh.
