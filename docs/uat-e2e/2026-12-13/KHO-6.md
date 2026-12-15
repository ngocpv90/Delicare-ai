# Biên bản kiểm KHO-6 – Bật sơ chế đầy đủ là chế độ vận hành (D-192) · 13/12/2026

Nhánh `feat/KHO-6-bat-so-che-day-du`. DB dev, UAT chạy **chế độ mặc định** (`start-uat.ps1` không tham số `-PrepMode` → appsettings gốc `Prep:Mode = FULL`, `Prep:FullSince = 2026-12-13`, `-KitchenStore -KitchenReceive`). Bấm trên Chrome headless bằng tài khoản thật `uat.*` (không admin). Ảnh 1366 + 390 trong `kho-6/`.

## 1. Đã sửa
| # | Việc | Sửa |
|---|---|---|
| 1 | KHO-6.1: chế độ chạy thật là OFF (appsettings) / MEASURE (UAT) → nhận hàng xong không có đường giao sơ chế | `appsettings.json` `Prep:Mode = FULL` + khóa mới `Prep:FullSince` (không bảng / cột / API mới). Test: `InMemoryApiFactory` / `ApiFactory` mặc định `OFF`, test nào cần chế độ khác đặt rõ. |
| 2 | Bật FULL làm 41 lô / 20 nguyên liệu tồn thô cũ (nhận lúc OFF) thành "Đang nhập – sơ chế" → bếp kẹt (D-192 e) | `InventoryLotRules.LoadAsync(…, fullSince)` – lô nhận trước `FullSince` giữ là tồn thô dùng được; mọi chỗ gọi (Tồn kho, Xuất cho bếp, kế hoạch mua, kiểm kê, dưới tồn tối thiểu, tem, Kho hôm nay) truyền cùng mốc. |
| 3 | **Phát hiện khi bấm tay:** tab Nhận hàng liệt kê ~30 dòng phiếu nhận cũ (09–12/12) thành "Chờ giao sơ chế" → Nhân viên kho dễ giao nhầm tồn thô cũ (kịch bản đã bấm nhầm 1 dòng – Me tươi, phiếu SC-261213-0007, đã hủy) | `WarehouseTodayService.Intake`: dòng nhận trước `FullSince` không vào luồng giao sơ chế (trừ dòng đã giao). Test `Kho6PrepFullTests.Today_board_does_not_ask_to_give_raw_lines_received_before_full_since` (đỏ khi bỏ phần sửa, xanh khi có). |
| 4 | Thông báo sau khi Lưu ghi "giao khi QA Đạt" / chưa nói đã giao sơ chế | `GoodsReceiptService.Many`: *Đã lập n phiếu nhập: n đã ghi sổ, n dòng đã giao Tổ sơ chế* (+ ", n chờ QA" chỉ khi `Qc:Mode = GATE`). Ô Giao sơ chế: *Giao Tổ sơ chế ngay khi lưu*. |
| 5 | KHO-6.2: bản cài chưa bật FULL không có dấu hiệu | Dòng báo ở form nhận + Việc kho hôm nay: *Bản cài chưa bật sơ chế đầy đủ – hàng nhận xong vào thẳng kho hàng hóa, không có bước giao Tổ sơ chế (quản trị viên bật trong cài đặt Sơ chế).* (đổi chữ so với D-192 d: bỏ "kho thô" và "Prep:Mode" vì luật quét chữ kỹ thuật D-163 g / D-88 chặn). |
| 6 | full-flow chạy dưới FULL vỡ 5 bước (mẻ không còn công đoạn Sơ chế) | `full-flow.http`: 10.1 đổi thành chốt "mẻ FULL không có công đoạn Sơ chế → 400", bỏ 10.2, số công đoạn 3 → 2; thêm **mục 8b** – nhận rau cải cần sơ chế → tự giao → Tồn kho "Đang nhập – sơ chế" (khả dụng 0) → cân sau 27 kg → nhập kho → mã sơ chế khả dụng 27, hết "Đang nhập – sơ chế". |

## 2. Bấm tay trọn luồng (KHO-6.3)
Phiếu mới: PO-261212-0910 (Mướp đắng – cần sơ chế, hàng mát, **Hậu kiểm ưu tiên**; Trứng cút – không cần sơ chế), PO-261212-0913 (Mướp đắng – để lại rồi giao sau).

