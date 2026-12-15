# Biên bản MENU-FC – xử lý 33 điểm "Cần xử lý" thực đơn tuần 14/12 – 20/12 (13/12/2026, anh giao 22:4x)

**Hiện trạng (uat.ops-plan, `Menu/GetWeek` tuần 14/12):** 33 điểm = 28 suất FC vượt 55 % + 2 ô trống + 1 món chưa có công thức + 2 món chính trùng; FC TB 102,2 %.

## 1. Đã sửa dữ liệu (qua API `Menu/SaveCell`, người thao tác uat.ops-plan – có AuditChange)

| Ô | Trước | Sau | Lý do |
|---|---|---|---|
| Tối · Món chính 2 · T2 14/12 | Thịt rang cháy cạnh | Cá basa rim sa tế | Trùng món chính trong 7 ngày (cả tuần trước) |
| Tối · Món chính 2 · T6 18/12 | Thịt rang cháy cạnh | Bò sốt vang | Trùng món chính |
| Tối · Món phụ · T7 19/12 | (trống) | Trứng sốt xì dầu | Ô trống – món phụ rẻ nhất có công thức |
| Đêm · T3 15/12 | (trống) | Phở xào | Ô trống |
| Đêm · T4 16/12 | Xôi thịt kho (giá vốn 530.040 đ / suất – 1.776 %) | Bánh mỳ kẹp trứng, chả | **Lỗi công thức** MON-0574-V2: "Xôi" 5.500 suất / 100 suất + thịt 0,36 kg / suất – **Bếp trưởng sửa công thức** (không tự sửa số định lượng) |
| Đêm · T5 17/12 | Mì xào thập cẩm (chưa có công thức khóa) | Bún chả nướng | Món chưa có công thức – không ra lệnh được |

Sau sửa: ô trống 0 · thiếu công thức 0 · trùng 0 · FC TB **59,3 %** (từ 102,2 %).

## 2. 28 suất FC vượt – không xử lý bằng đổi món
- Thử tự động "món rẻ nhất cùng nhóm đưa FC ≤ 55 %": 21 / 21 suất sáng thành "Cháo thịt băm" (giá vốn ~2.000 đ – nghi công thức thiếu), mọi bữa trưa thành "Tỏi gà sốt mặn ngọt" → **không áp** (thực đơn giả, sai bữa ăn thật).
- Nguyên nhân thật: giá bán sáng bình quân 20.000 đ – 1 món bánh chưng / xôi / bánh mì que đã 9.000 – 11.000 đ + trứng + sữa → 60 – 78 %.
- **Phương án (3 – chọn 1, PROPOSED – BA/PO CONFIRM):** (1) cờ `BusinessRules:MenuFcBlocksSubmit` – `false`: FC vượt chỉ cảnh báo, không khóa Gửi duyệt / Duyệt (COO xem FC từng ô + FC TB khi duyệt) ← **chọn**, bật lại khóa = `true`; (2) ngưỡng FC theo buổi – cần anh chốt số; (3) thay món rẻ – thực đơn giả.
- Màn Thực đơn tuần: nút "Gửi duyệt · 28 suất FC vượt" (mở, chú thích "vẫn gửi / duyệt được, người duyệt xem FC từng ô trước khi duyệt"). uat.ops-plan đã bấm Gửi duyệt (máy chủ nhắn COO).

## 3. Kiểm
- `MenuFcWarnTests` (cờ bật → khóa, tắt → gửi được); nhóm Menu 93 / 93; `dotnet test` 1183 / 1186 – 3 test chậm (Messaging, Agent Hermes, IoT 429) chạy lại riêng đạt.
- Ảnh: `MENU-FC/ops-plan-*.png`.

## 4. Còn lại (anh / COO)
1. **COO** (uat.coo hoặc người thật) mở Thực đơn & Món ăn › Thực đơn tuần, tuần 14/12 – 20/12 → **Duyệt** → **Công bố**.
2. **Kế hoạch** mở Sản xuất › Kế hoạch sản xuất → **Lập lại** dòng 14/12 (và 16/12).
3. **Bếp trưởng** sửa công thức Xôi thịt kho (MON-0574-V2) và xem lại công thức giá vốn quá thấp (Cháo thịt băm, Bún chả nướng ~2.000 đ / suất).
4. Anh chốt luật FC (giữ cảnh báo hay khóa / ngưỡng theo buổi).
