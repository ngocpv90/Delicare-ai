# XK-1 – Kho: nhập / xuất tách rõ, mọi lần xuất có phiếu (D-195) – ghi chú giao diện

Mockup anh duyệt 14/12: `docs/frontend-handoff/assets/nhap-xuat-kho/index.html` (bảng A 7 điểm, bảng B 4.4 → 5.5).

## Màn và module
| Màn | Mã | Module | Thay đổi |
|---|---|---|---|
| (dùng chung) | – | `modules/kho-issue-form.js` (mới, nạp trước `kho-work.js`) | `APP.issueForm(o)` – form **Lập phiếu xuất**: loại Bổ sung cho bếp (gắn mẻ) / Khác (lý do bắt buộc), kho, mẻ, dòng (ô chọn có tìm), lô xuất (mặc định "Tự chọn theo hạn dùng gần nhất" + lô gợi ý `SuggestLots`; lô tạm giữ / hết hạn chỉ báo số, không chọn được), Lưu nháp / Lưu & ghi sổ. `o.req` = yêu cầu bếp → `UpdateDraft`. `APP.issueReject(req)` – Không xuất (lý do). `APP.issueExtraAsk(batch)` – bếp Xin xuất thêm |
| Việc kho hôm nay › Xuất cho bếp | `scm-today?tab=out` | `kho-work.js` | Tab chia nhóm **NHẬP** / **XUẤT** (nhãn nhóm trước tab đầu mỗi nhóm); nút đầu trang **+ Lập phiếu xuất** (Thêm `scm-issue`); khối **Bếp xin xuất thêm** (Lập phiếu xuất / Không xuất – Sửa `scm-issue`) + **Phiếu xuất bổ sung / khác hôm nay**; số trên tab cộng số yêu cầu chờ; `?req=<id>` (thẻ Việc của tôi) mở thẳng form |
| Việc kho hôm nay › Nhập kho | `scm-today?tab=post` | `kho-today.js` | Dòng **Đã nhập kho** hôm nay (hàng sau sơ chế) ở lại tab, có nút **Xuất cho bếp…** (Thêm `scm-issue`) → `InventoryBalance/GetByLot?MaterialLotId=` → hộp Lập phiếu xuất loại Bổ sung, điền sẵn kho / mặt hàng / lô / số khả dụng; số trên tab chỉ đếm dòng chờ nhập |
| Bếp hôm nay › Nấu | `prod-kitchen-today` | `kitchen-today.js` | Nút **Xin xuất thêm** trên mẻ đang nấu và mẻ chờ nấu / sẵn sàng (Sửa `prod-kitchen-today`); bảng **Yêu cầu xin xuất thêm của tôi (24 giờ)** – Chờ kho / Kho đã xuất / Kho không xuất + lý do |
| Chứng từ kho › Nhập kho (đổi tên từ Nhận hàng) | `scm-docs?tab=gr` | `kho-docs.js` | 4 nguồn: Nhận hàng NCC (`GoodsReceipt/GetAll`) + sổ kho ghi tăng gộp theo chứng từ: Sau sơ chế (`PrepOrder`), Trả về kho (`KitchenReturn`) / Nhận dư (`KitchenLeftover`), Chuyển kho đến (`StockTransfer`); lọc **Nguồn**; dòng sổ kho bấm → hộp dòng nhập (chuyển kho → phiếu chuyển). Không đọc được sổ kho (thiếu quyền) → chỉ còn Nhận hàng NCC |
| Chứng từ kho › Xuất kho | `scm-docs?tab=issue` | `kho-docs.js` | Nút **+ Lập phiếu xuất**; lọc **Nguồn** (Theo ca · Bổ sung · Khác · Bao bì) + **Định mức** (Vượt định mức); nhãn đỏ "Vượt định mức" ở cột Trạng thái |
| Tồn kho (theo mặt hàng / theo lô) | `scm-inv-balance` | `kho-stock.js`, `kho-docs.js` (`APP.khoLotSelect`) | Thanh chọn thêm **Xuất kho n** (nút đầu – Thêm `scm-issue`): cùng một kho; theo lô điền sẵn lô + số khả dụng, bỏ lô bị chặn |

## API
| API | Quyền | Ghi chú |
|---|---|---|
| `POST api/MaterialIssue/Create` (JSON) | Thêm `scm-issue` | thêm `issueKind` (`EXTRA` / `OTHER`; bỏ trống = phiếu cũ), `productionBatchId` (bắt buộc với EXTRA), `reason` (bắt buộc với OTHER và khi EXTRA vượt định mức). Dòng: `ingredientId`, `quantity`, `unitId`, `materialLotId` (bỏ trống = FEFO) |
| `POST api/MaterialIssue/UpdateDraft` (JSON, mới) | Sửa `scm-issue` | `{ id, reason, post, listLine[] }` – thay dòng phiếu Nháp (chọn / chia lô, sửa số), `post = true` ghi sổ luôn. Dùng cho yêu cầu bếp xin thêm (và đổi lô phiếu ca thiếu tồn – WH2-E15-1) |
| `GET api/MaterialIssue/SuggestLots` | như cũ | thêm `productionOrderId` / `productionBatchId` – tính số khả dụng **cho lệnh** (cộng phần đã giữ chỗ cho lệnh đó) như lúc ghi sổ; không có thì như cũ |
| `GET api/MaterialIssue/Print` | In `scm-issue` | form hỏi "In phiếu" ngay sau khi ghi sổ |
| `POST api/MaterialIssue/Cancel` (form) | Sửa `scm-issue` | "Không xuất" yêu cầu bếp – `Reason` hiện cho bếp |
| `POST api/ProductionBatch/RequestExtra` (JSON, mới) | Sửa `prod-kitchen-today` (hoặc Sửa `prod-batch`) | `{ id, reason, listLine: [{ ingredientId, quantity, warehouseId? }] }` → mỗi kho 1 phiếu EXTRA Nháp, dòng chưa chọn lô |
| `GET api/WarehouseToday/GetKitchenOut` | như cũ | thêm `listExtraRequest[]` (Nháp EXTRA – bếp xin), `listExtraToday[]` (EXTRA / OTHER lập trong ngày, trừ Nháp bếp xin) |
| `GET api/ProductionBatch/GetKitchenToday` | như cũ | thêm `listMyExtra[]` (phiếu EXTRA của người đang đăng nhập, 24 giờ) |
| `GET api/MyTask/GetMine` | như cũ | thẻ `ISSUE_EXTRA` "Bếp xin xuất thêm – …" (Sửa `scm-issue`, quá 30 phút = Gấp, link `#/scm-today?tab=out&req=<id>`); bếp: chờ kho / kho đã xuất / kho không xuất ở mục Đang chờ / Tin mới |

Mô hình `IssueExtraRequestModel`: `id, issueNumber, status, statusName (Chờ kho / Đã xuất / Kho không xuất / Nháp / Hủy), batchId, batchNumber, dishName, warehouseId, warehouseName, items, reason, rejectReason, isOverNorm, isKitchenRequest, kind, kindName, requestedByName, requestedAt, doneAt, listLine[]`.

## Quy tắc (PROPOSED – BA/PO CONFIRM)
- Vượt định mức = đã xuất + đang Nháp + xin thêm > định mức mẻ × (1 + `BusinessRules:Issue:ExtraWarnPercent` %) (mặc định 5) → vẫn xuất được, bắt lý do, Ghi chú phiếu có "Vượt định mức: …" để hậu kiểm (lọc ở Chứng từ kho).
- Phiếu bếp xin chưa chọn lô không ghi sổ thẳng được (`MaterialIssue/Post` báo "chưa chọn lô") → kho bấm Lập phiếu xuất.
- Không bảng / cột mới; `MaterialIssue.IssueKind` thêm giá trị `EXTRA`, `OTHER` (migration `20261214_01_material_issue_kind_extra.sql` – chỉ đổi CHECK).

## Quyền (Seeds.Menu5.cs)
- **OPS-KSTORE** (NV kho bảo quản) thêm Xem / Thêm / Sửa / In / Xuất `scm-issue` (mã IX) – lập / ghi sổ phiếu xuất ở kho mình; form tự chọn kho của người dùng (`KitchenStore/GetToday`).
- Bếp xin thêm: Sửa `prod-kitchen-today`; kho duyệt / không xuất: Sửa `scm-issue`.

## Kiểm tra
- `full-flow.http` mục **11b** (6 bước: xin thêm ngoài định mức → chặn khi thiếu lý do → chặn ghi sổ thẳng → kho chọn lô + ghi sổ (cờ Vượt định mức) → phiếu Khác thiếu lý do bị chặn → phiếu Khác có lý do); giá thành mục 14 cộng 1 kg rau cải xuất thêm.
- Test `AppDelicare.Tests/Production/IssueExtraXk1Tests.cs` (5).
- Biên bản UAT theo vai: `docs/uat-e2e/2026-12-14/XK-1/XK-1.md`.
