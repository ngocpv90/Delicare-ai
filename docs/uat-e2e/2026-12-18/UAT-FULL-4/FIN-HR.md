# UAT-FULL-4 – FIN-HR (uat.fin-hr) – 18/12/2026

**Kết luận vai:** Đạt (mục 3) – menu 8/8, quyền âm chặn đúng.

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **8** mục / mong đợi 8 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Phê duyệt0 · Nhân viên · Phân ca · Chấm công · Nghỉ & đổi ca · Danh mục · Kho tri thức
- Trang đầu: [081-fin-hr-trang-dau-1366.png](img/flow/081-fin-hr-trang-dau-1366.png), [081-fin-hr-trang-dau-390.png](img/flow/081-fin-hr-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/acc-voucher` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/scm-po` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |

