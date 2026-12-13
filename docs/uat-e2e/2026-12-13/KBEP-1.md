# Biên bản nghiệm thu KBEP-1 – Nối Kho ↔ Bếp (13/12/2026)

Nhánh `feat/KBEP-1-noi-kho-bep` · D-194 gói 1 · DB dev `AppDelicare` (localdb) · API http://localhost:5125 (Prep:Mode FULL) · FE http://localhost:4200.
Chạy bằng Chrome có giao diện (Playwright), tài khoản không phải admin: `uat.ops-wh`, `uat.ops-kit`, `uat.ops-kstore`.

## 1. Phương án đã làm (A – ghi ở PROGRESS mục KBEP-1.0)

- Phiếu xuất cả ca (gắn lệnh sản xuất, không có số mẻ) được tính cho **mọi mẻ chưa hủy của lệnh**; phần của mỗi mẻ = suất kế hoạch mẻ ÷ tổng suất các mẻ của lệnh. Một hàm dùng chung cho Kho (Xuất cho bếp), Bếp (Bếp hôm nay, Nhận hàng, Kết thúc mẻ, trả dư), giá thành mẻ.
- Đơn vị đếm (đơn vị có số chữ số thập phân = 0: Cái, Hũ, Hộp…): nhu cầu làm tròn **lên** số nguyên; giữ hàng làm tròn **xuống**; máy chủ **chặn số lẻ** khi lưu công thức, lập phiếu xuất, giao dư, nhận dư.
- Kết thúc mẻ: đo lõi dưới ngưỡng rồi đo lại → lưu **cả 2 lần đo** vào Nhật ký nhiệt độ.
- Bắt đầu nấu: thông báo cụ thể "Đã bắt đầu nấu mẻ … lúc HH:mm"; mẻ bắt đầu khi thiếu gắn nhãn "Nấu khi thiếu NL"; bước ① chỉ đếm mẻ đã có đủ hàng thật.
- Kho bảo quản: "Cân và nhận" trên từng dòng chỉ mở đúng mẻ đó; "Nhận cả ca (n mẻ)" là nút riêng (chỉ hiện khi ≥ 2 mẻ chờ).
- Chia suất: thẻ "Món đã chia x / n" + số phụ "n sẵn sàng chia" / "n chờ đủ mẻ".

## 2. Chạy lại UAT E15 → E18

| Bước | Vai | Kết quả | Bằng chứng |
|---|---|---|---|
| E15 Xuất cho bếp ca Trưa 13/12 | uat.ops-wh | **Đạt** – mỗi mẻ hiện đúng phần của mẻ: Nem rán 74 Cái / mẻ, Thạch 144.200 Hũ / mẻ, Cơm trắng 230,72 kg / mẻ, kèm "phiếu ca chung 3 mẻ"; không còn mẻ "chưa có dòng nguyên liệu" (0) | [1366](KBEP-1/img/e15-ops-wh-xuat-cho-bep-trua-1366.png) · [390](KBEP-1/img/e15-ops-wh-xuat-cho-bep-trua-390.png) |
| E16 Bếp hôm nay ca Trưa | uat.ops-kit | **Đạt** – ME-261213-TRUA-07/08/12 "Kho đã xuất đủ 1/1 nguyên liệu · Sẵn sàng nấu"; bấm Bắt đầu nấu **không hỏi lý do**, báo "Đã bắt đầu nấu mẻ ME-261213-TRUA-07 lúc 13:39"; mẻ 05 (bắt đầu trước khi sửa) gắn "Nấu khi thiếu NL", hiện "1.442/1.442 suất" | [1366](KBEP-1/img/e16-ops-kit-bep-hom-nay-trua-1366.png) · [390](KBEP-1/img/e16-ops-kit-bep-hom-nay-trua-390.png) |
| E17 Kết thúc mẻ + giao dư | uat.ops-kit | **Đạt** – hộp Kết thúc mẻ có dòng trả dư "Nem rán … 74 Cái" (phần của mẻ); lõi 65 °C → khắc phục → đo lại 75 °C: "Đã ghi 2 lần đo lõi: 65 °C (dưới ngưỡng, đã khắc phục) → đo lại 75 °C", tự Đạt QC; giao dư "2,5" bị chặn ("đơn vị đếm được không nhận số lẻ"), "3" → "Đã giao dư mẻ … chờ kho bảo quản cân và nhận"; dòng mẻ "1.440/1.442 suất" | [đo lại](KBEP-1/img/e16-ops-kit-ket-thuc-me-do-lai-1366.png) · [số lẻ bị từ chối](KBEP-1/img/e17-ops-kit-giao-du-so-le-bi-tu-choi-1366.png) · [đã giao dư](KBEP-1/img/e17-ops-kit-da-giao-du-1366.png) |
| E17 Kho bảo quản nhận dư | uat.ops-kstore | **Đạt** – dòng "ME-261213-TRUA-07 Nem rán 3 Cái · Chờ nhận · Cân và nhận"; hộp chỉ mở **1 mẻ**; "2,5" bị chặn; "3" → "Đã nhận dư 1 mặt hàng vào kho bảo quản (GD-261213-0027)" | [chờ nhận](KBEP-1/img/e17-ops-kstore-cho-nhan-du-1366.png) · [cân 1 mẻ](KBEP-1/img/e17-ops-kstore-can-va-nhan-mot-me-1366.png) · [đã nhận](KBEP-1/img/e17-ops-kstore-da-nhan-du-1366.png) · [390](KBEP-1/img/e17-ops-kstore-nhan-du-390.png) |
| E18 Chia suất & đóng gói | uat.ops-kit | **Đạt** – ca Sáng (đã chia xong): "Món đã chia 6 / 6" (trước: "Món sẵn sàng chia 6"); ca Trưa: "Món đã chia 0 / 7 · 7 chờ đủ mẻ" | [Sáng 1366](KBEP-1/img/e18-ops-kit-chia-suat-sang-1366.png) · [Sáng 390](KBEP-1/img/e18-ops-kit-chia-suat-sang-390.png) · [Trưa 1366](KBEP-1/img/e18-ops-kit-chia-suat-trua-1366.png) · [Trưa 390](KBEP-1/img/e18-ops-kit-chia-suat-trua-390.png) |

Không có lỗi JS / API trong cả 5 lượt.

## 3. Mã vấn đề

| Mã | Kết quả | Ghi chú |
|---|---|---|
| KIT-E17-1 🔴 | **Đóng** | Phiếu xuất ca tính cho mẻ của lệnh; giao dư → kho bảo quản chạy trọn (E17) |
| KIT-E16-6 🟠 | **Đóng** | Kho và Bếp cùng một số (74 Cái / mẻ ở cả hai màn) |
| KIT-E16-3 | **Đóng** | Mẻ hiện "Kho đã xuất đủ 1/1" sau khi ghi sổ phiếu ca |
| KIT-E16-1 | **Đóng** | Nhãn "Nấu khi thiếu NL"; bước ① chỉ đếm mẻ có đủ hàng thật |
| KIT-E16-4 | **Đóng** | "1.440/1.442 suất" (thực / kế hoạch) |
| KIT-E16-5 | **Đóng** | Lưu 2 lần đo lõi (dưới ngưỡng + đo lại cách 1 giây) |
| KIT-E16-2 | **Đóng** | "Đã bắt đầu nấu mẻ … lúc 13:39" |
| KIT-E15-2 | **Đóng** | Mẻ không có dòng phiếu, không được cấp, công thức không có nguyên liệu → không hiện ở Xuất cho bếp (E15: 0 mẻ rỗng) |
| KIT-E18-2 | **Đóng** | Thẻ "Món đã chia x / n" + "sẵn sàng chia" / "chờ đủ mẻ" |
| KSTORE-E17-1 | **Đóng phần thao tác** | "Cân và nhận" 1 mẻ + "Nhận cả ca" riêng. Phần lọc mẻ [DEMO] nhiều ngày / đơn vị "[DEMO] kg …" → **GOLIVE-1** (dọn dữ liệu DEMO) |
| KSTORE-E17-2 | **Đóng phần số lẻ** | Máy chủ chặn số lẻ đơn vị đếm khi nhận dư. Phần nhắc / tạo việc khi quá hạn giữ → **VCT-1** (Việc của tôi) |
| WH-E15-1 🟠 | **Đóng phần máy chủ; định mức chờ Bếp trưởng** | Máy chủ chặn số lẻ + làm tròn lên ở đơn vị đếm. Định mức sai là **dữ liệu công thức** – danh sách ở mục 4, Bếp trưởng sửa trên màn Công thức (lập phiên bản mới) |
| KIT-E18-1 | **Chuyển SX-1** | Số phần / suất lệch là cách tính suất – phần (cùng gốc COO-E06-2) |

## 4. Định mức đơn vị đếm cần Bếp trưởng xem (`DB/scripts/CHECK_count_unit_recipe.sql`, chỉ đọc)

Một suất = định lượng ÷ suất chuẩn. "Quá ít" < 0,1 / suất; "Quá nhiều" > 10 / suất; "Số lẻ" = định lượng không nguyên.

| Món | Phiên bản | Trạng thái | Nguyên liệu | Định lượng / suất chuẩn | Một suất | Cần xem |
|---|---|---|---|---|---|---|
| Thạch rau câu | MON-0553-V1 | Đang dùng | Thạch cốc vị vải 100g | 10.000 Hũ / 100 | 100 Hũ | Quá nhiều (đúng ra 100 Hũ / 100 suất) |
| Tỏi gà sốt mặn ngọt | MON-0374-V2 | Đang dùng | Tỏi gà CN 8-10 | 4.400 Gói / 100 | 44 Gói | Quá nhiều |
| Xôi thịt kho | MON-0574-V2 | Đang dùng | Xôi | 5.500 Suất / 100 | 55 Suất | Quá nhiều |
| Nem rán | MON-0292-V2 | Đang dùng | Nem rán | 5 Cái / 100 | 0,05 Cái | Quá ít |
| Chả rim mắm | MON-0423-V1 | Đang dùng | Nem rán | 5 Cái / 100 | 0,05 Cái | Quá ít |
| Thịt chân giò hầm khoai cà rốt | MON-0326-V2 | Đang dùng | Sa tế | 1 Lọ / 100 | 0,01 Lọ | Quá ít (có thể đúng – gia vị) |
| Nem rán | MON-0292-V1 | Ngừng dùng | Nem rán | 5,102 Cái | – | Số lẻ (phiên bản cũ) |
| Tỏi gà sốt mặn ngọt | MON-0374-V1 | Ngừng dùng | Tỏi gà CN 8-10 | 7.126,66 Gói | – | Số lẻ (phiên bản cũ) |

## 5. Kiểm tra kỹ thuật

| Mục | Kết quả |
|---|---|
| `dotnet test` toàn bộ | **1161 / 1161 đạt** (gồm 4 test mới `Kbep1ShiftIssueTests` và các test Pilot / FullFlow SQL Server) |
| full-flow.http (`tools/seed-demo`, API 5125 Prep FULL) | **238 / 238 đạt** (ngày ăn 2028-06-19) |
| Build FE (`ng build`) | Đạt |
| responsive-audit 7 cỡ (390 / 768 / 820 / 1024 / 1180 / 1366 / 1440) – `prod-kitchen-today`, `scm-today`, `log-packing-order` × uat.ops-kit / ops-wh / ops-kstore / ops-log | **28 lượt, 0 lỗi** (gồm luật chữ kỹ thuật + thẻ chỉ số) |
| Script DB | Chỉ thêm `DB/scripts/CHECK_count_unit_recipe.sql` (chỉ đọc, khai báo `deploy/db/scripts.merged`); không bảng / cột mới |
