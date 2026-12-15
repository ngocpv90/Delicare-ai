# PM-2 (D-183) – Mua hàng: gộp Bảng giá NCC vào trang Nhà cung cấp / Nguyên liệu

Không API mới, không bảng / cột. Mockup: `docs/frontend-handoff/assets/gop-bang-gia-ncc/index.html`.

## Máy chủ
| Thay đổi | Chỗ |
|---|---|
| `#/scm-supplier-material` = tab của `#/scm-supplier` (giữ dòng quyền + IsActive = 1 – quyền giá máy chủ + người nhận job còn nguyên; không tính là màn; tìm kiếm "Nhà cung cấp › …") | `Model/Helper/MenuTabs.cs` |
| `PurchaseOrder/GetAll?IngredientId=` thêm `ingredientReceivedQuantity` (đã ghi sổ + chờ ghi sổ) | `PurchaseOrderService.GetAll` |
| `GoodsReceipt/GetAll?IngredientId=` thêm `ingredientInIntake` (Prep FULL: lô của dòng còn tồn ở khâu sơ chế) | `GoodsReceiptService.GetAll` |
| Job nhắc báo giá tháng: link `#/scm-supplier?tab=month` | `Jobs/SupplierQuoteMonthJobs.cs` |
| Cảnh báo NCC PRICE_EXPIRING: `scm-supplier-360?id=…&tab=price&eff=exp` | `SupplierService` |

## Giao diện (engine `src/assets/delicare/js`)
| Màn | Thay đổi | File |
|---|---|---|
| Thanh bên | bỏ mục Bảng giá NCC (`CHILD`, `TAB_OF`) | `core/app.js`, `core/store.js` |
| Đơn mua / Nhận hàng / Xuất kho / Đề nghị mua | bỏ khung *Lọc theo nguyên liệu* (`ingList` → `genericList`) | `modules/scm.js` |
| Đơn mua | bỏ lọc Trạng thái; dòng chỉ còn In; cột **Nhận hàng** → "Nhận ở Kho hôm nay ›" (`APP.goToday`); bỏ form nhận cũ (`receiveLive`) | `modules/scm.js` |
| Chi tiết đơn mua | bỏ nút Nhận hàng; khung "Nhận hàng làm ở Kho hôm nay › " | `modules/detail-scm.js` |
| Kho hôm nay | nhận `?tab=WAIT_RECEIVE&sup=<tên NCC>` | `modules/kho-today.js` |
| Danh sách NCC | tab Đang / Ngừng giao dịch; lọc Bảng giá; nút Báo giá tháng (nhãn chốt) + Xuất bảng giá; cột giá theo quyền | `modules/scm.js` |
| Trang NCC | tab Bảng giá nguyên liệu mới (GetMatrix): Hiệu lực, Mẫu báo giá, Gia hạn n, Quy về ĐVT kho, Thấp nhất NCC khác; nút Nhập báo giá Excel; `?tab=price&eff=exp` | `modules/supplier360.js` |
| Danh sách Nguyên liệu | lọc **Giá NCC** (6 cờ) + cột **Cần chú ý (giá)**; bỏ tab "Chưa có giá NCC" (trùng cờ) | `modules/group-panel.js` |
| Trang Nguyên liệu | tab Giá NCC (quyền giá): quy về ĐVT kho, so giá trước, tỷ lệ chia, đúng hẹn, Đặt ưu tiên, Chia tỷ lệ NCC…, + Thêm giá; tab mới **Đơn mua & nhận hàng**; ẩn chỉ số / cảnh báo giá khi không có quyền | `modules/detail-scm.js` |
| Dùng chung | `APP.priceMatrix / priceOpen / priceNew / pricePref / priceExtend / priceAlloc / priceExportCsv / quoteImport / quoteTemplate / quoteMonthState`; route cũ chuyển về Nhà cung cấp | `modules/supplier-price.js` |
| Kế hoạch mua / Phiếu mua | bỏ mục "Bảng giá & thời gian NCC giao"; chữ trỏ Nguyên liệu › Giá nhà cung cấp | `modules/purchase-plan.js`, `modules/purchase-slip.js` |
