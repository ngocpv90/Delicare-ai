# Biên bản UAT-E2E – KHO-5: Quản lý Kho là một nghiệp vụ (D-188)

- Ngày: 12/12/2026 · nhánh `feat/KHO-5-kho-mot-nghiep-vu` · DB dev (LocalDB `AppDelicare`) · API :5125 · FE :4200
- Chế độ chạy: (A) mặc định – sơ chế **Tắt**, có kho bảo quản; (B) `-PrepMode FULL -KitchenStore -KitchenReceive`.
- Chế độ **Chỉ đo (MEASURE)**: chưa chạy thật trên trình duyệt – logic ẩn tab đọc `WarehouseToday/GetSetup.prepMode` (Sơ chế hiện khi ≠ OFF, Nhập kho chỉ khi FULL); đã kiểm 2 đầu OFF + FULL.
- Ảnh: `docs/frontend-handoff/assets/kho-5/` (mockup-1366 / mockup-390 = ảnh mockup bản 2 để đặt cạnh ảnh màn thật).
- Chưa kiểm SQL Server 2022 thật (máy chưa có Docker) – test `SqlServer2022CompatibilityTests` xanh.

## 1. Tab theo vai (D-188 d) – mở `#/scm-today`

| # | Vai (tài khoản) | Chế độ | Tab thấy (số việc) | Mở sẵn | Kết quả |
|---|---|---|---|---|---|
| 1 | NV kho `uat.ops-wh` | A | Nhận hàng 53 · Xuất cho bếp 0 · Cuối ngày 1 · Việc khác 1 · Đã xong | Nhận hàng | Đạt (Sơ chế / Nhập kho ẩn khi Tắt) |
| 2 | NV kho `uat.ops-wh` | B | Nhận hàng · Sơ chế · Nhập kho · Xuất cho bếp · Cuối ngày · Việc khác · Đã xong | Nhận hàng | Đạt |
| 3 | Trưởng kho `uat.ops-scm-head` | A | **Tất cả** · Nhận hàng · Xuất cho bếp · Nhận dư & hạn giữ 15 · Cuối ngày · Việc khác · Đã xong | Tất cả | Đạt |
| 4 | COO `uat.coo` | A | như Trưởng kho; Cuối ngày không có nút (chỉ xem) | Tất cả | Đạt |
| 5 | Tổ sơ chế `uat.ops-kit` | B | Sơ chế · Đã xong | Sơ chế | Đạt (lần đầu chưa vào được – thiếu quyền vào `scm-today`, sửa ở KHO-5.5) |
| 6 | NV kho bảo quản `uat.ops-kstore` | B | Xuất cho bếp · Nhận dư & hạn giữ · Cuối ngày · Việc khác · Đã xong | Xuất cho bếp | Đạt sau sửa (lần đầu thấy cả Nhận hàng / Nhập kho – sửa: tab Kho hàng hóa cần **Sửa** `scm-today`) |
| 7 | QA `uat.qa` | B | Sơ chế · Đã xong (chỉ xem) | Sơ chế | Đạt |
| 8 | Mọi vai trên | A, B | Lỗi JS / API 500 | – | không có – Đạt |

## 2. Chuỗi thao tác thật trên giao diện (chế độ B)

| # | Vai | Thao tác | Kết quả máy chủ / giao diện | Kết quả |
|---|---|---|---|---|
| 1 | `uat.ops-kstore` | Nhận dư & hạn giữ › **Cân và nhận** | mở form nhận dư của ca (số bếp khai điền sẵn) | Đạt |
| 2 | `uat.ops-wh` | Nhận hàng › **Giao sơ chế** (Cá trê phi lê) | "Đã giao sơ chế 1 mặt hàng" + Hoàn tác 10 giây | Đạt |
| 3 | `uat.ops-kit` | Sơ chế › gõ số cân sau 1,35 + Enter (SC-261212-0001) | "Đã ghi 1,4 kg Cá trê phi lê – chờ Kho nhập kho" + Hoàn tác | Đạt |
| 4 | `uat.ops-wh` | Nhập kho › **Nhập kho** (Cá trê phi lê) | "Đã nhập kho 1 mặt hàng" + Hoàn tác | Đạt |
| 5 | `uat.ops-wh`, `uat.ops-kit` | Đã xong | 28 việc trong ngày, dòng đầu "Nhập kho Cá trê phi lê (sơ chế) 1,35 – SC-261212-0001 · Kho mát · uat.ops-wh" | Đạt sau sửa (lần đầu trống – FE đọc sai trường danh sách; số "1.35" → "1,35") |
| 6 | `uat.ops-wh` | Xuất cho bếp (ca Trưa 12/12) | 2 mẻ × nguyên liệu: Cần · ① Không có · ② PX + lô + Đã ghi sổ · Bếp nhận Chưa cân; chỉ số "2 dòng bếp nhận lệch" | Đạt (ca hôm nay đã ghi sổ hết – Ghi sổ xuất Ca n đã kiểm ở KHO-5.0 cùng API PostShift) |

## 3. Đối chiếu 23 bước (mockup › Ghi chú duyệt) – chỗ làm sau KHO-5

| Bước | Chỗ làm trên web | Bằng chứng |
|---|---|---|
| 1 Nhận hàng · 2 không sơ chế vào tồn · 3 Chờ QA (chỉ xem) | Việc kho hôm nay › Nhận hàng (nhóm NCC + **Đã nhận – còn việc**: Chờ QA / Để lại) | ảnh k53-ops-wh-rcv-left-1366, k53-ops-scm-head-rcv-1440 |
| 4 Giao sơ chế | Nhận hàng › Giao sơ chế (chọn nhiều được) | mục 2 #2 |
| 5 Cân sau / Tách lỗi | Sơ chế (nhúng `prep.js`) | mục 2 #3, ảnh k53d-3 |
| 6 Chế độ sơ chế | ẩn tab theo `Prep:Mode` | mục 1 #1 / #2 |
| 7 Nhập kho · 8 In tem | Nhập kho (cân kiểm khi lệch, In tem, tự in tem) | mục 2 #4 |
| 9 Xuất ca | Xuất cho bếp › Quét lô · **Ghi sổ xuất Ca n** (hộp xác nhận – không có hàm hoàn tác) | ảnh k53-ops-scm-head-out-1440 |
| 10 Kho bảo quản cấp | Xuất cho bếp › ① Cấp cho mẻ (NV kho bảo quản) | cột ① + nút theo `KitchenStore/GetToday.listSupply` |
| 11 Bếp cân nhận | Xuất cho bếp › cột Bếp nhận (lệch tô cam, Xem lệch → mẻ) | chỉ số "2 dòng bếp nhận lệch" |
| 12 Nhận dư / Không có dư · 13 Đề xuất hủy / Trả về Kho | Nhận dư & hạn giữ | mục 2 #1 |
| 14 Nhận chuyển · 17 Kiểm kê 2 cấp · 18 Hủy · 19 Trả NCC | Việc khác (cả 2 loại kho) | ảnh k53-ops-scm-head-other-1440 |
| 15 Kiểm kê cuối ngày kho bảo quản · 16 **Kiểm nhanh cuối ngày Kho** (trước KHO-5 chưa có chỗ bấm) | Cuối ngày › Bắt đầu đếm / Đếm tiếp | ảnh k53-ops-scm-head-end-1440 |
| 20 Chuyển kho từ lô · 21 Dưới tối thiểu | Tình trạng kho (tên mới) + lọc **Dạng hàng** | responsive-audit `scm-inv-balance` 0 lỗi |
| 22 job · 23 tắt kho bảo quản / phạm vi kho | không giao diện / cấu hình (`GetSetup.hasKitchenStore`) | test `Kho5TodayTests` |

## 4. Menu + quyền (KHO-5.5)
- Menu Quản lý Kho: **Việc kho hôm nay · Tình trạng kho · Chứng từ kho** (ảnh mọi vai ở trên). `scm-kstore`, `scm-prep`, `scm-wh-status` (đổi tên "Tổng quan kho (Trưởng kho)") giữ IsActive = 1 + quyền, là tab (MenuTabs / FE `CHILD`, `TAB_OF`).
- `scm-today` Xem cộng cho mọi vai có Xem 1 trong 3 mã trên (OPS-SCM, OPS-KSTORE, OPS-KIT, QA – D79 "CẤP THÊM" 4 dòng); chạy lại lần 2 = 0 dòng; `CHECK_menu_permission` = 0.
- Route cũ: `#/scm-kstore` → tab Nhận dư & hạn giữ · `#/scm-prep` → Sơ chế · `#/scm-wh-status` → Tất cả · `#/scm-today?tab=WAIT_RECEIVE|…` → tab mới.

## 5. Responsive-audit (4 cỡ, gồm luật chữ kỹ thuật / thẻ chỉ số)
| Màn / tab | Vai | Lượt | Lỗi |
|---|---|---:|---:|
| scm-today (màn + chi tiết dòng) + tab rcv / post / end / done | uat.ops-wh | 48 | 0 |
| tab keep / out | uat.ops-kstore | 16 | 0 |
| tab prep | uat.ops-kit | 8 | 0 |
| tab all / other | uat.ops-scm-head | 24 | 0 |
| scm-inv-balance | uat.ops-wh | 8 | 0 |
| **Tổng** | | **104** | **0** |

Lần chạy đầu có 8 lượt lỗi "chữ kỹ thuật" – đã sửa: số 3 chữ số thập phân → 2 (như Kho hôm nay); luật từ cũ "kho hàng" bỏ qua "Kho hàng hóa" (tên loại kho chuẩn D-188 a).

## 6. Xanh toàn bộ
- `dotnet test`: 1090/1090 + 70/70 (SqlServer / Schema). `full-flow.http`: **226/226** (chế độ mặc định). Ở chế độ FULL full-flow lỗi 5 bước công đoạn Sơ chế của mẻ – đúng thiết kế SCB-1.4 (FULL bỏ công đoạn SO_CHE), kịch bản viết cho chế độ Tắt.
- FE `npm run build` đạt.

## 7. Bổ sung – chế độ Chỉ đo (`-PrepMode MEASURE`, chạy sau merge)
6 vai (ops-wh, ops-kit, ops-kstore, ops-scm-head, coo, qa) – 43 bước **Đạt**: Trưởng kho / COO thấy Tổng quan · Nhận hàng · Sơ chế · Xuất cho bếp · Nhận dư & hạn giữ · Cuối ngày · Việc khác · Đã xong, **không có tab Nhập kho** (đúng D-188 l – Chỉ đo hàng vào tồn khi nhận); QA chỉ Sơ chế + Đã xong; mọi tab mở được, không lỗi JS / 500.
