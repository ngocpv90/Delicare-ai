# CT-1 – Công thức: tab Công thức của trang món (bảng cây), Áp dụng ngay, COO hậu kiểm (D-181)

Màn: **Món ăn › trang món** `menu-dish-detail?id=<món>` › tab **Công thức** (engine `modules/menu.js` – `APP.dishRecipeTab`). Bỏ màn *Công thức chế biến* khỏi menu: `menu-recipe` vào nhóm "mục quyền không lên menu" (`CHILD` trong `core/app.js`), ObjectMenu + quyền giữ nguyên; link cũ `#/menu-recipe?id=<công thức>` (thông báo, bot, đánh dấu trang) tra `Recipe/GetById` → mở trang món, tab Công thức; không có id → `menu-dish`. Khung API cũ, **không thêm bảng / cột** – hậu kiểm = `ApprovalRequest` loại `RECIPE_REVIEW`.

## API

| Việc | API (khung cũ) | Quyền | Ghi chú |
|---|---|---|---|
| Các phiên bản của món | `GET api/Recipe/GetByDishId?dishId=` | Xem `menu-recipe` (mục quyền) – Mua hàng (OPS-SCM / OPS-SCM-HEAD) nay được Xem `menu-dish` | mỗi phần tử: `recipe`, `listLine`, `costPerMeal`, `costComplete` + **mới**: `approvalRequestId`, `approvalScreenId`, `approvalStepName`, `approvalCanDecide` (bản Chờ duyệt), `reviewRequestId`, `reviewReason`, `reviewCanDecide` (bản đang hậu kiểm) |
| Kiểm ngày áp dụng + ảnh hưởng đơn mua | `GET api/Recipe/CheckApply?id=&effectiveFrom=yyyy-MM-dd` | Xem | trả `effectiveFrom`, `earliestDate`, `blocked` + `blockMessage`, `needsReview`, `reasonRequired`, `impactFrom/To`, `impactMeals`, `impactAmount`, `listImpact[{ingredientName, unitName, quantity, amount, lateQuantity, kind UP/DOWN}]`, `supplierCutoffTime`. Chỉ đọc |
| Áp dụng ngay | `POST api/Recipe/ApplyNow` (form: `Id`, `EffectiveFrom`, `Reason`) | Duyệt `menu-recipe` (COO) **hoặc** `menu-recipe-l1` (bếp trưởng) | bản Nháp (≥ 1 dòng) / Đã duyệt → khóa ngay; ⛔ ngày đã qua / đã có kế hoạch SX phát hành, thiếu lý do khi `reasonRequired`, món đang có bản Chờ duyệt, không có quyền (403 / 400). Không phải COO → tạo hậu kiểm RECIPE_REVIEW, thông báo "– đã báo COO hậu kiểm" |
| COO hậu kiểm: Đồng ý / Hoàn tác | `POST api/ApprovalRequest/Decide` (form: `Id` = `reviewRequestId`, `Approve` true/false, `Note` – bắt buộc khi Hoàn tác) | Duyệt `wf-inbox?type=menu-recipe` | Từ chối = **Hoàn tác về bản trước** (bản trước dùng lại, bản mới *Hết hiệu lực* "Hoàn tác bởi COO"). Không duyệt hàng loạt |
| Duyệt bản Chờ duyệt ngay trên tab | `POST api/ApprovalRequest/Decide` (`Id` = `approvalRequestId`) | theo `approvalScreenId` (cấp 1 `menu-recipe-l1` / cấp cuối `menu-recipe`) | như cũ; duyệt cấp cuối = khóa & áp dụng, ngày áp dụng tự lùi tới ngày sớm nhất hợp lệ |
| Tạo phiên bản / dòng / gửi duyệt / lưu nháp | `Recipe/CreateVersion` (`CopyFromRecipeId`), `RecipeLine/Insert` / `Update` / `Delete`, `Recipe/Submit` | như cũ | không đổi |
| Hộp duyệt + chi tiết | `ApprovalRequest/GetMyPending?type=menu-recipe`, `GetDetail?id=` | | loại mới "Hậu kiểm công thức" – tóm tắt: lý do, ⚠ nguyên liệu lệch (thành tiền), bản trước |
| Thẻ việc | `MyTask/GetMine` | | COO: `RECIPE_REVIEW` → `#/wf-inbox?type=menu-recipe`; Mua hàng: `RECIPE_CHANGED` "Công thức món … đổi từ dd/MM – n nguyên liệu" → `#/scm-purchase?tab=plan` |

## Giao diện (đã làm trong engine)

- Thanh trên: **+ Phiên bản mới** (Chép từ · Cách lưu *Nháp* / *Áp dụng ngay*) · công tắc **So sánh với bản đang áp dụng** · Mở tất cả / Thu gọn · giá vốn đang áp dụng / suất.
- Dòng phiên bản (bấm mở / gập): mã · số nguyên liệu · ngày lập / áp dụng · nhãn trạng thái + *Chờ COO hậu kiểm* + lý do · hiệu lực · tóm tắt khác biệt · giá vốn / suất ± % · nút theo quyền (Lưu nháp, Gửi duyệt, Áp dụng ngay, Duyệt cấp 1, Đồng ý / Từ chối, Hoàn tác về bản trước, Chép thành bản mới). Cột nút ghim bên phải khi bảng cuộn ngang (≥ 700 px).
- Dòng nguyên liệu: bản Nháp sửa trực tiếp (định lượng, hao hụt), nhãn *mới / bỏ / đổi* + số cũ gạch ngang khi so sánh, dòng thay thế ⇄, ô **+ Gõ tên nguyên liệu để thêm**.
- Hộp **Áp dụng**: ngày (mặc định ngày sớm nhất), dòng chặn / gợi ý ngày, bảng nguyên liệu lệch (tăng / giảm / muộn), ô lý do (bắt buộc khi cần), nút "Áp dụng từ dd/MM/yyyy".
