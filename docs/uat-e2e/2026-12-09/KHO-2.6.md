# KHO-2.6 – Kiểm một ngày Kho + Kho bảo quản (09/12/2026)

Đóng vai theo sổ tay mockup tab ④ (`docs/frontend-handoff/assets/quan-ly-kho`) trên DB dev, UAT chạy `start-uat.ps1 -PrepMode FULL -KitchenStore`, tài khoản `uat.*` (không admin). Script lặp lại được: `tools/uat/kho-day.mjs --yes` (gọi đúng các lệnh mà màn Kho hôm nay / Kho bảo quản hôm nay / Chờ in tem / Chuyển kho / Hủy hàng gọi). Kết quả thô: `KHO-2.6_day.json`.

**Kết quả: 20 / 20 bước đạt** (lượt chạy liền một mạch, sau khi sửa 1 lỗi – xem "Vấn đề").

## 1. Các bước

| # | Vai trò | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|---|
| 1 | uat.ops-wh | Mở Kho hôm nay | Chuỗi 5 chặng + việc cần làm | Hàng về 22/34 · Sơ chế 2/2 · Xuất kho 0/36 · Trả NCC 0/0 · Cuối ngày 0/1 · 50 việc | Đạt |
| 2 | uat.ops-wh | Nhận hàng HỘ KINH DOANH VŨ THỊ HIỀN 92 (4 dòng, nhận đủ) | Lập phiếu nhập theo đơn mua, chờ QA | PN-261209-0044, PN-261209-0045 · ghi sổ 0 · chờ QA 2 | Đạt |
| 3 | uat.ops-wh | Nhận hàng CÔNG TY TNHH KINH DOANH VÀ THƯƠNG MẠI HHK VIỆT NAM (1 dòng, nhận đủ) | Lập phiếu nhập theo đơn mua, chờ QA | PN-261209-0046 · ghi sổ 0 · chờ QA 1 | Đạt |
| 4 | uat.qa | Kết luận QA PN-261209-0044 (HỘ KINH DOANH VŨ THỊ HIỀN 92) | Đạt → tự ghi sổ nhập kho, tạo lô | Đã kết luận QC – hệ thống đã tự ghi sổ phần đạt vào kho | Đạt |
| 5 | uat.qa | Kết luận QA PN-261209-0045 (HỘ KINH DOANH VŨ THỊ HIỀN 92) | Đạt → tự ghi sổ nhập kho, tạo lô | Đã kết luận QC – hệ thống đã tự ghi sổ phần đạt vào kho | Đạt |
| 6 | uat.qa | Kết luận QA PN-261209-0046 (CÔNG TY TNHH KINH DOANH VÀ THƯƠNG MẠI HHK VIỆT NAM) | Đạt → tự ghi sổ nhập kho, tạo lô | Đã kết luận QC – hệ thống đã tự ghi sổ phần đạt vào kho | Đạt |
| 7 | uat.ops-wh | Giao sơ chế PN-261209-0044 (1 dòng) | Gom vào phiếu sơ chế trong ngày, hàng thành Đang sơ chế | Đã giao sơ chế 1 dòng → SC-261209-0003 – SC-261209-0003 | Đạt |
| 8 | uat.ops-kit | Bếp sơ chế cân sau SC-261209-0003 Cải ngồng: 49.196 → 41.817 kg | Ghi số cân, Kho thấy việc Nhận lại | Đã ghi số cân sau sơ chế – hao hụt 15 % | Đạt |
| 9 | uat.ops-wh | Nhận lại hàng đã sơ chế – Nhận lại Cải ngồng · 49,2 kg đã sơ chế | Nhập Kho lô đã sơ chế, hết dòng Đang sơ chế | Đưa 49.196 → nhập 41.8170 · Đã nhập kho 41,817 kg Cải ngồng – lô LO-261209-SC-03, hao hụt 15 % | Đạt |
| 10 | uat.ops-wh | Chờ in tem: chọn 20 lô, in một lần | Tải 1 PDF tem 50 × 30, các lô rời danh sách chờ | HTTP 200 application/pdf · chờ in 51 → 31 | Đạt |
| 11 | uat.ops-kstore | Cấp cho mẻ | Mẻ hôm nay / mai cần hàng kho bảo quản đang giữ | Không có mẻ nào dùng được hàng đang giữ (đã kiểm ở KitchenStoreTests: cấp trừ dòng Nháp về 0) | Đạt |
| 12 | uat.ops-wh | Xuất kho theo ca – Xuất kho Tối (08/12) | Ghi sổ mọi phiếu xuất Nháp của ca (FEFO) | Đã ghi sổ 4 phiếu xuất của ca | Đạt |
| 13 | uat.ops-kstore | Nhận dư mẻ ME-271023-TRUA-02: [DEMO] Gạo DEMODEMOKHO23BGAO đã mở 2 + [DEMO] Gạo DEMODEMOKHO23BGAO nguyên bao 1 → Trả về Kho | Lô BQ mới (hạn giữ) + phiếu chuyển về Kho đã xuất | Đã nhận dư 2 mặt hàng vào kho bảo quản (GD-261209-0093) · trả về Kho: CK-261209-0005 | Đạt |
| 14 | uat.ops-wh | Nhận lại 1 mặt hàng từ [DEMO] Kho bếp DEMODEMODKT16K (CK-261209-0005) | Cộng lại lô gốc vào Kho, phiếu Đã nhận | Đã nhận phiếu CK-261209-0005 | Đạt |
| 15 | uat.ops-kstore | Đề xuất hủy [DEMO] Gạo DEMODEMOKHO23BGAO 0.5 [DEMO] kg DEMOKHO23B (Đến 15:20 10/12) | Lập yêu cầu duyệt hủy, lô bị giữ chỗ | Đã gửi đề xuất hủy (yêu cầu XN-261209-183) – chờ lãnh đạo duyệt, duyệt xong mới hủy | Đạt |
| 16 | uat.coo | Duyệt XN-261209-183 | Đã duyệt → chờ kho xác nhận hủy | Lưu thông tin thành công | Đạt |
| 17 | uat.ops-kstore | Xác nhận hủy XN-261209-183 | Ghi sổ STOCK_DISPOSAL, trừ tồn kho bảo quản | Đã hủy và ghi sổ (GD-261209-0094) | Đạt |
| 18 | uat.ops-wh | Xem dưới tồn tối thiểu | Danh sách mặt hàng dưới mức (Kho + kho bảo quản), không có nút đề nghị mua (KHO-2.4-Q1) | 2 mặt hàng, 2 chưa đặt: Cá cơm 300/310, Cá chim bỏ đầu 842.158/853 · nút Tạo đề nghị mua: không | Đạt |
| 19 | uat.ops-wh | Cảnh báo dưới tồn tối thiểu (chuông + bot 1 lần) | Chuông có mục Dưới tồn tối thiểu; bot báo 1 lần / đợt (MinStockTests: gà 7 / 10 kg báo 1 lần, lần 2 = 0) | Chuông: Nguyên liệu dưới tồn tối thiểu – 2 mặt hàng · bot: tài khoản UAT chưa liên kết Telegram nên không có tin | Đạt |
| 20 | uat.ops-scm | Mua hàng tạo đề nghị mua Cá cơm, Cá chim bỏ đầu | Đề nghị mua Nháp (Mua hàng gửi duyệt / đặt; "Đã đặt, chờ về" chỉ khi có đơn mua) | Lưu thông tin thành công · chưa đặt 2 → 2 | Đạt |

