# RESP_AUDIT – quét giao diện điện thoại / máy tính bảng (D-156, RESP-1)

> Sinh tự động bởi `node tools/ui-check/responsive-audit.mjs` – **không sửa tay** (chạy lại để cập nhật).

- Lúc chạy: 2026-12-13 21:58 (giờ VN) · commit `b769a80c` · FE http://localhost:4200 · 4 phút
- Tài khoản: uat.ceo-pmo, uat.ops-scm, uat.ops-pos, uat.sal-sales, uat.sal-con, uat.fin-hr, uat.fin-it, uat.acc-hr (mỗi màn quét với vai trò đầu tiên có màn đó)
- Cỡ: điện thoại 390 (390×844, cảm ứng) · máy tính bảng dọc 768 (768×1024, cảm ứng) · iPad dọc 820 (820×1180, cảm ứng) · máy tính bảng ngang 1024 (1024×768, cảm ứng) · iPad ngang 1180 (1180×820, cảm ứng) · máy tính 1366 (1366×768) · máy tính 1440 (1440×900)
- Số màn: 10 · số lượt đo (màn × biến thể × cỡ): 140 · lượt có lỗi: 0

## Tổng hợp theo loại lỗi × cỡ (số lượt đo có lỗi)

| Loại lỗi | 390 | 768 | 820 | 1024 | 1180 | 1366 | 1440 | Tổng |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Lỗi JS | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| API 4xx/5xx | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Tràn ngang trang | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Ra ngoài màn | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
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

## Nhóm 1 – hiện trường

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Phê duyệt `wf-inbox` | màn | 390 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 768 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 820 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1024 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1180 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1366 | đạt |  |
| Phê duyệt `wf-inbox` | màn | 1440 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 390 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 768 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 820 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1024 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1180 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1366 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | màn | 1440 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 390 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 768 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 820 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 1024 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 1180 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 1366 | đạt |  |
| Nghỉ & đổi ca `hr-leave` | hộp thoại Thêm | 1440 | đạt |  |

## Nhóm 2 – quản lý trên máy tính bảng

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Đơn hàng theo ngày `crm-order` | màn | 390 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 768 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 820 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1024 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1180 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1366 | đạt |  |
| Đơn hàng theo ngày `crm-order` | màn | 1440 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 390 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 768 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 820 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 1024 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 1180 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 1366 | đạt |  |
| Đơn hàng theo ngày `crm-order` | hộp thoại Thêm | 1440 | đạt |  |

## Nhóm 3 – còn lại

| Màn | Biến thể | Cỡ | Lỗi (số lượng · ví dụ) | Ảnh |
|---|---|---:|---|---|
| Hợp đồng `crm-contract` | màn | 390 | đạt |  |
| Hợp đồng `crm-contract` | màn | 768 | đạt |  |
| Hợp đồng `crm-contract` | màn | 820 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1024 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1180 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1366 | đạt |  |
| Hợp đồng `crm-contract` | màn | 1440 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 390 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 768 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 820 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 1024 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 1180 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 1366 | đạt |  |
| Hợp đồng `crm-contract` | chi tiết dòng đầu | 1440 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 390 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 768 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 820 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 1024 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 1180 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 1366 | đạt |  |
| Phản ánh khách hàng `log-complaint` | màn | 1440 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 390 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 768 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 820 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 1024 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 1180 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 1366 | đạt |  |
| Phản ánh khách hàng `log-complaint` | chi tiết dòng đầu | 1440 | đạt |  |
| Món ăn `menu-dish` | màn | 390 | đạt |  |
| Món ăn `menu-dish` | màn | 768 | đạt |  |
| Món ăn `menu-dish` | màn | 820 | đạt |  |
| Món ăn `menu-dish` | màn | 1024 | đạt |  |
| Món ăn `menu-dish` | màn | 1180 | đạt |  |
| Món ăn `menu-dish` | màn | 1366 | đạt |  |
| Món ăn `menu-dish` | màn | 1440 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 390 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 768 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 820 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 1024 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 1180 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 1366 | đạt |  |
| Món ăn `menu-dish` | chi tiết dòng đầu | 1440 | đạt |  |
| Mua hàng `scm-purchase` | màn | 390 | đạt |  |
| Mua hàng `scm-purchase` | màn | 768 | đạt |  |
| Mua hàng `scm-purchase` | màn | 820 | đạt |  |
| Mua hàng `scm-purchase` | màn | 1024 | đạt |  |
| Mua hàng `scm-purchase` | màn | 1180 | đạt |  |
| Mua hàng `scm-purchase` | màn | 1366 | đạt |  |
| Mua hàng `scm-purchase` | màn | 1440 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 390 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 768 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 820 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 1024 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 1180 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 1366 | đạt |  |
| Mua hàng `scm-purchase` | tab plan | 1440 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 390 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 768 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 820 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 1024 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 1180 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 1366 | đạt |  |
| Mua hàng `scm-purchase` | tab slips | 1440 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 390 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 768 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 820 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 1024 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 1180 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 1366 | đạt |  |
| Mua hàng `scm-purchase` | tab send | 1440 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 390 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 768 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 820 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 1024 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 1180 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 1366 | đạt |  |
| Công ty & đơn vị `adm-orgunit` | màn | 1440 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 390 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 768 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 820 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 1024 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 1180 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 1366 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | màn | 1440 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 390 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 768 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 820 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 1024 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 1366 | đạt |  |
| Nhật ký thay đổi dữ liệu `adm-audit` | chi tiết dòng đầu | 1440 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 390 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 768 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 820 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 1024 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 1180 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 1366 | đạt |  |
| Nhật ký tích hợp `int-log` | màn | 1440 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 390 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 768 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 820 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 1024 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 1180 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 1366 | đạt |  |
| Nhật ký tích hợp `int-log` | chi tiết dòng đầu | 1440 | đạt |  |
