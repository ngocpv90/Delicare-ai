# RESP_AUDIT – quét giao diện điện thoại / máy tính bảng (D-156, RESP-1)

> Sinh tự động bởi `node tools/ui-check/responsive-audit.mjs` – **không sửa tay** (chạy lại để cập nhật).

- Lúc chạy: 2026-12-18 15:17 (giờ VN) · commit `1294e363` · FE http://127.0.0.1:4204 · 3 phút
- Tài khoản: uat.ceo, uat.ceo-pmo, uat.coo, uat.fin-hr-head, uat.fin-hr, uat.fin-acc-head, uat.fin-acc, uat.sal-head, uat.sal-sales, uat.qa, uat.ops-kit-head, uat.ops-kit, uat.ops-scm-head, uat.ops-wh, uat.ops-log, uat.ops-drv, uat.sec-head, uat.sec, uat.fin-it, uat.khachle (mỗi màn quét với vai trò đầu tiên có màn đó)
- Cỡ: điện thoại 390 (390×844, cảm ứng) · máy tính bảng dọc 768 (768×1024, cảm ứng) · iPad dọc 820 (820×1180, cảm ứng) · máy tính bảng 900 (900×1200, cảm ứng) · máy tính bảng ngang 1024 (1024×768, cảm ứng) · iPad ngang 1180 (1180×820, cảm ứng) · máy tính 1366 (1366×768)
- Số màn: 13 · số lượt đo (màn × biến thể × cỡ): 85 · lượt có lỗi: 2

## Tổng hợp theo loại lỗi × cỡ (số lượt đo có lỗi)

| Loại lỗi | 390 | 768 | 820 | 900 | 1024 | 1180 | 1366 | Tổng |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Lỗi JS | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 1 |
| API 4xx/5xx | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Tràn ngang trang | 1 | 0 | 0 | 0 | 0 | 0 | 0 | 1 |
| Ra ngoài màn | 1 | 0 | 0 | 0 | 0 | 0 | 0 | 1 |
| Chữ bị cắt | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Chồng nhau | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Vùng chạm < 44 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Ô nhập < 16 px | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Chỉ khi rê chuột | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Hộp thoại vượt màn | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Lớp nổi che nút | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Tab xuống dòng | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Chữ tiếng Anh / mã (D-88) | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Chữ kỹ thuật (D-163 g) | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Thẻ chỉ số (UI-6.10) | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Lớp trùng giao diện nền (D-189) | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |

## Nhóm 2 – quản lý trên máy tính bảng

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Đăng ký suất tuần `crm-order-week` | màn | 390 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 768 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 820 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 900 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 1024 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 1180 | đạt |  |
| Đăng ký suất tuần `crm-order-week` | màn | 1366 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 390 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 768 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 820 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 900 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1024 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1180 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1366 | đạt |  |

## Nhóm 3 – còn lại

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Khách hàng `crm-customer` | màn | 390 | **Tràn ngang trang** 1: trang rộng 521 px > màn 390 px<br>**Ra ngoài màn** 9: a#notificationBtn.nav-link.bell «0» · svg | [ảnh](../img/resp/crm-customer-390.png) |
| Khách hàng `crm-customer` | màn | 768 | đạt |  |
| Khách hàng `crm-customer` | màn | 820 | đạt |  |
| Khách hàng `crm-customer` | màn | 900 | đạt |  |
| Khách hàng `crm-customer` | màn | 1024 | đạt |  |
| Khách hàng `crm-customer` | màn | 1180 | đạt |  |
| Khách hàng `crm-customer` | màn | 1366 | đạt |  |
| Hợp đồng `crm-contract` | màn | 390 | đạt |  |
| Hợp đồng `crm-contract` | màn | 768 | đạt |  |
| Hợp đồng `crm-contract` | màn | 820 | đạt |  |
| Hợp đồng `crm-contract` | màn | 900 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1024 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1180 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1366 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 390 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 768 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 820 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 900 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 1024 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 1180 | đạt |  |
| Đối soát suất ăn `crm-reconciliation` | màn | 1366 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 390 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 768 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 820 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 900 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 1024 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 1180 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 1366 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 390 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 768 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 820 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 900 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 1024 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 1180 | đạt |  |
| Chứng từ kế toán `acc-voucher` | màn | 1366 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 390 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 768 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 820 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 900 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 1024 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 1180 | đạt |  |
| Bảng kê thanh toán `crm-billing` | màn | 1366 | đạt |  |
| Chốt sổ tháng `acc-period` | màn | 390 | đạt |  |
| Chốt sổ tháng `acc-period` | màn | 768 | đạt |  |
| Chốt sổ tháng `acc-period` | màn | 820 | đạt |  |
| Chốt sổ tháng `acc-period` | màn | 900 | đạt |  |
| Chốt sổ tháng `acc-period` | màn | 1024 | đạt |  |
| Chốt sổ tháng `acc-period` | màn | 1180 | đạt |  |
| Chốt sổ tháng `acc-period` | màn | 1366 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 390 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 768 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 820 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 900 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 1024 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 1180 | đạt |  |
| Thực đơn tuần `menu-menu` | màn | 1366 | đạt |  |
| Món ăn `menu-dish` | màn | 390 | đạt |  |
| Món ăn `menu-dish` | màn | 768 | đạt |  |
| Món ăn `menu-dish` | màn | 820 | đạt |  |
| Món ăn `menu-dish` | màn | 900 | đạt |  |
| Món ăn `menu-dish` | màn | 1024 | đạt |  |
| Món ăn `menu-dish` | màn | 1180 | đạt |  |
| Món ăn `menu-dish` | màn | 1366 | đạt |  |
| Tin nhắn & bot `int-outbound` | màn | 390 | đạt |  |
| Tin nhắn & bot `int-outbound` | màn | 768 | đạt |  |
| Tin nhắn & bot `int-outbound` | màn | 820 | đạt |  |
| Tin nhắn & bot `int-outbound` | màn | 900 | đạt |  |
| Tin nhắn & bot `int-outbound` | màn | 1024 | đạt |  |
| Tin nhắn & bot `int-outbound` | màn | 1180 | đạt |  |
| Tin nhắn & bot `int-outbound` | màn | 1366 | đạt |  |
| Đăng nhập `(đăng nhập)` |  |  | **Lỗi JS** 1: đăng nhập không được |  |
