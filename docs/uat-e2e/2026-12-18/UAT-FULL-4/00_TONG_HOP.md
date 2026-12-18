# UAT-FULL-4 – Biên bản tổng hợp (18/12/2026, phần ban ngày)

Nhánh `feat/UAT-FULL-4-uat-20-vai` (worktree `wt-uat4`) – bắt đầu từ `main` 310275b1 (ROLE-2 20 vai, HOME-1, MENU-6, GH-2, HHN-1, LOTX-1b); **trước E23 đã `git merge main` 1294e363 (ACC-UI-1 – 3 màn Kế toán)**, build lại và chạy lại API. Thao tác như người dùng thật: đăng nhập form thật (có mã xác nhận), Chrome headless qua CDP. **Chỉ ghi vấn đề – không sửa code / dữ liệu tay**; truy vấn DB chỉ đọc để tìm nguyên nhân.

Mục tiêu: (1) đóng tiêu chí nghiệm thu UAT-FULL-2 (0 🔴, 0 🟠) – kiểm lại 5 🟠 của UAT-FULL-3; (2) hồi quy DoD điểm 9 cho HOME-1.5, GH-2, MENU-6, HHN-1, ROLE-2.

**Kết luận ngắn (cập nhật sau lượt tối 18/12):** 0 🔴 · 🟠 còn mở: **LOG4-E05-4 (mới – phiếu giao không theo sửa đơn sau chốt)**; KIT4-E08-1 / SCM4-E08-1 đã sửa trên main (merge 928f505a – Bún tươi 19/12 còn 152,6 kg), lượt tối chỉ thấy số liệu, chưa kiểm lại toàn bộ. 2 🟠 cũ chờ lượt tối: **SALES3-E05-1 đóng**, **PLAN3-E06-1 đóng phần số liệu** (3 nơi cùng số) nhưng MaterialRequirement 19/12 vẫn 0 dòng (PLAN4-E06-1 🟡). Ban ngày: 22 🟡 · 6 ⚪ · quét 3.Z 642 lượt 0 lỗi thật. Tiêu chí 0 🟠 **chưa đạt**.

## 0. Ánh xạ vai cũ → 20 vai mới (D-202, `docs/claude/UAT_ROLES.md`, `tools/uat/roles.mjs`)

Kịch bản `UAT_KICH_BAN_THEO_VAI.md` viết theo vai cũ. 7 nhóm ngừng (0 người): OPS-PLAN, OPS-SCM, OPS-KSTORE, OPS-POS, OPS-MNT, SAL-CON, SAL-CS; kiêm nhiệm uat.kit-plan / uat.wh-scm bỏ.

| Việc của vai cũ | Vai mới chạy | Tài khoản |
|---|---|---|
| SAL-CON – khách, hợp đồng, đơn | SAL-SALES | uat.sal-sales |
| OPS-PLAN – kế hoạch, thực đơn tuần | SAL-SALES | uat.sal-sales |
| OPS-SCM – kế hoạch & phiếu mua, gửi NCC | SAL-SALES | uat.sal-sales |
| SAL-CS – phản ánh khách | SAL-SALES | uat.sal-sales |
| Đối soát suất ăn | SAL-SALES | uat.sal-sales |
| OPS-KSTORE – kho bảo quản, nhận dư | OPS-WH | uat.ops-wh |
| OPS-POS – xác nhận nhận suất ở Bàn giao | OPS-DRV | uat.ops-drv |
| OPS-MNT; Món ăn / bao bì / dây chuyền | OPS-KIT-HEAD | uat.ops-kit-head |
| Chốt đối soát (kế toán) / khóa kỳ | FIN-ACC / FIN-ACC-HEAD | uat.fin-acc / uat.fin-acc-head |
| Duyệt phiếu mua, hợp đồng | COO / CEO | uat.coo / uat.ceo |

20 vai + khách lẻ + 2 kiêm nhiệm: uat.ceo, ceo-pmo, coo, fin-hr-head, fin-hr, fin-acc-head, fin-acc, sal-head, sal-sales, qa, ops-kit-head, ops-kit, ops-scm-head, ops-wh, ops-log, ops-drv, sec-head, sec, fin-it · uat.khachle · uat.acc-hr, uat.ceo-coo.

## 1. Chuẩn bị

- Worktree `D:/Duan/Delicare/wt-uat4`, API `--no-build` cổng **5194** (Development, DB dev), FE `ng serve` cổng **4204** (proxy /api → 5194), Chrome headless cổng 9455. Không đụng 5125 / 4200 / 5199 / 4209.
- **API bật `BusinessRules__KitchenStore__Enabled=true` + `BusinessRules__Leftover__Enabled=true`** (giống UAT-FULL-3; appsettings gốc = false). Prep.Mode = FULL, Retail.Enabled = false.
- **AppDelicare.Job KHÔNG chạy** trong phần ban ngày (kiểm trước: không có tiến trình Job nào) → các bước giờ tối để lượt tối (mục 8).
- `prepare-uat --yes`: 4 thay đổi, 4 đã đúng, 0 lỗi (danh mục AMIS mẫu [DEMO] 873 vật tư / 134 ĐVT / 124 khách / 140 NCC; 0 chi nhánh). `check-roles` 22/22 đạt.
- `full-flow.http` (seed-demo, `--day 2028-09-12`): **255/255 đạt** (bộ mã DEMOSQ8CO3). Lần 1 báo "0 ngày trống trong 20 ngày tới" → chạy lại với ngày 2028.
- DB dev có **seed của phiên khác chạy song song** (DEMOSQ8D9N, DEMOSQ8DAF…) – số [DEMO] trên nhiều màn tăng trong ngày.
- 13:2x – merge main 1294e363 (ACC-UI-1), `dotnet build` 0 lỗi, chạy lại API 5194 (giữ 2 biến môi trường trên), FE tự nạp.

## 2. Luồng một ngày E01 → E24

| Bước | Vai (mới) | Kết quả | Ghi chú / mã |
|---|---|---|---|
| E01 Khách + hợp đồng | SAL-SALES | **Đạt (có vấn đề)** | KHB-00356 + điểm giao DP-00275 "Nhà ăn A"; HD-261218-007 Trưa 35.000 / Tối 32.000, hiệu lực 19/12/2026–31/12/2027 → Chờ duyệt, người gửi không có nút Duyệt. Số máy bàn bị chặn (SALES4-E01-1) |
| E02 Duyệt hợp đồng | CEO | **Đạt** | Thẻ duyệt trên Trang chủ; Phê duyệt 2,0 s; chi tiết có giá vốn chuẩn BQ 27.287 đ; sal-sales nhận Tin báo |
| E03 Đăng ký suất tuần | SAL-SALES | **Có vấn đề** | 4,5 s; T7 19/12 Trưa 120 / Tối 80, CN Trưa 60 → DH-261218-0007 / 0008 Đã xác nhận. Chép số tuần trước không chép (SALES4-E03-1); thực đơn tuần 21/12 chỉ món [DEMO] (PLAN4-E03-2) |
| E04 Chốt đơn 20:00 | Hệ thống | **Đạt (có vấn đề)** – lượt tối | 23 đơn 19/12 khóa, chạy lại 0; 36 điểm thiếu số gồm [DEMO] (SALES3-E04-1) – mục 8b |
| E05 Sửa sau chốt | SAL-SALES → SAL-HEAD | **Đạt (có vấn đề)** – lượt tối | SALES3-E05-1 🟠 đóng (đơn Đang sản xuất vẫn xin sửa được, duyệt → kế hoạch đổi); phiếu giao không đổi (LOG4-E05-4 🟠 mới) – mục 8b |
| E06 Job tối / MRP / tin 21:00 | Hệ thống → SAL-SALES | **Đạt (có vấn đề)** – lượt tối | 3 nơi cùng số thiếu (24 chưa giữ đủ / 2 sau giờ chốt NCC) – PLAN3-E06-1 đóng phần số liệu; Mrp Skipped, MaterialRequirement 19/12 vẫn 0 (PLAN4-E06-1 🟡) – mục 8b |
| E07 Kế hoạch sản xuất 19/12 | SAL-SALES | **Đạt (có vấn đề)** – lượt tối | 13.994 suất đã chốt = tổng đơn; 1.630,7 lẻ (KIT4-E16-2) – mục 8b |
| E08 Kế hoạch & phiếu mua | SAL-SALES | **Có vấn đề** | 3,7 s; PM-261218-0020 18 dòng / 7 NCC / 71.765.232 đ, không tự duyệt được (đúng). Bún tươi 152.600 kg (KIT4-E08-1 🟠); Nem rán 74.075 đ/Cái, dòng 672 tr (SCM4-E08-1 🟠); dòng 0,16–0,18 kg (SCM4-E08-2) |
| E09 Duyệt phiếu mua | COO | **Có vấn đề** | Duyệt 6 phần → PO-261218-0020…0025, từ chối phần HTX có lý do (PO-0026 Hủy). Hạn / thứ tự sai (COO4-E09-1); phiếu quá hạn 4–6 ngày còn chờ (COO4-E09-2) |
| E10 Gửi NCC | SAL-SALES | **Đạt** | "Ghi đã gửi cả ngày" Zalo 6 PO; clipboard headless bị chặn → hộp chọn tay (đúng thiết kế) |
| E11 Nhận hàng | OPS-WH | **Đạt (có vấn đề)** | HTX Đông Cao gộp PO-261214-0013/0055, 6 °C bắt khắc phục, phần thiếu → Chờ NCC giao bù, 2 phiếu nhập ghi sổ, tự giao 7 dòng sơ chế, 4 sự cố NCC. 82 việc / 58 quá hạn, mã ISSUE_EXTRA (WH4-E11-1) |
| E12 Sơ chế | OPS-KIT | **Đạt** | SC-261218-0007…0010, gõ + Enter, Hoàn tác 8 s. Chưa thử Tách lỗi (QA2-E14-1 chưa kiểm lại) |
| E13 Nhập kho sau sơ chế | OPS-WH | **Đạt** | chọn nhiều; cân kiểm Cải thảo 468 → nhập kho, tách theo 2 PO |
| E14 Hậu kiểm QA | QA | **Đạt (có vấn đề)** | Đạt / Không đạt + sự cố NCC + giao việc; 424 chờ / 378 quá hạn [DEMO], ô tìm bị xóa (QA4-E14-1) |
| E15 Xuất cho bếp | OPS-WH | **Có vấn đề** | LOTX-1: hàng tươi bắt quét tem (đúng); quét lô báo "đủ" rồi tự đổi lô + tách phiếu Nháp PX-261218-0043 (WH4-E15-1) |
| E16 Nấu / CCP | OPS-KIT | **Có vấn đề** | "Bắt đầu cả 8 mẻ" (hỏi lý do); lõi 65 → khắc phục → 78 đạt; Quýt bắt lõi ≥ 70 °C (KIT4-E16-1); suất lẻ 1.630,7 (KIT4-E16-2); 20/21 mẻ Tối chờ Kho mà Kho không có phiếu (KIT4-E16-3) |
| E17 Giao dư / kho bảo quản | OPS-KIT / OPS-WH | **Có vấn đề** | **KSTORE3-E17-1 đóng**: TOI-07 Quýt thành phẩm 5 kg → kho bảo quản LO-261218-BQ-01 hạn 14:48 19/12 (GD-261218-0025). Không có ô Thành phẩm dư khi mẻ chưa có phiếu xuất (KIT4-E17-1); khai 2 dòng báo 1 (KIT4-E17-2); 55 kho [DEMO] (WH4-E17-1) |
| E18 Chia suất & đóng gói | OPS-KIT | **Đạt (có vấn đề)** | Trứng luộc "Xong món này · 17 điểm" → lệnh tự đóng + phiếu bao bì PX-261218-0044. Chia 1.631 > mẻ ra 1.630 (KIT4-E16-2) |
| E19 Xếp xe / xuất bến | OPS-LOG | **Có vấn đề** | Xếp có điều kiện được; 58 °C bắt khắc phục; xuất bến chặn đúng khi mẻ chưa đóng gói / chưa lưu mẫu; không có ô đo lại (LOG4-E19-1) |
| E20 Tài xế / Bàn giao | OPS-DRV | **Một phần** (làm lại lượt tối) | Ban ngày: Chuyến của tôi trống (DRV4-E20-1). Tối: ops-log đổi tài xế chuyến Trưa 19/12 sang uat.ops-drv → tài xế thấy chuyến + thẻ điểm; Bàn giao chưa kiểm được (chuyến chưa xuất bến) – mục 8b |
| E21 Phản ánh | SAL-SALES | **Đạt (có vấn đề)** | PA-261218-0017 Mới → Đang xử lý → Đã xử lý → Đóng (mỗi bước bắt nội dung). 91 quá hạn [DEMO]; "Phụ trách: CSKH" (CS4-E21-1) |
| E22 Job đêm | Hệ thống | **Bỏ** (phạm vi rút gọn lượt tối) | – |
| E23 Kế toán (sau ACC-UI-1) | FIN-ACC / FIN-ACC-HEAD | **Đạt (có vấn đề)** | Bảng kê 2,0 s (Chờ đối soát 16 khách / 389 đơn, tạm tính), Chứng từ 1.362 / 379 cần xử lý theo 4 nguyên nhân, Chốt sổ 0/6 điều kiện, chỉ KTT có nút Khóa kỳ. Giá thành mẻ ở Sổ sản xuất › Nguyên liệu & xuất kho (2.050 ₫/suất). Tạm tính 0 đ (ACC4-E23-1) |
| E24 Bảng điều hành | COO / CEO | **Có vấn đề** | 2,0 s / Hao hụt 3,7 s. Khâu Nấu −62,4 %, Kho 44 % do [DEMO] (HHN4-E24-1); khay thiếu 8.839 (CEO4-E24-2); giá vốn [DEMO] (CEO4-E24-1) |

Tổng (sau lượt tối): **Đạt 4** (E02, E10, E12, E13) · **Đạt có vấn đề 10** (E01, E04, E05, E06, E07, E11, E14, E18, E21, E23) · **Có vấn đề 8** (E03, E08, E09, E15, E16, E17, E19, E24) · **Một phần 1** (E20 – tài xế thấy chuyến, Bàn giao chưa kiểm được) · **Bỏ 1** (E22).

## 3. Từng vai (mục 3 kịch bản) – menu, trang đầu, quyền âm, HOME-1

Chi tiết: một file mỗi vai trong thư mục này; dữ liệu `_data/roles-scan.json`; ảnh trang đầu `img/flow/077…098-*-trang-dau-{1366,390}.png`.

| Vai | Menu thực / UAT_ROLES | Giao việc | Quyền âm (dán URL) | Kết luận |
|---|---|---|---|---|
| CEO | 42 / 42 | có | Tài khoản → chặn | Đạt |
| CEO-PMO | 40 / 40 | có | Tài khoản → chặn | Đạt |
| COO | 42 / 42 | có | Tài khoản → chặn | Một phần (E09, E24) |
| FIN-HR-HEAD | 9 / 9 | có | Chứng từ KT, Tài khoản, Đơn mua → chặn | Đạt |
| FIN-HR | 8 / 8 | – | Chứng từ KT, Tài khoản, Đơn mua → chặn | Đạt |
| FIN-ACC-HEAD | 23 / 23 | có | Tài khoản → chặn | Đạt |
| FIN-ACC | 21 / 21 | – | Phê duyệt, Tài khoản → chặn | Một phần (E23) |
| SAL-HEAD | 32 / 32 | có | Chứng từ KT, Tài khoản, Chấm công → chặn | Đạt |
| SAL-SALES | 30 / 30 | – | **Phê duyệt**, Chứng từ KT, Tài khoản → chặn | Một phần (E03, E08) |
| QA | 21 / 21 | – (đúng UAT_ROLES) | Chứng từ KT, Tài khoản, Đơn mua → chặn | Một phần (E14) |
| OPS-KIT-HEAD | 20 / 20 | có | Chứng từ KT, Tài khoản, Đơn mua → chặn | Đạt |
| OPS-KIT | 19 / 19 | – | Chứng từ KT, Tài khoản, Đơn mua → chặn | Một phần (E16, E17) |
| OPS-SCM-HEAD | 21 / 21 | có | Chứng từ KT, Tài khoản, Chấm công → chặn | Đạt |
| OPS-WH | 15 / 15 | – | Chứng từ KT, Tài khoản, Chấm công → chặn | Một phần (E11, E15) |
| OPS-LOG | 18 / 18 | có | Chứng từ KT, Tài khoản, Đơn mua → chặn | Một phần (E19) |
| OPS-DRV | 3 / 3 | – | Phê duyệt, Chứng từ KT, Tài khoản → chặn | Không đạt (E20) |
| SEC-HEAD | 3 / 3 | có | Phê duyệt, Chứng từ KT, Tài khoản → chặn | Đạt |
| SEC | 2 / 2 | – | Phê duyệt, Chứng từ KT, Tài khoản → chặn | Đạt |
| FIN-IT | 49 / 49 | – | (có mọi màn) | Đạt |
| uat.acc-hr (kiêm) | 25 | – | Tài khoản → chặn | Đạt |
| uat.ceo-coo (kiêm) | 42 | có | Tài khoản → chặn | Đạt |
| uat.khachle | – | – | – | Không áp dụng (Bán lẻ tắt – không đăng nhập form nhân viên) |

- **ROLE-2 / MENU-6:** 19/19 vai menu khớp UAT_ROLES; 10 vai trưởng (CEO, CEO-PMO, COO, FIN-HR-HEAD, FIN-ACC-HEAD, SAL-HEAD, OPS-KIT-HEAD, OPS-SCM-HEAD, OPS-LOG, SEC-HEAD) có Giao việc; 58 lượt dán URL không có quyền đều chặn bằng "Tài khoản chưa được cấp quyền truy cập màn hình này" (0 lỗi API) → **G3-QY-1 đóng**.
- **HOME-1.5:** mọi vai vào Trang chủ; SAL-HEAD giao việc CV-261218-0191 cho NV kinh doanh → sal-sales thấy ở Trang chủ (Giao cho tôi 1) → Nhận làm → Báo xong (bắt kết quả) → người giao nhận tin báo: **đạt**. Vấn đề: 4 việc Agent mở hôm nay nằm ở nhóm ngừng SAL-CS / OPS-SCM – không ai thấy (HOME4-G-1 🟡); nhãn "Phụ trách: CSKH" (CS4-E21-1).
- **GH-2 (Giao hàng theo ca):** chuyến theo ca CX-261218-XE00111-05…08, xếp có điều kiện, xuất bến theo điều kiện ca – chạy được (E19); vai tài xế chưa kiểm được (DRV4-E20-1).
- **HHN-1 (Hao hụt & NCC):** mở 3,7 s, 5 khâu theo đường của hàng, NCC thật (Sơn Lâm, HTX Đông Cao, Vũ Thị Hiền) – CEO3-E24-4 đóng; tỷ lệ âm khâu Nấu (HHN4-E24-1).

## 4. Kiểm chung G1 → G8

| Mục | Kết quả |
|---|---|
| G1 Tốc độ | Màn chính 2,0–4,5 s (Đăng ký suất tuần 4,5 s, Trang chủ CEO 4,0 s, Kế hoạch & phiếu mua 3,7 s, Hao hụt 3,7 s). `api/Common/GetAlerts` 336 ms, `WorkTask/GetBoard` 37–50 ms; AuditChange có `IX_AuditChange_CreatedDate` (193.302 dòng) → **G3-HN-1 đóng** |
| G2 Ngõ cụt | Mẻ "Chờ Kho xuất" mà Kho không có phiếu (KIT4-E16-3); tài xế không có chuyến (DRV4-E20-1) |
| G3 Quyền | 58/58 URL không quyền bị chặn; người gửi HĐ / phiếu mua không tự duyệt được |
| G4 Chữ / mã kỹ thuật | Thẻ "ISSUE_EXTRA" (WH4-E11-1); "1630.7" dấu chấm (KIT4-E16-2); quét UI-6.10 ở mục 5 |
| G5 Dữ liệu [DEMO] | Lẫn ở Hậu kiểm, Phản ánh, Thực đơn tuần, Hao hụt, Giá vốn, ô chọn kho (55 kho) – thêm seed song song của phiên khác |
| G6 Hàng loạt | Xác nhận điểm tuần, gửi NCC cả ngày, nhập kho chọn nhiều, bắt đầu cả 8 mẻ, xong món 17 điểm – đạt |
| G7 Thông báo | Tin duyệt HĐ tới người gửi; giao việc / báo xong có tin báo |
| G8 Điện thoại 390 | Ảnh 390 mọi bước; quét tự động 7 cỡ 0 lỗi thật (mục 5) |

## 5. Quét giao diện 3.Z (responsive-audit)

Lệnh (mật khẩu chỉ qua biến môi trường, không ghi ra): `node tools/ui-check/responsive-audit.mjs --fe http://127.0.0.1:4204 --sizes 390,768,820,900,1024,1180,1366 …`. Chạy đủ `--all-users` với tab / chi tiết / hộp thoại ước > 3 giờ (đo thử: ~10 s / lượt) → **giới hạn** như sau, chạy song song 4 + 3 tiến trình:

| Lượt | Phạm vi | Lượt đo | Lỗi | Kết quả |
|---|---|---:|---:|---|
| A1–A4 (`_data/resp-A1…A4.md/.json`) | **50 màn** (mọi màn trong menu của 20 vai) × 7 cỡ, mỗi màn với vai đầu tiên có màn, biến thể "màn" (`--no-tabs --no-detail --no-dialog`) | 354 | 5 | 4 = uat.khachle "đăng nhập không được" (Bán lẻ tắt – không áp dụng); 1 = Khách hàng `crm-customer` 390 "trang rộng 521 px" + chuông ra ngoài màn |
| A2 chạy lại (`_data/resp-A2-lai-crm-customer.md`) | Khách hàng × **mọi vai có màn** × 7 cỡ | 64 | 1 | chỉ uat.khachle – lỗi 390 **không lặp lại** (ảnh `img/resp/crm-customer-390.png` không thấy tràn – nghi đo lúc đang vẽ) → G4-RESP-1 ⚪ |
| B1–B3 (`_data/resp-B1…B3.md/.json`) | **Trang chủ + Giao việc** (HOME-1.5) × **21 tài khoản** (20 vai + 2 kiêm nhiệm, `--all-users`) × 7 cỡ, đủ biến thể | 224 | 0 | đạt |

**Tổng: 642 lượt đo · 0 lỗi thật sau chạy lại** (0 lỗi JS / API 4xx-5xx, 0 chữ tiếng Anh / mã kỹ thuật D-88, 0 thẻ chỉ số sai UI-6.10). Chưa quét: tab / trang chi tiết / hộp thoại của 50 màn với mọi vai (để lượt sau hoặc chạy đêm).

## 6. Danh sách vấn đề (ban ngày 30: 🔴 0 · 🟠 2 · 🟡 22 · ⚪ 6; lượt tối thêm 6: 🟠 1 · 🟡 3 · ⚪ 2)

Dữ liệu: `_data/issues.jsonl`. Loại: NV nghiệp vụ · DL dữ liệu · TB thông báo / việc · UX · HT hiển thị.

### 🟠

| Mã | Vai | Màn | Mô tả | Nghi nguyên nhân / file |
|---|---|---|---|---|
| KIT4-E08-1 | OPS-KIT-HEAD (dữ liệu) → SAL-SALES thấy | Món ăn / Kế hoạch & phiếu mua | Công thức đang khóa sai đơn vị: MON-0564-V2 Bún chả nướng "Bún tươi 28.000 kg / 100 suất" → cần 152.600 kg bún cho 19/12 (Kế hoạch mua + thẻ Việc tôi cần làm); còn MON-0574-V2 "Xôi 5.500 Suất / 100 suất", MON-0374-V2 "Tỏi gà 4.400 Gói / 100 suất" | Cùng dạng KIT3-E16-1: bản sửa chỉ sửa dữ liệu MON-0087. Thiếu chặn định mức / suất bất thường khi gửi duyệt / khóa công thức (`RecipeService` Submit / Lock) và cảnh báo ở kế hoạch mua |
| SCM4-E08-1 | SAL-SALES | Kế hoạch & phiếu mua → Gửi NCC | Giá Nem rán 74.074,74 đ / Cái: PO đã duyệt + gửi NCC 19/12 "29 Cái × 74.074,74" (≈ 2,15 tr); dòng CN 20/12 9.073,47 Cái = 672.114.931 đ; số Cái lẻ | Giá NCC theo đơn vị khác (kg / hộp) không quy đổi; không cảnh báo giá / tiền dòng bất thường khi lập phiếu và khi COO duyệt (lập dòng giá của kế hoạch mua / phiếu mua) |

### 🟡 và ⚪

| Mã | Mức | Vai | Mô tả ngắn | Mã cũ |
|---|---|---|---|---|
| SALES4-E01-1 | 🟡 | SAL-SALES | Ô điện thoại công ty không nhận số máy bàn 024 3888 8888 | SALCON3-E01-1 |
| SALES4-E03-1 | 🟡 | SAL-SALES | Chép số tuần trước "không có số" khi tuần sau có thêm dòng lựa chọn (OrderService.Week.cs CopyPreviousWeek ghép theo MenuOptionNo) | SALES3-E03-1 |
| PLAN4-E03-2 | 🟡 | SAL-SALES | Thực đơn tuần 21/12 "Đã công bố" chỉ món [DEMO] | PLAN3-E07-1, SALES3-E03-2 |
| SCM4-E08-2 | 🟡 | SAL-SALES | Dòng mua 0,16–0,18 kg vẫn lên PO | SCM3-E10-1 |
| COO4-E09-1 | 🟡 | COO | Phiếu giao ngày mai "Còn 48 giờ", đứng cuối, gộp "… và 1 yêu cầu" | COO3-E09-1 |
| COO4-E09-2 | ⚪ | COO / CEO | Phiếu mua quá hạn 4–6 ngày vẫn chờ duyệt | COO3-E09-2 |
| WH4-E11-1 | 🟡 | OPS-WH | 82 việc / 58 quá hạn; thẻ hiện mã ISSUE_EXTRA | WH3-E11-1 |
| QA4-E14-1 | 🟡 | QA | 424 chờ / 378 quá hạn [DEMO]; ô tìm bị xóa sau mỗi thao tác | QA3-E14-1 |
| QA4-E14-2 | ⚪ | QA | Sự cố NCC tự lập – cột Phụ trách trống | – |
| WH4-E15-1 | 🟡 | OPS-WH | Quét lô báo "đủ" rồi Ghi sổ tự đổi lô + tách phiếu Nháp; 2 hộp xác nhận chồng | – |
| KIT4-E15-1 | 🟡 | OPS-KIT-HEAD | Củ đậu MON-0546-V2 vẫn chỉ có "Ổi 10 kg" | KIT3-E15-1 |
| KIT4-E16-1 | 🟡 | OPS-KIT | Quýt (hoa quả) bắt lõi ≥ 70 °C | – |
| KIT4-E16-2 | 🟡 | OPS-KIT | Suất lẻ 1.630,7, ô điền "1630.7"; chia 1.631 > mẻ 1.630 | PROD3-E23-1 |
| KIT4-E16-3 | 🟡 | OPS-KIT / OPS-WH | 20/21 mẻ Tối "Chờ Kho xuất" nhưng Kho chỉ có phiếu Quýt (thiếu tồn không lên việc); mẻ đóng gói khi Xuất NL = 0 | KIT3-E17-1 (gốc) |
| KIT4-E17-1 | 🟡 | OPS-KIT | Mẻ chưa có phiếu xuất – không có ô Thành phẩm dư | KIT3-E17-1 |
| KIT4-E17-2 | 🟡 | OPS-KIT | Khai 2 dòng dư báo "1 mặt hàng"; không thấy phiếu trả 3 kg nguyên bao | – |
| WH4-E17-1 | 🟡 | OPS-WH | Ô chọn kho 55 kho [DEMO] | KSTORE3-E17-2 |
| LOG4-E19-1 | 🟡 | OPS-LOG | Xếp có điều kiện được nhưng xuất bến đòi đủ mẻ của ca; không có ô đo lại | – |
| LOG4-E19-2 | ⚪ | OPS-LOG | Xe riêng không khai sức chở, chở 4.254 suất | LOG3-E20-2 |
| DRV4-E20-1 | 🟡 | OPS-DRV | Tài xế không có chuyến – chuyến gán người lập (xe không có tài xế mặc định) | POS3-E20-1 |
| CS4-E21-1 | 🟡 | SAL-SALES | 91 phản ánh quá hạn [DEMO]; "Phụ trách: CSKH" (vai ngừng) | CS3-E21-1 |
| HOME4-G-1 | 🟡 | SAL-SALES / OPS-SCM-HEAD | 4 việc Agent mở gán nhóm ngừng SAL-CS / OPS-SCM (0 người) – không chuyển khi ROLE-2 (AgentCenter.cs OwnerGroups đã đổi, việc cũ không) | – |
| ACC4-E23-1 | 🟡 | FIN-ACC | Bảng kê: khách có 18–109 đơn chờ đối soát tạm tính 0 đ; tab "Tất cả 25" nhưng danh sách > 100 khách | ACC3-E23-2 |
| ACC4-E23-2 | ⚪ | FIN-ACC | "thành phẩm TP0002 (270) · TP0002 (12)" – cùng mã 2 nhãn | – |
| HHN4-E24-1 | 🟡 | COO | Hao hụt khâu Nấu −62,4 %; khâu Kho 44 % do lô [DEMO] hủy | CEO3-E24-4 (khác gốc) |
| CEO4-E24-1 | ⚪ | CEO | Giá vốn & lãi gộp bị HĐ [DEMO] chi phối (NL/DT 176 %) | ACC3-E23-4 |
| G4-RESP-1 | ⚪ | (quét) | Khách hàng 390: 1 lượt "trang rộng 521 px" – chạy lại 63 lượt không lặp lại | – |
| CEO4-E24-2 | 🟡 | COO | Khay inox thiếu 8.839; "Việc của tôi 4" ≠ "10 việc" cùng màn | CEO3-E24-2 |

### Lượt tối 18/12 – mã mới (6: 🟠 1 · 🟡 3 · ⚪ 2)

| Mã | Mức | Vai | Mô tả | Nghi nguyên nhân / file |
|---|---|---|---|---|
| LOG4-E05-4 | 🟠 | SAL-HEAD → OPS-LOG / OPS-DRV | Duyệt sửa đơn sau chốt DH-261218-0007 Trưa 120 → 125 (đơn 205, kế hoạch 4.728) nhưng phiếu giao GH-261219-0020 vẫn 120 suất → chuyến Trưa CX-261219-XE00111-02 4.723 suất, thẻ tài xế "Nhà ăn A 120 suất" – giao thiếu 5 suất / lệch đối soát | `OrderService.ApplyChangeAfterCutoffAsync` sửa OrderLine + kế hoạch, không cập nhật DeliveryOrder.MealQuantity / DeliveryStop.PlannedMealQty của phiếu giao LockOrders đã lập 20:00 |
| PLAN4-E06-1 | 🟡 | Hệ thống | MaterialRequirement kế hoạch 19/12 (và 18/12) = 0 dòng: LockOrders 20:00 tự phát hành nên Mrp 20:30 luôn Skipped; số hiển thị đã khớp nhờ đọc giữ chỗ | `MaterialRequirementService` (MrpPlanNotDraft) chỉ tính kế hoạch Nháp; thứ tự LockOrders → Mrp (cũ PLAN3-E06-1) |
| SALES4-E05-1 | 🟡 | SAL-SALES | Bấm "Yêu cầu sửa sau chốt" ngay khi trang chi tiết vừa hiện: bảng suất trống / nhãn "…" | `modules/ghep.js` orderChange đọc Store OrderLine / ContractMeal chưa nạp xong |
| SALES4-E05-2 | 🟡 | SAL-HEAD | Phiếu duyệt +5 suất ghi "Thiếu Trứng gà 80 Quả … Nem rán 6,25 Cái (+10)" – không rõ thiếu của phần +5 hay cả ngày; đơn vị đếm lẻ | cảnh báo thiếu NL của yêu cầu sửa đơn lấy thiếu cả kế hoạch, không làm tròn đơn vị đếm |
| PLAN4-E05-3 | ⚪ | (DB) | Dòng kế hoạch đổi 4.723 → 4.728 nhưng ModifiedDate / ModifiedBy giữ 20:00:22 của Job | cập nhật số kế hoạch khi duyệt sửa đơn không gán Modified* |
| PLAN4-E07-1 | ⚪ | SAL-SALES | Bảng sản xuất ngày: hàng "Tổng suất" 82.329,5 thực là tổng phần món (suất đã chốt 13.994) | `modules/detail-prod.js` nhãn dòng tổng |

Mã cũ thấy lại ở lượt tối: SALES3-E04-1 🟡 ([DEMO] trong điểm thiếu số), KIT4-E16-2 🟡 (1.630,7), DRV4-E20-1 🟡 (Job LockOrders lập chuyến 19/12 vẫn gán tài xế = Quản lý giao vận).

## 7. Đối chiếu mã còn mở của UAT-FULL-3 (40 mã)

**Đã đóng 8** · **Đóng một phần 5** · **Còn 20** · **Chờ lượt tối 0** (sau lượt tối 18/12; PLAN3-E22-1 chuyển Chưa kiểm lại) · **Không áp dụng 1** · **Chưa kiểm lại 6** (thêm 2 dòng ngoài 40 mã: QA2-E14-1 của UAT-FULL-2, khách lẻ)

| Mã cũ | Mức | Trạng thái 18/12 | Bằng chứng / mã mới |
|---|---|---|---|
| KIT3-E16-1 | 🟠 | **Đóng một phần** (món đã sửa đạt · cùng dạng còn) | MON-0087-V3 Sa tế 1 lọ / 100 suất; Bún tươi / Xôi / Tỏi gà sai đơn vị → KIT4-E08-1 🟠 |
| KSTORE3-E17-1 | 🟠 | **Đã đóng** | Quýt thành phẩm 5 kg → kho bảo quản LO-261218-BQ-01 (GD-261218-0025) |
| G3-HN-1 | 🟠 | **Đã đóng** | Index `IX_AuditChange_CreatedDate`; GetAlerts 336 ms; màn chính ≤ 4,5 s |
| SALES3-E05-1 | 🟠 | **Đã đóng** (lượt tối 18/12) | Đơn Đang sản xuất vẫn có "Yêu cầu sửa sau chốt"; XN-261218-103 duyệt → đơn 205, kế hoạch 4.728. Phiếu giao không đổi → mã mới LOG4-E05-4 🟠 |
| PLAN3-E06-1 | 🟠 | **Đóng một phần** (lượt tối 18/12) | Tin 21:00 = Kế hoạch SX = Trang chủ (24 / 2); MaterialRequirement 19/12 vẫn 0 dòng (Mrp Skipped) → PLAN4-E06-1 🟡 |
| SALCON3-E01-1 | 🟡 | Còn | SALES4-E01-1 |
| SALES3-E03-1 | 🟡 | Còn (dạng khác) | SALES4-E03-1 – nay không chép ô nào |
| SALES3-E03-2 | 🟡 | Còn | PLAN4-E03-2 |
| SALES3-E03-3 | 🟡 | Chưa kiểm lại | – |
| PLAN3-E07-1 | 🟡 | Còn | PLAN4-E03-2 |
| COO3-E09-1 | 🟡 | Còn | COO4-E09-1 |
| COO3-E09-2 | ⚪ | Còn | COO4-E09-2 |
| SCM3-E10-1 | 🟡 | Còn | SCM4-E08-2 |
| SCM3-E10-2 | ⚪ | Đóng một phần | Gửi NCC gộp theo ngày, "Ghi đã gửi cả ngày"; thẻ từng PO chưa kiểm |
| WH3-E11-1 | 🟡 | Còn | WH4-E11-1 (82 / 58) |
| KIT3-E15-1 | 🟡 | Còn | KIT4-E15-1 |
| KIT3-E17-1 | 🟡 | Còn | KIT4-E17-1 |
| KIT3-E17-2 | 🟡 | Chưa kiểm lại | Không bấm "Không có dư" hàng loạt lượt này |
| KSTORE3-E15-1 | 🟡 | Không áp dụng | Vai OPS-KSTORE ngừng; việc kho bảo quản nay lên Trang chủ OPS-WH (thẻ Nhận dư) |
| KSTORE3-E17-2 | 🟡 | Còn | WH4-E17-1 |
| KIT3-E18-1 | 🟡 | **Đã đóng** | Xong món → phiếu bao bì PX-261218-0044 |
| LOG3-E19-1 | 🟡 | Chưa kiểm lại | Xe riêng không sức chở → LOG4-E19-2 |
| LOG3-E20-1 | 🟡 | Chưa kiểm lại | – |
| LOG3-E20-2 | 🟡 | Còn (dạng khác) | LOG4-E19-2 ⚪ |
| POS3-E20-1 | 🟡 | Còn (dạng khác) | DRV4-E20-1 |
| CS3-E21-1 | 🟡 | Còn | CS4-E21-1 |
| ACC3-E23-1 | 🟡 | Đóng một phần | Cần xử lý 1.162 / 1.169 → 379 / 1.362, gom 4 nguyên nhân (ACC-UI-1) |
| ACC3-E23-2 | 🟡 | Còn (dạng khác) | ACC4-E23-1 – nay có điều kiện khóa kỳ + Giao việc; T11 không kiểm |
| ACC3-E23-3 | 🟡 | **Đã đóng** | Giá thành mẻ ở Sổ sản xuất › Nguyên liệu & xuất kho (FIN-ACC xem được) |
| PROD3-E23-1 | 🟡 | Còn | KIT4-E16-2 |
| CEO3-E24-1 | 🟡 | Đóng một phần | Hoàn thành KH "–" thay số mâu thuẫn; Tiến độ 6 % có cách tính ghi rõ |
| CEO3-E24-2 | 🟡 | Còn | CEO4-E24-2 |
| CEO3-E24-3 | 🟡 | Chưa kiểm lại | – |
| ACC3-E23-4 | ⚪ | Còn | CEO4-E24-1 |
| CEO3-E24-4 | ⚪ | **Đã đóng** | Hao hụt & NCC hiện NCC thật |
| QA3-E14-1 | 🟡 | Còn | QA4-E14-1 |
| WH3-E15-1 | 🟡 | **Đã đóng** | Xuất cho bếp ca Tối 18/12 không lẫn [DEMO] (1 phiếu PX-261217-0002) |
| G3-QY-1 | ⚪ | **Đã đóng** | SAL-SALES / OPS-DRV / SEC / FIN-ACC dán wf-inbox → chặn |
| SALES3-E04-1 | 🟡 | Còn (lượt tối) | 36 điểm thiếu số lúc chốt gồm điểm [DEMO] |
| PLAN3-E22-1 | 🟡 | Chưa kiểm lại (bỏ E22) | – |
| QA2-E14-1 (UAT-FULL-2) | 🟠 | Chưa kiểm lại | Lượt này không bấm Tách lỗi ở sơ chế |
| RET (khách lẻ) | ⚪ | Không áp dụng | Bán lẻ tắt (Retail.Enabled=false) |

## 8. Lượt tối – hướng dẫn chạy (đã chạy rút gọn 18/12 – kết quả mục 8b)

Môi trường giữ như phần ban ngày (API 5194 có KitchenStore / Leftover, FE 4204). Trước khi chạy: kiểm **không có AppDelicare.Job nào khác đang chạy** (`Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" | ? CommandLine -like '*AppDelicare.Job*'`) để không chạy job 2 lần trên DB dev.

1. **≤ 19:55** – chạy Job theo lịch: `dotnet build AppDelicare/AppDelicare.Job -o $env:TEMP/jobbin-uat4` rồi `dotnet $env:TEMP/jobbin-uat4/AppDelicare.Job.dll` (ASPNETCORE_ENVIRONMENT / DOTNET_ENVIRONMENT = Development, cùng 2 biến `BusinessRules__KitchenStore__Enabled=true`, `BusinessRules__Leftover__Enabled=true`) – hoặc `powershell -File tools/uat/start-uat.ps1 -NoBuild -KitchenStore` nếu dùng cổng 5125 / 4200 của anh (không dùng khi anh đang chạy). `--list` để xem giờ kế tiếp.
2. **E04 20:00 – 20:06:** `LockOrders` 20:00 (đơn 19/12 DH-261218-0007 → Đã chốt), `OrderMissingAtCutoff` 20:05. Chạy lại tay `dotnet …/AppDelicare.Job.dll --run LockOrders` → phải "Khóa 0 đơn" (không khóa trùng). Ghi số điểm thiếu số – lọc [DEMO] (SALES3-E04-1).
3. **E05 20:10:** uat.sal-sales mở DH-261218-0007 (19/12) → yêu cầu sửa sau chốt (Trưa 120 → 125) **sau khi** kế hoạch tự phát hành / đơn sang Đang sản xuất → uat.sal-head duyệt → kiểm đơn, kế hoạch 19/12 đổi theo (SALES3-E05-1).
4. **E06 20:15 – 21:10:** `PurchasePlanEvening` 20:15, `Mrp` 20:30, `IngredientsTonight` 21:00. So 3 nơi cùng số: Kế hoạch sản xuất 19/12 "nguyên liệu chưa giữ đủ", Trang chủ sal-sales "thiếu … nguyên liệu", tin 21:00; truy vấn chỉ đọc `MaterialRequirement` của kế hoạch 19/12 phải > 0 dòng (PLAN3-E06-1). Lưu ý Bún tươi 152.600 kg (KIT4-E08-1) sẽ làm lệch số.
5. **E07:** uat.sal-sales mở Kế hoạch sản xuất 19/12 – suất = tổng đơn đã chốt; số lẻ 1.630,7 (KIT4-E16-2).
6. **E20 (làm lại):** uat.ops-log lập chuyến 19/12 cho xe có tài xế / chọn tài xế **[UAT] Tô Văn Yên (uat.ops-drv)** → uat.ops-drv Chuyến của tôi → Bàn giao, xác nhận nhận suất (việc cũ OPS-POS).
7. **E22 22:00 – 00:20:** `ForecastAutoSuggest` / `ProductionAutoClose` 22:00, `KPI_DAILY` 22:30, job 23:30, `LotExpiry` 00:15. Sáng 19/12: kiểm lệnh sản xuất ngày 18/12 đã đóng (PLAN3-E22-1), lô Quýt (đã nấu) LO-261218-BQ-01 quá hạn giữ 14:48 19/12 lên thẻ OPS-WH, việc Agent 18/12 tự đóng (HOME4-G-1).
8. Dừng Job sau 00:20; ghi kết quả vào `_data/flow.jsonl` (n ≥ 60) và cập nhật bảng mục 2 / 7.

## 8b. Kết quả lượt tối 18/12 (phạm vi rút gọn: E04, E05, E06, E07, E20 – bỏ E22)

Môi trường: `git merge main` 928f505a (có SCM4-E08-1 + KIT4-E08-1), build lại; API 5194 + FE 4204 (proxy → 5194) + Chrome 9455 như ban ngày, API bật KitchenStore / Leftover. Kiểm không có AppDelicare.Job nào khác → 19:36 chạy `dotnet %TEMP%/jobbin-uat4/AppDelicare.Job.dll` (Development, KitchenStore / Leftover bật); khởi động chạy bù job lỡ giờ trong ngày (42 job, 0 lỗi).