| # | Vai | Bước | Kết quả | Đạt? | Ảnh |
|---|---|---|---|---|---|
| 1 | `uat.ops-wh` | Việc kho hôm nay › Nhận hàng (FULL) | Không có dòng báo "chưa bật" | Đạt | 01 |
| 2 | `uat.ops-wh` | Nhận theo số đơn PO-261212-0910 → form nhận | Mướp đắng: *Cần sơ chế · Hậu kiểm ưu tiên · Hàng mát · Cân thật*, ô Giao sơ chế tích sẵn; Trứng cút: *Đóng gói · Hậu kiểm ưu tiên* | Đạt | 02 |
| 3 | `uat.ops-wh` | Nhiệt độ thùng xe 6,5 °C (vùng có điều kiện 5–8 °C) → Lưu khi chưa ghi khắc phục | Chặn: *Mướp đắng: nhiệt độ ở vùng nhận có điều kiện – ghi khắc phục … hoặc bỏ dòng này* | Đạt | 03 |
| 4 | `uat.ops-wh` | Ghi khắc phục "Chuyển ngay vào tủ mát, dùng trước ca trưa" | Ô Giao sơ chế vẫn tích (hàng Hậu kiểm ưu tiên không phải chờ QA) | Đạt | 04 |
| 5 | `uat.ops-wh` | **Lưu** | *Đã lập 2 phiếu nhập: 2 đã ghi sổ, **1 dòng đã giao Tổ sơ chế*** + sự cố NCC Nhiệt độ + tự in 2 tem – **không chờ QA** (AC 1) | Đạt | 05 |
| 6 | `uat.ops-wh` | PO-261212-0913: bỏ tích Giao sơ chế → Lưu | *1 đã ghi sổ* – dòng để lại | Đạt | 06 |
| 7 | `uat.ops-wh` | Tab Nhận hàng: dòng để lại có nút **Giao sơ chế**; chỉ còn dòng nhận từ ngày bật FULL (6 nút – trước khi sửa #3 là ~30) | Đạt | Đạt | 07 |
| 8 | `uat.ops-wh` | Bấm **Giao sơ chế** trên dòng | *Đã giao sơ chế 1 mặt hàng · Hoàn tác (10)* | Đạt | 08 |
| 9 | `uat.ops-wh` | **Hoàn tác** | Dòng về "Chờ giao sơ chế", nút hiện lại | Đạt | 08b |
| 10 | `uat.ops-wh` | Giao lại | Đang sơ chế – ghép vào phiếu SC-261213-0005 (cùng nguyên liệu, chưa cân, trong 2 giờ) | Đạt | – |
| 11 | `uat.ops-kit` (Tổ sơ chế) | Việc kho hôm nay › tab Sơ chế | SC-261213-0005 Mướp đắng → Mướp đắng (sơ chế), 7 kg, giao bởi uat.ops-wh; **không có nút Nhập kho** | Đạt | 09 |
| 12 | `uat.ops-kit` | **Tách lỗi…** 0,3 kg "Dập, úng lá – trả NCC" | *Đã tách 0,3 hàng lỗi khỏi phiếu SC-261213-0005 và ghi sự cố NCC* | Đạt | 10 |
| 13 | `uat.ops-kit` | Gõ cân sau 5,7 kg trên dòng → **Ghi** | *Đã ghi 5,7 kg Mướp đắng – chờ Kho nhập kho* (hao hụt 14,9 %) | Đạt | 10b, 11 |
| 14 | `uat.ops-kit` | Người cân tự gọi Nhập kho (API PostMany) | Máy chủ không nhập (HTTP 200, `responseCode` ≠ 200 – nội dung lỗi không lưu lại ở lần chạy này); DB: phiếu do `uat.wh-scm` nhập kho, người cân `uat.ops-kit`. Quy tắc có test `Kho3IntakeTests.Post_is_warehouse_only_and_weigher_cannot_post_own_weighing` | Đạt (xem ghi chú) | – |
| 15 | `uat.wh-scm` (Nhân viên kho **khác người cân**) | Tab Nhập kho | 2 dòng (PO-0910 5 kg → 4; PO-0913 2 kg → 1,7), hao hụt 14,9 %, người cân uat.ops-kit, không cần cân kiểm (chưa có trung bình 30 ngày) | Đạt | 12 |
| 16 | `uat.wh-scm` | Chọn 2 dòng → **Nhập kho 2** (chọn nhiều) | *Đã nhập kho 1 mặt hàng* (1 phiếu sơ chế) + tự in tem lô sau sơ chế | Đạt | 14, 15 |
| 17 | `uat.ops-wh` | Tồn kho, tìm "Mướp đắng" | **Mướp đắng (sơ chế)** Kho mát: tồn 5,7 · khả dụng 5,7 (lô LO-261213-SC-04) | Đạt | 17 |
| 18 | `uat.ops-wh` | Tình trạng kho (tab Tất cả) | Mở được, không lỗi | Đạt | 18 |
| 19 | `uat.ops-wh` | Xuất cho bếp | Tab mở được; hôm nay không có mẻ cần Mướp đắng → lập phiếu xuất thử 0,5 kg Mướp đắng (sơ chế) qua API: hệ thống lấy lô **LO-261213-SC-04** (FEFO) – phiếu PX-261213-0022 đã hủy ngay ([DEMO]) | Đạt | 19 |
| 20 | `uat.ops-wh` | UAT chạy `-PrepMode MEASURE` (tạm) | Việc kho hôm nay + form nhận có dòng báo "Bản cài chưa bật sơ chế đầy đủ…" (AC 3) | Đạt | 20, 21 |
| 21 | `uat.qa` | Hậu kiểm dòng vừa nhận | **Chưa kiểm** – màn Hậu kiểm QA là QA-1.2 (chưa làm) | – | – |

Bảng đo gốc từng chặng: `kho-6/k6-a.md` (nhận), `k6-b2.md` (giao sau / Hoàn tác), `k6-c.md` (Tổ sơ chế), `k6-d.md` (nhập kho – dòng 1 ghi "KHÔNG ĐẠT" vì kịch bản đọc mã HTTP thay vì `responseCode`, xem bước 14), `k6-e.md` (tồn / xuất), `k6-off.md` (dòng báo).

## 3. Giao diện – responsive-audit 7 cỡ (1366 / 1180 / 1024 / 900 / 820 / 768 / 390)
| Vai | Màn | Lượt | Lỗi |
|---|---|---|---|
| `uat.ops-wh` | Việc kho hôm nay – tab Nhận hàng, Nhập kho, Xuất cho bếp, Tất cả (FULL) | 42 | 0 |
| `uat.ops-kit` | Việc kho hôm nay – tab Sơ chế (FULL) | 21 | 0 |
| `uat.ops-wh` | Việc kho hôm nay – tab Nhận hàng (MEASURE, có dòng báo) | 21 | 0 (lần đầu 14 lỗi chữ kỹ thuật «kho thô» → đã đổi chữ) |

Biên bản: `kho-6/resp-ops-wh.md`, `kho-6/resp-ops-kit.md`, `kho-6/resp-ops-wh-measure.md`.

## 4. Còn lại / rủi ro
- **Hàng lỗi tách ra** (0,3 kg) vẫn nằm ở lô thô → hiện ở Tồn kho › "Đang nhập – sơ chế" cho tới khi lập phiếu Trả NCC (thiết kế KHO-3: Tách lỗi không trừ kho). Đề xuất (chờ anh): hiện riêng nhãn "Chờ trả NCC" thay vì "Đang nhập – sơ chế".
- **Lô nhận sáng 13/12 trước khi bật FULL** (Thịt nạc vai heo đông lạnh 148,66 kg, Mông sấn 577 kg…) nhận cùng ngày `FullSince` nên là "Đang nhập – sơ chế" + "Chờ giao sơ chế" – Kho giao sơ chế như hàng mới (đúng D-192 e theo mốc ngày; nếu anh muốn coi là tồn thô cũ thì đổi `FullSince` sang 2026-12-14).
- Phiếu **SC-261213-0001** (Cá rô phi lê, tồn thô 10/12) do `admin` giao lúc 10:08 khi danh sách còn lỗi #3 – em **không** hủy (không phải phiếu của kịch bản); anh xem nếu là thao tác thử thì hủy ở tab Sơ chế.
- Bước 14: nội dung lỗi trả về khi người cân tự nhập kho chưa chụp lại (chỉ có mã phản hồi + DB).
- Bước 21 (QA hậu kiểm) chờ QA-1.2.
- Chưa kiểm trên SQL Server 2022 thật (máy chưa chạy Docker).
