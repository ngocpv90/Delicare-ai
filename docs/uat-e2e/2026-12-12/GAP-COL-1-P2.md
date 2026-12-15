# Biên bản kiểm GAP-COL-1 đợt P2 – chuyển nốt thẻ ghi chú sang cột thật / nhật ký (12/12/2026)

DB dev (LocalDB AppDelicare), API UAT cổng 5125 + FE dev 4200 (`-KitchenStore -KitchenReceive`), tài khoản `uat.*` (không phải admin). Chưa kiểm SQL Server 2022 thật.

## 1. Chuyển dữ liệu (DB dev, chạy thật)

| Bước | Kết quả |
|---|---|
| Migration `20261212_02_note_tag_columns_p2.sql` (lần 1) | Thêm cột + đổ từ thẻ: phiếu xuất theo ca 232 (đều khớp kế hoạch) · số suất đơn giao 123 · số gợi ý dự báo 792 · nhu cầu tính dòng đề nghị 156 · lý do đơn phát sinh 4 · lệnh bổ sung 14 · phiếu trả NCC 2 · ca đổi sau chốt 2 · loại bao bì phiếu thu hồi 49 · xuất bao bì / đề nghị bao bì / vượt tỷ lệ thay thế / đơn bù: 0 (DB dev chưa có) |
| Migration lần 2 | 0 việc (14 × "0 rows affected") |
| `DB/scripts/GAPCOL1_strip_note_tags_p2.sql` DryRun → chạy thật | DryRun khớp số đổ; gỡ thẻ: phiếu xuất 232 · đơn giao 123 · dự báo 792 · đề nghị 156 · đơn phát sinh 4 · lệnh bổ sung 14 · ca 2 · trả NCC 2 · thu hồi 49; **chuyển nhật ký**: 19 đơn (dòng lệch dự báo / lệch TB 4 tuần / sau giờ chốt → AuditChange) · 5 kế hoạch (AutoRun → AuditChange); lần 2 = 0 |
| `CHECK_menu_permission.sql` | 0 |

## 2. Đóng vai theo vai trò (API, `node gc2.mjs`) · 16 / 16 đạt

Ghi chú dữ liệu thử `[DEMO] GAP-COL-1 P2`.

| # | Vai trò | Việc | Thực tế | Kết quả |
|---|---|---|---|---|
| 1 | uat.ops-wh | Xuất kho cả ca – danh sách nhóm theo ca | 200 · 29 nhóm · vd [XUAT_CA:KS-261211/TRUA] (1 nháp / ? phiếu) | Đạt |
| 2 | uat.ops-wh | Danh sách phiếu xuất (200 phiếu mới nhất): ghi chú không còn thẻ [XUAT_CA:] / [XUAT_BB:] | 200 phiếu · có thẻ: 0 | Đạt |
| 3 | uat.ops-log | Đơn giao: số suất từ cột MealQuantity, ghi chú sạch thẻ [SUAT:] | 50 đơn · có số suất 50 · có thẻ 0 | Đạt |
| 4 | uat.ops-log | Thu hồi bao bì: loại bao bì từ cột PackagingType | 200 · 50 phiếu · có loại 50 · ghi chú có thẻ 0 | Đạt |
| 5 | uat.sal-head | Ma trận dự báo tuần 21–27/12 (gợi ý từ cột) | 200 · có thẻ [GOI_Y=]: false | Đạt |
| 6 | uat.sal-sales | Đơn ngày 09/12: đơn phát sinh hiện lý do (cột), không còn thẻ | 200 · 3 đơn phát sinh · vd "Khách đặt thêm" · có thẻ false | Đạt |
| 7 | uat.ops-wh | Lập phiếu trả NCC 1 [DEMO] kg B23A lô LO-261124-NC00026-01 | 200 TH-261212-F0F2 · trạng thái Chờ NCC xác nhận · tiền 15000 | Đạt |
| 8 | uat.ops-scm | Ghi NCC không nhận mà không có lý do | 400 Ghi lý do NCC không nhận | Đạt |
| 9 | uat.ops-scm | Mua hàng ghi NCC không nhận | 200 · NCC không nhận · Lưu thông tin thành công | Đạt |
| 10 | uat.ops-wh | Sau khi NCC không nhận: phiếu đóng, lô về trạng thái cũ, mô tả sạch thẻ | NCC không nhận · lô  · có thẻ false | Đạt |
| 11 | uat.ops-wh | Lập phiếu thứ 2 (TH-261212-26E3) rồi hủy khi còn chờ NCC | 200 · Đã hủy · Lưu thông tin thành công | Đạt |
| 12 | uat.fin-hr | Lưới phân ca tuần 07–13/12: ô đổi sau chốt | 200 · 2 ô · "changedFrom":"HC→SANG_6H", "changedFrom":"HC→SANG_6H" | Đạt |
| 13 | uat.fin-hr | Bảng công tháng 12 mở được (bổ sung giờ đọc nhật ký + dòng cũ) | 200 · 235 nhân viên · ô bổ sung 0 | Đạt |
| 14 | uat.ops-plan | Kế hoạch SX – tab Nhật ký tự động (07–20/12) | 4 ngày có lời ghi · vd KS-261207: 07:20 07/12/2026 Hệ thống KHÔNG tự phát hành – chờ COO duyệt: Món chưa có công thức khóa: Canh me chua | Đạt |
| 15 | uat.coo | Hộp duyệt COO: kế hoạch bị giữ (chờ COO duyệt) | 4 việc · kế hoạch 1 · Ngày 13/12 · 74.283 phần món · 21 món | Đạt |
| 16 | uat.ops-scm | Bảng kế hoạch mua 14–20/12 | 200 · có thẻ [tính=]: false | Đạt |

Ghi chú: lần chạy đầu kịch bản cho `uat.ops-wh` bấm "NCC không nhận" để thử chặn – máy chủ cho làm vì quyền Xác nhận là **Sửa** trên màn Trả hàng NCC mà Kho cũng có (thiết kế ACC-5 có sẵn, không thuộc P2) → phiếu TH-261212-F45E đóng "NCC không nhận", lô về Sẵn dùng. Kịch bản sửa cho đúng vai (Mua hàng xác nhận) rồi chạy lại 16 / 16. Xem mục 5.

## 3. Phần chỉ kiểm bằng test (DB dev không có dữ liệu)

Xuất bao bì khi đóng gói + đề nghị mua bao bì thiếu (`PackagingNormTests` – cột IssueKind PACKAGING / ShiftCode / MealType / Portions, khóa ShiftDate + ShiftCode); đơn bù do phản ánh (`CompensationOrderTests`, `SalesOverviewTests`, `BillingStatementTests`, `MealMarginUi627Tests`, `AccountingVoucherTests` – cột CustomerComplaintId); bổ sung giờ chấm công ghi nhật ký (`AttendanceBoardUi638Tests`); lý do đơn phát sinh ở cột (`OrderDayTests`); dữ liệu phiếu trả NCC ở cột (`SupplierReturnTests`); nhật ký lệch / sau giờ chốt (`OrderTests`, `ContractForecastTests`, `ContractForecastSqlServerTests`); kế hoạch chờ COO duyệt (`ApprovalHubTests`, `ApprovalMilestoneTests`, `ProdOverviewTests`, `AutoPlanAfterLockTests`).

## 4. Giao diện – responsive-audit (4 cỡ 390 / 820 / 1180 / 1440, gồm luật chữ kỹ thuật)

| Màn | Vai trò | Lượt | Lỗi |
|---|---|---:|---:|
| `prod-plan` (+ tab Nhật ký tự động) | uat.ops-plan | 4 | 0 |
| `log-route` (Điều phối giao hàng – số suất đơn giao) | uat.ops-log | 4 | 0 |
| `hr-shift-assign` | uat.fin-hr | 4 | 0 |
| `hr-attendance` | uat.fin-hr | 4 | 0 |
| `crm-order` (màn + hộp thoại Thêm) | uat.sal-sales | 8 | 0 |
| `acc-voucher` | uat.fin-acc | 4 | 0 (lần đầu 3 lượt lỗi có sẵn: tiêu đề cột «Số Delicare» viết hoa từng chữ → sửa «Số chứng từ Delicare», chạy lại 0) |

## 5. Còn lại / ghi nhận

- Quyền "Xác nhận NCC đồng ý / không nhận" phiếu trả NCC = quyền **Sửa** màn Trả hàng NCC → Kho (OPS-WH) cũng bấm được. Có sẵn từ ACC-5, không đổi trong P2; nếu cần tách cho riêng Mua hàng → tách quyền riêng (ghi DECISIONS).
- Dòng chấm công cũ có thẻ `[BỔ SUNG]` giữ nguyên (sổ chỉ ghi thêm – không sửa); máy chủ vẫn đọc.