| Bước | Vai | Kết quả | Ghi chú / mã |
|---|---|---|---|
| E04 Khóa đơn 20:00 | Hệ thống | **Đạt (có vấn đề)** | 20:00:22 `LockOrders` khóa 23 đơn 19/12, tự lập + phát hành **KS-261219-2**; DH-261218-0007 → **Đang sản xuất** (kế hoạch tự phát hành), DH-261218-0008 (20/12) giữ Đã xác nhận. Chạy lại tay `--run LockOrders` 20:01 → "Khóa 0 đơn" (không trùng). 20:05 `OrderMissingAtCutoff`: 36 điểm chưa có số – 0 tin (không người nhận liên kết bot); màn Đơn hàng theo ngày 19/12 đầu danh sách là điểm [DEMO] "Không có đơn (đã chốt)" (SALES3-E04-1 còn 🟡) |
| E05 Sửa sau chốt | SAL-SALES → SAL-HEAD | **Đạt (có vấn đề) – SALES3-E05-1 🟠 đóng** | 20:02 sal-sales mở DH-261218-0007 (**Đang sản xuất**) › Yêu cầu sửa sau chốt Trưa 120 → 125, lý do Khách báo muộn → 1,2 s **XN-261218-103**, số chưa ghi. sal-head: Phê duyệt 1 phiếu, 3 cảnh báo (kế hoạch đã phát hành – sinh lệnh bổ sung; thiếu nguyên liệu; người gửi bị từ chối 5 lần / 30 ngày), bắt tích "Tôi đã xem cảnh báo" → Duyệt 1,0 s. Đơn 205 suất / 6.935.000 đ; kế hoạch KS-261219-2 món Trưa 4.723 → **4.728** (Cơm 9.190 → 9.195). Hộp sửa mở sớm bảng trống / nhãn "…" (SALES4-E05-1 🟡); thiếu NL trong phiếu duyệt là của cả ngày, "Nem rán 6,25 Cái" (SALES4-E05-2 🟡); dòng kế hoạch không cập nhật ModifiedDate (PLAN4-E05-3 ⚪). **Nhưng phiếu giao GH-261219-0020 vẫn 120 suất** → chuyến Trưa 4.723, thẻ tài xế "Nhà ăn A 120 suất" (**LOG4-E05-4 🟠 mới**, thấy ở E20) |
| E06 Job tối / MRP / tin 21:00 | Hệ thống → SAL-SALES | **Đạt (có vấn đề) – PLAN3-E06-1 🟠 đóng phần số liệu; tiêu chí MaterialRequirement > 0 chưa đạt** | 20:15 `PurchasePlanEvening` lập 0 / cập nhật 0. 20:30 `Mrp` **Skipped** "KS-261219-2 đã Đã phát hành – không tính lại nhu cầu" → **MaterialRequirement 19/12 = 0 dòng** (18/12 cũng 0). 21:00 `IngredientsTonight`: "26 nguyên liệu, chưa giữ đủ / thiếu **24**, sau giờ chốt NCC thiếu **2**, 0 tin" (không ai liên kết bot). So 3 nơi: Kế hoạch SX "**24** nguyên liệu chưa giữ đủ" (Xem thiếu 24 dòng) · Trang chủ sal-sales "Ngày 19/12 thiếu **2** nguyên liệu sau giờ chốt NCC" · tin 21:00 24 / 2 → **cùng số**. Job 21:00 nay đọc giữ chỗ của lệnh (BotJobs IngredientsTonightJob – ReservationRules) nên không còn báo "0 thiếu"; bảng MaterialRequirement vẫn rỗng cho mọi ngày tự phát hành (PLAN4-E06-1 🟡). Trang chủ "Nguyên liệu & thiếu hụt" chỉ hiện "2 dưới định mức · 7 lô quá hạn", không hiện 24 – phải vào Việc tôi cần làm |
| E07 Kế hoạch sản xuất 19/12 | SAL-SALES | **Đạt (có vấn đề)** | KS-261219-2 Đã phát hành, mở 2,1 s: **Suất ăn đã chốt 13.994** = tổng đơn 19/12 (13.989 + 5 của E05); 20 món / 62 mẻ / 29 lệnh; món Trưa 4.728. Món sáng 1.630,7 phần lẻ (KIT4-E16-2 còn); hàng "Tổng suất" 82.329,5 thực là tổng phần món (PLAN4-E07-1 ⚪). Tab Nguyên liệu & giữ chỗ: 24 nguyên liệu thiếu; **Bún tươi 152,6 kg** (hết 152.600 kg – KIT4-E08-1 đã sửa thấy trên số liệu) |
| E20 Tài xế / Bàn giao (làm lại) | OPS-LOG → OPS-DRV | **Một phần** | Job LockOrders 20:00 tự lập 4 chuyến 19/12 (xe riêng 30M-67145) và lại gán tài xế [UAT] Đỗ Văn Khánh (Quản lý giao vận) – DRV4-E20-1 còn. ops-log: Giao hàng hôm nay › 19/12 › Trưa › ⋯ › Xe / tài xế… › chọn **[UAT] Tô Văn Yên** → "Đã cập nhật xe / tài xế". ops-drv: Chuyến của tôi 19/12 thấy **CX-261219-XE00111-02** Chờ xếp xe, 23 điểm, thẻ từng điểm (hẹn 10:30, địa chỉ, suất, thu khay kỳ trước) – **đạt phần tài xế thấy chuyến**. Bàn giao / xác nhận nhận suất **chưa kiểm được**: chuyến chỉ có nút khi đã xếp xe + xuất bến (cần chia suất, đóng gói 19/12) |

## 9. Chưa làm / còn rủi ro

- Lượt tối (mục 8b) làm E04–E07, E20; **bỏ E22** (job qua đêm: ForecastAutoSuggest / ProductionAutoClose 22:00, KPI 22:30, LotExpiry 00:15) → chưa kiểm PLAN3-E22-1, lô BQ quá hạn lên thẻ OPS-WH, việc Agent tự đóng (HOME4-G-1).
- E20: Bàn giao / xác nhận nhận suất của tài xế **chưa kiểm được** (chuyến 19/12 chỉ xuất bến sau chia suất + đóng gói ngày 19/12).
- Lượt tối đổi tài xế chuyến CX-261219-XE00111-02 (dữ liệu dùng chung DB dev) sang [UAT] Tô Văn Yên qua giao diện.
- Chưa thử Tách lỗi ở sơ chế (QA2-E14-1); chưa kiểm SALES3-E03-3, KIT3-E17-2, LOG3-E19-1, LOG3-E20-1, CEO3-E24-3.
- uat.khachle không kiểm (Bán lẻ tắt).
- Đối soát suất ăn / Bảng kê chưa có đơn của lượt này "Đã giao" (đơn 19–20/12 chưa tới ngày ăn) → doanh thu E23 chưa đối chiếu được với suất thật của lượt.
- DB dev có [DEMO] của full-flow + seed của phiên khác chạy song song → nhiều số trên Trang chủ / Bảng điều hành / Hao hụt sai lệch (G5).
- API chạy với KitchenStore / Leftover bật bằng biến môi trường (khác appsettings gốc).
- Chưa kiểm trên SQL Server 2022 thật.
