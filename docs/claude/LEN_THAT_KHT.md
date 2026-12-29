# Kế hoạch lên thật – Kế hoạch tuần, định lượng 1 suất, yêu cầu đặc biệt (KHT-ALL, D-224, D-227 → D-230)

> Người đọc: anh (PO) và người vận hành server. Chỉ làm khi anh ra lệnh riêng. Em **không** gộp product / main, **không** push, **không** triển khai, **không** chạy script lên DB thật.
> Bằng chứng thử: `docs/claude/UAT_KE_HOACH_TUAN.md` (U1 → U31, bảng đối chiếu yêu cầu).

## 1. Lên gì

| Phần | Nội dung | Công tắc |
|---|---|---|
| Kế hoạch tuần (D-228, D-229) | Một màn 4 bước thay hai mục **Thực đơn tuần** và **Đăng ký suất tuần** trên menu. Duyệt hai cấp COO → Tổng giám đốc. Doanh thu và lãi chỉ hiện cho quyền `week-plan-money`. | `BusinessRules:WeekPlan:Enabled` |
| Định lượng 1 suất (D-230 a → j) | Định lượng chín 1 suất trên tab Công thức. Mua, nấu, giá vốn và phiếu chia suất tính theo gam. | `BusinessRules:DishPortion:Enabled` |
| Yêu cầu đặc biệt (D-230 k → x) | Khách xin tăng định lượng hoặc đổi menu theo điểm giao. Tổng giám đốc duyệt. Yêu cầu hết hạn lúc 20:00. | cả hai công tắc |
| Sửa lỗi không phụ thuộc công tắc | Sau khi lên luôn có hiệu lực, kể cả khi công tắc tắt:<br>• Kế hoạch mua không mua trùng hàng đã nhận còn giữ chờ khai lại danh mục (979bc5db).<br>• Giá vốn tạm tính và lãi gộp theo giá chuẩn có hiệu lực **đúng ngày ăn** (a2e0dfa5, c52086f9).<br>• Chặn gửi trùng yêu cầu đổi món cùng ô (3ed9b915). | — |

Nhánh: `feat/KHT`, tính từ `product` 0472de11. Commit cuối của lượt thử ghi ở `UAT_KE_HOACH_TUAN.md` mục 1.

## 2. Thay đổi DB (một bảng, một cột – D-230 y)

- Chỉ có một migration mới: `DB/migrations/20261227_01_dish_portion_size.sql`. Nó thêm bảng `MealSpecialRequest` và cột `Recipe.PortionSize`.
  - Đã kiểm trên DB thử: không bảng hay cột nào khác bị thêm (bằng chứng ở `UAT_KE_HOACH_TUAN.md`, dòng D-230 y).
- Seed menu / quyền chạy qua `deploy/db/scripts.order`, như mọi lần lên: `ObjectMenu_seed`, `UserRole_seed`, `Z_Menu_sync`; cuối cùng `Deploy-Database.ps1` / `db-init.sh` tự chạy `CHECK_menu_permission.sql`.
  - Phần thêm: mục Kế hoạch tuần, mục quyền `week-plan-money`, 4 mục duyệt `wf-inbox?type=week-plan-*`.
  - Hai mục cũ **giữ nguyên dòng và quyền**. Chỉ giao diện ẩn chúng khi bật công tắc.
- Script lùi DB: `DB/scripts/DLM1_portion_size_rollback.sql`.
  - Chỉ chạy tay khi anh yêu cầu.
  - Nếu bảng `MealSpecialRequest` đã có dữ liệu thì script tự dừng.
  - Bình thường **không cần lùi DB**: tắt công tắc là đủ (mục 6).

## 3. Trước ngày lên

1. Anh duyệt bảng U1 → U31 và bảng đối chiếu yêu cầu.
2. **Bếp xác nhận định lượng** bằng tệp `docs/dlm/DLM0_BEP_XAC_NHAN_DINH_LUONG.xlsx`.
   - Từng món ghi rõ cân **chín** hay cân **sống**, và số gam 1 suất.
   - Em **không** sửa số liệu công thức thật. Bếp xác nhận xong thì nhập trên tab Công thức.
   - Chưa xác nhận thì **chưa bật** `DishPortion`. `WeekPlan` vẫn bật được độc lập.
3. Chọn giờ lên **sau mốc chốt tuần thứ Sáu 20:00** (thứ Bảy hoặc Chủ nhật), để không rơi vào lúc Kinh doanh đang sửa số tuần sau.
4. Kiểm mỗi nhóm duyệt có người:
   - nhóm COO có người duyệt cấp 1;
   - Tổng giám đốc có tài khoản duyệt cấp 2;
   - `CeoDelegateGroups` để trống nếu chưa có người duyệt thay.

## 4. Các bước lên (người vận hành, có anh)

1. **Sao lưu DB thật** theo `deploy/README.md`. Chỉ dùng script, không chuyển `.bak` giữa SQL Server 2025 và 2022 (D-61).
2. Anh gộp `feat/KHT` vào `product` (lệnh riêng của anh), rồi build image `api`, `job`, `web`.
3. Chạy `db-init`, hoặc `deploy/db/Deploy-Database.ps1`:
   - migration `20261227_01` chạy 1 lần;
   - seed chỉ thêm phần chưa có;
   - `CHECK_menu_permission.sql` phải ra **0 dòng lệch**.
4. Khởi động `api` và `job` với **cả hai công tắc tắt** (mặc định `WEEKPLAN_ENABLED=false`, `DISHPORTION_ENABLED=false` trong `.env`). Kiểm nhanh:
   - `/health` = 200;
   - đăng nhập một tài khoản Kinh doanh và một tài khoản Bếp: menu vẫn có Thực đơn tuần, Đăng ký suất tuần, không có Kế hoạch tuần;
   - mở Thực đơn tuần và Đăng ký suất tuần của tuần đang chạy: số suất và tiền như trước khi lên.
5. **Bật** trong `.env`: `WEEKPLAN_ENABLED=true` và, nếu bếp đã xác nhận, `DISHPORTION_ENABLED=true`.
   - Khởi động lại **cả `api` và `job`**: hai công tắc đọc chung khối biến môi trường. Job hết hạn yêu cầu 20:00 và job nhắc duyệt chạy ở `job`.
   - Không đặt `BusinessRules:TestClockNow` ở server. Đồng hồ giả này chỉ dùng cho bản thử; mã đã bỏ qua nó khi môi trường là Production.

## 5. Kiểm sau khi bật (15–30 phút, đúng vai)

| # | Vai | Kiểm | Mong đợi |
|---|---|---|---|
| 1 | Kinh doanh, Bếp trưởng, Kế hoạch | Menu trái, ô tìm chung | Có **Kế hoạch tuần**, không còn hai mục cũ. Tìm "Thực đơn tuần" không ra màn. |
| 2 | Kinh doanh | Kế hoạch tuần › tuần đang chạy (lập kiểu cũ) | Đúng tuần, đúng bước. Số suất và tiền bằng số trước khi bật (U29: bật / tắt không đổi số nào). |
| 3 | Kinh doanh | Liên kết cũ trong Việc của tôi và chuông thông báo | Mở Kế hoạch tuần đúng tuần, đúng bước (U28). |
| 4 | Bếp, Kho, Giao nhận, Nhân viên an ninh | Không có quyền xem tiền | Không thấy doanh thu / lãi (U27). |
| 5 | COO, Tổng giám đốc | Phê duyệt › Chờ tôi duyệt | Có mục duyệt thực đơn tuần, kế hoạch tuần, yêu cầu đặc biệt. |
| 6 | Bếp trưởng | Bếp hôm nay, phiếu chia suất ngày mai | Số suất như trước. Khi bật `DishPortion`, có thêm dòng gam / kg. |
| 7 | Quản trị | Log `api`, `job` 30 phút đầu | Không có lỗi 500 hay ngoại lệ mới. |

## 6. Lùi (nếu có sự cố)

1. Đặt `WEEKPLAN_ENABLED=false`, `DISHPORTION_ENABLED=false` rồi khởi động lại `api` và `job`. Không cần lùi DB.
2. Kết quả U30 (cùng DB, cùng giờ, 32 lệnh đọc của 6 vai):
   - nhánh đã tắt công tắc khớp product 0472de11 ở bếp, chia, giao, đối soát, bảng kê, giá vốn;
   - chỉ khác ở các chỗ sửa lỗi có chủ đích tại mục 1;
   - menu trở lại hai mục cũ; địa chỉ cũ mở màn cũ;
   - `#/week-plan` hiện thông báo "Kế hoạch tuần đang tắt".
3. Dữ liệu tạo ra trong lúc bật vẫn còn: yêu cầu đặc biệt, định lượng mới, kế hoạch đã duyệt. Khi tắt, mua / nấu / giá vốn **không** tính phần định lượng riêng nữa.
   - Nếu tắt sau khi đã có yêu cầu định lượng được duyệt cho ngày chưa nấu, báo Bếp trưởng và Mua hàng kiểm lại số mua của những ngày đó.
4. Chỉ lùi DB (`DLM1_portion_size_rollback.sql`) khi anh yêu cầu, sau khi đã tắt cả hai công tắc.

## 7. Rủi ro còn lại

Danh sách đầy đủ ở `UAT_KE_HOACH_TUAN.md` mục "Chưa làm / còn rủi ro". Các điểm chính:
- Chưa kiểm trên SQL Server 2022 thật bằng Docker (máy dev chưa có Docker – D-61). Test `SqlServer2022CompatibilityTests` xanh.
- `Menu4SqlServerTests.Document_lists_filter_by_ingredient_on_sql_server` không đạt do dữ liệu DB dev. Product 0472de11 cũng không đạt y hệt, không phải lỗi của nhánh.
- Bếp chưa xác nhận định lượng chín / sống (mục 3.2).
