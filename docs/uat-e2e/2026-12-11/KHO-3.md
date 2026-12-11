# Biên bản kiểm KHO-3 (11/12/2026) – Nhập hàng có sơ chế (D-182, mockup `nhap-hang-so-che-kho` bản 4)

Môi trường: DB dev AppDelicare (LocalDB), API UAT cổng 5125, FE dev 4200. Chưa kiểm SQL Server 2022 thật.

## 1. Quét giao diện theo vai (`tools/ui-check/responsive-audit.mjs`, 7 độ rộng 1366 · 1180 · 1024 · 900 · 820 · 768 · 390, chế độ `Prep:Mode = MEASURE`)
| Vai (tài khoản) | Màn | Lượt đo | Lỗi |
|---|---|---:|---:|
| Nhân viên kho (uat.ops-wh) | Kho hôm nay (+ chi tiết mặt hàng), Nhận hàng, Tồn kho (5 tab), Chuyển kho, Kiểm kê, Hủy hàng | 79 | 0 |
| Tổ sơ chế (uat.ops-kit) | Sơ chế hôm nay | 7 | 0 |
| QA (uat.qa) | Sổ kiểm tra hàng nhập | 7 | 0 |
| NV kho bảo quản (uat.ops-kstore) | Kho bảo quản hôm nay, Chuyển kho, Hủy hàng | 23 | 0 |
| Trưởng kho / COO (uat.ops-scm-head) | Tình trạng kho, Hủy hàng, Kiểm kê, Tồn kho | 49 | 0 |

Chế độ `Prep:Mode = FULL` + `KitchenStore:Enabled` (UAT bật tạm): Kho hôm nay, Nhận hàng, Tồn kho, Hủy hàng (uat.ops-wh), Sơ chế hôm nay, Kho bảo quản hôm nay, Tình trạng kho – 4 cỡ 390 / 820 / 1180 / 1440: 0 lỗi; ảnh 1440 đã xem (bảng NCC × tiến độ, 6 tab có số, Ngày ‹ ›, lọc NCC / Tem, "9/26 mặt hàng đã nhập kho").
Sau kiểm: UAT trả về `Prep:Mode = MEASURE` (mặc định appsettings).

## 2. Luồng nghiệp vụ (test tự động – `dotnet test` 1117/1117)
- `Kho3IntakeTests`: nhận hàng FULL tự giao sơ chế (bỏ tích = để lại), GetIntake theo chặng, tách nhiệm nhập kho (người cân ≠ người nhập), cân kiểm khi hao hụt lệch, tách hàng lỗi → sự cố NCC.
- `Kho3UndoTests`: Hoàn tác nhận hàng / giao sơ chế / nhập kho trong cửa sổ, chặn người khác và khi đã sang bước sau.
- full-flow.http 226/226.

## 3. Chưa kiểm / còn rủi ro
- Chưa bấm tay trọn luồng FULL trên trình duyệt bằng nhiều tài khoản (nhận → QA Đạt → cân sau → nhập kho → in tem PDF) – dữ liệu UAT hôm nay chủ yếu "Chờ nhận"; luồng đã phủ bằng test máy chủ.
- Kiểm kê chưa đếm riêng hàng Đang nhập – sơ chế (quy tắc mới #13) – máy chủ chưa làm.
- Xác nhận hủy hàng vẫn có hộp xác nhận (chưa có API hoàn tác hủy).

## Bổ sung 12/12/2026 – làm nốt phần PARTIAL
| Hạng mục | Kiểm | Kết quả |
|---|---|---|
| Kiểm kê bỏ hàng Đang nhập khỏi dòng kiểm, hiện riêng (ListIntake), thêm dòng / quét lô Đang nhập bị chặn | `Kho3IntakeTests` (FULL) | Đạt |
| Dưới tồn tối thiểu: sơ chế 8 kg ÷ (1 − 20 %) = 10 kg nhận; 40 kg Đang nhập = "Đã đặt, chờ về" | `Kho3IntakeTests` | Đạt |
| Hạn lô sau sơ chế = nhập kho + ShelfLifeDays (không dùng KitchenHoldHours) | `Kho3IntakeTests`, `PrepOrderScb14Tests` | Đạt |
| Tồn kho – tab trong khung; Kiểm kê theo khuôn (uat.ops-wh) | responsive-audit 1440 / 1024 / 390 – 15 lượt | 0 lỗi |
| full-flow.http | 226/226 | Đạt |
Còn lại: bấm tay trọn luồng FULL nhiều tài khoản (chưa làm).
