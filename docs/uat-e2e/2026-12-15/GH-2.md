# GH-2 – Đóng gói & Giao hàng theo vai (D-198) · UAT giao diện thật 15–16/12/2026

- Nhánh `feat/GH-2-dong-goi-giao-hang` · API bản nhánh (cổng 5136, DB dev `AppDelicare`, `KitchenStore:Enabled = true`) · giao diện `ng serve` 4211 · Playwright **có giao diện**.
- Tài khoản (không phải admin): **uat.ops-kit** (Bếp), **uat.ops-log** (Điều phối – kiêm tài xế của chuyến thử), **uat.ops-pos** (Điểm phát), **uat.coo** (Điều hành), **uat.fin-acc** (Kế toán), **uat.ceo** (Bảng điều hành).
- **uat.ops-drv** (Tài xế – nhóm mới OPS-DRV, NV-00292 [UAT] Tô Văn Yên, chức vụ **Lái xe**): FIN-HR lập nhân viên + FIN-IT `User/CreateForEmployee`; mật khẩu UAT + ca đặt bằng `tools/uat/setup-roles.mjs --yes` (admin DB dev). Lượt 15/12 (ca Sáng) phần tài xế chạy bằng uat.ops-log (tài xế của chuyến); lượt 16/12 (ca Sáng) chạy lại **bằng uat.ops-drv** – mục 1b.
- Ảnh: `GH-2/img/flow/` (từng bước, 1366 + 390) · `GH-2/img/real/` (màn thật) · `GH-2/img/mockup/` (mockup bản 2 `docs/frontend-handoff/assets/dong-goi-giao-hang/`) · `GH-2/resp/` (responsive-audit). Nhật ký bước: `GH-2/_data/flow.jsonl`.

## 1. Kịch bản E18 → E20 (bảng B 5.3 → 7.2)

