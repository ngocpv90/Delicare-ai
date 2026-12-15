# KHO-5 – Quản lý Kho là một nghiệp vụ (D-188) – ghi chú giao diện

## Màn và module
| Màn | Mã | Module | Ghi chú |
|---|---|---|---|
| Việc kho hôm nay | `scm-today` | `modules/kho-work.js` (điều phối) | Tab: Tất cả · Nhận hàng · Sơ chế · Nhập kho · Xuất cho bếp · Nhận dư & hạn giữ · Cuối ngày · Việc khác · Đã xong |
| ↳ Nhận hàng / Nhập kho | – | `kho-today.js` `APP.khoViews.intake(el, f, { embed: 'rcv' \| 'post', headEl, sup })` | `?key=` → trang chi tiết mặt hàng nhập (giữ) |
| ↳ Sơ chế | (quyền `scm-prep`) | `prep.js` `APP.khoViews.prep(el, f, { embed: true })` | chỉ phiếu chờ cân |
| ↳ Nhận dư & hạn giữ | (quyền `scm-kstore`) | `kstore.js` `APP.khoViews.keep(el, f, { embed: true })` | lọc bằng ô chọn; `APP.kstoreApi = { supply, endCount }` |
| ↳ Việc khác | – | `kho-docs.js` `APP.khoOtherWork(box, { all: true })` | |
| Tình trạng kho | `scm-inv-balance` | `kho-stock.js` | thêm lọc Dạng hàng (`processState`) |
| Chứng từ kho › Xuất kho | `scm-docs?tab=issue` | `kho-docs.js` | khối "Phiếu xuất theo ca" (KHO-5.0) gỡ → liên kết "Việc kho hôm nay › Xuất cho bếp"; giữ nút Quét lô / Ghi sổ / Hủy trên phiếu Nháp lẻ |

Các view nhúng gọi `APP.khoTabCount(tab, n)` để cập nhật số trên tab.

## API (đọc, không bảng / cột mới)
| API | Quyền | Dùng ở |
|---|---|---|
| `GET api/WarehouseToday/GetSetup` | Xem `scm-today` hoặc `scm-prep` / `scm-kstore` / `scm-issue` | cờ `prepMode`, `hasKitchenStore`, `kitchenStoreEnabled`, `kitchenDeviationCount`… – ẩn tab, chỉ số |
| `GET api/WarehouseToday/GetKitchenOut?date&shiftCode` | Xem `scm-issue` hoặc `scm-kstore` | tab Xuất cho bếp: `listShift`, `listBatch[].listLine[]` (need / supplied / issue / lot / received / deviation), `listPost[]` (tag cho `MaterialIssue/PostShift`) |
| `GET api/WarehouseToday/GetDone?date` | như GetSetup | tab Đã xong – `Results` (đọc `list` / `listData`) |
| `GET api/WarehouseToday/GetIntake`, `PrepOrder/GetBoard`, `KitchenStore/GetToday`, `WarehouseToday/GetToday` (`listQuickCount`), `WarehouseToday/GetStatus` (`listWeighing`) | như cũ | đếm việc mỗi tab, Cuối ngày, chỉ số "nghi không cân" |

## Quyền theo tab (FE – máy chủ vẫn chặn như cũ)
- Trưởng kho / COO = Xem `scm-wh-status` (mục quyền "Tổng quan kho (Trưởng kho)") → tab Tất cả, mở sẵn.
- Nhận hàng · Nhập kho · Kiểm nhanh Kho = **Sửa** `scm-today` (hoặc Trưởng kho). Xem `scm-today` được cộng cho mọi vai có tab (Seeds.Menu5 `KhoWorkTabs`) nên không dùng Xem.
- Sơ chế = Xem `scm-prep` (khi `prepMode` ≠ OFF); Xuất cho bếp = người làm kho có Xem `scm-issue` / `scm-kstore`; Nhận dư & hạn giữ = `scm-kstore` + có kho bảo quản.
- Đã xong: mọi vai vào được màn.

## Menu
`ObjectMenu` nhóm Quản lý Kho: 3 mục hiện; `scm-kstore`, `scm-prep`, `scm-wh-status` giữ dòng quyền (IsActive = 1), ẩn khỏi sidebar qua `CHILD` (core/app.js) + `TAB_OF` (store.js) + `MenuTabs.ParentOf` (máy chủ). Route cũ chuyển đúng tab (`kho-work.js` cuối file).

## Ảnh
`docs/frontend-handoff/assets/kho-5/` – mockup-1366 / mockup-390 (mockup bản 2) cạnh ảnh màn thật `k53-*`, chuỗi thao tác `k53d-*`. Biên bản: `docs/uat-e2e/2026-12-12/KHO-5.md`.