Ghi chú:
- **Bước 11 – Cấp cho mẻ:** dữ liệu UAT hôm nay không có mẻ nào cần mặt hàng kho bảo quản đang giữ (hàng dư là hàng [DEMO] của bộ seed). Phần "xuất ca đã trừ phần kho bảo quản" kiểm bằng `KitchenStoreTests` (cấp cho mẻ → dòng phiếu xuất Nháp của Kho giảm về 0) – không lặp trên UAT.
- **Bước 15 – Quá hạn giữ:** không chờ được hết giờ giữ (24 giờ) trong lượt chạy → đề xuất hủy lô vừa nhận dư với lý do ghi rõ *giả lập*; cảnh báo quá hạn (KS_OVERDUE, job `KitchenHoldAlert`) kiểm ở `KitchenStoreTests` (giờ máy cố định).
- **Bước 18 – 19 – Dưới tồn tối thiểu:** chuông hiện "Nguyên liệu dưới tồn tối thiểu – 2 mặt hàng". Bot chỉ báo **1 lần / đợt** (khóa `MINSTOCK:<nguyên liệu>:<lần nhập cuối>`) – kiểm ở `MinStockTests` (gà 7 / 10 kg: lần 1 gửi, lần 2 = 0, có lần nhập mới mà vẫn dưới mức → gửi lại 1). Tài khoản UAT chưa liên kết Telegram nên DB dev không có tin.
- **Bước 20 – Đề nghị mua:** Nhân viên kho **không** có nút (đã chốt KHO-2.4-Q1, giữ quyền Thêm `scm-pr` cho Mua hàng) → `uat.ops-scm` lập đề nghị Nháp. "Đã đặt, chờ về" chỉ đổi khi có **đơn mua** đang mở, không đổi khi mới có đề nghị.

