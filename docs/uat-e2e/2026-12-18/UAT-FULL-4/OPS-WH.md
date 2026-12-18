# UAT-FULL-4 – OPS-WH (uat.ops-wh) – 18/12/2026

**Kết luận vai:** Một phần – E11 nhận hàng, E13 nhập kho / cân kiểm, E17 nhận dư vào kho bảo quản đạt (KSTORE3-E17-1 đóng); quét lô báo đủ rồi tự đổi lô (WH4-E15-1); 82 việc / mã ISSUE_EXTRA (WH4-E11-1).

**Nhận thêm việc của vai cũ (D-202):** OPS-KSTORE (kho bảo quản, nhận dư)

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **15** mục / mong đợi 15 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Hao hụt & nhà cung cấp · Phê duyệt0 · Đơn mua hàng · Nhà cung cấp · Nguyên liệu · Việc kho hôm nay · Tình trạng kho · Chứng từ kho · Kế hoạch sản xuất · Sổ sản xuất · Ghi ATTP hôm nay · Sổ ATTP · Danh mục · Kho tri thức
- Trang đầu: [090-ops-wh-trang-dau-1366.png](img/flow/090-ops-wh-trang-dau-1366.png), [090-ops-wh-trang-dau-390.png](img/flow/090-ops-wh-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/acc-voucher` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/hr-attendance` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |

## Các bước luồng đã chạy

| # | Bước | Thao tác | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|---|
| 23 | E11 | Đăng nhập → Trang chủ (không phải Việc kho hôm nay) | 82 cần làm / 58 quá hạn; thẻ "Bếp xin xuất thêm … ISSUE_EXTRA" hiện mã kỹ thuật; thẻ Nhận dư (kho bảo quản về NV kho – D-202) | Có vấn đề | [023-ops-wh-e11-trang-dau-1366](img/flow/023-ops-wh-e11-trang-dau-1366.png) |
| 24 | E11 | Việc kho hôm nay (2,0 s) › Nhận hàng – 31 mặt hàng, toàn đơn cũ quá hẹn (giao 10–15/12) | Danh sách theo NCC, nút Nhận hàng theo nhóm | Đạt | [024-ops-wh-e11-viec-kho-1366](img/flow/024-ops-wh-e11-viec-kho-1366.png) |
| 25 | E11 | Nhận hàng HTX Đông Cao (PO-261214-0013 + 0055 gộp): Kho mát, HĐ-UAT4-001, nhiệt độ xe 6 °C (vùng có điều kiện → bắt ghi khắc phục chung), Cải thảo cân thật 550,8 (đủ), Củ sả cân 10 / 10,93 (thiếu 8,5%), Gừng + Hành tàu "Đã cân – khớp" | 1 lần Lưu → hộp "Nhận thiếu so với đơn mua" → Chờ NCC giao bù → "Đã lập 2 phiếu nhập: 2 đã ghi sổ, 7 dòng đã giao Tổ sơ chế; sự cố NCC Giao thiếu ×2, Nhiệt độ ×2; hạn dùng tự tính" | Đạt | [025-ops-wh-e11-form-nhan-1366](img/flow/025-ops-wh-e11-form-nhan-1366.png), [027-ops-wh-e11-form-du-so-1366](img/flow/027-ops-wh-e11-form-du-so-1366.png), [029-ops-wh-e11-da-luu-1366](img/flow/029-ops-wh-e11-da-luu-1366.png) |
| 27 | E13 | Việc kho hôm nay › Nhập kho: chọn nhiều Củ sả + Gừng ×2 → Nhập kho 3 | "Đã nhập kho 2 mặt hàng" + Hoàn tác (9 s) + tự in tem; dòng lệch định mức (Cải thảo 12,9 % / 20 %, Hành tàu 10,9 % / 5 %) bắt Cân kiểm | Đạt | [032-ops-wh-e13-nhap-kho-1366](img/flow/032-ops-wh-e13-nhap-kho-1366.png), [033-ops-wh-e13-chon-nhieu-1366](img/flow/033-ops-wh-e13-chon-nhieu-1366.png) |
| 28 | E13 | Cân kiểm Cải thảo: 468 kg → Nhập kho | "Đã nhập kho Cải thảo theo số cân kiểm 468" – tách 456,53 + 11,47 theo 2 PO, hao hụt 15 % | Đạt | [034-ops-wh-e13-sau-nhap-1366](img/flow/034-ops-wh-e13-sau-nhap-1366.png) |
| 31 | E15 | Việc kho hôm nay › Xuất cho bếp: ô chọn ca (Sáng / Trưa / Tối) – ca Tối KS-261218-2 còn 1 phiếu Nháp PX-261217-0002 (Quýt 3 mẻ, 377,445 kg) chưa quét lô; danh sách bổ sung trên đầu toàn [DEMO] | Ghi sổ xuất Tối → "Đã ghi sổ 0 phiếu … hàng tươi chưa quét tem" (đúng LOTX-1) | Đạt | [039-ops-wh-e15-xuat-cho-bep-1366](img/flow/039-ops-wh-e15-xuat-cho-bep-1366.png), [041-ops-wh-e15-ca-toi-1366](img/flow/041-ops-wh-e15-ca-toi-1366.png) |
| 32 | E15 | Quét lô → gõ LO-261213-NCCAVINA-03 (lô gợi ý, HSD 18/12) → "Đã quét 1 / 1 · đủ" → Ghi sổ xuất kho → xác nhận | "Đã ghi sổ xuất kho – Đổi lô LO-261213-NCCAVINA-03 → LO-261214-NCCAVINA-01 (12,5) – lô cũ thiếu khả dụng; 1 dòng chưa quét → phiếu Nháp mới PX-261218-0043". Hộp quét báo "đủ" dù lô thiếu khả dụng; bấm Ghi sổ 2 lần mở 2 hộp xác nhận chồng | Có vấn đề | [044-ops-wh-e15-quet-lo-1366](img/flow/044-ops-wh-e15-quet-lo-1366.png), [046-ops-wh-e15-da-ghi-so-1366](img/flow/046-ops-wh-e15-da-ghi-so-1366.png) |
| 39 | E17 | Việc kho hôm nay › Nhận dư & hạn giữ: TOI-07 "Quýt – thành phẩm đã nấu 5 kg" → Cân và nhận (Quýt NL: chưa động tới – trả về Kho 3 kg; thành phẩm 5) | "Đã nhận dư 1 mặt hàng vào kho bảo quản (GD-261218-0025)"; Đang giữ có "Quýt (đã nấu)" lô LO-261218-BQ-01 5 kg đến 14:48 19/12 (KSTORE3-E17-1 đóng). Không thấy phiếu chuyển trả Kho cho 3 kg; ô chọn kho 55 kho [DEMO] | Đạt | [056-ops-wh-e17-nhan-du-1366](img/flow/056-ops-wh-e17-nhan-du-1366.png), [057-ops-wh-e17-can-nhan-1366](img/flow/057-ops-wh-e17-can-nhan-1366.png), [058-ops-wh-e17-dang-giu-1366](img/flow/058-ops-wh-e17-dang-giu-1366.png) |

## Vấn đề của vai

| Mã | Mức | Màn | Mô tả | Nghi nguyên nhân | Mã cũ |
|---|---|---|---|---|---|
| WH4-E11-1 | 🟡 | Trang chủ ops-wh | Việc tôi cần làm 82 việc, 58 quá hạn (phần lớn đơn / phiếu cũ); thẻ "Bếp xin xuất thêm … ISSUE_EXTRA" hiện mã kỹ thuật (D-88 c). | Việc cũ không tự đóng; thiếu từ điển tiếng Việt cho mã ISSUE_EXTRA ở thẻ việc (MyTaskService / HOME-1). | WH3-E11-1 |
| WH4-E15-1 | 🟡 | Việc kho hôm nay › Xuất cho bếp | Quét LO-261213-NCCAVINA-03 (lô gợi ý) hộp báo "Đã quét 1 / 1 · đủ", nhưng khi Ghi sổ hệ thống tự đổi sang LO-261214-NCCAVINA-01 vì lô cũ thiếu khả dụng và tách phiếu Nháp PX-261218-0043; bấm Ghi sổ 2 lần mở 2 hộp xác nhận chồng. | Hộp quét không kiểm tồn khả dụng của lô; nút Ghi sổ không khóa khi đang mở hộp. |  |
| WH4-E17-1 | 🟡 | Việc kho hôm nay › Nhận dư & hạn giữ | Ô chọn kho 55 kho [DEMO]. | [DEMO] full-flow. | KSTORE3-E17-2 |