| # | Bước (vai) | Thao tác | Kết quả | Ảnh `img/flow` |
|---|---|---|---|---|
| E18.0 | Tiền đề | 8 mẻ ca Sáng 15/12 nấu xong (API `StartMany` + `Complete`, lõi 78 °C, có lưu mẫu) | Món ca Sáng đủ mẻ đạt | – |
| E18.1 | OPS-KIT · Chia suất & đóng gói | Ngày 15/12 › **Sáng** › tab **Cần chia** | 17 điểm nhóm theo chuyến (xuất bến sớm trước), ô số nguyên | 428–429 |
| E18.2 | OPS-KIT | Bấm ô sẵn sàng › hỏng **1,5** | Chặn: "Món đếm theo phần – nhập số nguyên" (D-198 d, **KIT2-E18-1**) | 430 |
| E18.3 | OPS-KIT | Hỏng **1** + lý do "Rơi vỡ khi chia" | Ô đỏ "thiếu 1" | 431 |
| E18.4 | OPS-KIT | **Xong điểm giao** (SGC Gia Bình – Bãi Đúc 2) | "Đã ghi chia 5 ô" (+ cảnh báo chưa có định mức bao bì – KIT3-E18-1, đúng luật) | 432 |
| E18.5 | OPS-KIT · tab **Theo món** | **Xong món này · 16 điểm** (hỏi lại 1 lần) cho 6 món | Sáng **6/6 món · 17/17 điểm · 12.409/12.409 phần**, chip "1 hỏng / thiếu ›" mở Sổ giao hàng › Chia suất | 433–439 |
| E18.6 | OPS-KIT · Việc của tôi | – | Hết ô sẵn sàng → không còn dòng PACKING (đúng thiết kế ⑫ bảng A) | 440–441 |
| E19.1 | OPS-LOG · Giao hàng hôm nay | Ca Sáng › chuyến đủ thực đơn › **Xếp lên xe** | "Đã xếp CX-261215-XE00111-01 lên xe" | 442–444 |
| E19.2 | OPS-LOG | **Xuất bến…** 55 °C, không khắc phục | Chặn "Dưới 60 °C – ghi hành động khắc phục" (giữ chặn an toàn) | 445–446 |
| E19.3 | OPS-LOG | Xuất bến 66 °C | Lần đầu bị chặn "Mẻ chưa đóng gói xong" (lỗi mới, đã sửa – mục 3) → sau sửa **"Đã xuất bến"** | 447–452 |
| E19.4 | OPS-LOG | Ca Trưa 16/12 › chuyến chưa đủ thực đơn › **Gửi duyệt xếp…** | XN-261216-001, nhãn "Chờ duyệt xếp – chờ COO / Trưởng mua hàng & kho duyệt" | 486–488 |
| E19.5 | COO · Phê duyệt | Lọc **Giao hàng** › Duyệt XN-261216-001 | "Đã duyệt XN-261216-001" (**COO2-E19-2**) | 489–494 |
| E19.6 | OPS-LOG | Chuyến › **Xếp lên xe (đã duyệt)** | "Đã xếp … lên xe (đã duyệt)" | 495–497 |
| E19.7 | OPS-LOG · Việc của tôi | – | Dòng Chuyến của tôi (4) + Điều phối giao hàng (1) (**LOG2-3.7-1**); ⋯ › Mở trang chuyến | 498–502 |
| E20.1 | Tài xế · Chuyến của tôi | Ngày 15/12 › Sáng › **Bàn giao…** điểm 1: 64 °C, người nhận, **ảnh**, thu khay kỳ trước 230 | `DocumentFile/Upload` 200 + `DeliveryStop/Deliver` 200 | 453–459 |
| E20.2 | OPS-LOG · Sổ giao hàng › Giao nhận | **Xem ảnh** | Ảnh mở ngay trong trang (rộng 1366), nút **Tải về** | 460–464 |
| E20.3 | Tài xế | Bàn giao 16 điểm còn lại, mỗi điểm 62–66 °C | Chuyến **Hoàn thành 17/17**, 4.254 suất; trang chuyến tab "Điểm giao & biên nhận" có Xem ảnh | 465–470 |
| E20.4 | OPS-POS · Việc của tôi / Đối soát | – | Chưa có dòng RECON: đơn 15/12 chưa **Đã giao** (các ca khác chưa giao; luật GH-1 chỉ chuyển Đã giao khi mọi ca giao xong). Dòng RECON kiểm bằng test | 471–474 |
| 6.5 | OPS-LOG · Sổ giao hàng › Khay hộp | **Khai tồn / nhập khay mới…** › Đếm thực tế (loại điền sẵn KHAY) **14.000** | "sạch 14.000 … đủ" (lần đầu "Nhập thêm" 3.000 không đổi số sạch – lỗi mới, đã sửa – mục 3) | 475–484 |
| 6.5 | CEO · Bảng điều hành | – | Không còn cảnh báo thiếu khay (**CEO2-E24-2** phần khay) | 485 |

### 1b. E20 bằng vai Tài xế OPS-DRV (16/12, ca Sáng)

| # | Bước (vai) | Thao tác | Kết quả | Ảnh `img/flow` |
|---|---|---|---|---|
| 0 | Tiền đề (OPS-KIT) | 9 mẻ Sáng 16/12: `StartMany` + `Complete` (78 °C, lưu mẫu) → Chia suất › Theo món › **Xong món này · 17 điểm** × 6 món | 6/6 món · 17/17 điểm · **14.040 / 14.040 phần**; mọi mẻ tự "đã đóng gói xong" (không còn mẻ kẹt) | e20drv-sang-16-da-du |
| 1 | OPS-LOG · Giao hàng hôm nay | ⋯ › **Xe / tài xế…** › chọn [UAT] Tô Văn Yên › Lưu; **Xếp lên xe** | "Đã cập nhật xe / tài xế"; chuyến "Đã xếp lên xe" (nhãn tài xế mới) | e20drv-gan-tai-xe, e20drv-xep-len-xe |
| 2 | OPS-DRV · menu | Mở Giao hàng hôm nay; Việc của tôi | **Bị từ chối** Giao hàng hôm nay (đúng – không quyền điều phối); Việc của tôi có dòng chuyến | e20drv-viec-cua-toi |
| 3 | OPS-DRV · Chuyến của tôi | Hôm nay 16/12 › Sáng › **Đo nhiệt độ & xuất bến** 65 °C | "Đã xuất bến" | e20drv-chuyen-cua-toi, e20drv-da-xuat-ben |
| 4 | OPS-DRV | **Bàn giao…** điểm 1: ảnh + 63 °C | `DocumentFile/Upload` **200** (tài xế chỉ có `log-my-trip` vẫn tải được ảnh chuyến của mình) + `DeliveryStop/Deliver` 200 | e20drv-ban-giao-hop, e20drv-sau-ban-giao |
| 5 | OPS-DRV | Bàn giao 16 điểm còn lại, 62–66 °C | Chuyến **Đã xong 17/17**, 4.254 suất, đã thu khay kỳ trước | e20drv-giao-du |

**Lỗi tìm thấy:** tài khoản tài xế không có chức vụ → không hiện trong ô "Tài xế" (danh sách lọc theo chức vụ Tài xế / Lái xe hoặc tài xế mặc định của xe) → `tools/uat/roles.mjs` gán chức vụ **CV-LAI-XE** cho OPS-DRV.

**Quyền (lượt màn × vai, không lỗi JS):** FIN-ACC / OPS-POS không mở được Giao hàng hôm nay / Chuyến của tôi / Chia suất (bị từ chối – đúng); COO chỉ xem; OPS-KIT xem Sổ giao hàng (mới). Ảnh 390–427.

## 2. Màn thật cạnh mockup (1366 + 390)

| Vai · màn | Mockup | Màn thật | Lệch |
|---|---|---|---|
| OPS-KIT · Chia suất | `img/mockup/kit-pack-*.png` | `img/real/kit-pack-*.png` | Khớp (đã thêm cột **Suất ca**) |
| OPS-KIT · Sổ giao hàng | `kit-book-*` | `kit-book-*` | Tab không ghi số đếm (mockup có) |
| OPS-LOG · Giao hàng hôm nay | `log-today-*` | `log-today-*` | Khớp |
| OPS-LOG · Chuyến của tôi | `log-mine-*` | `log-mine-*` | Khớp |
| OPS-LOG · Sổ giao hàng | `log-book-*` | `log-book-*` | Tab không ghi số đếm |
| OPS-DRV · Chuyến của tôi / Việc của tôi | `drv-mine-*`, `drv-my-*` | `drv-mine-*`, `drv-my-*` | Khớp (chuyến Đã xong 16/12) |
| OPS-POS · Sổ giao hàng / Việc của tôi | `pos-book-*`, `pos-my-*` | `pos-book-*`, `pos-my-*` | Khớp |
| COO · Giao hàng hôm nay / Chia suất | `coo-today-*`, `coo-pack-*` | `coo-today-*`, `coo-pack-*` | Khớp (chỉ xem) |
| FIN-ACC · Sổ giao hàng / Định mức bao bì | `acc-book-*`, `acc-norm-*` | `acc-book-*`, `acc-norm-*` | Định mức: DB dev chưa có định mức nào |

## 3. Lỗi tìm thấy trong lượt và đã sửa

1. Chia suất treo "Đang tải…" – tab danh sách thiếu điều kiện lọc → sửa; lỗi tải bảng hiện câu "Không hiển thị được bảng chia suất – tải lại trang".
2. Số phần lẻ (1.630,7) với món **không ghi đơn vị** – D-198 d coi "suất" là đơn vị đếm → món không có đơn vị hoặc đơn vị 0 chữ số lẻ đều chia số nguyên.
3. Hệ quả của (2): mẻ 1.630,7 phần chia 1.630 → mẻ kẹt "Đạt", chặn Xuất bến → phần dư < 1 của món đếm được coi là đã đóng gói xong (test `FlowGapDeliveryTests`); 5 mẻ kẹt trên DB dev chuyển Đã đóng gói bằng API `ProductionBatch/Pack` (uat.ops-kit).
4. Khai tồn khay tại bếp cộng 3.000 nhưng "sạch" vẫn 0 (lịch sử giao đi nhiều hơn nhập → số dư âm bị cắt) → **Đếm thực tế** = đặt đúng số đếm bằng một dòng điều chỉnh (AVAILABLE / LOSS), khớp sổ thì báo không cần ghi (test `Kitchen_stocktake_…`).
5. Ảnh giao nhận tải file thay vì xem → hộp xem ảnh trong trang + Tải về (Sổ giao hàng, trang chuyến).
6. Chữ kỹ thuật: nhãn nhiệt độ có `TemperatureC`; lỗi "Chưa đo nhiệt độ lõi (TemperatureLog CORE)" → bỏ mã.
7. Tên chuyến mới dùng tên ca ("Chuyến Sáng 15/12 – xe …") thay mã ca.
8. Nhãn "Nhiệt độ lúc giao (°C) *" thiếu dấu bắt buộc; thông báo chuyến chưa xếp ở Chuyến của tôi; câu trống tab Đã đủ thực đơn.
9. Định mức / loại khay: đường dẫn trang đúng nhóm Danh mục hệ thống; chip lọc định mức bị nhân đôi.
10. responsive-audit: tên món làm tiêu đề cột ("Sữa Mori") bị bắt là "viết hoa từng chữ" → đánh dấu `data-raw` (dữ liệu), công cụ bỏ qua tiêu đề có `data-raw`.

## 4. Kiểm tra

- `dotnet build` 0 lỗi · `dotnet test` **1.234 / 1.234** (2 lượt đầu lỗi rải rác khi máy bận – chạy riêng các lớp đó xanh, lượt 3 xanh toàn bộ).
- `full-flow.http` (`tools/seed-demo`, admin, DEMOGH2B): **255 / 255** (sửa 11b.3 theo luật quét tem lô tươi của LOTX-1 – thêm 11b.3b quét, 11b.3c ghi sổ).
- `ng build` xanh.
- responsive-audit 6 màn (`log-packing-order`, `log-route`, `log-my-trip`, `log-execution`, `log-packaging-norm`, `log-packaging-type`) × 7 cỡ (390 / 768 / 820 / 1024 / 1180 / 1366 / 1440) × 5 vai (OPS-KIT, OPS-LOG, OPS-POS, COO, FIN-ACC): **189 lượt · 0 lỗi**; OPS-DRV mọi màn của vai (Chuyến của tôi, Việc của tôi + hộp thoại, Hướng dẫn, Kho tri thức) × 7 cỡ: **35 lượt · 0 lỗi**.
- `CHECK_menu_permission` (API `ConfigCheck/Get`, DB dev): **0 dòng** – "Menu / quyền đúng bản chuẩn".

## 5. Còn lại

- Dòng RECON (Điểm phát) trên giao diện chờ ngày có đủ mọi ca giao xong (đã có test).
- KIT3-E18-1: DB dev chưa có định mức bao bì đã duyệt → cảnh báo khi chia là đúng luật; cần nhập định mức thật.
- `PackagingUnitsPerMeal` mặc định 1 khay / suất → "cần ngày mai" rất lớn (13.787) – anh chốt số khay mỗi suất trong cấu hình / định mức.
- Tab Sổ giao hàng chưa ghi số đếm như mockup; chuyến tạo trước GH-2 vẫn tên cũ ("Chuyến TRUA …").
