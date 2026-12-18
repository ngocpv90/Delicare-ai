# UAT-FULL-4 – FIN-HR-HEAD (uat.fin-hr-head) – 18/12/2026

**Kết luận vai:** Đạt (mục 3) – menu 9/9, có Giao việc, quyền âm chặn đúng (Chứng từ kế toán, Tài khoản, Đơn mua).

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **9** mục / mong đợi 9 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Giao việc · Phê duyệt0 · Nhân viên · Phân ca · Chấm công · Nghỉ & đổi ca · Danh mục · Kho tri thức
- Trang đầu: [080-fin-hr-head-trang-dau-1366.png](img/flow/080-fin-hr-head-trang-dau-1366.png), [080-fin-hr-head-trang-dau-390.png](img/flow/080-fin-hr-head-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/acc-voucher` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/scm-po` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |

