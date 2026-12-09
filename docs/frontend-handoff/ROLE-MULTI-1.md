# ROLE-MULTI-1 – Tách nhiệm + kiêm nhiệm nhiều vai trò (D-163 k, l)

Ngày: 2026-12-09 · Nhánh `feat/ROLE-MULTI-1-segregation`

## Dữ liệu
- Migration `DB/migrations/20261209_01_user_primary_group.sql` (GAP-ROLE-01, anh duyệt): `User.PrimaryGroupId uniqueidentifier NULL` + `FK_User_PrimaryGroup → UserGroup(Id)`. Null = nhóm gán sớm nhất.
- Không thêm bảng. Lý do kiêm nhiệm ghi `AuditChange` (`EntityName = User`, `Action = RoleConflict`, `Changes = {"Conflicts":[…],"Reason":"…"}`).

## Cấu hình (CONFIG_KEYS)
| Khóa | Mặc định | Ý nghĩa |
|---|---|---|
| `BusinessRules:ApprovalAdminSelfApproveAllowed` | false (Development: true) | Quản trị viên có được tự duyệt / tự kết luận QC chứng từ của mình không. Được phép vẫn ghi log `ADMIN_SELF_APPROVE` / `ADMIN_SELF_CONCLUDE`. |
| `BusinessRules:Roles:ConflictPairs` | 7 cặp (`OPS-WH+QA`, `OPS-SCM+OPS-SCM-HEAD`, `SAL-SALES+SAL-HEAD`, `SAL-CON+SAL-HEAD`, `OPS-KIT+COO`, `FIN-HR+FIN-IT`, `OPS-KIT+OPS-KSTORE` – SCB-2, D-164 n) | Cặp vai trò không nên kiêm, theo `UserGroup.Code`. |

## API (khung cũ)
| API | Thay đổi |
|---|---|
| `PUT api/User/Update` (form) | Thêm `PrimaryGroupId` (bỏ qua nếu không thuộc tập nhóm → giữ vai trò chính cũ), `ConflictReason`. Gán tạo cặp xung đột **mới** mà thiếu lý do (< 3 ký tự) → `400` *"Cặp vai trò xung đột: A + B. Ghi lý do kiêm nhiệm để vẫn gán"* (tiền tố cố định – giao diện nhận ra để hỏi lý do rồi gửi lại). Có lý do → lưu + AuditChange. |
| `POST api/User/Insert` | Như trên (`PrimaryGroupId`, `ConflictReason`). |
| `POST api/User/SetGroupsMany` | Tài khoản sinh cặp xung đột mới → **bỏ qua**, nằm trong `listSkipped` (*"uat.x: cặp vai trò xung đột … – gán riêng tài khoản này để ghi lý do kiêm nhiệm"*). |
| `GET api/User/GetRoleConflicts` (quyền xem `adm-user`) | `listData: [{ userId, listConflict: ["Tên A + Tên B"] }]` – tài khoản đang có cặp xung đột. |
| `GET api/User/GetById` | Thêm `primaryGroupId`. |
| `GET api/User/GetCurrent`, `POST api/Authentication/Login` | Thêm `primaryGroupId`, `primaryGroupName`, `homeScreen` (`dash-exec` / `scm-today` / `hr-my` theo **riêng** quyền vai trò chính; null nếu quản trị hoặc < 2 nhóm). |
| `POST api/QcInspection/Conclude` | Người lập phiếu nhận (`GoodsReceipt.CreatedBy`) không tự kết luận → `400` *QcSelfConcludeBlocked*. |
| Engine duyệt (`ApprovalRequest/Decide`, hộp duyệt, bot) | Chặn người gửi tự duyệt áp cả quản trị viên khi `ApprovalAdminSelfApproveAllowed = false`. Áp mọi loại duyệt qua engine (đơn sau chốt, đề nghị / PO, hợp đồng, công thức, kiểm kê, nghỉ…). |

## Giao diện (engine `assets/delicare/js`)
- `modules/admin.js` `assignGroups` (Đổi nhóm quyền): ô **Vai trò chính** hiện khi ≥ 2 nhóm; lỗi cặp xung đột → hộp *Lý do kiêm nhiệm* (bắt buộc) → **Vẫn gán** gửi lại kèm `ConflictReason`.
- `modules/account-create.js` `APP.groupPick` trả thêm `items()`.
- `modules/admin-account.js` (`adm-user`): chip **Có cặp xung đột · n** (lọc), nhãn *Kiêm nhiệm xung đột* ở cột Nhóm quyền / thẻ điện thoại.
- `core/app.js` `APP.home`: ưu tiên `DC_HOST.user.homeScreen` nếu có quyền; `delicare-shell.component.ts` lấy `homeScreen` từ `User/GetCurrent`.
- `modules/my-tasks.js` (Việc của tôi): ≥ 2 nguồn việc → chia nhóm theo vai trò (tiêu đề *Mua hàng · 20*, *Kho · 53*); câu tiêu đề Mua hàng chỉ đếm việc NCC + "n việc khác".
- Menu hợp nhóm đã bỏ trùng sẵn ở `UserRoleService`; chuông / bot dùng `RecipientResolver` (Distinct theo tài khoản) → kiêm nhiệm không nhận đôi (test khóa).

## UAT
`uat.kit-plan` (Bếp + Kế hoạch, chính Bếp) · `uat.wh-scm` (Kho + Mua hàng, chính Kho) · `uat.acc-hr` (Kế toán + Nhân sự, chính Kế toán) · `uat.ceo-coo` (CEO + COO, chính CEO) – `tools/uat/setup-roles.mjs` (MULTI trong `roles.mjs`), kiểm `check-roles.mjs` 25/25.
