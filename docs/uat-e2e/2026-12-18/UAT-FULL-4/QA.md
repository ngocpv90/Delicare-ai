# UAT-FULL-4 – QA (uat.qa) – 18/12/2026

**Kết luận vai:** Một phần – E14 hậu kiểm Đạt / Không đạt + sự cố NCC đạt; danh sách lẫn [DEMO], ô tìm bị xóa (QA4-E14-1).

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **21** mục / mong đợi 21 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Bảng điều hành · Hao hụt & nhà cung cấp · Phê duyệt0 · Phản ánh khách hàng · Ghi ATTP hôm nay · Hậu kiểm QA · Sự cố nhà cung cấp · Sổ ATTP · Thực đơn tuần · Món ăn · Nhà cung cấp · Nguyên liệu · Việc kho hôm nay · Tình trạng kho · Chứng từ kho · Kế hoạch sản xuất · Sổ sản xuất · Giao hàng hôm nay · Sổ giao hàng · Kho tri thức
- Trang đầu: [086-qa-trang-dau-1366.png](img/flow/086-qa-trang-dau-1366.png), [086-qa-trang-dau-390.png](img/flow/086-qa-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/acc-voucher` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/scm-po` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |

## Các bước luồng đã chạy

| # | Bước | Thao tác | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|---|
| 29 | E14 | Hậu kiểm QA (2,1 s): 424 chờ, 378 quá hạn; dòng đầu toàn [DEMO]; tìm "Cải thảo" | Thấy PN-261218-0021 / 0022 (Nhận có điều kiện 6 °C, có khắc phục). Sau mỗi lần bấm Đạt ô tìm bị xóa, danh sách về 424 dòng | Có vấn đề | [035-qa-e14-hau-kiem-1366](img/flow/035-qa-e14-hau-kiem-1366.png) |
| 30 | E14 | Cải thảo PN-261218-0021 → Đạt; Củ sả PN-261218-0021 → Không đạt… (lý do + Lập sự cố NCC + Giao việc khắc phục NV kho 2 giờ) | "Đã hậu kiểm Đạt 1 dòng · Hoàn tác"; "Đã ghi Không đạt" – hộp ghi rõ phần còn lại chuyển Tạm giữ, báo Kho / Mua; Sự cố NCC có 4 sự cố mới của HTX (giao thiếu ×2, nhiệt độ ×2), cột Phụ trách trống | Đạt | [036-qa-e14-khong-dat-form-1366](img/flow/036-qa-e14-khong-dat-form-1366.png), [038-qa-e14-su-co-ncc-1366](img/flow/038-qa-e14-su-co-ncc-1366.png) |

## Vấn đề của vai

| Mã | Mức | Màn | Mô tả | Nghi nguyên nhân | Mã cũ |
|---|---|---|---|---|---|
| QA4-E14-1 | 🟡 | Hậu kiểm QA | 424 chờ / 378 quá hạn, dòng đầu toàn [DEMO]; sau mỗi lần bấm Đạt ô tìm bị xóa, danh sách về 424 dòng – phải gõ lại. | [DEMO] full-flow + màn vẽ lại không giữ bộ lọc. | QA3-E14-1 |
| QA4-E14-2 | ⚪ | Sự cố nhà cung cấp | 4 sự cố NCC mới (giao thiếu ×2, nhiệt độ ×2) cột Phụ trách trống. | Sự cố tự lập không gán người phụ trách. |  |

