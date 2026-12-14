# UAT-FULL-3 – Biên bản tổng hợp (14/12/2026)

> UAT lại toàn bộ nghiệp vụ sau khi sửa UAT-FULL-2 (nhánh UAT-FULL-2-FIX, UF2-Y, MENU-FC-1, G2-HN-1) · kịch bản [UAT_KICH_BAN_THEO_VAI.md](../../UAT_KICH_BAN_THEO_VAI.md). Người chạy: Claude (đóng vai từng tài khoản `uat.*`).
> Chỉ thao tác trên màn như người dùng thật (Playwright có giao diện, form đăng nhập thật). **Không sửa code / dữ liệu tay trong lúc UAT** – chỉ ghi vấn đề. Truy vấn DB chỉ **đọc** để tìm nguyên nhân.

## 1. Chuẩn bị (2.0)

| Mục | Kết quả |
|---|---|
| Mã nguồn | `d5b04c14` (G2-HN-1) – nội dung trùng `main` @ `9c5c8b59` (đã gồm UAT-FULL-2-FIX, UF2-Y, GOLIVE-1.5, MENU-FC-1, G2-HN-1). Nhánh UAT `feat/UAT-FULL-3-uat-toan-bo` (worktree riêng), không sửa mã |
| Môi trường | DB dev (localdb `AppDelicare`), API bản publish của nhánh trên `http://localhost:5136` (`KitchenStore:Enabled = true`, `Leftover:Enabled = true`), FE `ng serve` `http://localhost:4211` |
| check-roles | **25/25 đạt** |
| full-flow | **250/250** (ngày thử 13/07/2028) |
| Ngày luồng | N = 14/12 (hôm nay, ngày ăn), N+1 = 15/12 · khách mới `[UAT-E2E] Thử Luồng 3` |
| Ảnh | 1366 + 390 cho bước luồng (`img/flow/`, đánh số toàn cục); ảnh quét từng vai ở `img/<vai>/` |
| Dữ liệu thô | `_data/flow.jsonl`, `_data/issues.jsonl`, `_data/sweep-*.jsonl` + `menu-*.json` |

**Phạm vi lượt ban ngày (14/12, 15:30 → 17:00):** E01→E03, E07→E11, E14→E21, E23, E24 + kịch bản từng vai 3.1→3.21 (lượt kiểm màn + quyền âm) + 3.Z quét 24 vai. **Lượt tối 14/12 20:04–21:10:** E04 (chốt đơn), E05 (sửa sau chốt → SAL-HEAD duyệt → người gửi nhận tin), E06 (job mua / MRP / nguyên liệu tối), E07 (kế hoạch 15/12, Việc của tôi COO / Mua hàng). **Lượt đêm 15/12 00:21:** E22 (job 22:00 / 23:30 / 00:15 + chạy lại tay). **Bán lẻ đang tạm tắt (GOLIVE-1)** → 3.13 B5, 3.16 B2, 3.21 không áp dụng.

**Kết luận nhanh:** luồng chính từ hợp đồng → đơn → mua → nhận → xuất → nấu → chia → giao → phản ánh **chạy thông**, không còn 🔴. Lỗi 🔴 của UAT-FULL-2 (WH2-E15-1 ghi sổ xuất, LOG2-E19-1 chuyến cũ cả ngày) **đã đóng**. Còn **5 🟠**: PLAN3-E06-1 (job 21:00 báo "0 nguyên liệu thiếu" vì bảng nhu cầu rỗng, trong khi màn Kế hoạch báo 20, Mua hàng báo 7), SALES3-E05-1 (sau 20:00 đơn đã "Đang sản xuất" nên không xin sửa số được – chỉ thêm được bằng Đơn phát sinh), KSTORE3-E17-1 (khai cơm dư đã nấu bị mất), KIT3-E16-1 (định mức Sa tế 1 lọ / suất) và G3-HN-1 (chuông cảnh báo quét AuditChange → 500 khi 24 phiên cùng mở). Đối soát → bảng kê → kế toán (E20 sau POD, E23) **chưa kiểm được trọn** vì đơn chỉ sang "Đã giao" khi giao đủ mọi ca, mà tài xế ca Trưa / Tối không có tài khoản `uat.*`.

## 2. Luồng một ngày E01 → E24

| Bước | Vai | Kết quả | Vấn đề chính |
|---|---|---|---|
| E01 | SAL-CON | Đạt (có vấn đề) | KHB-00343 + điểm giao DP-00262, mã tự sinh; HD-261214-016 gửi duyệt. Số bàn 11 số bị từ chối (SALCON3-E01-1) |
| E02 | CEO | Đạt | Thẻ ở Việc của tôi; chi tiết so giá thành chuẩn 27.176 đ; duyệt xong, SAL-CON nhận chuông |
| E03 | SAL-SALES | Đạt (có vấn đề) | Tuần 14/12: 1.065 suất xác nhận; tuần 21/12 gửi khách + xác nhận thay. Chép tuần trước bỏ sót ô (SALES3-E03-1), ô chép chưa lưu bị mất (SALES3-E03-3), món [DEMO] (SALES3-E03-2) |
| E04 | Job 20:00 | Đạt (20:00) | Lịch Job LockOrders 20:00:28 khóa 23 đơn 15/12; chạy lại bằng tay 20:04 → khóa 0 (không trùng). OrderMissingAtCutoff: 17 điểm [DEMO] chưa có số – 0 tin (SALES3-E04-1) |
| E05 | SAL-SALES | KHÔNG ĐẠT (20:06) – đường thay thế đạt | Đơn sang Đang sản xuất 1 giây sau chốt → không còn nút Đổi số / Yêu cầu sửa sau chốt dù màn ghi "xin duyệt đến 23:59" (SALES3-E05-1 🟠). Đơn phát sinh DH-261214-0033 (+10 suất) → SAL-HEAD duyệt có 2 cảnh báo, bắt tích đã xem → sinh 5 lệnh + 5 mẻ bổ sung; người gửi nhận thẻ + chuông |
| E06 | Job 20:15–21:00 / (COO) | Đạt (có vấn đề) | PurchasePlanEvening 20:15 (0 đề nghị mới), Mrp 20:30 Skipped vì KS-261215 đã phát hành, IngredientsTonight 21:00 "0 dòng nhu cầu, thiếu 0" – sai so với 20 / 7 NL thiếu ở màn khác (PLAN3-E06-1 🟠). Duyệt sau chốt do SAL-HEAD làm ở E05. Chạy lại tay 21:06 cùng kết quả |
| E07 | OPS-PLAN | Đạt (có vấn đề) | KS-261215 tự lập 20:00:28 + tự phát hành 20:00:30; 15/12 "20 NL chưa giữ đủ – lệnh vẫn chạy", thẻ Mua hàng "thiếu 7 NL" (PLAN3-E06-1). COO không có thẻ Chưa có kế hoạch (đúng). Tuần 21/12 "Đã công bố" chỉ nhờ thực đơn [DEMO] (PLAN3-E07-1) |
| E08 | OPS-SCM | Đạt | Thẻ "Ngày mai còn thiếu 13 nguyên liệu" số kiểu VN (SCM2-E08-1 đóng); PM-261214-0041 13 dòng, 6 NCC, 4.301.360 đ |
| E09 | COO | Đạt (có vấn đề) | Duyệt PM-261214-0041 sau khi tích đã xem cảnh báo. Hạn theo SLA không theo ngày giao (COO3-E09-1); PM quá ngày giao vẫn chờ (COO3-E09-2) |
| E10 | OPS-SCM | Đạt (có vấn đề) | Sao chép cả ngày & ghi đã gửi 6/6 NCC (PO-261214-0050…0055), tiền tròn đồng. Dòng rất nhỏ 0,13–0,24 kg (SCM3-E10-1); nhiều thẻ lẻ (SCM3-E10-2) |
| E11 | OPS-WH | Đạt | Nhận Quýt 12,5/13,16 kg 4 °C; 1 lần Lưu → hộp hỏi phần thiếu → Chờ NCC giao bù; PN-261214-0042 + sự cố NCC "Giao thiếu" tự lập (WH2-E11-1, WH2-E11-2 đóng). Việc của tôi 48 thẻ cũ (WH3-E11-1) |
| E12–E13 | OPS-KIT / QA | Không chạy riêng | Sơ chế / tách lỗi không nằm trong lượt này (QA2-E14-1 chưa kiểm lại) |
| E14 | QA | Đạt (có vấn đề) | Tìm Quýt → PN-261214-0042 Đạt. 396 dòng chờ, 322 quá hạn, phần lớn [DEMO] (QA3-E14-1) |
| E15 | OPS-WH | Đạt | Ca Tối KS-261214: ghi sổ PX-261213-0072 / 0073 (WH2-E15-1 🔴 đóng). Danh sách lẫn [DEMO] (WH3-E15-1); công thức Củ đậu dùng ổi (KIT3-E15-1) |
| E16 | OPS-KIT | Đạt (có vấn đề) | Bắt đầu 21 mẻ Tối (hỏi lý do 15 mẻ thiếu NL), xong 21/21 lõi 75 °C, lưu mẫu. Định mức Sa tế 1 lọ / suất (KIT3-E16-1 🟠) |
| E17 | OPS-KIT / OPS-KSTORE | Một phần | Giao dư 10 kg gạo + 6 kg cơm: kho nhận 10 kg gạo, trả kho GD-261214-0045 / CK-261214-0001; 6 kg cơm đã nấu mất (KSTORE3-E17-1 🟠); 20 lần bấm "Không có dư" (KIT3-E17-2) |
| E18 | OPS-KIT | Đạt (có vấn đề) | 7/7 món, 17/17 điểm đủ, suất nguyên (KIT2-E18-1 đóng). Thông báo lặp "Chưa có định mức bao bì" (KIT3-E18-1) |
| E19 | OPS-LOG | Đạt (có vấn đề) | Chuyến theo ca (LOG2-E19-1 🔴 đóng); lập CX-261214-XE00107-02, xếp + xuất bến 2 chuyến 66 °C. Cho chở quá tải 1.531 / 1.060 suất (LOG3-E19-1, LOG3-E20-2) |
| E20 | Tài xế / OPS-POS | Một phần | Tài xế uat.ops-log giao đủ 17 điểm chuyến Sáng (1 bấm / điểm, ~1,7 s), KM12 khách trả 2 suất → tự sinh PA-261214-0029. Ca Trưa / Tối: tài xế không có tài khoản → đơn chưa "Đã giao", Đối soát trống (POS3-E20-1) |
| E21 | SAL-CS | Đạt (có vấn đề) | PA-261214-0029 Mới → Đang xử lý → Đã xử lý → Đóng. Việc của tôi xếp PA cũ / [DEMO] lên đầu (CS3-E21-1) |
| E22 | Job 22:00 – 00:15 | Đạt (có vấn đề) | Lịch Job chạy đủ (đóng lệnh 22:00, bao bì 23:30, lô hết hạn 00:15 – 17 lô, GD-261215-0001); chạy lại tay 00:21 giải phóng giữ chỗ 2 lệnh 14/12, lô hết hạn 0 (không lặp). Lệnh ngày cũ chưa xong vẫn mở (PLAN3-E22-1); bao bì 0 phiếu Nháp (chưa có định mức – KIT3-E18-1); lô kho bảo quản quá hạn không có thẻ (KSTORE3-E15-1) |
| E23 | FIN-ACC | Chưa đạt | 1.162 / 1.169 chứng từ cần xử lý (chưa có danh mục AMIS – ACC3-E23-1); bảng kê / khóa kỳ T11 kẹt 20 đơn chưa đối soát (ACC3-E23-2); không xem giá thành mẻ (ACC3-E23-3); suất ra số lẻ (PROD3-E23-1) |
| E24 | CEO | Một phần | Xem được đủ 4 tab. Tiến độ SX 99 % vs Hoàn thành KH SX 0,8 % (CEO3-E24-1); cảnh báo khay / QA / nhiệt độ phồng do [DEMO] (CEO3-E24-2); Phản ánh đúng hạn 100 % sai (CEO3-E24-3) |

## 3. Từng vai

| Vai | Tài khoản | Kết luận | Biên bản |
|---|---|---|---|
| SAL-CON | uat.sal-con | Đạt (có vấn đề) – E01 tạo khách + HĐ + gửi duyệt; số bàn 11 số bị từ chối; dán URL Phê duyệt vẫn mở (G3-QY-1) | [SAL-CON.md](SAL-CON.md) |
| CEO | uat.ceo | Đạt – E02 duyệt HĐ; E24 Bảng điều hành còn số mâu thuẫn / [DEMO] | [CEO.md](CEO.md) |
| SAL-SALES | uat.sal-sales | Một phần – E03 đăng ký suất 2 tuần; E05 sau 20:00 không xin sửa số được (SALES3-E05-1 🟠), chỉ Đơn phát sinh; chép tuần trước bỏ sót ô; dán URL Phê duyệt vẫn mở (G3-QY-1) | [SAL-SALES.md](SAL-SALES.md) |
| OPS-PLAN | uat.ops-plan | Đạt (có vấn đề) – KH 15/12 tự lập + phát hành lúc chốt, ngoại lệ thiếu NL có thẻ Mua hàng; số thiếu lệch giữa các màn (PLAN3-E06-1); tuần sau "Đã công bố" nhờ [DEMO] | [OPS-PLAN.md](OPS-PLAN.md) |
| OPS-SCM | uat.ops-scm | Đạt – E08 lập PM, E10 gửi 6 NCC một lần; dòng mua quá nhỏ; Việc của tôi chậm 6,5 s | [OPS-SCM.md](OPS-SCM.md) |
| COO | uat.coo | Đạt – E09 duyệt PM; nhãn lọc Phê duyệt tiếng Việt (COO2-E19-2 đóng); hạn duyệt theo SLA | [COO.md](COO.md) |
| OPS-WH | uat.ops-wh | Đạt – E11 nhận + sự cố thiếu, E15 ghi sổ xuất Tối; Việc của tôi 48 thẻ cũ | [OPS-WH.md](OPS-WH.md) |
| QA | uat.qa | Đạt – E14 hậu kiểm Đạt; danh sách chờ đầy [DEMO] | [QA.md](QA.md) |
| OPS-KIT | uat.ops-kit | Đạt (có vấn đề) – E16–E18 chạy thông; giao dư phải bấm từng mẻ; định mức Sa tế sai | [OPS-KIT.md](OPS-KIT.md) |
| OPS-KSTORE | uat.ops-kstore | Một phần – nhận dư NL đạt; cơm dư đã nấu mất (🟠); Việc của tôi trống | [OPS-KSTORE.md](OPS-KSTORE.md) |
| OPS-LOG | uat.ops-log | Đạt (có vấn đề) – E19 xếp / xuất bến, E20 giao đủ chuyến Sáng; cho chở quá tải; ngăn kéo không đóng khi mở trang chuyến | [OPS-LOG.md](OPS-LOG.md) |
| OPS-POS | uat.ops-pos | Một phần – Phản ánh thấy PA tự sinh; Đối soát trống (chưa có đơn Đã giao) | [OPS-POS.md](OPS-POS.md) |
| SAL-CS | uat.sal-cs | Đạt – E21 đóng phản ánh 4 bước; Việc của tôi xếp sai thứ tự | [SAL-CS.md](SAL-CS.md) |
| FIN-ACC | uat.fin-acc | Chưa đạt – chứng từ / bảng kê / khóa kỳ kẹt do thiếu danh mục AMIS và đối soát tồn | [FIN-ACC.md](FIN-ACC.md) |
| SAL-HEAD | uat.sal-head | Đạt – E05 duyệt Đơn phát sinh sau chốt có cảnh báo (bắt tích đã xem); quét màn + quyền âm đạt | [SAL-HEAD.md](SAL-HEAD.md) |
| OPS-SCM-HEAD | uat.ops-scm-head | Đạt – quét màn + quyền âm đạt; Việc của tôi 41 s khi tải đông (G3-HN-1) | [OPS-SCM-HEAD.md](OPS-SCM-HEAD.md) |
| OPS-MNT | uat.ops-mnt | Đạt – quét màn đạt; Việc của tôi 16 s (G3-HN-1) | [OPS-MNT.md](OPS-MNT.md) |
| FIN-HR | uat.fin-hr | Đạt – quét màn + quyền âm đạt; Việc của tôi 16,6 s (G3-HN-1) | [FIN-HR.md](FIN-HR.md) |
| FIN-IT | uat.fin-it | Đạt – quét 72 màn, 0 lỗi API | [FIN-IT.md](FIN-IT.md) |
| CEO-PMO | uat.ceo-pmo | Đạt – quét màn + quyền âm đạt | [CEO-PMO.md](CEO-PMO.md) |
| CEO-COO | uat.ceo-coo | Đạt – quét 54 màn; Chứng từ kế toán / Khóa kỳ 3,5–3,6 s | [CEO-COO.md](CEO-COO.md) |
| KIT-PLAN | uat.kit-plan | Đạt – quét màn + quyền âm đạt | [KIT-PLAN.md](KIT-PLAN.md) |
| WH-SCM | uat.wh-scm | Đạt – quét màn + quyền âm đạt | [WH-SCM.md](WH-SCM.md) |
| ACC-HR | uat.acc-hr | Đạt – quét màn + quyền âm đạt | [ACC-HR.md](ACC-HR.md) |

## 4. Kiểm chung G1 → G8

| Mục | Kết quả | Vấn đề |
|---|---|---|
| G1 Số khớp | Một phần | Giá vốn T12 = 175.315.000 ₫ = bảng kê; Bảng điều hành 99 % vs 0,8 % (CEO3-E24-1); Phản ánh đúng hạn 100 % vs 66 quá hạn (CEO3-E24-3) |
| G2 Thông báo / Việc của tôi | Một phần | Chuông E02 / E09 / E10 đúng; OPS-LOG có thẻ (LOG2-3.7-1 đóng); OPS-KSTORE trống (KSTORE3-E15-1); SAL-CS / OPS-WH / QA đầy thẻ cũ / [DEMO] |
| G3 Quyền | Một phần | 23 vai dán URL 248 lượt màn nhạy cảm ngoài menu: chặn hết trừ Phê duyệt của SAL-SALES / SAL-CON (G3-QY-1); QA, OPS-PLAN nay đã chặn. Quét 663 lượt mở màn: 0 bị chặn trên menu, 0 lỗi API 403 (G2-QY-2 đóng) |
| G4 Tiếng Việt / chữ kỹ thuật | Đạt | Quét 24 vai: 0 chữ kỹ thuật ở bộ lọc nhanh; responsive-audit 0 lỗi; thông báo xe "2776", "XE-00107" (LOG3-E19-1) |
| G5 Dữ liệu [DEMO] | Chưa đạt | [DEMO] lẫn ở thực đơn tuần sau, hậu kiểm QA, xuất kho, kho bảo quản, phản ánh, giá vốn, hao hụt – xem các mã DL |
| G6 Giao diện 390 / 820 / 1180 / 1440 | Đạt | responsive-audit Chuyến của tôi, Phản ánh, Đối soát, Bảng điều hành: 44 lượt, 0 lỗi; ảnh 390 mọi bước luồng |
| G7 Hiệu năng | Chưa đạt | Mua hàng nay < 3 s (G2-HN-1 đóng). Mới: GetAlerts quét AuditChange → 500 khi 24 phiên, Việc của tôi 16–41 s (G3-HN-1 🟠) |
| G8 Nhật ký / lịch sử | Đạt | Phản ánh ghi diễn biến từng bước có người + giờ; chuyến ghi giờ thực tế / nhiệt độ |

## 5. Danh sách vấn đề (40: 🔴 0 · 🟠 5 · 🟡 30 · ⚪ 5)

Sắp theo mức. Loại: NV nghiệp vụ · UX trải nghiệm · QY quyền · DL dữ liệu / số liệu · GD giao diện · TB thông báo · HN hiệu năng.

| Mã | Loại | Mức | Vấn đề | Khuyến nghị | Ảnh |
|---|---|---|---|---|---|
| G3-HN-1 | HN | 🟠 | Chuông / cảnh báo (api/Common/GetAlerts – gọi trên mọi màn) quét toàn bảng AuditChange (178.000 dòng, 351 MB, chỉ có khóa chính; lọc CreatedDate + Action QaReview/QaHold…) – một mình 0,33 s. Khi 24 vai cùng mở phiên (lượt kiểm 16:24–16:34): GetAlerts quá 30 s → 500 (3 lần, một lần treo 280 s), kéo theo GetMyPending / GetCurrent 30–57 s → Việc của tôi mở 16–41 s, Phê duyệt 47 s. Khi chỉ còn các phiên mở sẵn: MyTask/GetMine vẫn 2–3 s mỗi lần gọi, Việc của tôi OPS-SCM 6,5–6,8 s, FIN-HR 16,6 s (quét 3.Z: FIN-HR / OPS-KSTORE / OPS-MNT 16,2–16,6 s). | Thêm chỉ mục không unique AuditChange(Action, CreatedDate) (được phép theo luật 3.1-11) hoặc lưu đếm QA ở bảng nghiệp vụ; đặt cache ngắn cho GetAlerts theo vai; kiểm tải ≥ 50 phiên trước go-live. |  |
| KIT3-E16-1 | DL | 🟠 | Định mức sai đơn vị (cùng loại WH2-E15-3, món khác): Cá basa rim sa tế MON-0087-V2 (đang khóa, áp dụng) ghi "Sa tế 100 Lọ / 100 suất" = 1 lọ sa tế mỗi suất → mẻ ca Tối 1.436 suất cần 1.436 lọ (cả ca ~4.300 lọ). Các dòng khác của công thức đúng cỡ (Cá basa 8,5 kg, hành 0,1 kg / 100 suất). Số này đi thẳng vào kế hoạch mua, giữ chỗ / xuất kho và giá vốn món. | Sửa định mức Sa tế (vd 0,5 kg hoặc 1 lọ / 100 suất), duyệt bản mới; mở rộng cảnh báo định lượng (đã có cho Nem rán) cho đơn vị Lọ / Chai / Gói: > 0,2 đơn vị / suất thì hỏi lại. | [e16-hop-bat-dau-1366](img/flow/095-ops-kit-e16-hop-bat-dau-1366.png) |
| KSTORE3-E17-1 | NV | 🟠 | Thành phẩm dư bị mất: bếp khai mẻ ME-261214-TOI-05 Cơm trắng "Thành phẩm dư 6 kg cơm" + trả 10 kg gạo nguyên bao, thông báo "Đã giao dư … 2 mặt hàng". Hộp "Cân và nhận dư" của kho bảo quản chỉ có dòng Gạo Nhật 10 kg – không có dòng cơm đã nấu. Nguyên nhân (đọc mã, chỉ đọc): KitchenStoreService chỉ dựng dòng "thành phẩm đã nấu" khi nguyên liệu chính là hàng sơ chế (Prepped / RequiresPrep); Gạo Nhật là hàng thô → dòng khai bị bỏ qua (không khớp dòng nào). Bếp vẫn được nhập ô Thành phẩm dư cho mọi món có phiếu xuất → số dư biến mất, không ai được báo (KSTORE2-E17-1 mới sửa trường hợp tắt Leftover). | Dựng dòng thành phẩm cho mọi nguyên liệu chính có khai báo (hoặc theo món, không theo loại nguyên liệu); hoặc giao diện bếp chỉ hiện ô Thành phẩm dư khi kho bảo quản nhận được món đó. | [e17-giao-du-dien-1366](img/flow/108-ops-kit-e17-giao-du-dien-1366.png), [e17-can-nhan-1366](img/flow/119-ops-kstore-e17-can-nhan-1366.png) |
| PLAN3-E06-1 | NV | 🟠 | Ba nơi báo ba số thiếu nguyên liệu khác nhau cho ngày 15/12: Kế hoạch sản xuất "20 nguyên liệu chưa giữ đủ", Việc của tôi OPS-SCM "thiếu 7 nguyên liệu sau giờ chốt", job IngredientsTonight 21:00 "0 dòng nhu cầu, thiếu 0". IngredientsTonight đọc bảng MaterialRequirement, mà từ khi kế hoạch tự phát hành lúc chốt (KS-261214/15/16) Mrp luôn "Skipped" nên bảng này rỗng → khi có người liên kết bot, tin 21:00 cho kho sẽ ghi "Cần 0 nguyên liệu · ✅ Đủ nguyên liệu (theo MRP)" – sai, kho không chuẩn bị. Thêm: số lẻ phi lý "Nem rán 199,46 Cái". | IngredientsTonight dùng cùng nguồn tính thiếu với thẻ Mua hàng / màn Kế hoạch (nhu cầu từ lệnh đã ra − tồn giữ), hoặc Mrp vẫn ghi MaterialRequirement khi kế hoạch đã phát hành; thống nhất định nghĩa "thiếu" giữa 3 nơi; làm tròn số lượng theo đơn vị đếm (Cái). | [289-ops-plan-e07-toi-ke-hoach-sx-15-1366](img/flow/289-ops-plan-e07-toi-ke-hoach-sx-15-1366.png), [295-ops-scm-e07-toi-viec-cua-toi--1366](img/flow/295-ops-scm-e07-toi-viec-cua-toi--1366.png) |
| SALES3-E05-1 | NV | 🟠 | Sau giờ chốt 20:00 không xin sửa số đơn được: LockOrders chốt đơn rồi kế hoạch tự phát hành → đơn sang "Đang sản xuất" sau 1 giây (DH-261214-0021: 20:00:28 Đã chốt → 20:00:29 Đang sản xuất; cả 23 đơn 15/12). Máy chủ chỉ cho "Yêu cầu sửa sau chốt" khi đơn Nháp / Đã gửi / Đã xác nhận / Đã chốt (OrderService.AfterCutoffChangeStatuses) → màn Đơn hàng theo ngày không có nút Đổi số dòng nào, trang chi tiết không có nút "Yêu cầu sửa sau chốt", trong khi đầu màn và nhãn đơn vẫn ghi "sửa phải xin duyệt đến 23:59". Khách báo GIẢM suất sau 20:00 không có đường nào (Đơn phát sinh chỉ thêm suất). Luật D-165 e (sửa qua duyệt tới 23:59) không dùng được. | Cho "Yêu cầu sửa sau chốt" cả với đơn Đang sản xuất khi còn trong hạn 23:59 (duyệt xong sinh lệnh bổ sung / giảm như Đơn phát sinh đang làm), hoặc chỉ chuyển Đang sản xuất khi bếp bắt đầu nấu. Kiểm thêm vào hồi quy E05. | [276-sal-sales-e05-sal-sales-don-ngay-15-sau-chot-1366](img/flow/276-sal-sales-e05-sal-sales-don-ngay-15-sau-chot-1366.png), [279-sal-sales-e05-chi-tiet-don-0021-sau-chot-1366](img/flow/279-sal-sales-e05-chi-tiet-don-0021-sau-chot-1366.png) |
| ACC3-E23-1 | NV | 🟡 | ACC2-E23-3 vẫn còn và tăng: Chứng từ kế toán T12 có 1.162 / 1.169 dòng "Cần xử lý" (trước 720 / 1.054) – "Chưa nhận danh mục AMIS – mọi chứng từ báo Lỗi tới khi nhập danh mục ở Khớp mã AMIS". | Nạp danh mục AMIS thật (chờ tài liệu AMIS – đang chặn ở anh). | [e23-acc-voucher](img/flow/184-fin-acc-e23-acc-voucher-1366.png) |
| ACC3-E23-2 | NV | 🟡 | Bảng kê thanh toán / Khóa kỳ T11: 20 đơn T11 (11 khách) chưa chốt đối soát → 0 / 11 khách sẵn sàng; khóa kỳ T11 quá hạn 10/12 (còn 4/5 điều kiện, 20 kho chưa kiểm kê). Không có nhắc tới người phụ trách đối soát trên Việc của tôi FIN-ACC (chỉ 1 thẻ tồn tối thiểu). | Thẻ Việc của tôi cho Kế toán: "Kỳ T11 quá hạn khóa – còn N việc"; nhắc SAL-CS/OPS-POS chốt đối soát tồn. | [e23-crm-billing](img/flow/185-fin-acc-e23-crm-billing-1366.png), [e23-acc-period](img/flow/187-fin-acc-e23-acc-period-1366.png), [e23-acc-hr-my](img/flow/182-sal-cs-e23-acc-hr-my-1366.png) |
| ACC3-E23-3 | TB | 🟡 | ACC2-E23-1 vẫn còn: FIN-ACC mở "Bếp hôm nay" báo "Tài khoản chưa được cấp quyền" → không xem giá thành từng mẻ; Sổ sản xuất không có cột giá thành. | Cấp xem Bếp hôm nay cho Kế toán hoặc thêm cột giá thành ở Sổ sản xuất. | [e23-prod-batch](img/flow/189-fin-acc-e23-prod-batch-1366.png), [e23-prod-book](img/flow/188-fin-acc-e23-prod-book-1366.png) |
| CEO3-E24-1 | NV | 🟡 | CEO2-E24-1 vẫn còn: cùng ngày 14/12 ô "Tiến độ sản xuất 99%" (Sáng/Trưa/Tối 100%) nhưng "Hoàn thành kế hoạch sản xuất 0,8% / 0,82%" (mục tiêu ≥ 98%) – 2 số mâu thuẫn, không ghi cách tính của chỉ số 0,8%. | Thống nhất cách tính hoặc ghi rõ công thức; kiểm lại chỉ số Hoàn thành KH SX. | [e24-dash-exec](img/flow/190-ceo-e24-dash-exec-1366.png), [e24-tab-chỉ-số-kinh-doanh](img/flow/196-ceo-e24-tab-chỉ-số-kinh-doanh-1366.png) |
| CEO3-E24-2 | DL | 🟡 | CEO2-E24-2 vẫn còn: "Khay sạch thiếu cho ngày mai – Khay inox thiếu 14.082" (≈ toàn bộ số suất 15/12), "Chờ QA hậu kiểm 419 (322 quá hạn)", "Nhiệt độ ngoài ngưỡng 86 lần / 48 giờ", "46 lô sắp hết hạn" – phần lớn do [DEMO], cảnh báo mất ý nghĩa với CEO. | Dọn [DEMO] khỏi DB dùng UAT/production; kiểm lại công thức khay sạch (tồn khay sạch đầu ngày). | [e24-dash-exec](img/flow/190-ceo-e24-dash-exec-1366.png) |
| CEO3-E24-3 | NV | 🟡 | Chỉ số "Phản ánh xử lý đúng hạn – Đạt 100%" trong khi danh sách Phản ánh có 66 phản ánh "Quá hạn" và Việc của tôi SAL-CS có PA-261128-0023 quá hạn từ 29/11. | Tính chỉ số theo mọi phản ánh đến hạn trong kỳ (kể cả chưa đóng), không chỉ phản ánh đã đóng. | [e24-tab-chỉ-số-kinh-doanh](img/flow/196-ceo-e24-tab-chỉ-số-kinh-doanh-1366.png), [e21-phan-anh-pos](img/flow/169-ops-pos-e21-phan-anh-pos-1366.png) |
| COO3-E09-1 | TB | 🟡 | Phê duyệt (COO): phiếu mua PM-261214-0041 giao NGÀY MAI 15/12 (hạn gửi NCC 20:00 hôm nay) đứng CUỐI danh sách với nhãn "Còn 48 giờ", sau 3 phiếu cũ giao 12/12 – 21/12; thẻ Việc của tôi "Duyệt 4 Phiếu mua" chỉ kể các phiếu cũ ("giao 12/12, 17/12, 14/12…") – không nêu phiếu cần duyệt trước 20:00. Hạn duyệt tính theo SLA 48 giờ, không theo ngày giao hàng. | Hạn duyệt phiếu mua = min(SLA, giờ gửi NCC của ngày giao sớm nhất); xếp và ghi "cần duyệt trước 20:00 – giao 15/12". | [050-coo-e09-thu-tu-hop-duyet-1366](img/flow/050-coo-e09-thu-tu-hop-duyet-1366.png) |
| CS3-E21-1 | TB | 🟡 | CS2-E21-1 vẫn còn: Việc của tôi SAL-CS 7 thẻ – đầu là PA-261128-0023 (quá hạn từ 29/11), "Còn 80 phản ánh mới chưa ai nhận" toàn [DEMO]; 5 thẻ "Phản ánh mới" đều [DEMO] (GH-2806xx). Phản ánh thật PA-261214-0029 sinh lúc 16:10 không lên Việc của tôi trước khi em mở từ danh sách. | Xếp thẻ phản ánh mới nhất / hạn gần nhất lên đầu; ẩn dữ liệu [DEMO] khỏi Việc của tôi. | [e21-cs-hr-my](img/flow/180-sal-cs-e21-cs-hr-my-1366.png) |
| KIT3-E15-1 | DL | 🟡 | Công thức sai nguyên liệu: món "Củ đậu" (MON-0546-V2, đang khóa) chỉ có 1 nguyên liệu "ổi" 10 kg / 100 suất; món "Ổi" (MON-0550-V2) có cả "ổi" 10 và "Quýt" 10. Ca Tối 14/12 Kho xuất 478,56 kg ổi cho 3 mẻ Củ đậu (PX-261213-0073) – sai hàng thật, giá vốn và mua hàng theo công thức này đều sai. | Bếp trưởng rà công thức món tráng miệng / rau quả (Củ đậu → củ đậu; Ổi bỏ Quýt), duyệt bản mới; thêm cảnh báo khi tên món và tên nguyên liệu chính khác nhau hẳn. | [e15-ca-toi-1366](img/flow/088-ops-wh-e15-ca-toi-1366.png) |
| KIT3-E17-1 | NV | 🟡 | Giao dư: mẻ nấu khi thiếu nguyên liệu (chưa có phiếu xuất đã ghi sổ) – 15 / 21 mẻ ca Tối 14/12, vd ME-261214-TOI-02 Bò kho củ cải – hộp Giao dư chỉ có "Mẻ chưa có phiếu xuất đã ghi sổ – không có nguyên liệu để trả dư" + "Không có dư"; KHÔNG có ô "Thành phẩm dư (món đã nấu)" dù đã bật nhận thành phẩm dư. Món nấu thừa của các mẻ này không giao được cho kho bảo quản → mất số dư (đúng chỗ KSTORE2-E17-1 đã sửa cho trường hợp tắt). | Ô Thành phẩm dư không phụ thuộc phiếu xuất (quy đổi theo số suất / kg thành phẩm); chỉ phần "Trả dư nguyên liệu" mới cần phiếu xuất. | [e17-hop-giao-du-1366](img/flow/104-ops-kit-e17-hop-giao-du-1366.png) |
| KIT3-E17-2 | UX | 🟡 | Bếp hôm nay › tab Giao dư: hết ca Tối có 21 mẻ "Chưa giao dư", 20 mẻ không có dư phải bấm "Không có dư" từng mẻ (20 lượt bấm, mỗi lượt màn tải lại "Đang tải…" ~1–2 giây); không có chọn nhiều / "Cả ca không có dư (trừ mẻ đã giao)". Trái chuẩn giảm thao tác (CLAUDE §4.5 mục 6). | Nút "Ca Tối: các mẻ còn lại không có dư" + ô chọn nhiều; hoặc tự coi là không có dư khi hết giờ ca + n giờ mà bếp chưa giao. | [e17-khong-du-ca-toi-1366](img/flow/111-ops-kit-e17-khong-du-ca-toi-1366.png) |
| KIT3-E18-1 | NV | 🟡 | Mỗi lần "Xong món này" (7 lần ca Tối) thông báo lặp: "Chưa có định mức bao bì đã duyệt cho suất trưa – chưa lập phiếu xuất bao bì · … suất sáng … · … suất tối …" → không có phiếu xuất hộp / khay / túi cho cả ca, Kho không trừ tồn bao bì; câu báo nhắc cả suất sáng / trưa khi đang đóng gói ca Tối. Không có thẻ việc cho người duyệt định mức bao bì. | Duyệt định mức bao bì (Đóng gói & Giao hàng › Định mức bao bì) trước go-live; câu báo chỉ nêu loại suất của ca, 1 lần / ca, kèm thẻ việc cho OPS-PLAN. | [126-ops-kit-e18-chia-xong-toi-1440](img/flow/126-ops-kit-e18-chia-xong-toi-1440.png) |
| KSTORE3-E15-1 | TB | 🟡 | KSTORE2-E15-1 vẫn còn trên giao diện: Việc của tôi của uat.ops-kstore (16:00 14/12) KHÔNG có thẻ nào – chỉ "CỦA RIÊNG TÔI" – trong khi Việc kho hôm nay có "Nhận dư & hạn giữ 42" (35 chờ nhận, 7 sắp hết hạn giữ) và bếp vừa giao dư mẻ ME-261214-TOI-05. (UF2-Y ghi "API có thẻ" – trên màn thật không hiện.) | Kiểm lại điều kiện hiện thẻ Kho bảo quản trên Việc của tôi (vai Nhân viên kho bảo quản, kho phụ trách); tối thiểu 1 thẻ "Nhận dư ca … n mẻ" + "n lô sắp hết hạn giữ". | [e17-kstore-viec-cua-toi-1366](img/flow/113-ops-kstore-e17-kstore-viec-cua-toi-1366.png) |
| KSTORE3-E17-2 | DL | 🟡 | KSTORE2-E17-2 vẫn còn: ô chọn kho ở tab Nhận dư & hạn giữ có 55 kho và CẢ 55 đều là "[DEMO] Kho bếp DEMO…" (mặc định chọn kho DEMO đầu tiên); danh sách chờ nhận lẫn 30+ mẻ [DEMO] ME-2807xx của năm 2028. Kho bảo quản thật không có trong ô chọn. | Như cũ: DB UAT không chạy full-flow / ẩn kho [DEMO]; kiểm kho bảo quản thật đã khai (loại kho bếp) chưa. | [e17-tab-nhan-du-1366](img/flow/117-ops-kstore-e17-tab-nhan-du-1366.png) |
| LOG3-E19-1 | NV | 🟡 | Lập chuyến ca Tối: hộp Lập chuyến tích sẵn cả 15 điểm chưa gán (2.776 suất) cho xe 1.060 suất, không hiện tổng suất đã chọn so với sức chở; bấm Lập chuyến vẫn tạo CX-261214-XE00107-02 và chỉ báo trong thông báo nổi "Tổng 2776 suất vượt tải xe XE-00107 (1060 suất)" (số không phân tách nghìn, gọi xe bằng mã nội bộ XE-00107 thay vì biển số 30B-09031). | Hiện "Đã chọn x / sức chở y suất" ngay trong hộp, tô đỏ khi vượt và hỏi xác nhận (hoặc gợi ý tách chuyến); câu báo dùng biển số + số kiểu Việt Nam. | [e19-lap-chuyen-ca-15-diem-1366](img/flow/134-ops-log-e19-lap-chuyen-ca-15-diem-1366.png) |
| LOG3-E20-1 | UX | 🟡 | Giao hàng hôm nay → Chi tiết chuyến (ngăn kéo) → "Mở trang chuyến": trang chuyến mở nhưng ngăn kéo vẫn phủ lên, che tab và nút; phải tự đóng (X). | Đóng ngăn kéo khi điều hướng (đổi route). | [e20-trang-chuyen](img/flow/150-ops-log-e20-trang-chuyen-1366.png) |
| LOG3-E20-2 | NV | 🟡 | Chuyến CX-261214-XE00108-01 (xe 1.060 suất) chở 1.531 suất – Tải xe 144%; trang chuyến chỉ hiện số %, không cảnh báo màu/không chặn khi xếp xe (cùng gốc LOG3-E19-1). | Cảnh báo quá tải khi tạo/xếp chuyến; tô đỏ chỉ số Tải xe > 100%. | [e20-trang-chuyen](img/flow/150-ops-log-e20-trang-chuyen-1366.png) |
| PLAN3-E07-1 | DL | 🟡 | Thực đơn tuần 21–27/12 hiện "Đã công bố", "133 cần xử lý", "FC TB 171,8 %" nhưng thực chất chỉ có 5 thực đơn [DEMO] một ngày (NU-261221-003 … NU-261225-003, 2 dòng / ngày, do full-flow tạo 09–10/12). Thực đơn chung thật của tuần 21/12 chưa lập; vì cờ "Đã công bố" nên OPS-PLAN không có thẻ nhắc lập / công bố, còn Kinh doanh gửi khách số tuần kèm món [DEMO] (SALES3-E03-2). | Thực đơn [DEMO] không tính là thực đơn chung của tuần thật (hoặc dọn); nhắc OPS-PLAN khi tuần sau chưa có thực đơn chung của người thật. | [036-ops-plan-e07-tuan-21-demo-1366](img/flow/036-ops-plan-e07-tuan-21-demo-1366.png) |
| PLAN3-E22-1 | NV | 🟡 | Lệnh sản xuất của ngày đã qua mà chưa xong vẫn mở mãi: sau job đóng lệnh 22:00 (14/12) và chạy lại 00:21 (15/12), ngày 13/12 còn 14 lệnh "Đã phát hành" + 2 "Đang làm", ngày 14/12 còn 2 "Đã phát hành". Job chỉ đóng lệnh "Hoàn thành" và giải phóng giữ chỗ nguyên liệu (đúng FIX-E2E-1.2), không hủy / không nhắc ai xử lý lệnh bỏ dở → kế hoạch ngày cũ không bao giờ hoàn tất, số "lệnh chưa xong" và tiến độ sản xuất bị kéo sai (liên quan CEO3-E24-1). | Cuối ngày: lệnh ngày đã qua chưa bắt đầu → tự chuyển "Đã hủy" (lý do "không sản xuất"), lệnh đang làm → thẻ Việc của tôi Bếp trưởng / Kế hoạch "n lệnh ngày cũ chưa kết thúc – kết thúc hoặc hủy" (làm hàng loạt). |  |
| POS3-E20-1 | DL | 🟡 | Đối soát suất kỳ 08–14/12 trống: 0 đơn "Đã giao" (93 đơn ngày 08–13/12 còn "Đã khóa", 24 đơn 14/12 "Đang sản xuất"). Chuyến Trưa/Tối 14/12 gán tài xế không có tài khoản (Cao Đình Nghĩa, Nguyễn Văn Đức, Chu Văn Lợi) nên không ai ghi bàn giao → đối soát, bảng kê E23 không có dữ liệu thật. Đơn quá ngày không được nhắc. | Tạo tài khoản uat.tai-xe cho các tài xế; nhắc điều phối các đơn quá ngày chưa giao xong (hoặc cho điều phối ghi bàn giao thay tài xế có lý do). | [e20-doi-soat-pos-sau](img/flow/167-ops-pos-e20-doi-soat-pos-sau-1366.png) |
| PROD3-E23-1 | HT | 🟡 | Sổ sản xuất: "Suất ra" có số lẻ – ME-261214-SANG6H-04/05/06/07 = 1.630,7 suất, SANG6H-09 = 1.630,4 suất (suất phải là số nguyên). | Làm tròn / nhập suất ra số nguyên; số lẻ chỉ cho kg. | [e23-prod-book](img/flow/188-fin-acc-e23-prod-book-1366.png) |
| QA3-E14-1 | DL | 🟡 | QA2-E14-2 vẫn còn: Hậu kiểm QA 395–396 dòng chờ, 322 quá hạn – phần lớn [DEMO] do full-flow trên DB dev; QA phải dùng ô tìm mới thấy lô thật (Quýt PN-261214-0042). Chuông QA: "65 phản ánh đã quá hạn SLA". | Dọn [DEMO] trước go-live; lọc mặc định "hôm nay / lô thật". | [e14-hau-kiem](img/flow/081-qa-e14-hau-kiem-1366.png) |
| SALCON3-E01-1 | NV | 🟡 | Form khách hàng Doanh nghiệp: ô "Điện thoại" (công ty) không nhận số máy bàn 11 số (024 3888 8888 – mã vùng Hà Nội 024 + 8 số), báo "Số điện thoại: 0 + 9 số hoặc +84 + 9 số". Khách doanh nghiệp thường có số tổng đài / máy bàn. | Ô điện thoại công ty cho phép số máy bàn 02x + 8 số (10–11 số); giữ luật 10 số cho SĐT di động người liên hệ. | [003-sal-con-e01-sdt-ban-bi-chan-1366](img/flow/003-sal-con-e01-sdt-ban-bi-chan-1366.png) |
| SALES3-E03-1 | NV | 🟡 | Đăng ký suất tuần › điểm [UAT-E2E] Thử Luồng 3 – Nhà ăn A, tuần 21–27/12 › "Chép số tuần trước": tuần 14/12 có 1.065 suất (Trưa T3–T7 + CN, Tối T3–T7) nhưng chỉ điền 4 ô (Trưa T3–T6 = 485 suất), báo "điền 4 ô trống". Bỏ sót không báo: Trưa T7 120, CN 60 và cả 5 ô Tối 80 (ô "Không theo lựa chọn – Chưa có thực đơn" vẫn nhập được). Người dùng dễ tưởng đã chép đủ → thiếu 580 suất. | Chép cả ô chưa có thực đơn vào dòng "Không theo lựa chọn"; nếu bỏ qua thì nêu rõ "bỏ qua n ô (x suất) vì chưa có thực đơn". | [025-sal-sales-e03-chep-thieu-o-1366](img/flow/025-sal-sales-e03-chep-thieu-o-1366.png) |
| SALES3-E03-2 | DL | 🟡 | Tuần 21–27/12 dòng Trưa "Lựa chọn 1" hiện món của thực đơn [DEMO] ("[DEMO] Bò kho DEMOS4W9BOKHO · [DEMO] Cơm trắng…", nhiều bộ DEMO khác nhau mỗi ngày) – thực đơn chung tuần 21/12 chưa công bố nên thực đơn thử do full-flow tạo trên DB dev lọt vào màn Kinh doanh. Tối và T7 / CN: "Chưa có thực đơn". | DB UAT không chạy full-flow / thực đơn [DEMO] chỉ gắn khách [DEMO]; dọn trước go-live (GAP_PROD_PREP). | [025-sal-sales-e03-chep-thieu-o-1366](img/flow/025-sal-sales-e03-chep-thieu-o-1366.png) |
| SALES3-E03-3 | UX | 🟡 | Đăng ký suất tuần › điểm giao: sau "Chép số tuần trước" (4 ô Trưa T3–T6 = 485 suất, chưa lưu – màn bảo "bấm Lưu nháp các ô đã điền"), gõ tiếp ô khác rồi rời ô (tự lưu Nháp) → màn vẽ lại theo số máy chủ, 4 ô đã chép trở về trống, không cảnh báo. Kết quả: Trưa T3–T6 = 0, chỉ còn Tối 80 – mất 485 suất mà không hay. | Khi tự lưu một ô thì lưu luôn các ô đã chép chưa lưu (hoặc giữ chúng khi vẽ lại); hoặc chép xong lưu Nháp ngay. | [027-sal-sales-e03-mat-so-chep-1366](img/flow/027-sal-sales-e03-mat-so-chep-1366.png) |
| SALES3-E04-1 | DL | 🟡 | OrderMissingAtCutoff 15/12: "17 điểm chưa có số lúc chốt – 0 tin" – cả 17 điểm là khách [DEMO] Khách toàn luồng (dữ liệu thử, hợp đồng còn hiệu lực) làm nhiễu cảnh báo thiếu số; 0 tin vì không ai liên kết bot (như SALES-E05-3 của UAT-FULL). | Dọn / ngừng hợp đồng khách [DEMO] trước UAT người dùng thật; liên kết bot cho TP KD khi thử thật. |  |
| SCM3-E10-1 | NV | 🟡 | Đơn bổ sung gửi NCC có dòng lẻ vài trăm gam: "Ớt sừng 0,16 kg × 35.000 = 5.600 đ", "Hành tàu bóc 0,13 kg = 2.600 đ", "Gừng 0,23 kg", "Củ sả 0,24 kg = 1.920 đ" (PO-261214-0054 / 0055). Phiếu mua lấy đúng phần thiếu tính toán, không có số lượng đặt tối thiểu / bước làm tròn theo NCC – NCC rau không giao 130 g; người mua phải tự sửa từng dòng. | Làm tròn lên theo bước đặt / số lượng tối thiểu của NCC – nguyên liệu (hoặc mặc định 0,5 / 1 kg cho rau gia vị); dòng dưới ngưỡng gộp vào lần đặt sau / lấy từ tồn. |  |
| WH3-E11-1 | TB | 🟡 | Việc của tôi OPS-WH 14/12 chiều có 48 việc, 47 thẻ Kho phần lớn là "Xuất kho <ca> (13/12) – n phiếu chờ soạn" của các kế hoạch cũ / đã qua (KS-261213-2, KS-261214, KS-261216) và kế hoạch [DEMO] năm 2028 (KS-280610 … KS-280616 – do full-flow tạo) nhưng gắn nhãn "(13/12)". Việc thật hôm nay (nhận 2 NCC, xuất ca Tối 14/12) bị chìm. | Thẻ "Xuất kho" chỉ lấy ca của hôm nay / ngày mai, gộp theo ca; phiếu của kế hoạch đã qua ngày → một thẻ "n phiếu xuất quá ngày chưa soạn – hủy / ghi sổ"; bỏ kế hoạch [DEMO] khỏi thẻ. | [e11-wh-viec-cua-toi-1366](img/flow/064-ops-wh-e11-wh-viec-cua-toi-1366.png) |
| WH3-E15-1 | DL | 🟡 | WH2-E15-2 còn một phần: ghi sổ xuất ca Tối đạt, nhưng danh sách Xuất cho bếp (bổ sung) và ca Trưa vẫn lẫn dòng [DEMO] KX… / mẻ ME-2807xx (kế hoạch 2028). | Dọn [DEMO]; lọc theo ngày kế hoạch. | [e15-xuat-cho-bep](img/flow/086-ops-wh-e15-xuat-cho-bep-1366.png) |
| ACC3-E23-4 | DL | ⚪ | ACC2-E23-4 vẫn còn: Giá vốn & lãi gộp T12 – NL / doanh thu 178,2 %, lãi sau NL −137,14 tr do 5 HĐ [DEMO] (990 suất, giá bán 35.283 ₫, NL 63.030 ₫/suất). | Dọn [DEMO]. | [e24-tab-giá-vốn-lãi-gộp](img/flow/194-ceo-e24-tab-giá-vốn-lãi-gộp-1366.png) |
| CEO3-E24-4 | DL | ⚪ | Hao hụt & nhà cung cấp: bảng "So NCC theo giá thực sau sơ chế" toàn dòng [DEMO] Rau cải / [DEMO] NCC toàn luồng – không thấy NCC thật. | Dọn [DEMO]. | [e24-dash-waste](img/flow/192-ceo-e24-dash-waste-1366.png) |
| COO3-E09-2 | NV | ⚪ | Phiếu mua PM-261210-0012 (giao 12/12) và PM-261212-0022 (có phần giao 14/12) vẫn "Chờ duyệt" dù ngày giao đã qua (quá hạn 41 giờ) – còn nằm trong hộp duyệt / thẻ COO, làm loãng việc thật. | Phần phiếu mua có ngày giao đã qua chưa duyệt → tự hết hiệu lực (hoặc nhắc người lập hủy / dời ngày). | [050-coo-e09-thu-tu-hop-duyet-1366](img/flow/050-coo-e09-thu-tu-hop-duyet-1366.png) |
| G3-QY-1 | QY | ⚪ | G2-QY-3 còn một phần: SAL-SALES và SAL-CON không có "Phê duyệt" trên menu nhưng dán URL wf-inbox vẫn mở trang (không báo chặn). QA và OPS-PLAN nay đã bị chặn. | Chặn wf-inbox theo quyền menu như các màn khác (hoặc hiện "không có quyền"). |  |
| SCM3-E10-2 | UX | ⚪ | SCM2-E10-2 còn: Việc của tôi Mua hàng ngày 14/12 có 9 thẻ "Gọi <NCC> xác nhận đơn giao 15/12" riêng từng PO (và trước khi gửi: 6 thẻ "Gửi NCC" riêng) – trong khi màn Gửi NCC đã gộp theo ngày. | Gộp theo ngày giao: "Gọi 9 NCC xác nhận – giao 15/12" + mở tab Gửi NCC. |  |

