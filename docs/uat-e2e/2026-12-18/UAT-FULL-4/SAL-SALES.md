# UAT-FULL-4 – SAL-SALES (uat.sal-sales) – 18/12/2026

**Kết luận vai:** Một phần – nhận việc 5 vai cũ: E01, E02 (nhận tin), E03, E08, E10, E21 chạy được; chép tuần trước không chép (SALES4-E03-1); giá Nem rán sai (SCM4-E08-1); định mức Bún tươi (KIT4-E08-1); dán URL Phê duyệt nay bị chặn (G3-QY-1 đóng).

**Nhận thêm việc của vai cũ (D-202):** SAL-CON (hợp đồng / đơn), OPS-PLAN (kế hoạch, thực đơn), OPS-SCM (mua hàng), SAL-CS (phản ánh), đối soát suất ăn

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **30** mục / mong đợi 30 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Bảng điều hành · Hao hụt & nhà cung cấp · Khách hàng · Hợp đồng · Đăng ký suất tuần · Đơn hàng theo ngày · Đối soát suất ăn · Phản ánh khách hàng · Thực đơn tuần · Món ăn · Kế hoạch & phiếu mua · Đơn mua hàng · Nhà cung cấp · Nguyên liệu · Bếp hôm nay · Kế hoạch sản xuất · Sổ sản xuất · Bảng kê thanh toán · Việc kho hôm nay · Tình trạng kho · Chứng từ kho · Ghi ATTP hôm nay · Hậu kiểm QA · Sự cố nhà cung cấp · Sổ ATTP · Giao hàng hôm nay · Sổ giao hàng · Danh mục · Kho tri thức
- Trang đầu: [085-sal-sales-trang-dau-1366.png](img/flow/085-sal-sales-trang-dau-1366.png), [085-sal-sales-trang-dau-390.png](img/flow/085-sal-sales-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/wf-inbox` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/acc-voucher` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |

## Các bước luồng đã chạy

| # | Bước | Thao tác | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|---|
| 1 | E01 | Khách hàng › Thêm khách hàng › Doanh nghiệp – [UAT-E2E] Thử Luồng 4 + điểm giao Nhà ăn A 10:30–11:15; Điện thoại công ty 024 3888 8888 | Bị chặn: "Số điện thoại: 0 + 9 số hoặc +84 + 9 số" (SALCON3-E01-1 còn) | Có vấn đề | [001-sal-sales-e01-khach-moi-form-1366](img/flow/001-sal-sales-e01-khach-moi-form-1366.png), [002-sal-sales-e01-khach-moi-sau-tao-1366](img/flow/002-sal-sales-e01-khach-moi-sau-tao-1366.png) |
| 2 | E01 | Đổi điện thoại 0988 777 666 → Tạo mới | Đã tạo khách hàng – mã KHB-00356 · 1 liên hệ chính · 1 điểm giao DP-00275 | Đạt | [003-sal-sales-e01-khach-moi-da-tao-1366](img/flow/003-sal-sales-e01-khach-moi-da-tao-1366.png) |
| 3 | E01 | Hợp đồng › Tạo hợp đồng – khách [UAT-E2E] Thử Luồng 4, hiệu lực 19/12/2026–31/12/2027, Trưa 35.000 + Tối 32.000 | Đã tạo hợp đồng HD-261218-007 (Nháp); số HĐ chỉ đọc, tên suất tự điền | Đạt | [004-sal-sales-e01-hop-dong-form-1366](img/flow/004-sal-sales-e01-hop-dong-form-1366.png) |
| 4 | E01 | Bấm Gửi duyệt trên dòng HD-261218-007 | HD-261218-007 Chờ duyệt; dòng không còn nút (người gửi không có Duyệt) | Đạt | [005-sal-sales-e01-hd-cho-duyet-1366](img/flow/005-sal-sales-e01-hd-cho-duyet-1366.png), [005-sal-sales-e01-hd-cho-duyet-390](img/flow/005-sal-sales-e01-hd-cho-duyet-390.png) |
| 8 | E02 | Người gửi kiểm thông báo: Trang chủ › Việc tôi cần làm › Tin báo | "Đã duyệt Hợp đồng HD-261218-007 … – [UAT] Nguyễn Văn An (uat.ceo)" 18/12 14:31. Chuông (Cảnh báo & công việc) chỉ có cảnh báo chung (QA hậu kiểm 406, nhiệt độ, khay…) – không có tin duyệt | Đạt | [009-sal-sales-e02-chuong-1366](img/flow/009-sal-sales-e02-chuong-1366.png) |
| 9 | E03 | Đăng ký suất tuần (4,5 s) › tuần 14/12 › điểm Nhà ăn A (khách mới) › Nhập số: T7 19/12 Trưa 120, Tối 80; CN 20/12 Trưa 60 (gõ + rời ô) | "Đã lưu Nháp" – tự tạo DH-261218-0007 / 0008 Nháp; T2–T6 Khóa (ngoài HĐ) | Đạt | [010-sal-sales-e03-nhap-so-19-12-1366](img/flow/010-sal-sales-e03-nhap-so-19-12-1366.png) |
| 10 | E03 | Xác nhận điểm này (hộp xác nhận 260 suất) | "Đã lưu tuần: … xác nhận 2 đơn" – DH-261218-0007 / 0008 Đã xác nhận | Đạt | [011-sal-sales-e03-xac-nhan-1366](img/flow/011-sal-sales-e03-xac-nhan-1366.png) |
| 11 | E03 | Tuần 21/12 › Nhà ăn A › Chép số tuần trước | "Tuần trước không có số suất để chép" dù tuần 14/12 có 260 suất đã xác nhận (Trưa T7/CN, Tối T7) – tuần 21/12 Trưa có dòng "Không theo lựa chọn" + "Lựa chọn 1" [DEMO], khớp theo số lựa chọn nên không chép | Không đạt | [012-sal-sales-e03-chep-tuan-truoc-1366](img/flow/012-sal-sales-e03-chep-tuan-truoc-1366.png) |
| 12 | E03 | Thực đơn tuần › tuần 21/12 (thứ Sáu 14:35, chốt tuần 20:00 hôm nay) | "Đã công bố" nhưng chỉ Trưa T2 có món [DEMO] (Bò kho DEMOS4W9…), mọi ô khác "+ chọn món"; FC 172,5%; 133 cần xử lý | Có vấn đề | [013-sal-sales-e03-thuc-don-tuan-1366](img/flow/013-sal-sales-e03-thuc-don-tuan-1366.png) |
| 13 | E08 | Mua hàng › Kế hoạch & phiếu mua (3,7 s): "Ngày mai còn 19 dòng chưa lên phiếu · hạn 20:00" | Kế hoạch mua tuần: Bún tươi T7 19/12 cần 152.600 kg (định mức Bún chả nướng MON-0564-V2 = 28.000 kg / 100 suất); Bánh giò 1.630,7 Suất | Có vấn đề | [014-sal-sales-e08-ke-hoach-mua-1366](img/flow/014-sal-sales-e08-ke-hoach-mua-1366.png) |
| 14 | E08 | Lập phiếu mua (41) › Ngày mai – hệ thống điền sẵn phần thiếu, NCC gợi ý | 19 dòng 19/12; Bún tươi "Chưa có giá NCC" → 0; dòng nhỏ Tía tô 0,18 kg, lá lốt 0,16 kg, Cải xanh 2,1 kg; CN 20/12 Nem rán 9.073,47 Cái × 74.075 = 672.114.931 đ | Có vấn đề | [015-sal-sales-e08-lap-phieu-1366](img/flow/015-sal-sales-e08-lap-phieu-1366.png) |
| 15 | E08 | Lập phiếu & gửi duyệt | PM-261218-0020 (18 dòng, 7 NCC, 71.765.232 đ) Chờ duyệt – XN-261218-051; "Bạn không có quyền duyệt loại yêu cầu này" (không tự duyệt) | Đạt | [016-sal-sales-e08-pm-cho-duyet-1366](img/flow/016-sal-sales-e08-pm-cho-duyet-1366.png) |
| 21 | E10 | Kế hoạch & phiếu mua › Gửi NCC: giao T7 19/12 – 6 NCC · 71.621.677 đ (phần HTX bị từ chối hiện lại "1 dòng chưa lên phiếu") | Sao chép cả ngày: trình duyệt thử chặn clipboard → hộp chọn tay (đúng thiết kế); nội dung tin đủ PO, ngày giao, dòng; Nem rán "29 Cái × 74.074,74" | Đạt | [021-sal-sales-e10-gui-ncc-1366](img/flow/021-sal-sales-e10-gui-ncc-1366.png) |
| 22 | E10 | Ghi đã gửi cả ngày (kênh Zalo) | 6 PO-261218-0020…0025 "gửi 18/12 14:37 qua Zalo" → mục Đã gửi – chờ NCC xác nhận | Đạt | [022-sal-sales-e10-da-gui-1366](img/flow/022-sal-sales-e10-da-gui-1366.png) |
| 45 | E21 | Phản ánh khách hàng › Tạo phản ánh (khách Thử Luồng 3, đơn DH-261214-0024, Zalo, Giao trễ, Trung bình) → Đang xử lý → Đã xử lý → Đóng (mỗi bước bắt nhập nội dung xử lý) | PA-261218-0017 tạo được, hạn 24 giờ; 4 lần ghi nhận, đóng trong 0 giờ. Danh sách 206 phản ánh, 91 quá hạn, [DEMO] lẫn đầu danh sách. Trang chủ sal-sales: khâu Phản ánh khách “Phụ trách: CSKH” (vai ngừng D-202) – 91 quá hạn; Việc tôi cần làm có “Bún tươi 152.600 kg” (hệ quả KIT4-E08-1) | Có vấn đề | [067-sales-E21-phan-anh-1366](img/flow/067-sales-E21-phan-anh-1366.png) |
| 51 | 3 / HOME-1 | Trang chủ › Việc được giao (Giao cho tôi 1) → Giao việc › Nhận làm → Báo xong (bắt nhập kết quả, đính kèm không bắt buộc) | "Đã nhận làm – người giao thấy Đang làm" → "Đã báo xong – người giao nhận Tin báo". api/Common/GetAlerts 336 ms, WorkTask/GetBoard 37–50 ms (G3-HN-1 đóng) | Đạt | [100-sal-sales-home1-bao-xong-1366](img/flow/100-sal-sales-home1-bao-xong-1366.png) |

## Vấn đề của vai

| Mã | Mức | Màn | Mô tả | Nghi nguyên nhân | Mã cũ |
|---|---|---|---|---|---|
| SCM4-E08-1 | 🟠 | Kế hoạch & phiếu mua › Lập phiếu / Gửi NCC | Giá Nem rán 74.074,74 đ / Cái (giá của đơn vị khác – kg / hộp): PO đã duyệt và đã gửi NCC 19/12 có dòng "Nem rán 29 Cái × 74.074,74" (≈ 2,15 tr); dòng CN 20/12 "9.073,47 Cái × 74.075 = 672.114.931 đ" trên phiếu mua; số lượng Cái có số lẻ. | Nguồn giá NCC (bảng giá / giá nhập gần nhất / AMIS) theo đơn vị khác không quy đổi sang đơn vị mua; không cảnh báo giá / dòng tiền bất thường khi lập phiếu và khi COO duyệt (PurchasePlan / PurchaseRequest lập dòng giá). |  |
| SALES4-E01-1 | 🟡 | Khách hàng › Thêm | Ô Điện thoại công ty không nhận số máy bàn 024 3888 8888 ("0 + 9 số hoặc +84 + 9 số"). | Kiểm số điện thoại chỉ theo di động 10 số. | SALCON3-E01-1 |
| SALES4-E03-1 | 🟡 | Đăng ký suất tuần › Chép số tuần trước | Tuần 21/12 điểm Nhà ăn A (KHB-00356): "Tuần trước không có số suất để chép" dù tuần 14/12 có 260 suất đã xác nhận – tuần 21/12 có thêm dòng "Lựa chọn 1" (thực đơn [DEMO] công bố) nên ghép theo số lựa chọn không khớp. | OrderService.Week.cs CopyPreviousWeek (~dòng 488–520) ghép theo ContractMealId + ShiftId + MenuOptionNo, dự phòng MealType + ShiftId + MenuOptionNo – số lựa chọn khác giữa 2 tuần → không chép. | SALES3-E03-1 |
| PLAN4-E03-2 | 🟡 | Thực đơn tuần 21/12 | Tuần 21–27/12 "Đã công bố" nhưng chỉ Trưa T2 có món [DEMO]; FC 172,5 %, 133 cần xử lý – thực đơn chung do full-flow tạo. | Dữ liệu [DEMO] full-flow trên DB dev. | PLAN3-E07-1 / SALES3-E03-2 |
| SCM4-E08-2 | 🟡 | Lập phiếu mua | Dòng mua rất nhỏ: Tía tô 0,18 kg, lá lốt 0,16 kg (vẫn lên PO riêng gửi NCC). | Không có lượng mua tối thiểu / làm tròn theo quy cách. | SCM3-E10-1 |
| CS4-E21-1 | 🟡 | Phản ánh khách hàng / Trang chủ | 206 phản ánh, 91 quá hạn, [DEMO] đầu danh sách; Trang chủ khâu Phản ánh khách ghi "Phụ trách: CSKH" (tên vai đã ngừng – D-202, nay SAL-SALES). | [DEMO] + nhãn phụ trách của bước luồng chưa đổi theo ROLE-2. | CS3-E21-1 |
| HOME4-G-1 | 🟡 | Giao việc / Trang chủ | Còn 4 việc Agent MỞ hôm nay gán nhóm đã ngừng 0 người: CV-261218-0188 / 0189 (SAL-CS – phản ánh quá hạn / đang mở), CV-261218-0179 / 0186 (OPS-SCM – tồn dưới tối thiểu, 23 PO quá hẹn); sal-sales "Giao cho tôi 0", "Đơn vị · Kinh doanh 0". Tạo 08:37–08:54 (trước khi API này chạy bản ROLE-2) – mã nay đã đổi (AgentCenter.OwnerGroups) nhưng việc đã sinh không được chuyển. | ROLE-2 không có bước chuyển việc đang mở của nhóm ngừng sang nhóm mới (AgentCenter.cs OwnerGroups ~dòng 496; WorkTask.AssigneeGroupId). Tự đóng 23:59 – nhưng sẽ lặp lại ngày triển khai thật. |  |

