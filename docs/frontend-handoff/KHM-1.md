# KHM-1 – Kế hoạch mua theo khối nhà cung cấp (D-166)

Màn: `scm-requirement` (engine `modules/purchase-plan.js`). Khung API cũ, không thêm bảng / cột.

## API

| Màn / việc | API (khung cũ) | Ghi chú |
|---|---|---|
| Đầu màn + khối NCC | `GET api/PurchasePlan/GetBoard?Days=7&OrganizationUnitId=` | thêm `head` (title, toSend, toSendAmount, pending, unconfirmed, decrease, milestoneText, listMilestone) và `listSupplierBlock` |
| Gửi NCC (cả khối) | `GET api/PurchaseOrder/GetSendText` + `POST api/PurchaseOrder/MarkSent` (qua `APP.poCopySend`) | lặp theo `listSendId` |
| NCC đã xác nhận | `POST api/PurchaseOrder/MarkSupplierConfirmed` | lặp theo `listConfirmId` |
| Báo NCC giảm | `POST api/PurchaseOrder/DecreaseLine` | dòng `listDecrease`, bắt buộc lý do |
| Lập đơn ngay (phần đến hạn) | `POST api/PurchasePlan/Run` | theo nguyên liệu dòng `kind = PLAN` |
| Lập đơn mua (đề nghị đã duyệt) | `POST api/PurchaseOrder/CreateFromPick` | `listPurchaseRequestLineId` của khối |
| Gửi duyệt đơn nháp | `POST api/PurchaseOrder/Submit` | lặp theo `listSubmitId`; cần quyền Sửa `scm-po` |
| Đổi / chia NCC một dòng | `POST api/PurchasePlan/OverrideSplit` | như UI-6.54 (lý do, Chỉ lần này / Từ nay về sau) |

## Khối NCC (`listSupplierBlock[]`)

`key` = `<supplierId N>:<yyyy-MM-dd>`; `status` ∈ PLANNED / PENDING / TO_SEND / SENT / CONFIRMED; `statusName` tiếng Việt do máy chủ đặt (gồm các nhãn con: *Đã duyệt – chờ lập đơn mua*, *Nháp – chờ gửi duyệt*, *Đến hạn đặt – cần lập đơn*, *Đã gửi 1 phần – còn phần đến hạn đặt*); `primaryAction` ∈ decrease / send / confirm / pick / submit / approve / order / null; `needPick`, `needSubmit`, `isDue`, `isOverdue` (từ `cutoffAt` = ngày giao − 1 + giờ NCC chốt), `link` = `#/scm-requirement?sup=<id N>&day=yyyy-MM-dd`; `listLine[]` (kind PO / PR / PLAN, splitPct, isSubstitute, isSupplement, isDecreased).

Giao diện: khối còn `listConfirmId` mà nút chính khác `confirm` → thêm nút phụ **NCC đã xác nhận**. Quá giờ chốt: nút `pick` / `submit` vẫn hiện kèm dòng cảnh báo; `send` đổi chữ "(quá giờ chốt)".

## Link tới khối

`MyTaskService` (PO_TO_SEND / CONFIRM / DECREASE), tin nhắc 15:00 (`PurchasePlanSend`), 19:30 (`Cutoff` – link theo ngày), agent `ke_hoach_mua` (`KhoiNcc`), `PROC/quick.yaml` (mo_man) đều mở `scm-requirement`. Danh sách đơn mua: nút **Gửi NCC** mở khối (có quyền Kế hoạch mua) hoặc hộp sao chép cũ.

## Đã bỏ

Màn Đơn mua (`scm-po`) không còn khối đầu màn "Chọn nhà cung cấp / Chờ gửi NCC" (UI-6.18 / KD-1.6) – thay bằng khối NCC ở Kế hoạch mua. Menu Mua hàng xếp lại: Kế hoạch mua · Đơn mua · Nhà cung cấp · Bảng giá NCC · Đề nghị mua · Nguyên liệu · Nhóm nguyên liệu.
