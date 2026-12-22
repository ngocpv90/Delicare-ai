# UAT-E2E GV-2 / GV-3 / GV-1.6 / GV-1.7 – Kế hoạch giao vận tuần, đếm lại trên xe, đơn đổi số, tọa độ, mất sóng (D-213) – 22/12/2026

Nhánh `feat/GV-2-ke-hoach-xe` (từ main `8a7be755`, sau GV-1). **Chưa gộp main, chưa push.** Máy dev: API :5125 + FE :4200 + Job từ worktree nhánh (`tools/uat/start-uat.ps1 -NoHttps`), DB dev AppDelicare. Mockup: `docs/frontend-handoff/assets/ke-hoach-giao-van/index.html`.

## 1. Kết quả tổng

| Kiểm | Kết quả |
|---|---|
| `dotnet test` (toàn bộ) | **1230 / 1230 đạt** – gồm `Delivery/Gv2DeliveryPlanTests` (7), 4 test mới trong `Gv1DeliveryTests` (đếm lại, gửi lại khi mất sóng, đơn đổi số Giữ / Cập nhật, tọa độ GPS), `Frontend/EngineSyntaxTests` (mới – `node --check` mọi tệp engine) |
| `full-flow.http` (seed-demo, ngày 23/02/2027) | **260 / 260 đạt** |
| Deploy DB dev lần 2 (`Deploy-Database.ps1`) | Migration chạy 0 / 32; `CHECK menu / quyền: 0 lệch` |
| Đóng vai GV-2 (`tools/uat/gv-2.mjs --week 2027-01-04`) | **35 / 35 đạt** (mục 2) |
| Hồi quy GV-1 tài xế (`tools/uat/gv-1.mjs`, chuyến CX-270616-XE00319-01) | **25 / 25 đạt** (`GV-2/hoi-quy-gv-1.md`) |
| `responsive-audit` 7 cỡ (390 / 768 / 820 / 1024 / 1180 / 1366 / 1440) | OPS-LOG 4 màn + trang kế hoạch: 42 lượt · COO `log-plan`: 14 · SAL-SALES `log-plan`: 14 · OPS-DRV `log-my-trip` + Lịch tuần: 14 · **mọi màn OPS-KIT: 224** · **mọi màn OPS-LOG: 175** – **0 lỗi** (`GV-2/resp-audit-ops-log.md`) |
| Build FE (`npm run build`) | Xanh |

## 2. Các bước đóng vai (OPS-LOG → COO → OPS-LOG → OPS-DRV → SAL-SALES; quyền API OPS-KIT / OPS-DRV / COO / SAL-SALES)

| # | Bước | Kết quả | Ghi chú |
|---|---|---|---|
| 1 | Danh sách tuần có tuần 2027-01-04 | Đạt | 7 điểm · 7000 suất đăng ký |
| 2 | OPS-LOG lập kế hoạch tuần (theo tuyến cố định, Thứ Hai → Thứ Bảy) | Đạt | Đã lập kế hoạch: 6 chuyến. Điểm chưa có xe và cảnh báo ở tab Cảnh báo |
| 3 | Có ô ngày × ca có suất | Đạt | 2027-01-04 Trưa: 1000 suất, 1 chuyến, 0 điểm chưa có xe |
| 4 | Thêm chuyến xe thuê ngoài (120 suất, giờ xuất bến 06:30) | Đạt | Đã lưu kế hoạch |
| 5 | San tải tự động: tính đề xuất (không chặn) | Đạt | Không xe nào quá tải |
| 6 | SAL-SALES xem được chi tiết kế hoạch | Đạt |  |
| 7 | SAL-SALES gửi duyệt → bị từ chối 403 | Đạt |  |
| 8 | OPS-KIT không có quyền màn Kế hoạch giao vận → 403 | Đạt |  |
| 9 | OPS-DRV công bố → 403 | Đạt |  |
| 10 | COO sửa chuyến → 403 (chỉ xem + duyệt) | Đạt |  |
| 11 | OPS-LOG: danh sách tuần (tab Các tuần · Tuyến cố định · Tọa độ gợi ý) | Đạt |  |
| 12 | Danh sách tuần: không lỗi JS / 500 | Đạt |  |
| 13 | Tuyến cố định: không lỗi JS / 500 | Đạt |  |
| 14 | Tọa độ gợi ý: không lỗi JS / 500 | Đạt |  |
| 15 | OPS-LOG: chi tiết tuần – Cả tuần | Đạt |  |
| 16 | Cả tuần: không lỗi JS / 500 | Đạt |  |
| 17 | OPS-LOG: Theo ngày – chuyến, xe thuê, điểm chưa có xe, nút sắp / chuyển | Đạt |  |
| 18 | Theo ngày: không lỗi JS / 500 | Đạt |  |
| 19 | Hộp Thêm chuyến có chọn xe thuê ngoài | Đạt |  |
| 20 | Xe & tài xế: không lỗi JS / 500 | Đạt |  |
| 21 | Cảnh báo: không lỗi JS / 500 | Đạt |  |
| 22 | OPS-LOG gửi duyệt (cảnh báo không chặn) → Chờ duyệt | Đạt |  |
| 23 | Gửi duyệt: không lỗi JS / 500 | Đạt |  |
| 24 | COO: có Duyệt / Trả lại, không có nút sửa | Đạt |  |
| 25 | COO mở kế hoạch: không lỗi JS / 500 | Đạt |  |
| 26 | COO duyệt → Đã duyệt | Đạt |  |
| 27 | Hộp Phê duyệt (COO): không lỗi JS / 500 | Đạt |  |
| 28 | OPS-LOG công bố → Đã công bố, tạo chuyến cho ngày đã chốt đơn | Đạt |  |
| 29 | Công bố: không lỗi JS / 500 | Đạt |  |
| 30 | OPS-DRV: tab Lịch tuần (kế hoạch đã công bố) | Đạt |  |
| 31 | Lịch tuần tài xế: không lỗi JS / 500 | Đạt |  |
| 32 | SAL-SALES: xem kế hoạch, không có nút sửa / gửi / công bố | Đạt |  |
| 33 | SAL-SALES xem: không lỗi JS / 500 | Đạt |  |
| 34 | OPS-LOG mở log-route: không lỗi JS / 500 | Đạt |  |
| 35 | OPS-LOG mở log-execution: không lỗi JS / 500 | Đạt |  |

**35/35 bước đạt.**

## 3. Ảnh (1366 + 390, `GV-2/`)

| Ảnh | Vai | Nội dung |
|---|---|---|
| 01 | OPS-LOG | Danh sách tuần (Các tuần · Tuyến cố định · Tọa độ gợi ý) |
| 02 | OPS-LOG | Tuyến cố định |
| 03 | OPS-LOG | Tọa độ gợi ý từ GPS các lần giao |
| 04 | OPS-LOG | Kế hoạch tuần – Cả tuần (ngày × ca, thanh tải, cảnh báo) |
| 05 | OPS-LOG | Theo ngày – chuyến xe nhà / xe thuê, ▲▼, Chuyển xe, Sắp theo đường đi, Chạy thêm vòng |
| 06 | OPS-LOG | Hộp Thêm chuyến (xe thuê ngoài, tài xế xe thuê, giờ xuất bến, vòng) |
| 07 | OPS-LOG | Xe & tài xế (xe × ngày) |
| 08 | OPS-LOG | Cảnh báo (Mở ca này) |
| 09 | OPS-LOG | Đã gửi duyệt – Chờ duyệt (Rút lại) |
| 10 | COO | Duyệt / Trả lại trên trang kế hoạch, không có nút sửa |
| 11 | OPS-LOG | Đã công bố |
| 12 | OPS-DRV | Chuyến của tôi › Lịch tuần |
| 13 | SAL-SALES | Xem kế hoạch – chỉ xem |

## 4. Đối chiếu đề xuất anh duyệt (22/12/2026)

| Mục | Làm | Bằng chứng |
|---|---|---|
| GV-1.6 đếm lại trên xe | Hộp Giao suất: "Đếm trên xe khác số n?" → số đếm + lý do, lưu `DeliveryEvent.Quantity` (GAP-GV-02 – 1 cột); Sổ giao hàng hiện "đếm trên xe ±n" | test `P3_recount…`; ảnh hồi quy GV-1 |
| GV-1.7 nhãn đơn đổi số | Nhãn cam ở Xếp xe, Xếp hàng (bếp), thẻ điểm tài xế; nút hàng loạt **Giữ số / Cập nhật theo đơn**; Xếp lên xe hỏi lại 1 lần (không chặn) | test `P3_order_change_keep_plan…`; responsive OPS-KIT 224 lượt |
| Tọa độ + kg/suất (GAP-GV-03) | Sức chở giữ kg + `BusinessRules:DeliveryKgPerMeal`; tọa độ: ô nhập + "Cách 3 – theo GPS các lần giao" (người dùng xác nhận) + tab Tọa độ gợi ý (chọn nhiều) | test `P3_gps_of_past_deliveries…`; ảnh 03 |
| GV-2 (5 bảng, kế hoạch tuần) | Lập theo tuyến cố định / gần nhất, sửa chuyến / điểm, xe thuê, vòng, chép ngày, gửi duyệt → COO duyệt → công bố → sinh chuyến cho ngày đã chốt đơn; Lịch tuần tài xế | `Gv2DeliveryPlanTests` (7); bước 1–35 |
| GV-3.1 / 3.2 | Gợi ý xe gần nhất (đường chim bay), Sắp theo đường đi, San tải tự động (chuyển ít điểm nhất) | test balance; bước 5 |
| Mất sóng (GAP-GV-04) | Lưu tạm `localStorage` + `ClientEventId` (máy chủ bỏ trùng), có sóng tự gửi / Gửi ngay | test `P3_resending_offline…` |
| D-213 (p3) không chặn luồng | Mọi cảnh báo / đề xuất chỉ hiện; công bố được khi chưa duyệt ("chưa được duyệt" trong nhật ký) | bước 15, 18 |

## 5. Chưa làm / còn rủi ro
- Mất sóng: kiểm bằng test API (gửi lại cùng `ClientEventId` không nhân đôi); **chưa đóng vai trên trình duyệt ở chế độ ngoại tuyến** (Chrome offline) – rủi ro thấp, logic hàng đợi ở `log-trip.js` `send / flush`.
- "Giữ số kế hoạch" ở khung đơn đổi số của trang kế hoạch chỉ ẩn trên máy đang dùng (PROPOSED – không có cột lưu, D-213 p2).
- Bản đồ: không vẽ SVG như mockup (§4.5 cấm vẽ tay) – nút "Xem trên bản đồ" mở Google Maps theo thứ tự điểm.
- Đường đi / khoảng cách là **đường chim bay** (không gọi dịch vụ bản đồ ngoài).
- Chưa kiểm trên SQL Server 2022 thật (Docker) – test `SqlServer2022CompatibilityTests` xanh.
