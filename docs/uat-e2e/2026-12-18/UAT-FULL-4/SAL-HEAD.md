# UAT-FULL-4 – SAL-HEAD (uat.sal-head) – 18/12/2026

**Kết luận vai:** Đạt – HOME-1 Giao việc cho NV kinh doanh → nhận làm → báo xong đạt; menu 32/32.

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **32** mục / mong đợi 32 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Giao việc · Bảng điều hành · Hao hụt & nhà cung cấp · Phê duyệt0 · Khách hàng · Hợp đồng · Đăng ký suất tuần · Đơn hàng theo ngày · Đối soát suất ăn · Phản ánh khách hàng · Bảng kê thanh toán · Thực đơn tuần · Món ăn · Kế hoạch & phiếu mua · Đơn mua hàng · Nhà cung cấp · Nguyên liệu · Bếp hôm nay · Kế hoạch sản xuất · Sổ sản xuất · Việc kho hôm nay · Tình trạng kho · Chứng từ kho · Ghi ATTP hôm nay · Hậu kiểm QA · Sự cố nhà cung cấp · Sổ ATTP · Giao hàng hôm nay · Sổ giao hàng · Danh mục · Kho tri thức
- Trang đầu: [084-sal-head-trang-dau-1366.png](img/flow/084-sal-head-trang-dau-1366.png), [084-sal-head-trang-dau-390.png](img/flow/084-sal-head-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/acc-voucher` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/hr-attendance` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |

## Các bước luồng đã chạy

| # | Bước | Thao tác | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|---|
| 50 | 3 / HOME-1 | Giao việc (2,0 s) › Giao việc: "[UAT-FULL-4] Gọi khách Thử Luồng 3 xác nhận số suất tuần 21/12", người nhận [UAT] Lý Thị Ngọc, hạn 19:00, Cần chú ý | "Đã giao việc – người nhận thấy trên Trang chủ và nhận tin bot" – CV-261218-0191 ở Tôi đã giao 1 / Đơn vị · Kinh doanh 1; ô người nhận có cả "Vai: Nhân viên kinh doanh · 1 người". Trước khi giao: Đơn vị · Kinh doanh 0 trong khi 4 việc Agent hôm nay nằm ở nhóm ngừng (HOME4-G-1) | Đạt | [099-sal-head-home1-giao-viec-1366](img/flow/099-sal-head-home1-giao-viec-1366.png) |

