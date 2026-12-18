# UAT-FULL-4 – KHACHLE (uat.khachle) – 18/12/2026

**Kết luận vai:** Không kiểm – uat.khachle không đăng nhập được form nhân viên (Bán lẻ tắt – Retail.Enabled=false, GOLIVE-1); không áp dụng.

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): không đăng nhập được · trang đầu `#/dang-nhap`
- Menu: **0** mục
- Trang đầu: [096-khachle-trang-dau-1366.png](img/flow/096-khachle-trang-dau-1366.png), [096-khachle-trang-dau-390.png](img/flow/096-khachle-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/wf-inbox` | Về trang đăng nhập (chưa đăng nhập) |
| `#/quan-tri/acc-voucher` | Về trang đăng nhập (chưa đăng nhập) |
| `#/quan-tri/adm-user` | Về trang đăng nhập (chưa đăng nhập) |

