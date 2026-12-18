# ROLE-2 – 20 vai thực tế (D-202) · biên bản kiểm tra 18/12/2026

Nhánh `feat/ROLE-2-vai-thuc-te` · DB dev `AppDelicare` (localdb) · API `:5197` + FE `ng serve :4207` · tài khoản `uat.*` (mật khẩu không ghi ở đây).
Mockup đối chiếu: `docs/frontend-handoff/assets/vai-thuc-te/index.html` bản 2 (bảng `R20`, ở repo chính – chỉ đọc).

## 1. Menu từng vai (thanh bên thật, quét CDP, 1366 + 390)

| Vai | Tài khoản | Thật | Mockup | Lệch | Ảnh |
|---|---|---|---|---|---|
| CEO – Tổng giám đốc | uat.ceo | 42 | 42 | – | [1366](ROLE-2/app-ceo-1366.png) · [390](ROLE-2/app-ceo-390.png) |
| CEO-PMO – Trợ lý TGĐ | uat.ceo-pmo | 40 | 40 | – | [1366](ROLE-2/app-ceo-pmo-1366.png) · [390](ROLE-2/app-ceo-pmo-390.png) |
| COO – Giám đốc vận hành | uat.coo | 42 | 42 | – | [1366](ROLE-2/app-coo-1366.png) · [390](ROLE-2/app-coo-390.png) |
| FIN-HR-HEAD – TP nhân sự | uat.fin-hr-head | 9 | 9 | – | [1366](ROLE-2/app-fin-hr-head-1366.png) · [390](ROLE-2/app-fin-hr-head-390.png) |
| FIN-HR – Nhân sự | uat.fin-hr | 8 | 8 | – | [1366](ROLE-2/app-fin-hr-1366.png) · [390](ROLE-2/app-fin-hr-390.png) |
| FIN-ACC-HEAD – Kế toán trưởng | uat.fin-acc-head | 23 | 23 | – | [1366](ROLE-2/app-fin-acc-head-1366.png) · [390](ROLE-2/app-fin-acc-head-390.png) |
| FIN-ACC – Nhân viên kế toán | uat.fin-acc | 21 | 21 | – | [1366](ROLE-2/app-fin-acc-1366.png) · [390](ROLE-2/app-fin-acc-390.png) |
| SAL-HEAD – TP kinh doanh | uat.sal-head | 32 | 32 | – | [1366](ROLE-2/app-sal-head-1366.png) · [390](ROLE-2/app-sal-head-390.png) |
| SAL-SALES – Nhân viên kinh doanh | uat.sal-sales | 30 | 31 | −wf-inbox – giữ KD-1.8 / D-165 n (NV kinh doanh không có Phê duyệt), PROPOSED (13) | [1366](ROLE-2/app-sal-sales-1366.png) · [390](ROLE-2/app-sal-sales-390.png) |
| QA – Nhân viên QA | uat.qa | 21 | 21 | – | [1366](ROLE-2/app-qa-1366.png) · [390](ROLE-2/app-qa-390.png) |
| OPS-KIT-HEAD – Bếp trưởng | uat.ops-kit-head | 20 | 20 | – | [1366](ROLE-2/app-ops-kit-head-1366.png) · [390](ROLE-2/app-ops-kit-head-390.png) |
| OPS-KIT – Nhân viên bếp | uat.ops-kit | 19 | 19 | – | [1366](ROLE-2/app-ops-kit-1366.png) · [390](ROLE-2/app-ops-kit-390.png) |
| OPS-SCM-HEAD – Quản lý kho | uat.ops-scm-head | 21 | 21 | – | [1366](ROLE-2/app-ops-scm-head-1366.png) · [390](ROLE-2/app-ops-scm-head-390.png) |
| OPS-WH – Nhân viên kho | uat.ops-wh | 15 | 15 | – | [1366](ROLE-2/app-ops-wh-1366.png) · [390](ROLE-2/app-ops-wh-390.png) |
| OPS-LOG – Quản lý giao vận | uat.ops-log | 18 | 18 | – | [1366](ROLE-2/app-ops-log-1366.png) · [390](ROLE-2/app-ops-log-390.png) |
| OPS-DRV – Nhân viên giao vận | uat.ops-drv | 3 | 3 | – | [1366](ROLE-2/app-ops-drv-1366.png) · [390](ROLE-2/app-ops-drv-390.png) |
| SEC-HEAD – Quản lý bảo vệ | uat.sec-head | 3 | 3 | – | [1366](ROLE-2/app-sec-head-1366.png) · [390](ROLE-2/app-sec-head-390.png) |
| SEC – Nhân viên bảo vệ | uat.sec | 2 | 2 | – | [1366](ROLE-2/app-sec-1366.png) · [390](ROLE-2/app-sec-390.png) |
| FIN-IT – Quản trị hệ thống (admin) | uat.fin-it | 49 | 49 | – | [1366](ROLE-2/app-fin-it-1366.png) · [390](ROLE-2/app-fin-it-390.png) |

