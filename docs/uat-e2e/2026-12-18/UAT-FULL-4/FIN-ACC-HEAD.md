# UAT-FULL-4 – FIN-ACC-HEAD (uat.fin-acc-head) – 18/12/2026

**Kết luận vai:** Đạt – E23 chỉ KTT có nút Khóa kỳ (đang khóa vì 0/6 điều kiện), có Giao việc.

**Nhận thêm việc của vai cũ (D-202):** khóa kỳ

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **23** mục / mong đợi 23 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Giao việc · Bảng điều hành · Hao hụt & nhà cung cấp · Phê duyệt0 · Khách hàng · Hợp đồng · Đơn hàng theo ngày · Đối soát suất ăn · Phản ánh khách hàng · Chứng từ kế toán · Bảng kê thanh toán · Chốt sổ tháng · Đơn mua hàng · Nhà cung cấp · Tình trạng kho · Chứng từ kho · Kế hoạch sản xuất · Sổ sản xuất · Sổ giao hàng · Chấm công · Danh mục · Kho tri thức
- Trang đầu: [082-fin-acc-head-trang-dau-1366.png](img/flow/082-fin-acc-head-trang-dau-1366.png), [082-fin-acc-head-trang-dau-390.png](img/flow/082-fin-acc-head-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/task-board` | Không có màn này (mã màn không tồn tại) → về Trang chủ |

## Các bước luồng đã chạy

| # | Bước | Thao tác | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|---|
| 47 | E23 | KTT: 23 mục menu (đúng), Chốt sổ tháng có nút “Khóa kỳ 12/2026” (bị khóa vì 0/6 điều kiện), có Giao việc ở điều kiện 1 và 3 | Đạt – chỉ KTT thấy nút khóa kỳ; điều kiện 3 đếm 34 kho (gồm kho [DEMO]) | Đạt | [072-fin-acc-head-e23-chot-so-1366](img/flow/072-fin-acc-head-e23-chot-so-1366.png) |

