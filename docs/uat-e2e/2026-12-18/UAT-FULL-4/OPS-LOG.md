# UAT-FULL-4 – OPS-LOG (uat.ops-log) – 18/12/2026

**Kết luận vai:** Một phần – E19 xếp có điều kiện được, xuất bến chặn đúng khi mẻ chưa xong; không có ô đo lại (LOG4-E19-1).

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **18** mục / mong đợi 18 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Giao việc · Phê duyệt0 · Khách hàng · Đăng ký suất tuần · Đơn hàng theo ngày · Đối soát suất ăn · Phản ánh khách hàng · Thực đơn tuần · Chia suất & đóng gói · Kế hoạch sản xuất · Ghi ATTP hôm nay · Sổ ATTP · Giao hàng hôm nay · Chuyến của tôi · Sổ giao hàng · Danh mục · Kho tri thức
- Trang đầu: [091-ops-log-trang-dau-1366.png](img/flow/091-ops-log-trang-dau-1366.png), [091-ops-log-trang-dau-390.png](img/flow/091-ops-log-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/acc-voucher` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/scm-po` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |

## Các bước luồng đã chạy

| # | Bước | Thao tác | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|---|
| 42 | E19 | Giao hàng hôm nay (2,0 s) › ca Sáng: chuyến CX-261218-XE00111-05 (tài xế [UAT] Đỗ Văn Khánh), 0/17 điểm đủ thực đơn → Xếp có điều kiện… (bắt lý do) | "Đã xếp CX-261218-XE00111-05 có điều kiện" (Quản lý giao vận tự xếp được) | Đạt | [062-ops-log-e19-giao-hang-1366](img/flow/062-ops-log-e19-giao-hang-1366.png), [063-ops-log-e19-xep-dk-1366](img/flow/063-ops-log-e19-xep-dk-1366.png) |
| 43 | E19 | Xuất bến… nhiệt độ 58 °C → bắt "Hành động khắc phục" → ghi khắc phục → Xuất bến | Lưu lần đo; chặn xuất bến: 7 mẻ chưa đóng gói xong + mẻ chưa lưu mẫu (đúng chặn). Không có ô đo lại sau khắc phục; xếp có điều kiện được nhưng xuất bến vẫn đòi đủ mẻ của ca | Có vấn đề | [064-ops-log-e19-xuat-ben-1366](img/flow/064-ops-log-e19-xuat-ben-1366.png) |

## Vấn đề của vai

| Mã | Mức | Màn | Mô tả | Nghi nguyên nhân | Mã cũ |
|---|---|---|---|---|---|
| LOG4-E19-1 | 🟡 | Giao hàng hôm nay › Xuất bến | Xếp có điều kiện được, nhưng Xuất bến vẫn đòi đủ mẻ của ca (chặn vì 7 mẻ chưa đóng gói + mẻ chưa lưu mẫu); nhiệt độ 58 °C bắt khắc phục nhưng không có ô đo lại sau khắc phục. | Điều kiện xuất bến theo cả ca, không theo món trên chuyến. |  |
| LOG4-E19-2 | ⚪ | Giao hàng hôm nay | Xe riêng XE-00111 không khai sức chở, chở 4.254 / 4.387 suất – không cảnh báo tải. | Vehicle.Capacity trống. | LOG3-E20-2 |

