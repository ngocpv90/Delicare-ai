# XNK-1 – Làn D: chứng từ, UAT, tài liệu (XNK-1.7 · 1.8 · 1.9)

Nhánh `feat/XNK-1d` (từ XNK-1.0 `7753ae21`), worktree `wt-xnk-d`.

## Kế hoạch
1. XNK-1.7 BE: hàm chung `XnkActorRules` lấy người làm từng bước (nhận NCC, sửa số nhận, cân sau sơ chế, nhập kho, xuất, bếp nhận, hủy) từ dữ liệu sẵn có; gắn vào `GetDetail` / bản in phiếu nhận, phiếu xuất; API danh sách `GetActorList`.
2. XNK-1.7 FE: cột **Người làm** ở Chứng từ kho (tab Nhận hàng / Xuất kho), khối Người làm ở trang chi tiết phiếu nhận, hộp chi tiết phiếu xuất (cột Bếp nhận, In phiếu).
3. Test xUnit (in-memory).
4. XNK-1.8: kịch bản `tools/uat/xnk-1-e2e.mjs` + biên bản `docs/uat-e2e/2026-12-23/XNK-1.md`.
5. XNK-1.9: HDSD 05 Kho, 07 Bếp, UAT_ROLES (+ nguồn `check-roles.mjs`), bảng full-flow trong biên bản.

## Đã làm
| Commit | Nội dung |
|---|---|
| `ff7c18b2` XNK-1.7 | `Model/Model/XnkDocActorModels.cs` (bước + nhãn, partial bổ sung detail model); `Services/Implement/XnkActorRules.cs`; `MaterialIssueService.Actors.cs`, `GoodsReceiptService.Actors.cs` (`GetActorList(fromDate)` mặc định 90 ngày); `I*Service.XnkD.cs`; `*Controller.XnkD.cs` (`GET api/MaterialIssue/GetActorList`, `GET api/GoodsReceipt/GetActorList` – quyền Xem scm-issue / scm-gr theo PermissionConvention); 1 dòng gọi `FillIssueAsync` / `FillReceiptAsync` trong `GetDetail` (+ `GoodsReceiptService.GetOverview`); `PrintService` bản in phiếu nhận / xuất; test `Tests/Inventory/Xnk1DActorTests.cs` (5 test) |
| `a4f96df1` XNK-1.7 | FE `modules/kho-docs.js` (cột Người làm, tìm, Excel; hộp chi tiết phiếu xuất gọi `MaterialIssue/GetDetail`: cột Bếp nhận, khối Người làm, In phiếu), `modules/detail-scm.js` (khối Người làm, chữ nhỏ ở dòng: sửa số nhận / cân sau sơ chế / nhập kho); ghi chú bước Nhập kho cho hàng sơ chế |
| `a8caa9a7` XNK-1.8 | `tools/uat/xnk-1-e2e.mjs`, `docs/uat-e2e/2026-12-23/XNK-1.md` |
| `1fa4a305` XNK-1.9 | HDSD `05_KHO.md` mục 19, `07_BEP_SAN_XUAT.md` mục 9, `UAT_ROLES.md` + `tools/uat/check-roles.mjs` (luồng XNK-1, dòng L6) |

Nguồn dữ liệu từng bước (không thêm bảng / cột):
- Lập phiếu / Nhận hàng từ NCC = `CreatedBy/CreatedDate` phiếu. Người xuất = giao dịch `ISSUE` đầu tiên của phiếu. Nhập kho = giao dịch `RECEIPT` đầu tiên tham chiếu `GoodsReceipt`; Nhập kho sau sơ chế = `RECEIPT` tham chiếu `PrepOrder`.
- Bếp nhận = `MaterialIssue.KitchenReceivedBy/KitchenReceivedDate` (GAP-XNK-01), số = `MaterialIssueLine.ReceivedQuantity`. Phiếu bao bì không có bước này.
- Sửa số nhận = `AuditChange` `GoodsReceiptLine` "Modified" có `ReceivedQuantity: From … to …` (bỏ lượt Added); Cân sau sơ chế = `AuditChange` `OutputQuantity` của `PrepOrderLine` (bỏ lượt ghi sổ – cùng cách `PrepOrderService.WeigherAsync`); Hủy = `AuditChange` "to 'Cancelled'".
- Vai trò = nhóm chính (`PrimaryGroupId`) của user, không có thì các nhóm `UserClaim`. Không có dữ liệu → "–" (không lấy ModifiedBy để đoán).

## Kiểm tra
- `dotnet build AppDelicare/AppDelicare.sln`: đạt (chỉ cảnh báo cũ).
- `dotnet test --filter Xnk1DActorTests|PrintTests|Kho4DocsTests|LotTagTests|LotxIssueTests`: 21/21; `--filter Inventory|GoodsReceipt|Receiving|Security|Permission|Swagger`: 202/202; sau sửa cuối `Xnk1DActorTests|PrintTests` 8/8; `KnowledgeHelpAi22Tests|CatalogMenuTests|Role2MatrixTests` (đụng HDSD) 11/11.
- `node --check` kho-docs.js, detail-scm.js, xnk-1-e2e.mjs, check-roles.mjs: đạt.
- API làn D chạy thật trên DB dev (cổng 5134): `GetActorList` 1192 phiếu xuất / 49 ms, 886 phiếu nhận / 131 ms; chi tiết trả đúng bước, phiếu cũ Bếp nhận "–". `xnk-1-e2e.mjs` chế độ kiểm (không ghi) `--day 2026-12-23`: **18 đạt / 0 lỗi**, làn B tự nhận "chưa gộp".
- **Chưa** mở FE trên trình duyệt / chưa chạy `responsive-audit.mjs` (luật làn: không `ng build`) → làm ở bước gộp.

## Quyết định tự chọn
1. **Cột Người làm ở danh sách lấy thế nào?** (a) sửa SP `uspGoodsReceipt_GetAll` / `uspMaterialIssue_GetAll` thêm cột – một lần gọi, nhưng đụng SP CodeGen + scripts.order, dễ xung đột làn C; (b) FE tự tra tên user từ Store – không có vai trò / giờ bếp nhận; (c) **API riêng `GetActorList?fromDate`** trả bước theo Id, FE ghép theo Id. → **Chọn (c)**: đúng D-218 i (tên + vai trò + giờ), không đổi tồn / giá, người dùng không thêm thao tác, không đụng SP / file làn khác; đổi lại thêm 1 lượt gọi (đo 49–131 ms trên 90 ngày).
2. **Người sửa số / cân / hủy lấy từ đâu?** (a) `ModifiedBy` – sai khi có người sửa việc khác sau đó; (b) cột mới – cấm; (c) **AuditChange** (ghi tự động mọi lần CommitAsync, có giá trị cũ → mới). → **Chọn (c)**, không có thì "–" (không đoán).
3. **Sửa file chung thế nào?** (a) sửa thẳng model / interface / controller; (b) model mới song song – FE phải gọi 2 API; (c) **partial** (thêm đúng chữ `partial` vào 4 model, 2 interface, 2 controller) + file `.XnkD.cs` / `.Actors.cs`. → **Chọn (c)**: dấu chân nhỏ nhất, gộp ít xung đột.
4. **Trang chi tiết phiếu nhận dùng `GetOverview`** (ngoài phạm vi "GetDetail / Print") → thêm 1 dòng `FillReceiptAsync` vào `GetOverview`, vì FE `detail-scm.js` đọc từ đó; không đổi gì khác.

## Yêu cầu chéo
- **Làn C (sửa số nhận):** sửa `GoodsReceiptLine.ReceivedQuantity` phải đi qua `CommitAsync` (để có AuditChange `ReceivedQuantity: From … to …`). Nếu làn C ghi kiểu khác (bút toán điều chỉnh với `ReferenceType` riêng, lý do ở `Note`) → báo tên ReferenceType để em đọc thêm lý do sửa vào bước QTY_EDITED. **Sau gộp (XNK-1.9):** làn C ghi `AuditChange` riêng (Action "ReceiveAdjust" trên dòng phiếu nhận, `Changes` = "Sửa số nhận: cũ → mới · Lý do") + bút toán ADJUSTMENT tham chiếu phiếu nhận (`GoodsReceiptService.Xnk.cs` `AdjustReceived`); chi tiết phiếu nhận đọc bước Sửa số nhận từ AuditChange đó.
- **Làn C:** nếu đổi `uspGoodsReceipt_GetAll` thì không ảnh hưởng làn D (làn D không sửa SP).
- **Chủ `PrepOrderService`:** đưa `WeigherAsync` thành `internal static` dùng chung để `XnkActorRules.WeighersAsync` gọi lại (hiện là bản sao, khác ở chỗ không lấy ModifiedBy dự phòng).
- **Làn B (bếp nhận / xử lý lệch):** nếu có người xử lý lệch theo dòng (Kho xuất sai / Hao hụt) → em thêm bước "Xử lý lệch" vào chi tiết + bản in phiếu xuất sau gộp. Bếp nhận phải ghi `KitchenReceivedBy/Date` + `ReceivedQuantity` (đã đọc sẵn).
- **`scm.js` (không phải file làn D):** trang chi tiết chung `#/scm-issue?id=` chưa hiện Người làm – cần 1 khối `ListActorStep` khi gộp (hộp chi tiết ở Chứng từ kho đã có).
- Không đụng `deploy/db/scripts.order`, ConstantHelper*, core/*.js, app.css, Seeds.

## Kịch bản `tools/uat/xnk-1-e2e.mjs`
```
# mật khẩu: biến UAT_PASSWORD hoặc tools/uat/uat.local.env (không in ra)
node tools/uat/xnk-1-e2e.mjs --base http://localhost:5125 --day 2027-04-22            # chỉ kiểm, không ghi
node tools/uat/xnk-1-e2e.mjs --base … --day 2027-04-22 --yes --merged all [--fe http://localhost:4200] [--only 1,4,7] [--out <thư mục>]
```
- Ghi kết quả `ket-qua.json` / `ket-qua.md` vào `docs/uat-e2e/2026-12-23/XNK-1/<ngày>` (mặc định). Dữ liệu ghi gắn tiền tố **XD**, ngày từ 2027-04-22; không xóa dữ liệu người khác.
- Bước phụ thuộc làn chưa gộp ghi **CHỜ** (`--merged A,B,C` hoặc tự dò làn B qua thông báo "Tính năng chưa được nâng cấp").
- **Còn chờ:** A – tự giữ chỗ / tự thêm vào phiếu ca, nhiều kho, tăng / giảm suất (Lấy số mới), tách phiếu xuất thêm; B – bếp nhận cả ca, lệch > 2 % xử lý, hủy phiếu khi bếp chưa nhận; C – 2 loại hàng, chặn quá hạn, quy đổi đơn vị, giao thiếu từng món, sửa số nhận (tên API chốt sau gộp).

## Chưa làm / còn rủi ro
- Chưa chạy bản ghi (`--yes`) đủ chuỗi cho ngày 2027-04-22: cần kế hoạch đã phát hành cho ngày đó (chạy sau gộp cả 3 làn, trên nhánh gộp).
- Chọn hàng khô / hàng tươi trong kịch bản dựa vào dữ liệu nguyên liệu (cờ cần sơ chế, kiểu bảo quản) – dữ liệu dev đổi thì có thể bỏ qua tình huống.
- Không có `uat.ops-plan` (D-202): kế hoạch do `uat.sal-sales` phát hành, `uat.coo` duyệt.
- FE chưa kiểm trên trình duyệt + `responsive-audit.mjs` (cột Người làm `minor` – ẩn ở điện thoại); làm ở bước gộp.
- Người sửa số nhận phụ thuộc cách làn C ghi (xem Yêu cầu chéo).
- Trạng thái: **PARTIAL** đến khi gộp + chạy kịch bản đủ + kiểm giao diện.