Tập mục khớp mockup 18/19 vai (SAL-SALES thiếu Phê duyệt có chủ đích). Giao việc nằm ở nhóm Trang chủ theo HOME-1 (mockup để ở Điều hành) – cùng mục. **Lỗi JS khi mở menu: 0.** Không có tài khoản cho OPS-SUPPORT (nhóm hệ thống, 0 quyền).

## 2. UAT-E2E theo vai qua API (đúng lệnh giao diện gọi)

| Tài khoản | Kiểm | Kết quả | |
|---|---|---|---|
| uat.sec | Bảo vệ không xem đơn hàng | HTTP 403 | ĐẠT |
| uat.sec | Bảo vệ xem việc được giao (Trang chủ) | HTTP 200 · 200 | ĐẠT |
| uat.sec-head | QL bảo vệ: danh sách giao được (Giao việc) | HTTP 200 · 200 | ĐẠT |
| uat.sal-sales | NV kinh doanh xem đối soát suất ăn | HTTP 200 · 200 · 1 dòng | ĐẠT |
| uat.sal-sales | NV kinh doanh không có Dây chuyền bếp | HTTP 403 | ĐẠT |
| uat.ops-kit-head | Bếp trưởng xem Dây chuyền bếp | HTTP 200 · 200 · 1 dòng | ĐẠT |
| uat.ops-log | QL giao vận xem đối soát (chỉ xem) | HTTP 200 · 200 · 1 dòng | ĐẠT |
| uat.fin-acc | NV kế toán không khóa kỳ | HTTP 403 | ĐẠT |
| uat.fin-hr | NV nhân sự: hộp duyệt nghỉ trống quyền | HTTP 200 · 200 · 0 dòng | ĐẠT |
| uat.fin-hr-head | TP nhân sự: hộp duyệt nghỉ | HTTP 200 · 200 · 0 dòng | ĐẠT |
| uat.coo | COO còn duyệt yêu cầu đang chờ | HTTP 200 · 200 · 5 dòng | ĐẠT |
| uat.fin-it | Quản trị hệ thống còn duyệt tài khoản | HTTP 200 · 200 · 2 dòng | ĐẠT |
| uat.ops-drv | NV giao vận không xem đối soát | HTTP 403 | ĐẠT |
| uat.ops-plan | Tài khoản nhóm ngừng đã khóa | không đăng nhập được | ĐẠT (tài khoản nhóm ngừng bị khóa, đúng PROPOSED 11) |

14/14 đạt.

## 3. Bộ tài khoản (`tools/uat/check-roles.mjs`)

22/22 đạt (19 vai + khách lẻ + 2 kiêm nhiệm acc-hr, ceo-coo). Tài khoản trưởng đơn vị (fin-hr-head, fin-acc-head, ops-kit-head, sec-head) có 2 nhóm: nhóm nhân viên + nhóm trưởng (D-202 m). Bảng chi tiết: `docs/claude/UAT_ROLES.md`.

## 4. DB dev

- Deploy lần 1: D79 cập nhật 123 dòng; `ROLE2_usergroup` thêm 1 nhóm (OPS-SUPPORT) + đổi 22 nhóm; `ROLE2_user_groups` xóa mềm 10 claim / thêm 10; `ROLE2_org_units` chuyển 19 nhân viên, ngừng 17 đơn vị. Sửa mục ẩn giữ quyền: D79 thêm 7 dòng.
- Deploy lần 2, 3 (cả sau khi gộp main): 0 thay đổi, **CHECK menu / quyền = 0 lệch**; chạy thử lại 2 script 1 lần = 0.
- Quyền đọc 13 agent: 610 dòng trước = sau.
- Quyền theo người: mất 62 ô, tất cả thuộc danh sách có chủ đích (kb-sop, Thêm wf-task, acc-period, stockcount-l2, hr-leave, menu-recipe-l1, danh mục của OPS-PLAN cũ, OPS-POS → OPS-DRV, mua hàng của OPS-SCM-HEAD).

## 5. Hồi quy

- full-flow (`tools/seed-demo`): 255/255.
- responsive-audit: admin × adm-user, adm-usergroup, adm-orgunit, home – 42 lượt, 0 lỗi; uat.sec, sec-head, fin-acc-head, ops-kit-head, fin-hr-head, sal-sales × home, wf-task, wf-inbox – 21 lượt, 0 lỗi.
- `ng build` xanh. `dotnet test` toàn bộ 1.264 / 1.264 xanh.