## 6. Đối chiếu 28 mã còn mở của UAT-FULL-2

**Đã đóng:** 11 · **Đóng một phần:** 3 · **Còn:** 12 · **Không áp dụng:** 1 · **Chưa kiểm lại:** 1

| Mã cũ | Mức | Trạng thái 14/12 (UAT-FULL-3) | Bằng chứng / mã mới |
|---|---|---|---|
| WH2-E15-1 | 🔴 | **Đã đóng** | E15: ghi sổ PX-261213-0072 / 0073 ca Tối đạt |
| LOG2-E19-1 | 🔴 | **Đã đóng** | E19: chuyến theo ca (CX-261214-XE00107-02, XE00108-01), không còn chuyến cũ cả ngày |
| WH2-E15-3 | 🟠 | **Đã đóng** (Thạch) · cùng dạng còn ở Sa tế | MON-0553-V2 Thạch 100 / 100 suất; Sa tế 100 lọ / 100 suất → KIT3-E16-1 |
| QA2-E14-1 | 🟠 | Chưa kiểm lại | Lượt này không chạy tách lỗi sơ chế (E12–E13) |
| SCM2-E08-1 | 🟡 | **Đã đóng** | Thẻ "Ngày mai còn thiếu 13 nguyên liệu" số kiểu VN |
| SCM2-E10-1 | 🟡 | **Đã đóng** | PO-261214-0050…0055 tiền tròn đồng; mới: dòng 0,13–0,24 kg → SCM3-E10-1 |
| WH2-E11-1 | 🟡 | **Đã đóng** | 1 lần bấm Lưu → hộp hỏi phần thiếu |
| WH2-E11-2 | 🟡 | **Đã đóng** | Quýt thiếu 0,66 kg → sự cố NCC "Giao thiếu" tự lập |
| KIT2-E18-1 | 🟡 | **Đã đóng** | Chia suất số nguyên, 17/17 điểm |
| COO2-E19-2 | 🟡 | **Đã đóng** | Phê duyệt "Đang lọc: Xếp xe chưa đủ hàng", "Hợp đồng" |
| LOG2-3.7-1 | 🟡 | **Đã đóng** | Việc của tôi OPS-LOG có thẻ "48 đơn giao hôm nay chưa xếp chuyến", "Chuyến … đủ hàng – xếp lên xe" |
| G2-HN-1 | 🟡 | **Đã đóng** | Mua hàng mở < 3 s ở mọi vai; vấn đề hiệu năng mới → G3-HN-1 |
| G2-QY-2 | 🟡 | **Đã đóng** | Quét 663 lượt: 0 lỗi API (Sổ ATTP của OPS-LOG / OPS-WH không còn 403) |
| WH2-E15-2 | 🟡 | Đóng một phần | Ghi sổ đạt; danh sách còn lẫn [DEMO] → WH3-E15-1 |
| CS2-E21-1 | 🟡 | Còn | CS3-E21-1 |
| G2-QY-3 | ⚪ | Đóng một phần | QA, OPS-PLAN đã chặn; SAL-SALES, SAL-CON còn → G3-QY-1 |
| QA2-E14-2 | 🟡 | Còn | QA3-E14-1 |
| KSTORE2-E15-1 | 🟡 | Còn | KSTORE3-E15-1 |
| KSTORE2-E17-1 | 🟡 | Còn (dạng khác, nặng hơn) | KSTORE3-E17-1 🟠 – cơm đã nấu khai dư không tới kho |
| KSTORE2-E17-2 | 🟡 | Còn | KSTORE3-E17-2 |
| KSTORE2-E17-3 | 🟡 | Còn | Job 00:15 15/12 coi HSD 14/12 dùng được hết ngày (17 lô → Hết hạn); kho bảo quản vẫn tính quá hạn giữ từ giờ ghi trên lô – chưa sửa |
| SCM2-E10-2 | ⚪ | Còn | SCM3-E10-2 |
| ACC2-E23-1 | 🟡 | Còn | ACC3-E23-3 |
| ACC2-E23-3 | 🟡 | Còn (tăng 720 → 1.162 dòng) | ACC3-E23-1 |
| ACC2-E23-4 | ⚪ | Còn | ACC3-E23-4 |
| CEO2-E24-1 | 🟡 | Còn | CEO3-E24-1 (nay 99 % vs 0,8 %) |
| CEO2-E24-2 | 🟡 | Còn | CEO3-E24-2 |
| RET2-3.13-1 | ⚪ | Không áp dụng | Bán lẻ vẫn tạm tắt (GOLIVE-1) – probe SAL-SALES / SAL-CS bị chặn đúng |

## 7. Chưa làm / còn rủi ro

- E04–E07 chạy lượt tối 20:04–21:10, E22 lượt đêm 00:21 15/12. Chưa kiểm khách GIẢM suất sau chốt (không có đường – SALES3-E05-1).
- **E20 / E23 chưa kiểm trọn:** chưa có đơn nào "Đã giao" (cần giao đủ mọi ca) → Đối soát, Bảng kê, Chứng từ doanh thu chưa có dữ liệu thật của lượt này. Cần tài khoản tài xế `uat.*` hoặc cách cho điều phối ghi bàn giao thay.
- **E12–E13 (sơ chế, tách lỗi)** không chạy → QA2-E14-1 chưa kiểm lại.
- Dữ liệu [DEMO] của full-flow nằm chung DB dev làm sai nhiều số / thẻ (G5) – nên dọn trước UAT với người dùng thật.
- Chưa kiểm trên SQL Server 2022 thật (máy chưa có Docker).
