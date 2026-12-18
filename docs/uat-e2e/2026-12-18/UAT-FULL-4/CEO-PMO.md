# UAT-FULL-4 – CEO-PMO (uat.ceo-pmo) – 18/12/2026

**Kết luận vai:** Đạt – menu 40/40, Trang chủ cả chuỗi, Giao việc có; dán URL Tài khoản bị chặn.

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **40** mục / mong đợi 40 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Giao việc · Bảng điều hành · Hao hụt & nhà cung cấp · Phê duyệt0 · Khách hàng · Hợp đồng · Đăng ký suất tuần · Đơn hàng theo ngày · Đối soát suất ăn · Phản ánh khách hàng · Chứng từ kế toán · Bảng kê thanh toán · Chốt sổ tháng · Thực đơn tuần · Món ăn · Kế hoạch & phiếu mua · Đơn mua hàng · Nhà cung cấp · Nguyên liệu · Việc kho hôm nay · Tình trạng kho · Chứng từ kho · Bếp hôm nay · Chia suất & đóng gói · Kế hoạch sản xuất · Sổ sản xuất · Ghi ATTP hôm nay · Hậu kiểm QA · Sự cố nhà cung cấp · Sổ ATTP · Giao hàng hôm nay · Chuyến của tôi · Sổ giao hàng · Nhân viên · Phân ca · Chấm công · Nghỉ & đổi ca · Danh mục · Kho tri thức
- Trang đầu: [078-ceo-pmo-trang-dau-1366.png](img/flow/078-ceo-pmo-trang-dau-1366.png), [078-ceo-pmo-trang-dau-390.png](img/flow/078-ceo-pmo-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/task-board` | Không có màn này (mã màn không tồn tại) → về Trang chủ |

