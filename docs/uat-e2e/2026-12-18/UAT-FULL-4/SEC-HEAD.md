# UAT-FULL-4 – SEC-HEAD (uat.sec-head) – 18/12/2026

**Kết luận vai:** Đạt (mục 3) – menu 3/3 (Trang chủ, Giao việc, Tài liệu & Tri thức), quyền âm chặn đúng.

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **3** mục / mong đợi 3 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Giao việc · Kho tri thức
- Trang đầu: [093-sec-head-trang-dau-1366.png](img/flow/093-sec-head-trang-dau-1366.png), [093-sec-head-trang-dau-390.png](img/flow/093-sec-head-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/wf-inbox` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/acc-voucher` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |

