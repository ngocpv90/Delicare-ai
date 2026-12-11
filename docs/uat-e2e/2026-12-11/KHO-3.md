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

## Bổ sung 11/12/2026 – KHO-3.6 (D-184): Phiếu nhận hàng chỉ tra cứu, form nhận không bỏ qua cân, QA Đạt 1 bấm

Môi trường như trên, `Prep:Mode = MEASURE`. Chưa kiểm SQL Server 2022 thật.

### 1. Đóng vai qua API (tài khoản `uat.*`, PO-261210-0039 – [DEMO] Gạo, 250 kg)
| Bước | Vai | Kết quả |
|---|---|---|
| 1 | Kho `uat.ops-wh` nhận vào **kho bếp** (KITCHEN) | 400 *Không nhận hàng nhà cung cấp thẳng vào kho bảo quản – chọn kho nhận hàng…* ✓ |
| 2 | Kho nhận vào Kho khô, gửi `conclude: true` | 200, phiếu **Chờ QC** + cảnh báo *không có quyền kết luận – đã gửi QA* ✓ |
| 3 | QA `uat.qa` mở hàng chờ (GetBook PENDING) | thấy phiếu vừa nhận ✓ |
| 4 | Kho gọi `QcInspection/Conclude` | 403 ✓ |
| 5 | QA kết luận Đạt | 200 *Đã kết luận QC – hệ thống đã tự ghi sổ phần đạt* ✓ |
| 6 | Danh sách phiếu nhận | **Đã ghi sổ**, Cân nhận 250, Nhập kho 250 ✓ |
- `GoodsReceipt/GetAll?Stage=`: Tất cả 502 = Chờ QA 3 + Đang nhập 0 (MEASURE) + Đã nhập kho 494 + Không nhập kho 5 (Bị loại) – ops-wh / fin-acc / qa đều 200.
- Test tự động `Kho36ReceivingGuardTests` (5): FULL dòng cần sơ chế chưa cân → từ chối có tên mặt hàng (CreateMany + Create); MEASURE giữ như cũ; chặn kho bảo quản (kho chung, kho từng dòng, Create); người nhận có quyền QA vẫn không tự kết luận → Chờ QC + cảnh báo; Hoàn tác hủy sự cố Giao thiếu do chính lần lưu tự lập. Người kết luận ≠ người lập ở `QcInspection/Conclude` đã có (ROLE-MULTI-1.2, `IsSelfConcludeAsync`).

### 2. Quét giao diện (responsive-audit, 7 cỡ 1366 · 1180 · 1024 · 900 · 820 · 768 · 390; Nhận hàng + chi tiết, Kho hôm nay, Phê duyệt, `wf-inbox?type=qc-inspection`)
| Vai | Lượt | Lỗi |
|---|---:|---:|
| uat.ops-wh | 42 | 0 |
| uat.qa | 28 | 0 |
| uat.fin-acc | 28 | 1 – hộp nổi "Có đơn khách lẻ mới" (có sẵn, không thuộc KHO-3.6) che tab chi tiết ở 390 |
| uat.coo | 42 | 2 – cùng hộp nổi trên (Phê duyệt 1024, chi tiết phiếu 390) |
Lần quét đầu phát hiện vai không có quyền QA (ops-wh, fin-acc) mở `wf-inbox?type=qc-inspection` → 403 GetBook → đã sửa (màn báo không có quyền, không gọi API); lần 2: 0 lỗi API.

### 3. Còn lại
- Form nhận / hộp "Không đạt…" kiểm bằng quét giao diện + API, chưa bấm tay đủ trên trình duyệt ở chế độ FULL.

### 4. KHO-3.5 – đóng vai trọn luồng FULL (11/12/2026 tối, UAT `-PrepMode FULL -KitchenStore`)

| # | Ai | Bước | Kết quả |
|---|---|---|---|
| 1 | `uat.ops-scm` | Lập phiếu mua Thịt đùi gà 10 kg giao ngày mai | PM-261211-0019 chờ duyệt |
| 2 | `uat.coo` | Duyệt phiếu mua | PO-261210-0017 Đã duyệt |
| 3 | `uat.ops-wh` | Nhận hàng 10 kg, −18 °C, Lưu | PN-261211-0023 chờ QA (không tự kết luận) |
| 4 | `uat.qa` | Đạt | Tự giao sơ chế SC-261211-0002 |
| 5 | `uat.ops-wh` | Ghi số cân sơ chế | 403 (không phải việc của Kho) |
| 6 | `uat.ops-kit` | Cân 9 kg | "hao hụt 10 %" → Chờ nhập kho |
| 7 | `uat.ops-kit` | Tự nhập kho | Chặn "do Kho làm ở Kho hôm nay" |
| 8 | `uat.ops-wh` | Nhập kho | Hỏi cân kiểm (10 % lệch TB 17 %) |
| 9 | `uat.ops-wh` | Nhập số cân kiểm 8,4 → Nhập kho | LO-261211-SC-02, hao hụt 16 % |
| 10 | `uat.ops-wh` | Hoàn tác (≤ 10 giây) | Về Chờ nhập kho |
| 11 | `uat.ops-wh` | Nhập kho lại | **Lỗi** "Người cân sau không được tự nhập kho" → đã sửa (`WeigherAsync`) → kiểm lại: Đã nhập kho LO-261211-SC-03 |
| 12 | `uat.ops-wh` | Hoàn tác sau 30 giây | Chặn (hết thời gian) |
| 13 | `uat.coo` | Tình trạng kho | 200 (hạn dùng, hàng kẹt, dưới mức, hao hụt) |
| 14 | `uat.fin-acc` | Tra phiếu nhận PN-261211-0023 | Đã nhập kho |

Thao tác NV kho cho 1 lô: Nhận hàng → Lưu → Nhập kho = **3 bấm** (+ 1 ô số khi phải cân kiểm). Phụ: nguyên liệu bật "Cần sơ chế" nhưng chưa có mã sơ chế (Hành lá) → form không còn đòi cân / ô Giao sơ chế (sửa cùng đợt). `responsive-audit` 6 màn Kho × 6 vai × 7 cỡ ở FULL: 245 lượt, 3 lượt = thông báo khách lẻ toàn cục (có từ trước). UAT trả về MEASURE; full-flow 226 / 226.