## 2. Trước / sau – số lần bấm của Nhân viên kho (không tính gõ số / quét tem)

| Việc | Bấm trước | Mockup | **App (đếm trên màn thật)** | Lần / ngày |
|---|---|---|---|---|
| Nhận hàng 1 NCC | 6 | 2 | **3** – thẻ Nhận hàng · Nhận đủ – Đạt tất cả · Lưu | 9 |
| Sơ chế: đưa bếp + nhận lại | 9 | 1 | **4** – phiếu nhập › Giao sơ chế · Giao sơ chế (hộp) · thẻ Nhập Kho · Nhập Kho (+1 – 2 bấm mở phiếu nhập) | 6 |
| In tem | 3 × 15 lô | 2 / lần (~3 lần) | **2 / lần** – Chọn tất cả · In N tem | 3 |
| Xuất kho một ca | 5 | 2 | **2** – thẻ Soạn hàng · Ghi sổ cả ca | 2 |
| Trả hàng NCC | 7 | 1 | **2** – thẻ Trả hàng · Xác nhận (điền sẵn từ QA; không chạy trong lượt này) | 1 |
| Kiểm nhanh cuối ngày | 7 | 2 | **2** – thẻ Kiểm nhanh · Lưu (số sổ điền sẵn, chỉ sửa ô lệch; không chạy trong lượt này) | 1 |
| Báo tồn kho bảo quản cho Kho / kinh doanh | báo miệng | 0 | **0** – ô "Kho bảo quản đang giữ N mặt hàng" tự hiện | 1 |
| Xem dưới tồn tối thiểu | 4 | 0 | **1** – ô "N dưới tồn tối thiểu" | 2 |
| **Cả ngày** | **185** | **37** | **≈ 67 – 79** (giảm ~57 – 64 %) | |

## 3. Vấn đề

| # | Mức | Vấn đề | Xử lý |
|---|---|---|---|
| 1 | Cao | Nhận dư "Nguyên bao – trả về Kho": kho đích lấy theo kho đã xuất lô; dữ liệu demo xuất từ kho loại KITCHEN → phiếu CK-261209-0003 chuyển **sang một kho bảo quản khác** | **Đã sửa** (`KitchenStoreService.MainWarehouseOfAsync` bỏ kho loại KITCHEN, + test `Return_to_main_never_targets_another_kitchen_store`); CK-261209-0003 hủy có lý do, chạy lại → CK-261209-0004 / 0005 về Kho mát |
| 2 | Trung bình | Giao sơ chế chưa có trên Kho hôm nay – phải mở phiếu nhập (thêm 1 – 2 bấm so mockup); sau Lưu nhận hàng chỉ báo bằng chữ | Đề xuất: sau nhận hàng có dòng Cần sơ chế → mở luôn hộp Giao sơ chế (sau hộp In tem) – ghi PROPOSED |
| 3 | Thấp | Ô chọn kho của Kho bảo quản hôm nay có nhiều "[DEMO] Kho bếp …" (seed-demo dùng kho KITCHEN làm kho chính) | Dữ liệu demo; dữ liệu thật 1 kho bảo quản / nhà máy (đã ghi SCB-2) |

## 4. Ảnh (1180 · 820 · 390)

`shots/kho26-<màn>-<tài khoản>-<cỡ>.jpg`: Kho hôm nay (uat.ops-wh), Kho bảo quản hôm nay (uat.ops-kstore), Chờ in tem, Chuyển kho (uat.ops-wh), Hộp duyệt (uat.coo).

## 5. Quét giao diện

`responsive-audit.mjs` (390 / 820 / 1180 / 1440, có luật chữ tiếng Anh / mã + thẻ chỉ số): scm-today, scm-label-queue, scm-transfer (uat.ops-wh) 12 lượt · scm-kstore (uat.ops-kstore) 4 · wf-inbox (uat.coo) 4 → **20 lượt, 0 lỗi**.
