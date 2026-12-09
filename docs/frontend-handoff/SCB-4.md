# SCB-4 – Chuẩn hao hụt được duyệt + cảnh báo theo dải + báo cáo định mức / kiểm kê (D-161 j, D-162 d)

Ngày: 2026-12-09 · Nhánh `feat/SCB-4-waste-standard`

## Dữ liệu
- Migration `DB/migrations/20261209_04_waste_standard.sql` (GAP-SCB-05, anh duyệt): bảng **`WasteStandard`** – `IngredientId`, `SupplierId` NULL (= chuẩn chung mọi NCC), `StageCode` `PREP` / `DELIVERY`, `StandardPercent decimal(9,4)` (0 ≤ x < 100), `EffectiveFrom date`, `EffectiveTo date` NULL, `ApprovedBy`, `ApprovedAt`, `Note`. CHECK khâu / % / kỳ; FK tới Ingredient, Supplier (theo đúng script anh duyệt); index `IX_WasteStandard_Key`.
- **Không có cột trạng thái** – đề xuất nằm trong `ApprovalRequest` `WASTE_STANDARD` (BusinessId = khóa nối, nội dung ở PayloadJson.proposal, kèm số phiếu / trung vị / MAD / chuẩn hiện tại lúc đề xuất). Duyệt → ghi dòng WasteStandard; chuẩn cũ cùng khóa có `EffectiveFrom` trước ngày áp dụng mới → `EffectiveTo` = hôm trước; cùng ngày / sau → xóa mềm (chưa dùng ngày nào). Không Thêm / Sửa / Xóa tay.
- SP `uspWasteStandard_GetAll` (CodeGen) – khai báo `deploy/db/scripts.order`.

## Cách tính
- **Mẫu** (`WasteStats`): sơ chế = 1 mẫu / phiếu sơ chế đã ghi số (khóa NCC trống) + 1 mẫu / NCC nếu phiếu chỉ 1 NCC hoặc đo đối chứng (D-162 c); giao = 1 mẫu / dòng phiếu nhập có số phiếu giao NCC: (giao − nhận) ÷ giao.
- **Thống kê:** trung vị, MAD = trung vị |x − trung vị|, bình quân theo khối lượng. Đề xuất = trung vị, chỉ khi ≥ `Waste:MinSamples` (8) phiếu trong `Waste:StandardDays` (60) ngày tới hôm qua.
- **Dải:** chuẩn đã duyệt ± max(K × MAD, `MinBandPct`) (đủ mẫu) / chuẩn ± `AlertDeltaPct` (chưa đủ) → chưa chuẩn: trung vị ± max(K × MAD, `MinBandPct`) (đủ mẫu) → còn lại TB 30 ngày ± `AlertDeltaPct` (sơ chế) / giao thiếu > `AlertDeltaPct` % (giao). Chuẩn: ưu tiên đúng NCC, không có → chuẩn chung. **Chỉ báo vượt dải** (PROPOSED).

## Cấu hình
| Khóa | Mặc định | Ý nghĩa |
|---|---|---|
| `BusinessRules:Waste:StandardDays` | 60 | Số ngày lấy mẫu đề xuất / dải trung vị. |
| `BusinessRules:Waste:MinBandPct` | 1 | Dải tối thiểu ± điểm % (PROPOSED). |
| `BusinessRules:Waste:AlertGroups` | OPS-SCM-HEAD, OPS-SCM, OPS-KIT | Nhóm nhận tin job `WasteAlertDaily`. |
| `Jobs:WasteAlertDaily` | Enabled, 07:30 | Phiếu ngoài dải của hôm qua → 1 tin / ngày (khóa `WASTEALERT:yyyyMMdd`). |
| (đã có) `Waste:AlertK` / `MinSamples` / `AlertDeltaPct` / `AvgDays` | 3 / 8 / 5 / 30 | |

## API (khung cũ)
| API | Quyền | Mô tả |
|---|---|---|
| `GET api/WasteStandard/GetProposal?stage=&ingredientId=` | Xem `dash-waste` | `{ fromDate, toDate, minSamples, alertK, listRow[{ingredientId, ingredientName, supplierId, supplierName, stageCode, stageName, sampleCount, weightedPercent, medianPercent, madPercent, suggestedPercent, currentPercent, currentFrom, bandLow, bandHigh, eligible, pending}] }` |
| `POST api/WasteStandard/Propose` (JSON `{effectiveFrom, note, listLine[{ingredientId, supplierId, stageCode, standardPercent}]}`) | **Thêm** `dash-waste` (Mua hàng, Trưởng mua hàng) | 400: không dòng / ngày trước hôm nay / % ngoài [0, 100) / khâu sai / trùng khóa / ghi chú > 400 / khóa đang chờ duyệt / chưa đủ phiếu. Trả số yêu cầu duyệt. |
| `GET api/WasteStandard/GetAll` · `GetById` · `GetAllData` | Xem `dash-waste` | Danh sách chuẩn (CodeGen). Không còn Insert / Update / Delete. |
| `POST api/ApprovalRequest/Decide` | Mục `#/wf-inbox?type=dash-waste-std` (Access + Edit; mặc định COO, CEO) | Duyệt / từ chối đề xuất (loại `WASTE_STANDARD`, nhãn "Chuẩn hao hụt"). |
| `GET api/WasteReport/GetDashboard` | Xem `dash-waste` | Thêm `standardPercent`, `bandLow`, `bandHigh`, `bandBasis` (nguyên liệu trên biểu đồ); mỗi `listAlert[]` thêm `ingredientId`, `bandLow`, `bandHigh`, `standard`, `basis`; `average` = tâm dải. |
| `GET api/WasteReport/GetIssueVariance?fromDate=&toDate=` | Xem `dash-waste` | Mặc định 7 ngày, tối đa 31. `{ fromDate, toDate, batchCount, listIngredient[], listDish[] }` – dòng `{ingredientId, ingredientName, dishId, dishName, unitName, requiredQuantity, actualQuantity, leftoverQuantity, varianceQuantity, variancePercent, unitMismatch, batchCount}` – `leftoverQuantity` (SCB-4.3, 10/12/2026) = thành phẩm dư quy về nguyên liệu (kg chín ÷ hệ số chín) đã trừ trong `actualQuantity`. |
| `GET api/WasteReport/GetStockLoss?month=` | Xem `dash-waste` | `{ month, countVarianceValue, countShortValue, disposalValue, stockCountCount, listWarehouse[], listCategory[], listTopItem[] (20), listDisposal[] }` – dòng `{group, name, unitName, quantity, value, count}`. |
| `GET api/WasteReport/Export?month=` | Xuất `dash-waste` | Thêm sheet: Dinh muc vs thuc xuat, Theo mon, Kiem ke theo kho, Kiem ke theo nhom, Kiem ke mat hang, Huy hang; sheet Canh bao có dải + căn cứ. |

## Giao diện (`modules/waste.js`, màn `dash-waste`)
- 4 tab (`?tab=ov|std|iv|loss`): **Tổng quan** (như SCB-1.5 + đường chuẩn đã duyệt trên biểu đồ, cảnh báo ghi căn cứ dải) · **Chuẩn hao hụt** (3 thẻ, chip Tất cả / Sơ chế / Giao, bảng chọn dòng đủ phiếu, ô Đề xuất điền sẵn trung vị, nút **Gửi đề xuất (n)** → hộp xác nhận ngày áp dụng + ghi chú) · **Định mức vs thực xuất** (Từ / Đến ngày, Theo nguyên liệu / Theo món) · **Kiểm kê & hao hụt** (◀ tháng ▶, 3 thẻ, 4 bảng).
- `modules/approval.js`: nhãn loại `WASTE_STANDARD` / mục `dash-waste-std` = "Chuẩn hao hụt".

## Menu / quyền (nguồn `Seeds.Menu5.cs`)
- Mục mới **Phê duyệt › Chuẩn hao hụt** `#/wf-inbox?type=dash-waste-std` – người duyệt mặc định COO, CEO.
- `dash-waste`: Mua hàng (OPS-SCM) + Trưởng mua hàng (kế thừa) thêm quyền **Thêm** (= đề xuất chuẩn).
