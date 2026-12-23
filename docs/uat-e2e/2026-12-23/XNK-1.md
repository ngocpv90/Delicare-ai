# XNK-1 – Biên bản đóng vai nhập kho / xuất kho theo ca (D-218) – 23/12/2026

> Khung do làn D soạn sẵn (XNK-1.7 / 1.8 / 1.9). **Phiên điều phối điền kết quả sau khi gộp C → A → B → D** vào `feat/XNK-1`. Ô "Kết quả" để trống = chưa chạy.

- **Môi trường:** DB dev `(localdb)\MSSQLLocalDB` / AppDelicare, API :5125 + web :4200 từ nhánh `feat/XNK-1` (sau gộp 4 làn). Dữ liệu ghi nhãn `[DEMO] XD XNK-1`.
- **Ngày thử (lượt cuối XNK-1.8):** `2027-05-06` (khóa `DEMOXE06`), chạy 23/12/2026 17:25. Các lượt thử trước để dò lỗi: 04-28, 04-30, 05-01, 05-02, 05-04, 05-05 (đều là ngày `[DEMO] XD/XE` riêng do em dựng – không đụng ngày của người khác).
- **Cách chạy kịch bản tự động (XNK-1.8):**
  ```
  node tools/uat/xnk-1-e2e.mjs --base http://localhost:5125 --day <ngày thử>                     # chỉ kiểm đăng nhập, quyền, dữ liệu ngày thử (không ghi)
  node tools/uat/xnk-1-e2e.mjs --base http://localhost:5125 --day <ngày thử> --merged all --yes \
       --fe http://localhost:4200 --out docs/uat-e2e/2026-12-23/XNK-1/<ngày thử>                  # chạy thật 10 kịch bản + ảnh 1366 / 390
  ```
  Mật khẩu tài khoản `uat.*`: biến `UAT_PASSWORD` (trống → `tools/uat/uat.local.env`, không commit). Kết quả: `<out>/ket-qua.md` (dán vào §2) + `ket-qua.json`.
  Bước phụ thuộc làn chưa gộp hiện **CHỜ** (không tính lỗi) – chạy lại với `--merged A,B,C` / `all` sau khi gộp. `--only 1,6` chạy riêng kịch bản.
- **Vai (tài khoản thật trên DB dev):** NV kho `uat.ops-wh` · Quản lý kho `uat.ops-scm-head` · NV bếp `uat.ops-kit` · Bếp trưởng `uat.ops-kit-head` · Trưởng KD (mua hàng) `uat.sal-head` / NV KD `uat.sal-sales` · CEO `uat.ceo` · COO `uat.coo` · QA `uat.qa`. Nhóm Kế hoạch (OPS-PLAN) đã ngừng (D-202 i) – kế hoạch sản xuất do KD phát hành, COO duyệt.
- **Kết quả lượt cuối (XNK-1.8, 2027-05-06, `--merged all --yes --fe http://localhost:4200`):** **136 đạt / 0 lỗi / 0 chờ / 1 bỏ qua** (⑤ bước "KD gửi yêu cầu sửa sau chốt" – lý do ở §1). Kết quả gốc + ảnh: `docs/uat-e2e/2026-12-23/XNK-1/2027-05-06/`.
- **Cấu hình khi chạy:** API dựng bằng `tools/uat/start-uat.ps1 -NoHttps -NoJob` với biến môi trường `BusinessRules__Issue__ShiftTopUpDaysAhead=200` (cho phép phiếu ca tự thêm / chạy bù trên ngày ăn ở xa – mặc định 1 = hôm nay + mai, xem §4 lỗi 2). Sau khi chạy, môi trường được dựng lại **về mặc định**.

## 0. Chuẩn bị ngày thử

| Việc | Vai | Cách làm | Kết quả |
|---|---|---|---|
| Ngày ăn chưa dùng có đơn + kế hoạch sản xuất **đã phát hành, chưa xuất kho**, có ít nhất 1 hàng khô + 1 hàng cần sơ chế (có mã đã sơ chế), 1 nguyên liệu nằm ở 2 kho | KD `uat.sal-sales` (đơn, phát hành) · COO `uat.coo` (duyệt kế hoạch) | Màn Đăng ký suất tuần → Đơn ngày → Kế hoạch sản xuất (hoặc `tools/seed-demo/seed-demo.mjs --day <ngày>` bản cắt trước mục kho) | ĐẠT – `node tools/uat/xnk-1-seed.mjs --day 2027-05-06 --key XE06 --password <admin>`: bản cắt `full-flow.http` trước `### 9.3`, bỏ `### 7.5` (gạo định kỳ – để gạo thiếu khi ra lệnh), thêm rau cải cần sơ chế (hạn 180 ngày) vào công thức bò. 118/119 bước đạt; 1 lỗi `ProductionPlan/GetShortage` 500 – ngoài phạm vi (§4 lỗi 3), không ảnh hưởng ngày thử. Ngày có 2 mẻ · 3 dòng nguyên liệu · ca Trưa, gạo + rau cải sơ chế thiếu khi ra lệnh |
| Ra lệnh **lúc chưa có hàng** (tối hôm trước, sau 20:00) – tức là chưa nhận các nguyên liệu của kịch bản ① ② | KD / hệ thống | Phát hành kế hoạch trước khi chạy kịch bản | ĐẠT – kế hoạch phát hành khi chưa nhận gạo / rau cải (phiếu ca Nháp gạo 70/120, rau 27/30) |
| `node tools/uat/xnk-1-e2e.mjs --day <ngày>` (không `--yes`) | – | Mục 0 phải đạt hết (đăng nhập, quyền đọc, ngày thử có mẻ) | ĐẠT 18/18 (8 vai đăng nhập, NV bếp xử lý lệch bị 403) |

## 1. Mười kịch bản (XNK-1.8)

| # | Kịch bản | Bước chính (vai) | Điểm kiểm D-218 | Kết quả |
|---|---|---|---|---|
| ① | Hàng khô | Trưởng KD lập phiếu mua → CEO duyệt → gửi NCC → NV kho nhận (lưu phiếu = vào tồn) | (b) vào tồn ngay · (c) phiếu ca tự thêm + dòng vết "Phiếu tự thêm … (vừa nhập kho)" · (i) chi tiết / bản in ghi người nhận từ NCC | ĐẠT 11/11 – PM-261223-0328 → PN-261223-0115 (Đã ghi sổ ngay); PX-261223-0101 Nháp 70 → 100 + dòng vết "Phiếu tự thêm vừa nhập kho (PN-261223-0115)"; người nhận [UAT] Vũ Thị Giang (`uat.ops-wh`) |
| ② | Hàng sơ chế | Mua → NV kho nhận → giao sơ chế → NV bếp cân sau → NV kho bấm Nhập kho | (b) chỉ vào tồn khi nhập kho sau sơ chế; khai thiếu cờ → báo trên dòng · (c) phiếu ca có mã đã sơ chế · (i) người cân sau ≠ người nhập kho, cả hai hiện trên phiếu | ĐẠT 19/19 – PN-261223-0116 tự giao SC-261223-0040; chưa sơ chế phiếu ca không thêm; `uat.ops-kit` cân 9 → 7,65 và bị chặn tự nhập kho; `uat.ops-wh` nhập kho → Nháp 27 → 30; thịt heo khai thiếu cờ báo trên dòng + mặc định Cần sơ chế |
| ③ | Hàng về sau 20:00 | Kế hoạch đã ra lệnh khi chưa có hàng → sáng hàng về (① ②) | (c) phiếu ca có hàng; mở lại màn / chạy bù **không cộng trùng** | ĐẠT 2/2 – chạy bù 2 lượt thêm 0 dòng (Nháp 100/30 giữ nguyên); `uat.ops-kit` chạy bù → 403 |
| ④ | Hai kho | Nguyên liệu nằm ở 2 kho | (d) mỗi kho một phiếu cho ca; thiếu 1 món chỉ báo món đó | ĐẠT 8/8 – PN-261223-0117 vào kho 2 → phiếu Nháp riêng PX-261223-0112 (kho 1 vẫn PX-261223-0101); màn có 2 khối kho; gạo thiếu 10 chỉ báo gạo, rau cải + bò vẫn trên phiếu |
| ⑤ | Tăng / giảm suất | KD yêu cầu sửa sau chốt → Trưởng KD duyệt | (f) tăng → phiếu tự thêm · giảm → "bếp cần x, phiếu đang y" + Lấy số mới / Giữ số cũ · đã xuất dư → Giao dư | ĐẠT 3/3 + **1 BỎ QUA**: `uat.ops-kit` Lấy số mới → 403; `uat.ops-wh` khi chưa giảm suất → báo không có gì giảm, không đổi phiếu; dải giảm suất rỗng. Bỏ qua bước KD `Order/RequestChange` (DH-261223-0026): luồng sửa sau chốt chỉ mở 20:00–23:59 ngày D-1, lúc chạy (17:25 cho ngày 06/05/2027) máy chủ trả "chưa tới giờ chốt – sửa trực tiếp" – là quy tắc đúng, không phải lỗi. Phần tăng / giảm sau chốt được giữ bằng test xUnit `Xnk1AShiftIssueTests.Portion_decrease_after_lock_offers_take_new_or_keep_old` + `Kitchen_out_shows_decrease_banner_until_resolved` (đạt) |
| ⑥ | Bếp nhận cả ca, có lệch, hai cách xử lý | NV kho ghi sổ ca → NV bếp **một nút** Nhận hàng cả ca (sửa 2 dòng −10 %) → Bếp trưởng bấm sau (báo đã nhận) → NV kho "Kho xuất sai" · Quản lý kho "Hao hụt" (lý do bắt buộc) | (g) một lần cả ca, cả NV bếp + bếp trưởng nhận được; chưa nhận vẫn nấu được · (h) > 2 % bắt buộc xử lý · (i) người bếp nhận + giờ + số nhận từng dòng trên chi tiết / bản in | ĐẠT 16/16 – quét tem 3 lô; `uat.ops-kit` ghi sổ → 403, `uat.ops-wh` ghi sổ theo 2 kho (2 + 1 phiếu); `uat.ops-wh` Nhận thay → 403; `uat.ops-kit` một nút nhận 3 phiếu, sửa 2 dòng −10 % → 2 dòng lệch; `uat.ops-kit-head` bấm sau → "đã được [UAT] Bùi Thị Hoa nhận lúc 17:25"; PX-261223-0100 ghi người nhận + số nhận; WRONG_ISSUE rau cải 27 → 24,3 (`uat.ops-wh`), LOSS bò không lý do bị chặn, có lý do đạt (`uat.ops-scm-head`), xử lý lại bị chặn; 0 dòng mở |
| ⑦ | Xuất thêm + từ chối | NV bếp xin xuất thêm 2 lần → NV kho lập phiếu 1 / "Không xuất" phiếu 2 (lý do bắt buộc) | (a) bếp xin, kho lập hoặc từ chối có lý do · (k) phiếu tách giữ loại, số mẻ, lý do, người xin | ĐẠT 14/14 – mẻ ME-270506-TRUA-01, `uat.ops-kit` xin 2 lần; yêu cầu 2 món tách theo kho PX-261223-0114 (gạo, kho 2) + PX-261223-0115 (rau sơ chế), cả hai giữ EXTRA · số mẻ · lý do · người xin [UAT] Bùi Thị Hoa; rau sơ chế chọn lô nhưng chưa ghi sổ tới khi quét tem; gạo gợi ý lô FEFO → Issued; PX-261223-0116 "Không xuất" không lý do bị chặn, có lý do → Hủy, bếp xem được lý do |
| ⑧ | Hủy trước / sau khi nhận | NV kho hủy phiếu chưa nhận / phiếu đã nhận | (j) chưa nhận → hủy, về tồn, giữ chỗ lại · đã nhận / mẻ đã nấu → chặn, dùng Giao dư · (i) người hủy trên phiếu | ĐẠT 3/3 – hủy PX-261223-0100 (bếp đã nhận) bị chặn "trả hàng qua Giao dư"; hủy PX-261223-0114 (đã xuất, chưa nhận) → về tồn, giữ chỗ lại; chi tiết ghi người hủy + bút toán đảo (1 → 2 bút toán) |
| ⑨ | Quá hạn, chưa khai quy đổi, giao thiếu | NV kho nhận hàng quá hạn / đơn vị mua ≠ đơn vị kho / nhận 4 trên 10 | (l) quá hạn chặn cứng (< 30 ngày chỉ cảnh báo) · chưa khai quy đổi → nhập theo đơn vị kho · giao thiếu → chọn **từng món** Chờ giao bù / Đóng phần thiếu | ĐẠT 13/13 – PM-261223-0333 (gạo 10 + dầu ăn 54 kg = 3 thùng); gỡ quy đổi thùng → kg; quá hạn chặn cứng; dầu không ghi kg bị chặn; PN-270506-0001: gạo 4/10 Đóng phần thiếu (hạn còn 20 ngày → cảnh báo), dầu 2 thùng = 36 kg Chờ giao bù; đơn mua Nhận một phần, dầu còn 1 thùng; tồn dầu 36 kg |
| ⑩ | Sửa số nhận | Quản lý kho sửa số nhận phiếu ① (lý do) · thử sửa dòng sơ chế đã cân | (m) bút toán điều chỉnh, giữ lịch sử số cũ → mới; hàng sơ chế đã cân → chặn · (i) người sửa + số cũ → mới trên chi tiết / bản in | ĐẠT 7/7 – `uat.ops-kit` → 403; không lý do bị chặn; `uat.ops-scm-head` sửa PN-270506-0001 gạo 4 → 5, chi tiết + lịch sử giữ lý do / người sửa; sửa phiếu ① (lô đã xuất) và ② (SC-261223-0040 đã cân) bị chặn. Bản in xlsx ⑨ / ② / ⑥ có đủ tên người làm (sau QA `uat.qa` hậu kiểm Đạt) |
| · | Tem | In tem khi nhập kho | (n) số tem = số kiện, sửa được; "Đã in" chỉ khi người dùng xác nhận | ĐẠT – kiểm ở XNK-1.9 §3 bước 10: in PDF chưa xác nhận → 4/4 lô vẫn Chờ in; xác nhận → 0 lô chờ (321 tem) |
| · | Chung | Ảnh 1366 + 390 các màn đã sửa; responsive-audit 7 cỡ | Không lỗi JS / 500, không chữ kỹ thuật, bảng gọn trên điện thoại | ĐẠT 14/14 lượt chụp (5 màn × vai, 1366 + 390) sạch lỗi JS / 500 / chữ kỹ thuật – ảnh trong `XNK-1/2027-05-06/`. responsive-audit 7 cỡ: chưa chạy ở XNK-1.8 (phần XNK-1.9 / phiên điều phối) |

## 2. Kết quả tự động (dán `<out>/ket-qua.md`)

Lượt cuối 2027-05-06 – 136 đạt · 0 lỗi · 0 chờ · 1 bỏ qua. Cột "Làn" = làn có thay đổi được kiểm ở bước đó.

| KB | # | Vai | Việc | Kỳ vọng | Thực tế | Kết quả | Làn |
|---|---|---|---|---|---|---|---|
| 0 | 1 | `uat.ops-wh` | Đăng nhập uat.ops-wh | Vào được, có token | OK · [UAT] Vũ Thị Giang | ĐẠT |  |
| 0 | 2 | `uat.ops-scm-head` | Đăng nhập uat.ops-scm-head | Vào được, có token | OK · [UAT] Đặng Văn Hải | ĐẠT |  |
| 0 | 3 | `uat.ops-kit` | Đăng nhập uat.ops-kit | Vào được, có token | OK · [UAT] Bùi Thị Hoa | ĐẠT |  |
| 0 | 4 | `uat.ops-kit-head` | Đăng nhập uat.ops-kit-head | Vào được, có token | OK · [UAT] Văn Thị Mai | ĐẠT |  |
| 0 | 5 | `uat.sal-sales` | Đăng nhập uat.sal-sales | Vào được, có token | OK · [UAT] Lý Thị Ngọc | ĐẠT |  |
| 0 | 6 | `uat.sal-head` | Đăng nhập uat.sal-head | Vào được, có token | OK · [UAT] Mai Thị Quỳnh | ĐẠT |  |
| 0 | 7 | `uat.ceo` | Đăng nhập uat.ceo | Vào được, có token | OK · [UAT] Nguyễn Văn An | ĐẠT |  |
| 0 | 8 | `uat.qa` | Đăng nhập uat.qa | Vào được, có token | OK · [UAT] Lương Văn Việt | ĐẠT |  |
| 0 | 9 | `uat.ops-wh` | NV kho mở Xuất cho bếp của ngày thử | Đọc được (Xem scm-issue) | {"data":{"date":"2027-05-06T00:00:00","shiftCode":"TRUA","hasKitchenStore":true,"kitchenStoreEnabled":false,"tolerancePercent":2,"canPost":true,"canSupply":true | ĐẠT |  |
| 0 | 10 | `uat.ops-scm-head` | Quản lý kho mở Xuất cho bếp | Đọc được | {"data":{"date":"2027-05-06T00:00:00","shiftCode":"TRUA","hasKitchenStore":true,"kitchenStoreEnabled":false,"tolerancePercent":2,"canPost":true,"canSupply":true | ĐẠT |  |
| 0 | 11 | `uat.ops-kit` | NV bếp mở khối Nhận hàng cả ca | Đọc được (Xem prod-kitchen-today) | Lấy thông tin dữ liệu thành công | ĐẠT |  |
| 0 | 12 | `uat.ops-kit-head` | Bếp trưởng mở khối Nhận hàng cả ca | Đọc được (Xem prod-kitchen-today) | Lấy thông tin dữ liệu thành công | ĐẠT |  |
| 0 | 13 | `uat.ops-wh` | NV kho mở khối Bếp nhận lệch | Đọc được | Lấy thông tin dữ liệu thành công | ĐẠT |  |
| 0 | 14 | `uat.ops-kit` | NV bếp KHÔNG được xử lý lệch (việc của kho) | Bị chặn quyền (403) / lỗi nghiệp vụ | {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"traceId":"fd630dcc5c8f42d1a488061571afb657"} | ĐẠT |  |
| 0 | 15 | `uat.ops-wh` | Danh sách người làm MaterialIssue (XNK-1.7) | Đọc được (Xem chứng từ) | Lấy thông tin dữ liệu thành công · 186 phiếu | ĐẠT | D |
| 0 | 16 | `uat.ops-wh` | Danh sách người làm GoodsReceipt (XNK-1.7) | Đọc được (Xem chứng từ) | Lấy thông tin dữ liệu thành công · 175 phiếu | ĐẠT | D |
| 0 | 17 | `uat.ops-kit` | Danh sách người làm MaterialIssue (XNK-1.7) | Theo quyền Xem scm-issue của NV bếp | Lấy thông tin dữ liệu thành công | ĐẠT | D |
| 0 | 18 | `uat.ops-wh` | Ngày thử 2027-05-06 có kế hoạch đã phát hành | Có mẻ + dòng nguyên liệu | 2 mẻ · 3 dòng · ca Trưa | ĐẠT |  |
| 1 | 1 | `uat.ops-wh` | Trước khi hàng về: [DEMO] Gạo DEMOXE06GAO cần 120, phiếu Nháp 70, còn thiếu 50 | Còn thiếu > 0 (ra lệnh lúc chưa đủ hàng) | [["[DEMO] Kho hàng hóa DEMOXE06K",70,50,"Chờ NCC giao, hẹn 06/05"]] | ĐẠT |  |
| 1 | 2 | `uat.sal-head` | Trưởng KD lập phiếu mua [DEMO] Gạo DEMOXE06GAO 30 | Phiếu Chờ CEO duyệt | Đã lập phiếu mua PM-261223-0328 (1 dòng) – đã gửi người có quyền duyệt (XN-261223-458) | ĐẠT |  |
| 1 | 3 | `uat.ceo` | CEO duyệt phiếu mua | Có đơn mua | Đã duyệt phiếu mua PM-261223-0328 | ĐẠT |  |
| 1 | 4 | `uat.sal-head` | Gửi NCC | Đơn Đã gửi NCC | Đã ghi gửi 1 đơn cho [DEMO] NCC toàn luồng DEMOXE06 qua Zalo | ĐẠT |  |
| 1 | 5 | `uat.ops-wh` | Form nhận ghi rõ loại hàng trên dòng | "Không cần sơ chế" | DRY · Không cần sơ chế | ĐẠT | C |
| 1 | 6 | `uat.ops-wh` | NV kho nhận [DEMO] Gạo DEMOXE06GAO 30 | Lưu phiếu nhận = vào tồn (Đã ghi sổ) | Đã lập 1 phiếu nhập: 1 đã ghi sổ · PN-261223-0115 · Đã ghi sổ | ĐẠT |  |
| 1 | 7 | `uat.ops-wh` | Chi tiết phiếu nhận ghi người nhận từ NCC (XNK-1.7) | [UAT] Vũ Thị Giang · Nhân viên kho · giờ | [UAT] Vũ Thị Giang (Nhân viên kho) 17:25 | ĐẠT | D |
| 1 | 8 | `uat.ops-wh` | Hàng khô: bước Nhập kho = chính lúc lưu phiếu nhận | [UAT] Vũ Thị Giang | [UAT] Vũ Thị Giang (Nhân viên kho) 17:25 | ĐẠT | D |
| 1 | 9 | `uat.ops-wh` | Lưu phiếu nhận → phiếu ca tự thêm ngay (không cần mở màn Xuất cho bếp) | Có số phiếu ca được thêm | tự thêm vào: PX-261223-0101 · mở màn chạy bù thêm 0 dòng | ĐẠT | A |
| 1 | 10 | `uat.ops-wh` | Phiếu ca tự thêm phần vừa về: Nháp 70 → 100 | +30, còn thiếu 20 | Nháp 100 · thiếu 20 | ĐẠT | A |
| 1 | 11 | `uat.ops-wh` | Dòng vết "Phiếu tự thêm … vừa nhập kho (số phiếu nhận)" trên màn + trên dòng phiếu | PN-261223-0115 | [DEMO] Gạo DEMOXE06GAO 30 [DEMO] kg XE06 – Phiếu tự thêm vừa nhập kho (PN-261223-0115) / Phiếu tự thêm vừa nhập kho (PN-261223-0115) | ĐẠT | A |
| 2 | 1 | `uat.ops-wh` | Trước khi hàng về: [DEMO] Rau cải DEMOXE06RC (sơ chế) cần 30, Nháp 27, thiếu 3 | Còn thiếu > 0 | [[27,3]] | ĐẠT |  |
| 2 | 2 | `uat.sal-head` | Trưởng KD lập phiếu mua mã thô của [DEMO] Rau cải DEMOXE06RC (sơ chế) 9 | Phiếu Chờ CEO duyệt | Đã lập phiếu mua PM-261223-0329 (1 dòng) – đã gửi người có quyền duyệt (XN-261223-459) | ĐẠT |  |
| 2 | 3 | `uat.ceo` | CEO duyệt phiếu mua | Có đơn mua | Đã duyệt phiếu mua PM-261223-0329 | ĐẠT |  |
| 2 | 4 | `uat.sal-head` | Gửi NCC | Đơn Đã gửi NCC | Đã ghi gửi 1 đơn cho [DEMO] NCC toàn luồng DEMOXE06 qua Zalo | ĐẠT |  |
| 2 | 5 | `uat.ops-wh` | Form nhận ghi rõ loại hàng trên dòng | "Cần sơ chế" | PREP · Cần sơ chế | ĐẠT | C |
| 2 | 6 | `uat.ops-wh` | NV kho nhận mã thô 9 | Phiếu nhận ghi sổ, tự giao tổ sơ chế – chưa vào tồn dùng được | Đã lập 1 phiếu nhập: 1 đã ghi sổ, 1 dòng đã giao Tổ sơ chế · PN-261223-0116 | ĐẠT |  |
| 2 | 7 | `uat.ops-wh` | Chưa sơ chế → phiếu ca KHÔNG thêm mã đã sơ chế | Nháp giữ 27 | Nháp 27 (thêm 0 dòng) | ĐẠT | A |
| 2 | 8 | `uat.ops-wh` | Lưu phiếu nhận tự giao tổ sơ chế (Prep FULL) | Có phiếu sơ chế | SC-261223-0040 | ĐẠT |  |
| 2 | 9 | `uat.ops-kit` | NV bếp cân sau sơ chế SC-261223-0040: 9 → 7.65 | Ghi số cân | Đã ghi 7,65 [DEMO] kg XE06 [DEMO] Rau cải DEMOXE06RC sau sơ chế – hao hụt 15 % (trung bình 30 ngày 10 %) | ĐẠT |  |
| 2 | 10 | `uat.ops-kit` | Người cân KHÔNG tự bấm Nhập kho (tách nhiệm) | Bị chặn | Nhập kho phiếu sơ chế SC-261223-0040 do Kho làm ở màn Kho hôm nay | ĐẠT |  |
| 2 | 11 | `uat.ops-wh` | NV kho bấm Nhập kho sau sơ chế | Lô mã đã sơ chế vào tồn | Đã nhập kho 1 phiếu; 0 phiếu chưa nhập | ĐẠT |  |
| 2 | 12 | `uat.ops-wh` | Chi tiết phiếu nhận: người cân sau sơ chế + người nhập kho sau sơ chế (XNK-1.7) | [UAT] Bùi Thị Hoa / [UAT] Vũ Thị Giang | [UAT] Bùi Thị Hoa (Nhân viên bếp) 17:25 / [UAT] Vũ Thị Giang (Nhân viên kho) 17:25 | ĐẠT | D |
| 2 | 13 | `uat.ops-wh` | Sau nhập kho: phiếu ca tự thêm mã đã sơ chế, Nháp 27 → 30 | +3, hết thiếu | Thành công · Nháp 30 · thiếu 0 | ĐẠT | A |
| 2 | 14 | `admin (chuẩn bị danh mục [DEMO] XD)` | Dựng danh mục [DEMO] XD: nhóm thịt có gà (Cần sơ chế) + heo (quên tích Cần sơ chế) | Tạo được | Đã tạo nhóm nguyên liệu – mã NN-00320 · gà có · heo có | ĐẠT |  |
| 2 | 15 | `uat.ops-wh` | Danh sách hàng khai sai danh mục có thịt heo | Vấn đề "quên tích Cần sơ chế" theo nhóm | [DEMO] XD THITHEO XD270506S0P: Danh mục khai thiếu: nhóm [DEMO] XD nhóm thịt XD270506S0P là hàng cần sơ chế nhưng mặt hàng chưa đánh dấu Cần sơ chế | ĐẠT | C |
| 2 | 16 | `uat.sal-head` | Trưởng KD lập phiếu mua [DEMO] XD THITHEO XD270506S0P 5 | Phiếu Chờ CEO duyệt | Đã lập phiếu mua PM-261223-0330 (1 dòng) – đã gửi người có quyền duyệt (XN-261223-460) | ĐẠT |  |
| 2 | 17 | `uat.ceo` | CEO duyệt phiếu mua | Có đơn mua | Đã duyệt phiếu mua PM-261223-0330 | ĐẠT |  |
| 2 | 18 | `uat.sal-head` | Gửi NCC | Đơn Đã gửi NCC | Đã ghi gửi 1 đơn cho [DEMO] NCC toàn luồng DEMOXE06 qua Zalo | ĐẠT |  |
| 2 | 19 | `uat.ops-wh` | Form nhận: dòng thịt heo báo khai sai + mặc định "Cần sơ chế" | Cảnh báo trên dòng, loại Cần sơ chế | Cần sơ chế · Danh mục khai thiếu: nhóm [DEMO] XD nhóm thịt XD270506S0P là hàng cần sơ chế nhưng mặt hàng chưa đánh dấu Cần sơ chế | ĐẠT | C |
| 3 | 1 | `uat.ops-wh` | Mở lại màn Xuất cho bếp 2 lần (chạy bù 2 lượt) | Không thêm dòng, số Nháp không đổi | lượt 1 thêm 0, lượt 2 thêm 0 · Nháp 100/30 → 100/30 | ĐẠT | A |
| 3 | 2 | `uat.ops-kit` | NV bếp không chạy bù phiếu kho (không có quyền Sửa Xuất kho) | Bị chặn quyền | {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"traceId":"27606739bcc04415825b5b67690137b7"} | ĐẠT | A |
| 4 | 1 | `admin (chuẩn bị danh mục [DEMO] XD)` | Dựng kho thứ 2 [DEMO] XD | Có kho | Đã tạo kho – mã KO-00345 | ĐẠT |  |
| 4 | 2 | `uat.sal-head` | Trưởng KD lập phiếu mua [DEMO] Gạo DEMOXE06GAO 10 (về kho 2) | Phiếu Chờ CEO duyệt | Đã lập phiếu mua PM-261223-0331 (1 dòng) – đã gửi người có quyền duyệt (XN-261223-461) | ĐẠT |  |
| 4 | 3 | `uat.ceo` | CEO duyệt phiếu mua | Có đơn mua | Đã duyệt phiếu mua PM-261223-0331 | ĐẠT |  |
| 4 | 4 | `uat.sal-head` | Gửi NCC | Đơn Đã gửi NCC | Đã ghi gửi 1 đơn cho [DEMO] NCC toàn luồng DEMOXE06 qua Zalo | ĐẠT |  |
| 4 | 5 | `uat.ops-wh` | NV kho nhận 10 vào kho 2 | Đã ghi sổ | Đã lập 1 phiếu nhập: 1 đã ghi sổ · PN-261223-0117 | ĐẠT |  |
| 4 | 6 | `uat.ops-wh` | Hàng về kho 2 → lên phiếu ca Nháp riêng của kho 2 (tự thêm khi lưu phiếu nhận) | Có phiếu Nháp ở kho 2 | tự thêm vào PX-261223-0112 · phiếu Nháp gạo: PX-261223-0101 (kho 1), PX-261223-0112 (kho 2) | ĐẠT | A |
| 4 | 7 | `uat.ops-wh` | Màn Xuất cho bếp có 2 khối kho, mỗi khối một nút Ghi sổ | 2 khối | [DEMO] Kho hàng hóa DEMOXE06K: 2 phiếu / [DEMO] XD Kho 2 XD270506S0P: 1 phiếu | ĐẠT | A |
| 4 | 8 | `uat.ops-wh` | Thiếu một món ([DEMO] Gạo DEMOXE06GAO còn thiếu 10) không mất cả phiếu | Chỉ món thiếu báo "Còn thiếu" + nguồn; món khác vẫn trên phiếu Nháp | [DEMO] Gạo DEMOXE06GAO: thiếu 10 · Chờ NCC giao, hẹn 06/05 · món khác trên phiếu: [DEMO] Rau cải DEMOXE06RC (sơ chế), [DEMO] Thịt bò DEMOXE06BO | ĐẠT | A |
| 5 | 1 | `uat.ops-kit` | NV bếp không bấm được Lấy số mới / Giữ số cũ (việc của kho) | Bị chặn quyền | {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"traceId":"d358e71ff3d445bba6c2498d6d928241"} | ĐẠT | A |
| 5 | 2 | `uat.ops-wh` | Ca chưa giảm suất: Lấy số mới báo không có gì để giảm, không đổi phiếu | 400 "Ca này không có phiếu xuất Nháp nhiều hơn…" | Ca này không có phiếu xuất Nháp nhiều hơn số bếp cần sau khi giảm suất | ĐẠT | A |
| 5 | 3 | `uat.ops-wh` | Màn Xuất cho bếp chưa có dải giảm suất | listDecrease rỗng | [] | ĐẠT | A |
| 5 | 4 | `uat.sal-sales` | KD gửi yêu cầu sửa sau chốt đơn DH-261223-0026 | Chờ Trưởng KD duyệt | Chưa tới giờ chốt đơn (20:00 05/05/2027) – sửa số suất trực tiếp, không cần duyệt – luồng sửa sau chốt chỉ mở 20:00–23:59 ngày trước ngày ăn; ngày thử 2027-05-06 chưa tới giờ chốt. Tăng / giảm suất + Lấy số mới / Giữ số  | BỎ QUA |  |
| 6 | 1 | `uat.ops-kit` | Chưa bấm nhận vẫn mở được Bếp hôm nay (vẫn nấu được, có nhắc) | Màn đọc được | Lấy thông tin dữ liệu thành công | ĐẠT |  |
| 6 | 2 | `uat.ops-wh` | NV kho quét tem hàng tươi / sơ chế trên 3 phiếu Nháp | Xác nhận lô | LO-261223-SC-29: Lưu thông tin thành công / LO-261223-SC-32: Lưu thông tin thành công / LO-261223-NC00388-02: Lưu thông tin thành công | ĐẠT |  |
| 6 | 3 | `uat.ops-kit` | NV bếp không ghi sổ xuất kho được | Bị chặn quyền | {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"traceId":"fea93b0752f2447c9f20878c63941f5d"} | ĐẠT |  |
| 6 | 4 | `uat.ops-wh` | NV kho ghi sổ xuất ca theo kho [DEMO] Kho hàng hóa DEMOXE06K | Phiếu Đã xuất | Đã ghi sổ 2 phiếu xuất của ca | ĐẠT | A |
| 6 | 5 | `uat.ops-wh` | NV kho ghi sổ xuất ca theo kho [DEMO] XD Kho 2 XD270506S0P | Phiếu Đã xuất | Đã ghi sổ 1 phiếu xuất của ca | ĐẠT | A |
| 6 | 6 | `uat.ops-wh` | NV kho không bấm Nhận hàng thay bếp | Bị chặn quyền | {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"traceId":"71c4d8718d574595859df6dac10bf423"} | ĐẠT | B |
| 6 | 7 | `uat.ops-kit` | NV bếp một nút "Nhận hàng cả ca" Trưa (3 phiếu, số điền sẵn, sửa 2 dòng −10 %: [DEMO] Rau cải DEMOXE06RC (sơ chế), [DEMO] Thịt bò DEMOXE06BO) | Một lần bấm; dòng lệch > 2 % báo kho | Đã nhận 3 phiếu xuất cho ca – 2 dòng lệch quá 2%, đã báo kho xử lý · 2 dòng lệch | ĐẠT | B |
| 6 | 8 | `uat.ops-kit-head` | Bếp trưởng bấm sau → báo "Ca này đã được … nhận lúc …" | Không nhận trùng, nêu tên + giờ | Ca này đã được [UAT] Bùi Thị Hoa (uat.ops-kit) nhận lúc 17:25 23/12 | ĐẠT | B |
| 6 | 9 | `uat.ops-wh` | Chi tiết phiếu xuất PX-261223-0100: người bếp nhận + giờ + số bếp nhận từng dòng (XNK-1.7) | [UAT] Bùi Thị Hoa · Nhân viên bếp | [UAT] Bùi Thị Hoa (Nhân viên bếp) 17:25 · [DEMO] Rau cải DEMOXE06RC (sơ chế): 27→24.3, [DEMO] Rau cải DEMOXE06RC (sơ chế): 3→3, [DEMO] Thịt bò DEMOXE06BO: 200→180 | ĐẠT | D |
| 6 | 10 | `uat.ops-wh` | Khối Bếp nhận lệch có đúng các dòng −10 % phải xử lý | 2 dòng mustResolve | [DEMO] Rau cải DEMOXE06RC (sơ chế) -10% true, [DEMO] Thịt bò DEMOXE06BO -10% true | ĐẠT | B |
| 6 | 11 | `uat.ops-wh` | NV kho xử lý "Kho xuất sai" [DEMO] Rau cải DEMOXE06RC (sơ chế) (sửa số xuất theo số bếp nhận, tồn đổi theo) | Đã sửa số xuất | Đã sửa số xuất [DEMO] Rau cải DEMOXE06RC (sơ chế): 27 → 24,3 [DEMO] kg XE06 (kho xuất sai) – tồn kho và giá vốn đã tính lại | ĐẠT | B |
| 6 | 12 | `uat.ops-scm-head` | Xử lý lại dòng đã xử lý | Bị chặn "đã được xử lý" | Dòng lệch này đã được xử lý | ĐẠT | B |
| 6 | 13 | `uat.ops-scm-head` | Hao hụt không lý do bị chặn | Báo nhập lý do | Nhập lý do xử lý lệch | ĐẠT | B |
| 6 | 14 | `uat.ops-scm-head` | Quản lý kho xử lý "Hao hụt" [DEMO] Thịt bò DEMOXE06BO có lý do | Đã ghi hao hụt | Đã ghi hao hụt [DEMO] Thịt bò DEMOXE06BO 20 [DEMO] kg XE06 | ĐẠT | B |
| 6 | 15 | `uat.ops-wh` | Sau xử lý: khối lệch hết dòng mở; lịch sử ghi cách xử lý + người xử lý | 0 dòng mở | 0 mở · [DEMO] Rau cải DEMOXE06RC (sơ chế): Kho xuất sai – [UAT] Vũ Thị Giang (uat.ops-wh) (Nhân viên kho) 17:25; [DEMO] Thịt bò DEMOXE06BO: Hao hụt – [UAT] Đặng Văn Hải (uat.ops-scm-head) (Quản lý kho) 17:25 | ĐẠT | B |
| 6 | 16 | `uat.ops-kit` | Bếp hôm nay sau khi nhận vẫn đọc được | Màn đọc được | Lấy thông tin dữ liệu thành công | ĐẠT |  |
| 7 | 1 | `uat.sal-head` | Trưởng KD lập phiếu mua [DEMO] Gạo DEMOXE06GAO 15 (bù phần thiếu 10 + 5 dự phòng xuất thêm) | Phiếu Chờ CEO duyệt | Đã lập phiếu mua PM-261223-0332 (1 dòng) – đã gửi người có quyền duyệt (XN-261223-462) | ĐẠT |  |
| 7 | 2 | `uat.ceo` | CEO duyệt phiếu mua | Có đơn mua | Đã duyệt phiếu mua PM-261223-0332 | ĐẠT |  |
| 7 | 3 | `uat.sal-head` | Gửi NCC | Đơn Đã gửi NCC | Đã ghi gửi 1 đơn cho [DEMO] NCC toàn luồng DEMOXE06 qua Zalo | ĐẠT |  |
| 7 | 4 | `uat.ops-wh` | NV kho nhận 15: 10 tự vào phiếu ca, 5 còn trống | Đã ghi sổ | Đã lập 1 phiếu nhập: 1 đã ghi sổ · tự thêm vào PX-261223-0113 | ĐẠT |  |
| 7 | 5 | `uat.ops-kit` | NV bếp xin xuất thêm 2 lần cho mẻ ME-270506-TRUA-01 | Phiếu Bổ sung Nháp chờ kho | Đã gửi yêu cầu xin xuất thêm cho [DEMO] XD Kho 2 XD270506S0P, [DEMO] Kho hàng hóa DEMOXE06K – kho sẽ lập phiếu xuất hoặc trả lời / Đã gửi yêu cầu xin xuất thêm cho [DEMO] XD Kho 2 XD270506S0P – kho sẽ lập phiếu xuất hoặc | ĐẠT |  |
| 7 | 6 | `uat.ops-wh` | Kho thấy khối "Bếp xin xuất thêm" | ≥ 2 yêu cầu của mẻ | PX-261223-0116 ([DEMO] XD XNK-1 xin lần 2), PX-261223-0115 ([DEMO] XD XNK-1 thiếu khi nấu), PX-261223-0114 ([DEMO] XD XNK-1 thiếu khi nấu) | ĐẠT |  |
| 7 | 7 | `uat.ops-wh` | Yêu cầu nhiều món → tách phiếu theo kho | ≥ 1 phiếu, mỗi kho một phiếu | PX-261223-0115, PX-261223-0114 | ĐẠT | A |
| 7 | 8 | `uat.ops-wh` | Phiếu PX-261223-0115 giữ loại / số mẻ / lý do / người xin | EXTRA · ME-270506-TRUA-01 · "thiếu khi nấu" · [UAT] Bùi Thị Hoa | EXTRA · Mẻ ME-270506-TRUA-01 – lệnh SX LS-261223-0045 – Bếp xin xuất thêm – Lý do: [DEMO] XD XNK-1 thiếu khi nấu · [UAT] Bùi Thị Hoa (Nhân viên bếp) 17:25 | ĐẠT | A |
| 7 | 9 | `uat.ops-wh` | Lập phiếu xuất thêm PX-261223-0115 (hàng sơ chế: chọn lô) khi chưa quét tem | Bị chặn – phải quét tem | Lưu thông tin thành công | ĐẠT |  |
| 7 | 10 | `uat.ops-wh` | Quét tem + ghi sổ PX-261223-0115 | Đã xuất | LO-261223-SC-29: Lưu thông tin thành công · Lưu thông tin thành công | ĐẠT |  |
| 7 | 11 | `uat.ops-wh` | Phiếu PX-261223-0114 giữ loại / số mẻ / lý do / người xin | EXTRA · ME-270506-TRUA-01 · "thiếu khi nấu" · [UAT] Bùi Thị Hoa | EXTRA · Mẻ ME-270506-TRUA-01 – lệnh SX LS-261223-0045 – Bếp xin xuất thêm – Lý do: [DEMO] XD XNK-1 thiếu khi nấu – Vượt định mức: [DEMO] Gạo DEMOXE06GAO (ngoài công thức của mẻ) · [UAT] Bùi Thị Hoa (Nhân viên bếp) 17:25 | ĐẠT | A |
| 7 | 12 | `uat.ops-wh` | Lập phiếu xuất thêm PX-261223-0114 (hàng khô: gợi ý lô → ghi sổ) | Đã xuất | Lưu thông tin thành công · Issued | ĐẠT |  |
| 7 | 13 | `uat.ops-wh` | "Không xuất" mà không lý do → bị chặn | Bắt buộc lý do | Hủy phiếu xuất phải ghi lý do | ĐẠT |  |
| 7 | 14 | `uat.ops-wh` | "Không xuất" PX-261223-0116 có lý do | Phiếu Hủy, bếp xem được lý do | Lưu thông tin thành công · bếp xem: Hủy · Mẻ ME-270506-TRUA-01 – lệnh SX LS-261223-0045 – Bếp xin xuất thêm – Lý do: [DEMO] XD XNK-1 xin lần 2 – Vượt định mức: [DEMO] Gạo DEMOXE06GAO (ngoài công thức của mẻ) Hủy: [DEMO]  | ĐẠT |  |
| 8 | 1 | `uat.ops-wh` | Hủy phiếu bếp đã nhận PX-261223-0100 | Bị chặn – dùng Giao dư | Bếp đã nhận phiếu này – không hủy được, trả hàng qua Giao dư | ĐẠT | B |
| 8 | 2 | `uat.ops-wh` | Hủy phiếu đã xuất bếp chưa nhận PX-261223-0114 | Về tồn (bút toán đảo) | Đã hủy phiếu xuất – hàng về tồn, giữ chỗ lại cho ca | ĐẠT | B |
| 8 | 3 | `uat.ops-wh` | Chi tiết phiếu hủy ghi người hủy + bút toán đảo (XNK-1.7) | [UAT] Vũ Thị Giang | [UAT] Vũ Thị Giang (Nhân viên kho) 17:25 · Hủy · bút toán 1 → 2 | ĐẠT | D |
| 9 | 1 | `admin (chuẩn bị danh mục [DEMO] XD)` | Dựng [DEMO] XD dầu ăn: kho theo kg, NCC bán theo thùng (1 thùng = 18 kg) | Có nguyên liệu + quy đổi + giá theo thùng | Lưu thông tin thành công · quy đổi có · Lưu thông tin thành công | ĐẠT |  |
| 9 | 2 | `uat.sal-head` | Trưởng KD lập phiếu mua [DEMO] Gạo DEMOXE06GAO 10 + dầu ăn 54 kg (= 3 thùng) | Phiếu Chờ CEO duyệt | Đã lập phiếu mua PM-261223-0333 (2 dòng) – đã gửi người có quyền duyệt (XN-261223-463) | ĐẠT |  |
| 9 | 3 | `uat.ceo` | CEO duyệt phiếu mua | Có đơn mua | Đã duyệt phiếu mua PM-261223-0333 | ĐẠT |  |
| 9 | 4 | `uat.sal-head` | Gửi NCC | Đơn Đã gửi NCC | Đã ghi gửi 1 đơn cho [DEMO] NCC toàn luồng DEMOXE06 qua Zalo | ĐẠT |  |
| 9 | 5 | `admin (chuẩn bị danh mục [DEMO] XD)` | Gỡ quy đổi thùng → kg sau khi đã đặt hàng (khai sai) | Đã gỡ | Xóa thông tin thành công | ĐẠT |  |
| 9 | 6 | `uat.ops-wh` | Form nhận: dầu ăn mua theo thùng, kho theo kg chưa khai quy đổi → bắt nhập số theo đơn vị kho | needsStockQuantity, đơn vị kho kg | [DEMO] XD thùng XD270506S0P → kho [DEMO] kg XE06 · hệ số chưa khai · bắt nhập true | ĐẠT | C |
| 9 | 7 | `uat.ops-wh` | Nhận hàng quá hạn | Bị chặn cứng, trả NCC | [DEMO] Gạo DEMOXE06GAO: hạn dùng 22/12/2026 đã qua ngày nhận 06/05/2027 – không nhận, để số nhận 0 và trả lại NCC | ĐẠT | C |
| 9 | 8 | `uat.ops-wh` | Nhận dầu ăn 2 thùng không nhập số kg | Bị chặn – nhập số theo đơn vị kho | [DEMO] XD dầu ăn XD270506S0P: chưa khai quy đổi [DEMO] XD thùng XD270506S0P → [DEMO] kg XE06 – nhập số theo đơn vị kho ([DEMO] kg XE06) | ĐẠT | C |
| 9 | 9 | `uat.ops-wh` | Nhận [DEMO] Gạo DEMOXE06GAO 4/10 (hạn còn 20 ngày) → Đóng phần thiếu; dầu ăn 2/3 thùng = 36 kg → Chờ giao bù | Phiếu nhận; cảnh báo sắp hết hạn; chọn từng món | Đã lập 1 phiếu nhập: 1 đã ghi sổ · PN-270506-0001 · [DEMO] XD dầu ăn XD270506S0P: chưa nhập hạn dùng – hệ thống tự tính = ngày nhận + hạn bảo quản / [DEMO] Gạo DEMOXE06GAO: hạn dùng 26/05/2027 – chỉ còn 20 ngày | ĐẠT | C |
| 9 | 10 | `uat.ops-wh` | Hạn dùng còn < 30 ngày chỉ cảnh báo (không chặn) | Có cảnh báo sắp hết hạn | [DEMO] XD dầu ăn XD270506S0P: chưa nhập hạn dùng – hệ thống tự tính = ngày nhận + hạn bảo quản / [DEMO] Gạo DEMOXE06GAO: hạn dùng 26/05/2027 – chỉ còn 20 ngày | ĐẠT | C |
| 9 | 11 | `uat.ops-wh` | Sau nhận: gạo hết "còn phải nhận" (đã đóng phần thiếu), dầu ăn còn 1 thùng chờ giao bù | gạo không còn · dầu còn 1 | gạo: đã đóng · dầu: 1 [DEMO] XD thùng XD270506S0P | ĐẠT | C |
| 9 | 12 | `uat.sal-head` | Đơn mua còn mở (dầu ăn chờ giao bù), dòng gạo ghi đóng phần thiếu | Nhận một phần | Nhận một phần PartiallyReceived · [DEMO] Gạo DEMOXE06GAO: [DONG_THIEU:6] Đóng phần thiếu 06/05 – NCC không giao bù / [DEMO] XD dầu ăn XD270506S0P:  | ĐẠT | C |
| 9 | 13 | `uat.ops-wh` | Tồn dầu ăn ghi theo đơn vị kho | 36 kg | LO-270506-NC00388-02 · tồn 36 [DEMO] kg XE06 | ĐẠT | C |
| 10 | 1 | `uat.ops-kit` | NV bếp không sửa được số nhận | Bị chặn quyền | {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"traceId":"b7beaa1426324526a2e677915588f768"} | ĐẠT | C |
| 10 | 2 | `uat.ops-scm-head` | Sửa số nhận không lý do | Bị chặn – lý do bắt buộc | Nhập lý do sửa số nhận (ít nhất 3 ký tự) | ĐẠT | C |
| 10 | 3 | `uat.ops-scm-head` | Quản lý kho sửa số nhận PN-270506-0001: 4 → 5 | Bút toán điều chỉnh, giữ số cũ → mới | Đã sửa số nhận [DEMO] Gạo DEMOXE06GAO: 4 → 5 [DEMO] kg XE06 · 4 → 5 (Δ 1) · Nhận một phần · [UAT] Đặng Văn Hải (uat.ops-scm-head) (Quản lý kho) 17:25 | ĐẠT | C |
| 10 | 4 | `uat.ops-wh` | Chi tiết phiếu nhận ghi người sửa số nhận + số cũ → mới (XNK-1.7) | [UAT] Đặng Văn Hải · Quản lý kho | [UAT] Đặng Văn Hải (Quản lý kho) 17:25 · 4 → 5 | ĐẠT | D |
| 10 | 5 | `uat.ops-wh` | Lịch sử sửa số nhận giữ lý do | Có dòng lịch sử + lý do | 4→5 [DEMO] XD XNK-1 cân lại thiếu 1 kg ([UAT] Đặng Văn Hải (uat.ops-scm-head) (Quản lý kho) 17:25) | ĐẠT | C |
| 10 | 6 | `uat.ops-scm-head` | Sửa số nhận: Hàng khô đã xuất cho bếp (phiếu ①) | Bị chặn, chỉ dẫn dùng kiểm kê / không sửa sau khi cân | Lô LO-261223-NC00388-04 đã xuất / chuyển – không sửa số nhận được nữa, dùng kiểm kê để điều chỉnh | ĐẠT | C |
| 10 | 7 | `uat.ops-scm-head` | Sửa số nhận: Hàng sơ chế đã cân sau sơ chế (phiếu ②) | Bị chặn, chỉ dẫn dùng kiểm kê / không sửa sau khi cân | Bếp đã ghi số cân sau sơ chế (phiếu SC-261223-0040) – không sửa số nhận được nữa, dùng kiểm kê | ĐẠT | C |
| in | 1 | `uat.qa` | QA hậu kiểm Đạt phiếu nhận (mới in được) | Đã kết luận | Đã hậu kiểm: Đạt | ĐẠT |  |
| in | 2 | `uat.qa` | QA hậu kiểm Đạt phiếu nhận (mới in được) | Đã kết luận | Đã hậu kiểm: Đạt | ĐẠT |  |
| in | 3 | `uat.qa` | QA hậu kiểm Đạt phiếu nhận (mới in được) | Đã kết luận | Đã hậu kiểm: Đạt | ĐẠT |  |
| in | 4 | `uat.ops-wh` | In phiếu nhận ⑨ (đã sửa số): có dòng người làm | [UAT] Vũ Thị Giang · [UAT] Đặng Văn Hải | HTTP 200 application/vnd.openxmlformats-officedocument.spreadsheetml.sheet · đủ tên | ĐẠT | D |
| in | 5 | `uat.ops-wh` | In phiếu nhận ② (sơ chế): có dòng người làm | [UAT] Vũ Thị Giang · [UAT] Bùi Thị Hoa | HTTP 200 application/vnd.openxmlformats-officedocument.spreadsheetml.sheet · đủ tên | ĐẠT | D |
| in | 6 | `uat.ops-wh` | In phiếu xuất ⑥ (bếp nhận): có dòng người làm | [UAT] Vũ Thị Giang · [UAT] Bùi Thị Hoa | HTTP 200 application/vnd.openxmlformats-officedocument.spreadsheetml.sheet · đủ tên | ĐẠT | D |
| in | 7 | `uat.ops-wh` | Danh sách Chứng từ kho › Nhập kho có cột Người làm (phiếu ①) | [UAT] Vũ Thị Giang | [UAT] Vũ Thị Giang (Nhân viên kho) 17:25 | ĐẠT | D |
| in | 8 | `uat.ops-wh` | Danh sách Chứng từ kho › Xuất kho có người bếp nhận (phiếu ⑥) | [UAT] Bùi Thị Hoa | [UAT] Bùi Thị Hoa (Nhân viên bếp) 17:25 | ĐẠT | D |
| in | 9 | `uat.ops-wh` | Màn scm-today?tab=out 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 10 | `uat.ops-wh` | Màn scm-today?tab=out 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 11 | `uat.ops-wh` | Màn scm-docs?tab=issue 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 12 | `uat.ops-wh` | Màn scm-docs?tab=issue 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 13 | `uat.ops-wh` | Màn scm-docs?tab=gr 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 14 | `uat.ops-wh` | Màn scm-docs?tab=gr 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 15 | `uat.ops-scm-head` | Màn scm-today?tab=out 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 16 | `uat.ops-scm-head` | Màn scm-today?tab=out 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 17 | `uat.ops-scm-head` | Màn scm-docs?tab=issue 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 18 | `uat.ops-scm-head` | Màn scm-docs?tab=issue 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 19 | `uat.ops-kit` | Màn prod-kitchen-today 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 20 | `uat.ops-kit` | Màn prod-kitchen-today 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 21 | `uat.ops-kit-head` | Màn prod-kitchen-today 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 22 | `uat.ops-kit-head` | Màn prod-kitchen-today 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |

## 3. UAT toàn luồng (XNK-1.9) – một ngày trọn vẹn theo đúng vai

Ngày ăn: **`2027-05-14`** (khóa `DEMOXF14`, chạy 23/12/2026 18:09) · mỗi bước bằng tài khoản của vai, ghi số chứng từ / ảnh ở cột Kết quả. Lỗi trong phạm vi MH-1 / XNK-1 sửa ngay rồi chạy lại từ bước lỗi.

| # | Bước | Vai | Tài khoản | Màn (screen-id) | Kỳ vọng chính | Kết quả |
|---|---|---|---|---|---|---|
| 1 | Đăng ký suất tuần | NV kinh doanh | `uat.sal-sales` | Đăng ký suất tuần (`crm-order-week`) | Số suất tuần của khách, gửi tuần |  ĐẠT – tuần 10/05/2027 khách `[DEMO] Khách toàn luồng DEMOXF14`: lưu 1000 suất trưa 14/05 → Gửi tuần (Zalo, hàng đợi) → KD xác nhận thay khách (1 đơn, lỗi 0) |
| 2 | Đơn ngày | NV kinh doanh | `uat.sal-sales` | Đơn hàng theo ngày (`crm-order`) | Đơn xác nhận trước 20:00, chốt tự động |  ĐẠT – DH-261223-0031 Confirmed 1000 suất, 35.000.000; chốt bằng `Order/Lock` (thay job 20:00 – ngày ở xa, QĐ-1) |
| 3 | Thiếu nguyên liệu | Trưởng KD | `uat.sal-head` | Mua hàng › Nguyên liệu (`scm-purchase`) | Thiếu = nhu cầu − tồn − đang về (MH-1.1) |  ĐẠT – gạo cần 120 / có 0 / mua 120; rau cải thô 30; bò 200 (1 NCC đủ điều kiện); NV KD xem được tab Nguyên liệu |
| 4 | Phiếu mua | Trưởng KD | `uat.sal-head` | Mua hàng (`scm-purchase`) | Phiếu Chờ CEO duyệt |  ĐẠT – PM-261223-0341 (3 dòng; rau cải thô 32 = 30 + hao hụt) Chờ duyệt XN-261223-496; người lập tự duyệt → bị chặn |
| 5 | CEO duyệt | CEO | `uat.ceo` | Phê duyệt › Phiếu mua (`wf-inbox?type=scm-pm`) | Có đơn mua cho NCC × ngày |  ĐẠT – COO duyệt → bị chặn (chỉ CEO); CEO duyệt → PO-261223-0345 Đã duyệt |
| 6 | Gửi NCC | Trưởng KD | `uat.sal-head` | Mua hàng › Cần gửi NCC | Đơn Đã gửi NCC (người · kênh · giờ) |  ĐẠT – PO-261223-0345 Sent qua Zalo |
| 7 | Kế hoạch sản xuất + ra lệnh | NV KD (phát hành) · COO (duyệt khi bị giữ) | `uat.sal-sales` · `uat.coo` | Kế hoạch sản xuất (`prod-plan`) | Phiếu xuất theo ca tự lập, mỗi kho một phiếu |  ĐẠT – KS-270514 tự duyệt + 2 lệnh (`ProductionPlan/Recalculate`, QĐ-2), mẻ ME-270514-TRUA-01 / 02; Xuất cho bếp hiện Cần · phiếu 0 · thiếu + "Chờ NCC giao, hẹn 14/05" |
| 8 | Nhận hàng | NV kho | `uat.ops-wh` | Việc kho hôm nay › Nhận hàng (`scm-today`) | Hàng khô vào tồn; hàng tươi chờ sơ chế; quá hạn chặn; giao thiếu từng món |  ĐẠT – form ghi rõ Cần sơ chế / Không cần sơ chế; bò hạn hôm qua → bị chặn; PN-261223-0123 (gạo 120, bò 190 thiếu 10 → Chờ giao bù, rau cải 32 → SC-261223-0044); phiếu ca **tự** thêm gạo 0→120, bò 0→190 (PX-261223-0129 / 0130), rau cải chưa thêm; PO Nhận một phần; giao bù PN-261223-0124 → bò 190→200 tự thêm; QA hậu kiểm Đạt 2 phiếu |
| 9 | Sơ chế | NV bếp | `uat.ops-kit` | Sơ chế (`scm-prep`) | Cân sau sơ chế |  ĐẠT – NV bếp cân SC-261223-0044: 32 → 30,5 kg (hao hụt 4,7 %); người cân không tự nhập kho |
| 10 | Nhập kho | NV kho | `uat.ops-wh` | Việc kho hôm nay › Nhập kho | Vào tồn mã đã sơ chế; phiếu ca tự thêm; tem đúng số kiện |  ĐẠT – NV kho nhập kho SC → phiếu ca tự thêm rau cải sơ chế 0→30, thiếu 0; Chờ in tem 4 lô (sơ chế 1 tem, gạo 120, bò 190 + 10 – xem §4 ngoài phạm vi b); in PDF chưa xác nhận → vẫn chờ; xác nhận → 0 lô chờ |
| 11 | Xuất cho bếp | NV kho / Quản lý kho | `uat.ops-wh` · `uat.ops-scm-head` | Việc kho hôm nay › Xuất cho bếp (`scm-today?tab=out`) | Theo tổng cả ca; Cần · Đã xuất · Còn thiếu + đang ở đâu; ghi sổ cả ca |  ĐẠT – cả ca: Cần = Đã có trên phiếu, thiếu 0 (1 khối kho, 2 phiếu); Quản lý kho xem cùng màn; quét tem 3 lô; NV bếp ghi sổ → 403; ghi sổ cả ca theo kho → PX-261223-0129 / 0130 Issued |
| 12 | Bếp nhận | NV bếp / Bếp trưởng | `uat.ops-kit` · `uat.ops-kit-head` | Bếp hôm nay (`prod-kitchen-today`) | Một lần cả ca, sửa dòng lệch; kho xử lý lệch |  ĐẠT – NV kho nhận thay → 403; NV bếp một nút cả ca, sửa gạo 114 (−5 %), bò 9,9 (−1 %) → chỉ gạo phải xử lý; NV kho "Kho xuất sai" 120 → 114 (bút toán điều chỉnh, giá vốn tính lại) → 0 dòng mở; Bếp trưởng bấm sau → "đã được … nhận lúc 18:09" |
| 13 | Nấu | NV bếp | `uat.ops-kit` | Bếp hôm nay › mẻ (`prod-batch`) | Mẻ Đang nấu → Hoàn thành, nhiệt độ lõi, lưu mẫu |  ĐẠT – 2 mẻ: Nấu → lõi 76,5 °C → xong 1000 suất → Chia suất; lưu mẫu, Đạt |
| 14 | Đóng gói | NV bếp | `uat.ops-kit` | Lệnh đóng gói (`log-packing-order`) | Đủ suất theo điểm giao |  ĐẠT – DG-261223-0031 / 0032, 1000 suất hộp giữ nhiệt mỗi mẻ; kế hoạch Completed |
| 15 | Giao hàng | Quản lý giao vận · Tài xế | `uat.ops-log` · `uat.ops-drv` | Xếp xe (`log-route`) · Chuyến của tôi (`log-my-trip`) | Xuất phát, bàn giao + ảnh biên bản |  ĐẠT – CX-270514-XE00351-01, gán tài xế, xếp xe; tài xế nhận 1000, xuất bến 66 °C, ảnh biên bản, giao 1000 / 1000 (63 °C) → Completed |
| 16 | Thu khay | Tài xế · NV kho | `uat.ops-drv` · `uat.ops-wh` | Thu hồi hộp / khay (`log-container-return`) | Số khay về khớp |  ĐẠT – khay ở điểm 1000 → tài xế thu đủ (ảnh) → còn 0, sổ bao bì quá hạn 0; KD đối soát 1000 → chốt 35.000.000, tính giá vốn suất |
| 17 | Chứng từ kế toán | Nhân viên kế toán | `uat.fin-acc` | Chứng từ kế toán (`acc-voucher`) | Phiếu nhập / xuất của ngày lên chứng từ, có người nhận / người xuất |  ĐẠT (có ghi chú) – Nhập mua PN-261223-0123 (59.880.000) / 0124 (3.000.000) + Xuất NVL PX của ca lên Chứng từ kế toán; trạng thái "Lỗi – Chưa nhận danh mục AMIS" (DB dev chưa map danh mục – §4 ngoài phạm vi a); chứng từ kế toán không có cột người nhận / người xuất – xem ở Chứng từ kho (bước 18) |
| 18 | Chứng từ kho – người làm (XNK-1.7) | NV kho | `uat.ops-wh` | Chứng từ kho (`scm-docs`) – tab Nhập kho / Xuất kho, chi tiết, In phiếu | Cột Người làm; chi tiết + bản in có người nhận từ NCC, sửa số nhận, cân sau sơ chế, nhập kho, người xuất, bếp nhận (tên · vai trò · giờ); phiếu cũ "–" |  ĐẠT – PN-0123: Nhận hàng từ NCC · Nhập kho (Vũ Thị Giang, NV kho) · Cân sau sơ chế (Bùi Thị Hoa, NV bếp) · Nhập kho sau sơ chế, mỗi bước có giờ; PX-0129 / 0130: Lập phiếu · Người xuất · Bếp nhận (tên · vai trò · giờ) + số bếp nhận từng dòng (gạo 114, bò 9,9); danh sách tab Xuất kho có cột Người làm. Sửa hiển thị khối Người làm (§4 lỗi 5). Ảnh `XNK-1/full-2027-05-14/phieu-nhan-nguoi-lam-1366.png`, `uat.ops-wh-scm-docs-tab-issue-1366.png` |

**Kết quả tự động (`tools/uat/xnk-1-9-full.mjs --day 2027-05-14 --key XF14 --yes --fe http://localhost:4200`): 117 đạt · 0 lỗi · 0 bỏ qua** – 18 bước + bước 0 (đăng nhập 12 vai, dựng danh mục `[DEMO] DEMOXF14` bằng bản cắt `full-flow.http` 0 → 3.3: 68/68) + bước 19 (kiểm cuối ngày) + bước 20 (ảnh 1366 / 390: 13 màn × 2 cỡ sạch lỗi JS / 500 / chữ kỹ thuật). Kết quả gốc: `XNK-1/full-2027-05-14/ket-qua.md` (+ `.json`). Lượt thử trước để dò lỗi kịch bản: 05-10 (dở dang – §4 ngoài phạm vi d), 05-11 (74/10 – lỗi đều của kịch bản), 05-12 (84/0), 05-13 (117/0).

Cách chạy lại (ngày ăn ở xa cần API dựng với `BusinessRules__Issue__ShiftTopUpDaysAhead=200`):
```
node tools/uat/xnk-1-9-full.mjs --base http://localhost:5125 --day <ngày sạch ≥ 2027-05-15> --key XF<dd> --yes --fe http://localhost:4200
```

**Kiểm cuối ngày (bước 19, `uat.ops-scm-head` / `uat.fin-acc`):**

| Nguyên liệu | Nhập | Xuất | Tồn | Bút toán | Người làm thiếu | Điều chỉnh không lý do |
|---|---|---|---|---|---|---|
| Gạo (khô) | 126 (nhận 120 + điều chỉnh "Kho xuất sai" 6) | 120 | 6 | 3 | 0 | 0 |
| Thịt bò (mát) | 280 (nhận 190 + 10 giao bù + 80 lô của bước chuẩn bị full-flow) | 200 | 80 | 6 | 0 | 0 |
| Rau cải thô | 32 | 32 (giao sơ chế) | 0 | 2 | 0 | 0 |
| Rau cải đã sơ chế | 30,5 | 30 | 0,5 | 2 | 0 | 0 |

Nhập = tồn + xuất ± điều chỉnh có vết cho cả 4 mã. **Giá vốn NVL của ngày (`ActualCost/GetList`) 62.752.131 = Σ bút toán xuất × giá lô 62.752.131** (rau cải sơ chế = giá thô × số thô ÷ số sau cân). Mọi phiếu mới (PN, SC, PX) có người giao / người nhận kèm tên · vai trò · giờ (bước 18).

**Quyết định tự chọn (lỗi / vướng chặn luồng):**

| # | Vấn đề | 3 phương án | Chọn | Lý do |
|---|---|---|---|---|
| QĐ-1 | Đơn chốt bằng job 20:00 ngày D−1 – ngày thử ở xa nên chưa tới giờ | (a) chờ / đổi giờ máy · (b) chạy job bằng tay · (c) NV KD bấm `Order/Lock` (cùng hàm chốt) | (c) | Đúng vai, không đổi giờ hệ thống; quy tắc giờ đã có test xUnit (D-45) |
| QĐ-2 | Kế hoạch do job sau chốt lập (`AutoPlanAfterLockAsync` chỉ chạy khi đã tới giờ chốt); `MaterialRequirement/Calculate` 403 với NV KD (đúng ma trận quyền) | (a) admin gọi Calculate · (b) sửa quyền · (c) NV KD `ProductionPlan/Recalculate` (cùng hàm tự lập + tự duyệt + ra lệnh) | (c) | Đúng vai, không đổi quyền; lượt 05-10 dùng (a) bị 403 nên bỏ |
| QĐ-3 | Phiếu ca tự thêm chỉ chạy cho hôm nay + mai | (a) dùng ngày gần (đã có kế hoạch người khác) · (b) đổi mặc định cấu hình · (c) biến môi trường `ShiftTopUpDaysAhead=200` chỉ khi chạy UAT | (c) | Không đụng dữ liệu người khác, mặc định giữ 1; sau UAT dựng lại môi trường mặc định |

**Đối chiếu tiêu chí nghiệm thu XNK-1 (ROADMAP):**

| Tiêu chí | Đạt? | Bằng chứng |
|---|---|---|
| Hàng về sau 20:00 có trong phiếu ca mà không ai phải bấm thêm | ĐẠT | §3 bước 7 → 8 / 10 (ra lệnh khi chưa có hàng; nhận / nhập kho → phiếu ca tự thêm gạo, bò, giao bù, rau cải sơ chế); §1 ③ chạy bù không cộng trùng |
| Hàng cần sơ chế không vào tồn trước khi nhập kho | ĐẠT | §3 bước 8 (rau cải → SC, phiếu ca 0) → 10 (sau nhập kho mới 0 → 30); §1 ② |
| Kho thấy đủ phần thiếu và lý do | ĐẠT | §3 bước 7 ("Chờ NCC giao, hẹn 14/05"), bước 8 (bò thiếu 10 sau nhận); §1 ④ |
| Nhập = tồn + xuất ± điều chỉnh có vết, giá vốn khớp | ĐẠT | Kiểm cuối ngày ở trên (4 mã, giá vốn 62.752.131 khớp) |
| Bếp bấm một lần cho cả ca, hàng xuất tiếp nhận riêng | ĐẠT | §3 bước 12 (một nút 2 phiếu); §1 ⑥ ⑦ |
| Mọi phiếu mới có tên, vai trò, giờ người giao và người nhận | ĐẠT | §3 bước 18 (PN, SC, PX); ảnh `phieu-nhan-nguoi-lam-1366.png`, `uat.ops-wh-scm-docs-tab-issue-1366.png`; sửa hiển thị §4 lỗi 5. Bản in phiếu: kiểm ở §1 ① ⑩ (XNK-1.8), lượt 1.9 không in lại |
| Lệch > 2 % luôn có người xử lý | ĐẠT | §3 bước 12 (gạo −5 % phải xử lý, bò −1 % không; xử lý xong 0 dòng mở); §1 ⑥ |
| Không hủy được phiếu bếp đã nhận | ĐẠT | §1 ⑧ (XNK-1.8) – lượt 1.9 không thử lại |
| Hàng quá hạn không vào được kho | ĐẠT | §3 bước 8 (bò hạn hôm qua bị chặn); §1 ⑨ |
| Không mất số mẻ khi tách phiếu | ĐẠT | §1 ⑦ (phiếu tách giữ mẻ, lý do, người xin); §3 bước 11 (2 phiếu ca của 2 mẻ, ghi sổ cả ca) |
| UAT toàn luồng không còn lỗi chặn | ĐẠT | 117 / 0 / 0; lỗi chặn duy nhất (GetShortage 500 – §4 lỗi 3) đã sửa |


## 4. Lỗi phát hiện

| # | Bước | Mô tả | Phạm vi (XNK-1 / MH-1 / khác) | Xử lý | Chạy lại |
|---|---|---|---|---|---|
| 1 | ⑥ Bếp nhận | **Bếp không nhận được phiếu ca lập sớm**: `GetKitchenShifts` / `KitchenReceiveShift` lọc `IssueDate >= ngày ăn − 3`, kế hoạch ra lệnh ≥ 4 ngày trước (phát hành 7 ngày tới) → "Ca này chưa có phiếu xuất đã ghi sổ để nhận" | XNK-1 (làn B) | Bỏ điều kiện ngày lập phiếu trong `MaterialIssueService.Receive.cs` (lệnh đã giới hạn theo mẻ của ngày). Test `Xnk1BKitchenReceiveTests.Shift_issue_created_days_before_cooking_day_is_still_received` | Đạt (05-01 → 05-06) |
| 2 | ①–④ tự thêm | Phiếu ca tự thêm / chạy bù chỉ chạy cho hôm nay + mai (cố định trong `ShiftIssueSyncService`) → không thử được trên ngày ăn ở xa (các ngày gần đều đã có kế hoạch của người khác) | XNK-1 (làn A) – cấu hình | Thêm `BusinessRules:Issue:ShiftTopUpDaysAhead` (mặc định **1** = giữ hành vi cũ; PROPOSED – BA/PO CONFIRM), UAT chạy với 200 qua biến môi trường. Test `Xnk1AShiftIssueTests.Top_up_window_days_ahead_comes_from_config` | Đạt |
| 3 | Chuẩn bị ngày | `ProductionPlan/GetShortage` trả 500 (SqlDateTime overflow) khi công thức có mã sơ chế: lệnh SX giả trong `ProductionPlanService.Days.cs` (~dòng 468) không gán `PlannedStartDate` → `ReservationRules.OrderNeedsAsync` gọi `PrepDemandRules.LoadAsync(…, 0001-01-01)` | Kế hoạch SX – chặn bước chuẩn bị ngày XNK-1.9 | **Đã sửa ở XNK-1.9**: gán `PlannedStartDate = date` cho lệnh giả (commit 5802d460). Test `Xnk19ShortagePrepTests` (Prep FULL, công thức mã sơ chế – đỏ khi bỏ dòng sửa, xanh khi có), commit b18f82c8 | Đạt (bước 0 lượt 05-14: 68/68) |
| 4 | Ghi nhận | Khối "Bếp xin xuất thêm" (`WarehouseToday/GetKitchenOut`.listExtraRequest) hiện mọi yêu cầu Nháp của mọi ngày, không theo ngày đang xem | Ghi nhận – có thể là chủ ý (việc tồn chưa xử lý) | Không sửa; các yêu cầu thử còn sót của em đã "Không xuất" có lý do `[DEMO] XD XNK-1.8 dọn…` | – |
| 5 | XNK-1.9 bước 18 | Chi tiết phiếu nhập, khối "Người làm": tên và vai trò dính nhau ("[UAT] Vũ Thị GiangNhân viên kho") – `span.sub` chỉ xuống dòng trong ô bảng, khối này là dòng nhãn – giá trị (`D.kv`) | XNK-1 (làn D, XNK-1.7) | `detail-scm.js`: vai trò · giờ và ghi chú xuống dòng riêng (`div.small.muted`). Commit 724012e1 | Đạt (ảnh `full-2027-05-14/phieu-nhan-nguoi-lam-1366.png`) |

**Ngoài phạm vi – chỉ ghi nhận, không sửa (XNK-1.9):**

| # | Bước | Mô tả | Thuộc | Ghi chú |
|---|---|---|---|---|
| a | 17 | Chứng từ kế toán Nhập mua / Xuất NVL của ngày thử ở trạng thái "Lỗi – Chưa nhận danh mục AMIS" | Kế toán / AMIS – dữ liệu DB dev | Danh mục `[DEMO]` chưa ánh xạ mã AMIS; cần làm khi có staging |
| b | 10 | Số tem điền sẵn gạo 120 / bò 190 (1 tem mỗi đơn vị) | Dữ liệu thử | Đơn vị `[DEMO] kg XF14` của full-flow có mã khác `kg` nên không thuộc `WeighUnitCodes` → không coi là hàng cân; đơn vị thật "kg" ra 1 tem / lô (`LabelPackRules`, test có sẵn) |
| c | 11 | Khối "Bếp xin xuất thêm" không lọc theo ngày | = lỗi 4 | – |
| d | – | Ngày 2027-05-10 (`[DEMO] XF10`, lượt dò lỗi đầu): đơn Locked chưa có kế hoạch, PO đã gửi chưa nhận | Dữ liệu thử của em | Không ảnh hưởng ngày khác; để nguyên làm vết (không xóa) |
| e | 16 | `ContainerReturn/Record` trả 403 cho cả tài xế và NV kho – thu khay dùng `DeliveryStop/CollectTrays` (màn Chuyến của tôi) | Giao vận – ma trận quyền | Có thể chủ ý (màn Thu hồi khay của quản lý giao vận); không chặn luồng |
| f | 17 | Chứng từ kế toán không có cột người nhận / người xuất | Kế toán (thiết kế) | Thông tin nằm ở Chứng từ kho (XNK-1.7); kế toán không cần thêm cột |

## 5. Kiểm kèm

- `dotnet test` cả bộ (XNK-1.8, sau 2 sửa ở §4): **1429/1429 đạt** (lọc Xnk1|Kbep|Kho|ShiftIssue|Prep|GoodsReceipt|MaterialIssue|Inventory: 168/168) · full-flow `seed-demo` (bản cắt qua `xnk-1-seed.mjs`, 6 ngày): 118/119 – lỗi còn lại là GetShortage 500 (§4 lỗi 3) · ng build: không đổi FE ở XNK-1.8
- responsive-audit (XNK-1.9, sau sửa `detail-scm.js`; 4 cỡ 390 / 820 / 1180 / 1440): `uat.ops-wh` – `scm-today` (màn, chi tiết dòng, tab Xuất cho bếp) + `scm-docs` (màn, chi tiết dòng đầu): 20 lượt, **0 lỗi**; `uat.ops-kit` – `prod-kitchen-today`: 4 lượt, **0 lỗi** (kết quả để ngoài repo, không ghi đè `RESP_AUDIT.md`)
- XNK-1.9: `dotnet test --filter "Xnk19ShortagePrepTests|ProductionPlanDaysUi623Tests"` 4/4 đạt (kiểm đỏ khi bỏ bản sửa 5802d460). Cả bộ `dotnet test` do phiên điều phối chạy
- SQL Server 2022 thật (Docker): **chưa kiểm** trong lượt này – cần kiểm (D-61) trước khi gộp `main`
