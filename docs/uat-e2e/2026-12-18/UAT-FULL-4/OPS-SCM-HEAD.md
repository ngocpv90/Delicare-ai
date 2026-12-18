# UAT-FULL-4 – OPS-SCM-HEAD (uat.ops-scm-head) – 18/12/2026

**Kết luận vai:** Đạt (mục 3) – menu 21/21, Giao việc có, quyền âm chặn đúng.

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **21** mục / mong đợi 21 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Giao việc · Bảng điều hành · Hao hụt & nhà cung cấp · Phê duyệt0 · Kế hoạch & phiếu mua · Đơn mua hàng · Nhà cung cấp · Nguyên liệu · Việc kho hôm nay · Tình trạng kho · Chứng từ kho · Thực đơn tuần · Món ăn · Kế hoạch sản xuất · Sổ sản xuất · Hậu kiểm QA · Sự cố nhà cung cấp · Sổ ATTP · Danh mục · Kho tri thức
- Trang đầu: [089-ops-scm-head-trang-dau-1366.png](img/flow/089-ops-scm-head-trang-dau-1366.png), [089-ops-scm-head-trang-dau-390.png](img/flow/089-ops-scm-head-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/acc-voucher` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/hr-attendance` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |

