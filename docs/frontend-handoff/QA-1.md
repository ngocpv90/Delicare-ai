# QA-1 – Vận hành tự kiểm · QA hậu kiểm (D-190, D-194 gói 6)

Giao diện đã làm trong engine (`modules/qc-review.js` – 3 màn; `my-tasks.js` nút **Đã khắc phục**; `qc-issue.js` + `detail-scm.js` Lập sự cố NCC điền sẵn; `kho-work.js` / `kitchen-today.js` chỉ số ATTP; `kho-today.js` bỏ nhóm "Chờ QA"; `core/app.js` route cũ). Tài liệu này ghi hợp đồng API cho bot / màn khác dùng chung. Mockup: `docs/frontend-handoff/assets/qa-hau-kiem/index.html`.

## Menu Chất lượng & ATTP (6 → 5)

| Mã màn | Tên | Ghi chú |
|---|---|---|
| `qc-record` | Ghi ATTP hôm nay | tab Kiểm tra theo ca · Nhiệt độ · Vệ sinh khay – dùng lại màn ghi `qc-checklist-result` / `qc-temperature` / `qc-cleaning` (tab Hôm nay); chỉ tab có quyền Xem màn gốc; bộ kiểm tra lọc theo khu của vai (`APP.qcAreaOk`). |
| `qc-review` | Hậu kiểm QA | trang đầu của vai có quyền Sửa `#/qc-review` (QA). |
| `qc-supplier-issue` | Sự cố nhà cung cấp | giữ. |
| `qc-book` | Sổ ATTP | 6 tab Hàng nhập (`qc-inspection`) · Kiểm tra ca / mẻ · Nhiệt độ · Vệ sinh khay (sổ của màn gốc, In / Xuất giữ) · Lưu mẫu · Hậu kiểm QA (từ `QcReview/GetBoard`). |
| `qc-checklist` (Bộ kiểm tra) | giữ mục quyền. |

Mã cũ thành tab (giữ quyền, không lên sidebar): `qc-checklist-result`, `qc-temperature`, `qc-cleaning`, `qc-cleaning-result` → `qc-record`; `qc-inspection` → `qc-book`. Route cũ không `?id` chuyển hướng: `?tab=book` → Sổ ATTP đúng tab; còn lại → Ghi ATTP hôm nay đúng tab (`APP.qcOldRoute`). Mục duyệt `#/wf-inbox?type=qc-inspection|prod-batch|scm-lot|qc-hold` ẩn khỏi Phê duyệt, giữ quyền (`IPermissionService.HiddenKeepRights`).

## API mới – `QcReviewController` (khung cũ)

| Action | Vào | Ra / quy tắc |
|---|---|---|
| `GET api/QcReview/GetBoard?Date=` | ngày (mặc định hôm nay) | `{ from, to, pending, overdue, rate7d, fixCount, issueCount, canReview, canDecideHold, undoSeconds, holdDecideHours, listRow[], listIssue[], listAssignee[], kinds{} }`. `listRow`: `{ key, kind GR/PREP/BATCH/SAMPLE/CHECK/TEMP/TRAY/DLV, kindName, listId[], item, value, fix, by, at, priority, flowStatus, dueAt, isOverdue, isFix, result null/PASS/FAIL, reviewedBy, reviewedAt, reviewNote, isMine, canUndo, area, lotId, batchId, supplierId, goodsReceiptId, link }`. `listIssue`: `{ kind HOLD/NCC/KH, id, item, who, status, tone b/o/r, at, dueAt, isOverdue, link, listTrace[] }`. |
| `POST api/QcReview/Pass` (JSON) | `{ listItem: [{ kind, listId[] }] }` | `{ done, listSkip[], undoSeconds }` – bỏ qua dòng do chính mình ghi / đã hậu kiểm. |
| `POST api/QcReview/Undo` (JSON) | như Pass | trong `undoSeconds`, chỉ người đã hậu kiểm. |
| `POST api/QcReview/Fail` (JSON) | `{ item, reason, supplierIssue, supplierReturn, assigneeGroupId, dueHours (0 = hết ca), emergencyHold }` | 400 khi lý do < 3 ký tự hoặc **không chọn hành động nào**; sự cố / trả NCC chỉ cho GR / PREP. Ra `{ supplierIssueId, supplierReturnId, listTrace[] }`. |
| `POST api/QcReview/DecideHold` (form) | `Id`, `Decision` RELEASE / DISPOSE, `Note` | quyền Duyệt `qc-hold` (COO, CEO). |
| `POST api/QcReview/FixDone` (form) | `Id` (dấu giao việc), `Note` bắt buộc | người trong nhóm được giao. |

## API đổi
| Action | Thay đổi |
|---|---|
| `GET api/MyTask/GetMine` | nguồn mới `QA_REVIEW` (Hậu kiểm QA – OPEN `#/qc-review`), `QA_HOLD` (Tạm giữ khẩn cấp – OPEN `#/qc-review?tab=issue`, COO), `QA_FIX` (actionCode `FIX`, `actionApi = QcReview/FixDone`, `actionParams.Id`). |
| `GET api/FoodSafetyChecklistResult/GetDayBoard` | `listChecklist[].areaCode` (khu của bộ kiểm tra). |
| `GET api/MaterialLot/GetOverview`, `GetList`, `Ingredient/GetOverview` | Khả dụng = 0 cho lô bị chặn (tạm giữ / QC không đạt / hết hạn). |
| `GET api/SupplierIssue/GetList` | thứ tự: Mới + quá hạn → Đang xử lý → Đã xong; trong nhóm mới báo trước. |
| `GET api/Common/GetAlerts` | `QC_INCOMING_PENDING` (khi POST_REVIEW) = số dòng chờ hậu kiểm, route `#/qc-review`. |
| `GET api/User/GetCurrent` | `homeScreen = qc-review` cho vai có quyền Sửa `#/qc-review`. |

## Tin nhắn mới (NotificationCatalog)
`QC_REVIEW_FAIL` (Kho / Mua / khu liên quan), `QC_FIX_TASK` (người trong nhóm được giao), `QC_HOLD_DECIDE` (COO / CEO, kèm truy xuất), `QC_REVIEW_OVERDUE` (BotWatch, người có quyền Sửa Hậu kiểm QA). `CHECKLIST_DUE` / `TEMPERATURE_DUE` gửi theo khu.
