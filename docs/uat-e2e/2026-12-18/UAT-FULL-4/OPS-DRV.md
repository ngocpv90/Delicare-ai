# UAT-FULL-4 – OPS-DRV (uat.ops-drv) – 18/12/2026

**Kết luận vai:** Không đạt (chưa kiểm được) – menu 3/3, Chuyến của tôi trống vì chuyến gán người lập (DRV4-E20-1) → làm lại ở lượt tối.

**Nhận thêm việc của vai cũ (D-202):** OPS-POS (xác nhận nhận suất ở Bàn giao)

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **3** mục / mong đợi 3 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Chuyến của tôi · Kho tri thức
- Trang đầu: [092-ops-drv-trang-dau-1366.png](img/flow/092-ops-drv-trang-dau-1366.png), [092-ops-drv-trang-dau-390.png](img/flow/092-ops-drv-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/wf-inbox` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/acc-voucher` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |

## Các bước luồng đã chạy

| # | Bước | Thao tác | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|---|
| 44 | E20 | NV giao vận đăng nhập (3 mục menu: Trang chủ, Chuyến của tôi, Kho tri thức) › Chuyến của tôi 18/12 và 19/12 | "Ngày này bạn không có chuyến giao nào" – chuyến ca Sáng / Tối 18/12 tự gán [UAT] Đỗ Văn Khánh (Quản lý giao vận); Lập chuyến: ca đã gán hết điểm, không lập thêm chuyến cho uat.ops-drv được | Không đạt | [065-ops-drv-e20-chuyen-cua-toi-1366](img/flow/065-ops-drv-e20-chuyen-cua-toi-1366.png) |

## Vấn đề của vai

| Mã | Mức | Màn | Mô tả | Nghi nguyên nhân | Mã cũ |
|---|---|---|---|---|---|
| DRV4-E20-1 | 🟡 | Chuyến của tôi | Tài xế uat.ops-drv không có chuyến 18/12 và 19/12: 4 chuyến 18/12 (xe XE-00111 không có tài xế mặc định) do uat.ops-log lập 17/12 22:41 gán tài xế = chính người lập; ca đã gán hết điểm nên không lập thêm được → bước xác nhận nhận suất ở Bàn giao (việc cũ của OPS-POS, nay OPS-DRV) chưa kiểm được. | Lập chuyến lấy tài xế mặc định của xe, xe không có thì gán người lập (DeliveryRoute.DriverId); prepare-uat không gán xe cho uat.ops-drv. | POS3-E20-1 |

