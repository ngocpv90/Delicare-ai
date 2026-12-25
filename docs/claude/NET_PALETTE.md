# NET_PALETTE – màu xanh rêu đậm / mực gần đen cũ trong mã giao diện (NET-FIX-2.0, D-226)

> Sinh bởi `node tools/ui-check/net-palette.mjs --list` – không sửa tay. Phạm vi: mọi tệp .js .ts .css .html .scss trong `app-delicare-client/src` (trừ node_modules, phông, ảnh).

- Họ màu xét: giá trị bảng màu D-219 b (#263238, #55625A, #45514A, #5F6B63, #A12B1F, #A84A06, #2F5F8C, #5A3F92, #FFF1E3, #B84F06, #9A4205, #D5DCCB, #B9C2AE, #F3F6EE) + mọi mã xanh lá / xanh rêu tối (sắc 60–160°, độ sáng < 36 %) + mực gần đen ánh xanh.
- Tổng 414 chỗ · Đổi 320 · Giữ 94 · Chưa xếp loại 0

## Theo tệp

| Tệp | Đổi | Giữ | Chưa xếp |
|---|---:|---:|---:|
| `assets/delicare/css/app.css` | 167 | 12 | 0 |
| `assets/delicare/css/net.css` | 35 | 1 | 0 |
| `assets/delicare/js/modules/master-import.js` | 26 | 7 | 0 |
| `assets/delicare/js/modules/purchase-plan.js` | 17 | 4 | 0 |
| `assets/css/style.css` | 0 | 13 | 0 |
| `assets/delicare/js/modules/purchase-slip.js` | 10 | 1 | 0 |
| `assets/delicare/js/modules/rpt.js` | 0 | 10 | 0 |
| `app/pages/apps/shop/order/order.component.ts` | 0 | 9 | 0 |
| `assets/delicare/js/modules/waste.js` | 9 | 0 | 0 |
| `assets/delicare/js/modules/ai.js` | 4 | 4 | 0 |
| `assets/css/clinic.css` | 7 | 0 | 0 |
| `assets/delicare/js/modules/account-create.js` | 6 | 0 | 0 |
| `assets/delicare/js/modules/kho-work.js` | 6 | 0 | 0 |
| `assets/delicare/js/modules/ai-assist.js` | 0 | 5 | 0 |
| `assets/delicare/js/modules/help.js` | 5 | 0 | 0 |
| `assets/delicare/js/modules/sales.js` | 0 | 5 | 0 |
| `app/pages/account-pages/account-billing/account-billing.component.html` | 0 | 4 | 0 |
| `app/portal/portal.css` | 0 | 4 | 0 |
| `assets/delicare/js/core/ui.js` | 0 | 4 | 0 |
| `assets/delicare/js/modules/log-trip.js` | 4 | 0 | 0 |
| `assets/delicare/js/modules/my-tasks.js` | 4 | 0 | 0 |
| `app/attendance-qr/attendance-qr.component.ts` | 3 | 0 | 0 |
| `assets/delicare/js/modules/geo-pick.js` | 0 | 3 | 0 |
| `assets/delicare/js/modules/lot-tag.js` | 3 | 0 | 0 |
| `assets/delicare/js/modules/purchase-slip-edit.js` | 3 | 0 | 0 |
| `app/pages/apps/shop/ecom-customers/ecom-customers.component.ts` | 0 | 2 | 0 |
| `assets/delicare/js/modules/hr-shift.js` | 2 | 0 | 0 |
| `assets/delicare/js/modules/log-dispatch.js` | 2 | 0 | 0 |
| `assets/delicare/js/modules/log-today.js` | 2 | 0 | 0 |
| `app/plugins/charts/apex/heatmap/heatmap-color-range/heatmap-color-range.component.ts` | 0 | 1 | 0 |
| `assets/delicare/js/modules/admin-org.js` | 0 | 1 | 0 |
| `assets/delicare/js/modules/hr-attendance.js` | 1 | 0 | 0 |
| `assets/delicare/js/modules/label-queue.js` | 1 | 0 | 0 |
| `assets/delicare/js/modules/log-plan.js` | 1 | 0 | 0 |
| `assets/delicare/js/modules/plan-days.js` | 1 | 0 | 0 |
| `assets/delicare/js/modules/purchase-weekly.js` | 0 | 1 | 0 |
| `assets/delicare/js/modules/store-request.js` | 1 | 0 | 0 |
| `assets/scss/abstracts/_bs-custom.scss` | 0 | 1 | 0 |
| `assets/scss/components/ui/_ui-ribbon.scss` | 0 | 1 | 0 |
| `assets/scss/layout/version-dark/_dark-global.scss` | 0 | 1 | 0 |

## Từng chỗ

| Tệp | Dòng | Màu | Dùng cho | Đổi / giữ | Lý do | Đoạn mã |
|---|---:|---|---|---|---|---|
| `app/attendance-qr/attendance-qr.component.ts` | 93 | #1C2414 | --ink | Đổi | biến --pri / --ink của trang chấm công QR (mã QR giữ đen trên trắng) | `:2000;overflow:auto;background:#F6F8F4;--line:#E4E9DC;--ink:#1C2414;--` |
| `app/attendance-qr/attendance-qr.component.ts` | 93 | #4F6B1F | --pri | Đổi | biến --pri / --ink của trang chấm công QR (mã QR giữ đen trên trắng) | `nd:#F6F8F4;--line:#E4E9DC;--ink:#1C2414;--mut:#5E6853;--pri:#4F6B1F;--` |
| `app/attendance-qr/attendance-qr.component.ts` | 93 | #3D7A1F | --grn | Đổi | biến --pri / --ink của trang chấm công QR (mã QR giữ đen trên trắng) | `:#4F6B1F;--pri2:#EEF3E4;--org:#B5590F;--orgbg:#FDF1E4;--grn:#3D7A1F;--` |
| `app/pages/account-pages/account-billing/account-billing.component.html` | 166 | #285 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `<p class="fs-13">Ap #285-7193` |
| `app/pages/account-pages/account-billing/account-billing.component.html` | 174 | #285 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `<p class="fs-13">Ap #285-7193` |
| `app/pages/account-pages/account-billing/account-billing.component.html` | 182 | #285 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `<p class="fs-13">Ap #285-7193` |
| `app/pages/account-pages/account-billing/account-billing.component.html` | 190 | #285 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `<p class="fs-13">Ap #285-7193` |
| `app/pages/apps/shop/ecom-customers/ecom-customers.component.ts` | 67 | #242 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `address: '3448 Ile De France St #242,',` |
| `app/pages/apps/shop/ecom-customers/ecom-customers.component.ts` | 115 | #242 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `address: '3448 Ile De France St #242,',` |
| `app/pages/apps/shop/order/order.component.ts` | 37 | #181 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `order_id: '#181',` |
| `app/pages/apps/shop/order/order.component.ts` | 47 | #182 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `order_id: '#182',` |
| `app/pages/apps/shop/order/order.component.ts` | 57 | #183 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `order_id: '#183',` |
| `app/pages/apps/shop/order/order.component.ts` | 67 | #184 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `order_id: '#184',` |
| `app/pages/apps/shop/order/order.component.ts` | 77 | #185 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `order_id: '#185',` |
| `app/pages/apps/shop/order/order.component.ts` | 97 | #183 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `order_id: '#183',` |
| `app/pages/apps/shop/order/order.component.ts` | 107 | #184 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `order_id: '#184',` |
| `app/pages/apps/shop/order/order.component.ts` | 117 | #184 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `order_id: '#184',` |
| `app/pages/apps/shop/order/order.component.ts` | 127 | #181 | màu | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `order_id: '#181',` |
| `app/plugins/charts/apex/heatmap/heatmap-color-range/heatmap-color-range.component.ts` | 95 | #00A100 | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `color: "#00A100"` |
| `app/portal/portal.css` | 5 | #3F5A1C | --pt-green-deep | Giữ | cổng bán lẻ – bảng màu riêng (D-226 h) | `--pt-green-deep: #3f5a1c;` |
| `app/portal/portal.css` | 10 | #263238 | --pt-text | Giữ | cổng bán lẻ – bảng màu riêng (D-226 h) | `--pt-text: #263238;` |
| `app/portal/portal.css` | 331 | #1F2A1A | background | Giữ | cổng bán lẻ – bảng màu riêng (D-226 h) | `.pt-footer { background: #1f2a1a; c` |
| `app/portal/portal.css` | 713 | #263238 | color | Giữ | cổng bán lẻ – bảng màu riêng (D-226 h) | `-paused-card h1 { font-size: 22px; margin: 0 0 12px; color: #263238; }` |
| `assets/css/clinic.css` | 224 | #263238 | colours | Đổi | ghi đè viết tay trong net.css (màn Angular cũ) | `6F9131, light #EFF5E5), secondary #F07825, bg #F6F8F4, text #263238,` |
| `assets/css/clinic.css` | 236 | #263238 | --dc-ink | Đổi | ghi đè viết tay trong net.css (màn Angular cũ) | `--dc-ink: #263238;` |
| `assets/css/clinic.css` | 266 | #5A7727 | --bs-link-hover-color | Đổi | ghi đè viết tay trong net.css (màn Angular cũ) | `--bs-link-hover-color: #5A7727;` |
| `assets/css/clinic.css` | 267 | #263238 | --bs-body-color | Đổi | ghi đè viết tay trong net.css (màn Angular cũ) | `--bs-body-color: #263238;` |
| `assets/css/clinic.css` | 273 | #263238 | --title | Đổi | ghi đè viết tay trong net.css (màn Angular cũ) | `--title: #263238;` |
| `assets/css/clinic.css` | 293 | #5A7727 | color | Đổi | ghi đè viết tay trong net.css (màn Angular cũ) | `a:hover { color: #5A7727; }` |
| `assets/css/clinic.css` | 466 | #29352D | color | Đổi | ghi đè viết tay trong net.css (màn Angular cũ) | `eight: 800; letter-spacing: -0.3px; margin: 0 0 4px; color: #29352D; }` |
| `assets/css/style.css` | 251 | #297F00 | --bs-green | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `--bs-green: #297F00;` |
| `assets/css/style.css` | 286 | #175030 | --bs-success-text-emphasis | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `--bs-success-text-emphasis: #175030;` |
| `assets/css/style.css` | 388 | #0C2818 | --bs-success-bg-subtle | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `--bs-success-bg-subtle: #0c2818;` |
| `assets/css/style.css` | 396 | #237947 | --bs-success-border-subtle | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `--bs-success-border-subtle: #237947;` |
| `assets/css/style.css` | 9966 | #297F00 | color | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `color: #297F00; }` |
| `assets/css/style.css` | 17919 | #3F5239 | --primary-dark | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `--primary-dark: #3f5239;` |
| `assets/css/style.css` | 18008 | #3B8A21 | --primary-hover | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `--primary-hover: #3b8a21;` |
| `assets/css/style.css` | 18009 | #18380D | --primary-dark | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `--primary-dark: #18380d;` |
| `assets/css/style.css` | 18075 | #3B8A21 | --secondary-dark | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `--secondary-dark: #3b8a21; }` |
| `assets/css/style.css` | 18376 | #2A6729 | background-color | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `background-color: #2a6729 !i` |
| `assets/css/style.css` | 23286 | #1C673C | border-left | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `border-left: 0.25rem solid #1c673c !i` |
| `assets/css/style.css` | 25427 | #239132 | border-top | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `border-top: 0.625rem solid #239132;` |
| `assets/css/style.css` | 31410 | #2A6729 | background-color | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `background-color: #2a6729 !i` |
| `assets/delicare/css/app.css` | 9 | #4F6A14 | --btn-primary | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `--btn-primary:#4F6A14;--` |
| `assets/delicare/css/app.css` | 9 | #3A4F0C | --btn-primary-hover | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `--btn-primary:#4F6A14;--btn-primary-hover:#3A4F0C; /` |
| `assets/delicare/css/app.css` | 12 | #263238 | --ink | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `--ink:var(--dc-ink,#263238);-` |
| `assets/delicare/css/app.css` | 60 | #29352D | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `0px;letter-spacing:-.3px;margin:4px 0;font-weight:800;color:#29352D;li` |
| `assets/delicare/css/app.css` | 61 | #344138 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `al-content h2{font-size:16px;margin:0;font-weight:800;color:#344138;li` |
| `assets/delicare/css/app.css` | 62 | #344138 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `tent h3{font-size:14px;margin:0 0 8px;font-weight:800;color:#344138;li` |
| `assets/delicare/css/app.css` | 107 | #2E7D32 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.kpi-icon.lime{background:#E8F5EA;color:#2E7D32}` |
| `assets/delicare/css/app.css` | 116 | #1E2620 | color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `00;letter-spacing:-.6px;line-height:1.1;color:var(--kpi-ink,#1E2620);o` |
| `assets/delicare/css/app.css` | 119 | #29352D | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `font-weight:800;letter-spacing:-.7px;margin:8px 0 2px;color:#29352D}` |
| `assets/delicare/css/app.css` | 169 | #26352A | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.dc-toast{background:#26352A;co` |
| `assets/delicare/css/app.css` | 170 | #3F6420 | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.dc-toast.ok{background:#3F6420}.d` |
| `assets/delicare/css/app.css` | 171 | #263238 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `ndo>div{flex:1}.dc-toast.dc-undo .btn{background:#fff;color:#263238;bo` |
| `assets/delicare/css/app.css` | 209 | #4E7328 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.notice.ok{background:#F4F9EE;border-color:#D8E8C2;color:#4E7328}` |
| `assets/delicare/css/app.css` | 217 | #344138 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `50;color:#536057}.progress-row .value{font-weight:750;color:#344138}` |
| `assets/delicare/css/app.css` | 287 | #344138 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.kcard b{display:block;font-size:12px;color:#344138}` |
| `assets/delicare/css/app.css` | 473 | #263238 | color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `ize:11.5px;font-weight:600;line-height:1.3;color:var(--text,#263238);m` |
| `assets/delicare/css/app.css` | 475 | #4F6E1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `;border-radius:5px;padding:1px 5px;background:#EFF5E5;color:#4F6E1F;wh` |
| `assets/delicare/css/app.css` | 479 | #263238 | color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `.od-menu{margin-top:2px;color:var(--text,#263238);w` |
| `assets/delicare/css/app.css` | 556 | #4F6B1F | accent-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `k input,.apr-seen input{width:18px;height:18px;accent-color:#4F6B1F;fl` |
| `assets/delicare/css/app.css` | 560 | #4F6B1F | box-shadow | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.apr-item.open{background:#FCFDFB;box-shadow:inset 3px 0 0 #4F6B1F}` |
| `assets/delicare/css/app.css` | 568 | #3A5115 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `g.warn{color:#8A3E0B;background:#FFF6EE}.apr-flag.okf{color:#3A5115;ba` |
| `assets/delicare/css/app.css` | 594 | #3A5115 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.apr-empty{padding:40px;color:#3A5115;fo` |
| `assets/delicare/css/app.css` | 604 | #067647 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.apr-res{font-weight:600}.apr-res.okf{color:#067647}.a` |
| `assets/delicare/css/app.css` | 605 | #263238 | color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `.ink{color:var(--ink,#263238)}.` |
| `assets/delicare/css/app.css` | 634 | #263238 | color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `.d360-steps li.cur{color:var(--ink,#263238);f` |
| `assets/delicare/css/app.css` | 644 | #5E7F2E | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `dc-chart-tbl{background:none;border:0;padding:2px 4px;color:#5E7F2E;fo` |
| `assets/delicare/css/app.css` | 678 | #3F5A17 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.fw-step .s1{background:#EFF5E5;color:#3F5A17}.f` |
| `assets/delicare/css/app.css` | 696 | #3F5A17 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.fw-q.pub{border-color:#B9CB97;background:#EFF5E5;color:#3F5A17}` |
| `assets/delicare/css/app.css` | 727 | #1E2620 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.pp-table th b{display:block;font-size:13px;color:#1E2620}.p` |
| `assets/delicare/css/app.css` | 727 | #1E2620 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `rgin-top:4px}.pp-table th.pp-today{background:#EEF4E3;color:#1E2620}` |
| `assets/delicare/css/app.css` | 743 | #3F5A17 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ow-chip.ok{border-color:#B9CB97;background:#EFF5E5;color:#3F5A17}` |
| `assets/delicare/css/app.css` | 777 | #4F6B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `ze:20px;line-height:1.3;white-space:nowrap}.rc-m b.ok{color:#4F6B1F}.r` |
| `assets/delicare/css/app.css` | 798 | #1E2620 | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `tween;align-items:center;gap:10px;flex-wrap:wrap;background:#1E2620;co` |
| `assets/delicare/css/app.css` | 810 | #3F7A1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.mw-fc.good .small{color:#3F7A1F}.m` |
| `assets/delicare/css/app.css` | 821 | #3F7A1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.mw-ok{color:#3F7A1F;fo` |
| `assets/delicare/css/app.css` | 829 | #3F5A17 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `-block;margin-left:4px;font-size:10px;font-weight:700;color:#3F5A17;ba` |
| `assets/delicare/css/app.css` | 841 | #3F5A17 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.on{background:var(--green-soft);border-color:#B9CB97;color:#3F5A17;fo` |
| `assets/delicare/css/app.css` | 869 | #4F6E1E | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.k-approve{background:#E3EFD0;color:#4F6E1E}` |
| `assets/delicare/css/app.css` | 878 | #3F5A17 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `ive{background:var(--green-soft);border-color:#B9CB97;color:#3F5A17;fo` |
| `assets/delicare/css/app.css` | 914 | #3F5A17 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `rp-it.on{background:var(--green-soft);font-weight:600;color:#3F5A17}` |
| `assets/delicare/css/app.css` | 963 | #3F5A17 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `or:pointer;color:#6b756e}.seg-b.on{background:#EFF5E5;color:#3F5A17;fo` |
| `assets/delicare/css/app.css` | 977 | #1E2620 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `n;text-overflow:ellipsis;border:1px solid transparent;color:#1E2620;te` |
| `assets/delicare/css/app.css` | 987 | #1E2620 | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `position:absolute;top:-3px;bottom:-3px;width:2px;background:#1E2620}` |
| `assets/delicare/css/app.css` | 1040 | #2E7D32 | accent-color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `t { width: 34px; height: 18px; accent-color: var(--primary, #2e7d32);` |
| `assets/delicare/css/app.css` | 1072 | #3A5115 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-tab:hover { color: #3A5115; }` |
| `assets/delicare/css/app.css` | 1073 | #3A5115 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-tab.on { color: #3A5115; f` |
| `assets/delicare/css/app.css` | 1073 | #4F6B1F | border-bottom-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `on { color: #3A5115; font-weight: 600; border-bottom-color: #4F6B1F; }` |
| `assets/delicare/css/app.css` | 1074 | #A12B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-cnt { background: #FDECEA; color: #A12B1F; b` |
| `assets/delicare/css/app.css` | 1076 | #3F8A1C | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `{ width: 8px; height: 8px; border-radius: 50%; background: #3F8A1C; }` |
| `assets/delicare/css/app.css` | 1080 | #3F8A1C | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-dot.ok { background: #3F8A1C; }` |
| `assets/delicare/css/app.css` | 1082 | #2E6B12 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-chip.ok { color: #2E6B12; b` |
| `assets/delicare/css/app.css` | 1085 | #A12B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-chip.hot { color: #A12B1F; b` |
| `assets/delicare/css/app.css` | 1092 | #4F6B1F | border-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-tile.on { border-color: #4F6B1F; b` |
| `assets/delicare/css/app.css` | 1099 | #A12B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-group.hot h2 { color: #A12B1F; }` |
| `assets/delicare/css/app.css` | 1103 | #3A5115 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `h h2 { margin: 0; font-size: 13px; font-weight: 600; color: #3A5115; }` |
| `assets/delicare/css/app.css` | 1104 | #4F6B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `e: 12px; text-decoration: none; white-space: nowrap; color: #4F6B1F; }` |
| `assets/delicare/css/app.css` | 1114 | #4F6B1F | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `%; border-radius: 999px; background: linear-gradient(90deg, #4F6B1F, #` |
| `assets/delicare/css/app.css` | 1124 | #4F6B1F | box-shadow | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-row.on { background: #F4F8EC; box-shadow: inset 3px 0 0 #4F6B1F; }` |
| `assets/delicare/css/app.css` | 1128 | #36402B | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-desc { color: #36402B; l` |
| `assets/delicare/css/app.css` | 1134 | #36402B | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `9px; border: 1px solid #DCE6CF; background: #F6F8F2; color: #36402B; f` |
| `assets/delicare/css/app.css` | 1145 | #4F6B1F | box-shadow | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-ag.on { background: #F4F8EC; box-shadow: inset 3px 0 0 #4F6B1F; }` |
| `assets/delicare/css/app.css` | 1150 | #4F6B1F | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-msg.me { align-self: flex-end; background: #4F6B1F; c` |
| `assets/delicare/css/app.css` | 1150 | #4F6B1F | border-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `: flex-end; background: #4F6B1F; color: #fff; border-color: #4F6B1F; b` |
| `assets/delicare/css/app.css` | 1153 | #4F6B1F | border-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-asks button.on { border-color: #4F6B1F; b` |
| `assets/delicare/css/app.css` | 1161 | #4F6B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `; margin-top: 8px; } .ac-src span { font-size: 11px; color: #4F6B1F; b` |
| `assets/delicare/css/app.css` | 1170 | #36402B | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `er-radius: 999px; font-size: 13px; background: #fff; color: #36402B; b` |
| `assets/delicare/css/app.css` | 1172 | #3F8A1C | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `n i { background: #D69A12; } .ac-fchip.done i { background: #3F8A1C; }` |
| `assets/delicare/css/app.css` | 1173 | #1C2414 | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-fchip.on { background: #1C2414; c` |
| `assets/delicare/css/app.css` | 1173 | #1C2414 | border-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `-fchip.on { background: #1C2414; color: #fff; border-color: #1C2414; }` |
| `assets/delicare/css/app.css` | 1179 | #1C2414 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-task, .ac-task b, .ac-task .ac-todo div { color: #1C2414; f` |
| `assets/delicare/css/app.css` | 1182 | #3F8A1C | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `-sev.warn { background: #D69A12; } .ac-sev.ok { background: #3F8A1C; }` |
| `assets/delicare/css/app.css` | 1183 | #4F6B1F | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `er-radius: 8px; padding: 4px 10px; color: #fff; background: #4F6B1F; }` |
| `assets/delicare/css/app.css` | 1196 | #4F6B1F | border-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.hot { border-color: #F3C2BC; } .ac-step.on { border-color: #4F6B1F; b` |
| `assets/delicare/css/app.css` | 1197 | #36402B | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-step-n { font-size: 13px; line-height: 1.4; color: #36402B; o` |
| `assets/delicare/css/app.css` | 1198 | #A12B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-step-n.hot { color: #A12B1F; }` |
| `assets/delicare/css/app.css` | 1233 | #4F6B1F | border-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.dx-cal:focus-within { border-color: #4F6B1F; b` |
| `assets/delicare/css/app.css` | 1244 | #2E6B12 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.rp-state.ok { color: #2E6B12; b` |
| `assets/delicare/css/app.css` | 1251 | #3A5115 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.rp-menu button.pri { font-weight: 600; color: #3A5115; }` |
| `assets/delicare/css/app.css` | 1263 | #2E6B12 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.rp-good { color: #2E6B12; f` |
| `assets/delicare/css/app.css` | 1263 | #A12B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `good { color: #2E6B12; font-weight: 600; } .rp-bad { color: #A12B1F; f` |
| `assets/delicare/css/app.css` | 1280 | #2E4410 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `b tr.key td { font-weight: 700; background: #EEF4E4; color: #2E4410; }` |
| `assets/delicare/css/app.css` | 1281 | #36402B | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.rp-tb tr.lv1 td { font-size: 13px; color: #36402B; }` |
| `assets/delicare/css/app.css` | 1288 | #36402B | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `gap: 8px 24px; padding: 12px 16px; font-size: 13px; color: #36402B; b` |
| `assets/delicare/css/app.css` | 1301 | #3A5115 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.rp-tabs button.on { color: #3A5115; f` |
| `assets/delicare/css/app.css` | 1301 | #4F6B1F | border-bottom-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `on { color: #3A5115; font-weight: 600; border-bottom-color: #4F6B1F; }` |
| `assets/delicare/css/app.css` | 1305 | #4F6B1F | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `: 0; top: 1px; height: 7px; border-radius: 3px; background: #4F6B1F; }` |
| `assets/delicare/css/app.css` | 1331 | #263238 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `max-width: 860px; font-size: 15px; line-height: 1.7; color: #263238; o` |
| `assets/delicare/css/app.css` | 1353 | #3A5115 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.mc-tabs button.on { color: #3A5115; f` |
| `assets/delicare/css/app.css` | 1353 | #4F6B1F | border-bottom-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `on { color: #3A5115; font-weight: 700; border-bottom-color: #4F6B1F; }` |
| `assets/delicare/css/app.css` | 1360 | #4F6B1F | border-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.mc-chips .chip.active { border-color: #4F6B1F; b` |
| `assets/delicare/css/app.css` | 1360 | #3A5115 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `active { border-color: #4F6B1F; background: #EFF5E5; color: #3A5115; f` |
| `assets/delicare/css/app.css` | 1369 | #4F6B1F | box-shadow | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `mc-row.sel { background: #EFF5E5; box-shadow: inset 3px 0 0 #4F6B1F; }` |
| `assets/delicare/css/app.css` | 1372 | #4F6B1F | box-shadow | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.mc-row.drop-before { box-shadow: inset 0 3px 0 #4F6B1F; }` |
| `assets/delicare/css/app.css` | 1373 | #4F6B1F | box-shadow | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.mc-row.drop-after { box-shadow: inset 0 -3px 0 #4F6B1F; }` |
| `assets/delicare/css/app.css` | 1376 | #3A5115 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `border: 0; border-radius: 6px; background: #EFF5E5; color: #3A5115; f` |
| `assets/delicare/css/app.css` | 1379 | #4F6B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.mc-gi { display: inline-flex; color: #4F6B1F; f` |
| `assets/delicare/css/app.css` | 1397 | #263238 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `display: flex; align-items: center; font-size: 14px; color: #263238; }` |
| `assets/delicare/css/app.css` | 1402 | #4F6B1F | border-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.mc-ic.on { border-color: #4F6B1F; b` |
| `assets/delicare/css/app.css` | 1402 | #3A5115 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `-ic.on { border-color: #4F6B1F; background: #EFF5E5; color: #3A5115; b` |
| `assets/delicare/css/app.css` | 1402 | #4F6B1F | box-shadow | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `background: #EFF5E5; color: #3A5115; box-shadow: 0 0 0 1px #4F6B1F; }` |
| `assets/delicare/css/app.css` | 1405 | #4F6B1F | accent-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.mc-switch input { width: 20px; height: 20px; accent-color: #4F6B1F; }` |
| `assets/delicare/css/app.css` | 1418 | #3A5115 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.mc-prev-i.on { background: #EFF5E5; color: #3A5115; f` |
| `assets/delicare/css/app.css` | 1421 | #4F6B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.linkbtn { border: 0; background: none; padding: 0; color: #4F6B1F; f` |
| `assets/delicare/css/app.css` | 1444 | #2E6B12 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.aa-tag.t-ok { background: #E9F3DF; color: #2E6B12; }` |
| `assets/delicare/css/app.css` | 1444 | #A12B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `lor: #8A5A00; } .aa-tag.t-bad { background: #FDECEA; color: #A12B1F; }` |
| `assets/delicare/css/app.css` | 1446 | #36402B | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `f; font: inherit; font-size: 13px; font-weight: 600; color: #36402B; c` |
| `assets/delicare/css/app.css` | 1447 | #1C2414 | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-seg button.on { background: #1C2414; c` |
| `assets/delicare/css/app.css` | 1489 | #36402B | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `; padding: 6px 11px; font: inherit; font-size: 12px; color: #36402B; c` |
| `assets/delicare/css/app.css` | 1502 | #1C2414 | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `on: absolute; right: 66px; white-space: nowrap; background: #1C2414; c` |
| `assets/delicare/css/app.css` | 1513 | #4F6B1F | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.as-me { align-self: flex-end; background: #4F6B1F; c` |
| `assets/delicare/css/app.css` | 1531 | #3F6420 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `ight: 38px; border-radius: 50%; background: #E7EEDC; color: #3F6420; d` |
| `assets/delicare/css/app.css` | 1536 | #4F6B1F | border-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.pw-opt.primary { border-color: #4F6B1F; b` |
| `assets/delicare/css/app.css` | 1541 | #3F6420 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.pw-rules span.ok { color: #3F6420; }` |
| `assets/delicare/css/app.css` | 1581 | #1C2414 | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.bm .bm-chip.on { background: #1C2414; b` |
| `assets/delicare/css/app.css` | 1581 | #1C2414 | border-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.bm .bm-chip.on { background: #1C2414; border-color: #1C2414; c` |
| `assets/delicare/css/app.css` | 1606 | #4F6B1F | color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `.bm .lk, .bm-dlg .lk { color: var(--primary, #4F6B1F);` |
| `assets/delicare/css/app.css` | 1613 | #1C2414 | color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `.bm .bm-r2 b { color: var(--ink, #1C2414);` |
| `assets/delicare/css/app.css` | 1670 | #3D7A1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ai3-tag.t-grn { background: #EAF4E2; color: #3D7A1F; }` |
| `assets/delicare/css/app.css` | 1683 | #2C5A16 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `dius: 12px; padding: 10px 14px; background: #EAF4E2; color: #2C5A16; f` |
| `assets/delicare/css/app.css` | 1960 | #4F6B1F | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `g-logo{width:44px;height:44px;border-radius:12px;background:#4F6B1F;co` |
| `assets/delicare/css/app.css` | 1984 | #2C5A16 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.gp-acc.ok{background:#E8F3DD;color:#2C5A16}.g` |
| `assets/delicare/css/app.css` | 1998 | #4F6B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `dding:0;border-radius:50%;border:0;background:#EEF3E4;color:#4F6B1F;fo` |
| `assets/delicare/css/app.css` | 1999 | #4F6B1F | outline | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `{background:#E2EBD3}.vc-mic:focus-visible{outline:2px solid #4F6B1F;ou` |
| `assets/delicare/css/app.css` | 2007 | #3D7A1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.vc-hint .vc-ok{color:#3D7A1F;fo` |
| `assets/delicare/css/app.css` | 2016 | #4F6B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `ne}.vc-spk.on{background:#EEF3E4;border-color:#C9D7B0;color:#4F6B1F;fo` |
| `assets/delicare/css/app.css` | 2018 | #4F6B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `ng:0 12px;border:1px solid #C9D7B0;background:#EEF3E4;color:#4F6B1F;cu` |
| `assets/delicare/css/app.css` | 2053 | #4F6E1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ow3-tag.g{background:#EFF5E5;color:#4F6E1F}` |
| `assets/delicare/css/app.css` | 2058 | #4F6E1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ow3-prog .done .k{background:#EFF5E5;color:#4F6E1F}.o` |
| `assets/delicare/css/app.css` | 2058 | #263238 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `ne .k{background:#EFF5E5;color:#4F6E1F}.ow3-prog .cur{color:#263238;fo` |
| `assets/delicare/css/app.css` | 2059 | #263238 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ow3-prog b{color:#263238}` |
| `assets/delicare/css/app.css` | 2060 | #263238 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `line)}.ow3-stat:first-child{margin-left:0}.ow3-stat b{color:#263238;fo` |
| `assets/delicare/css/app.css` | 2062 | #263238 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `0 12px;min-height:36px;font-size:13px;background:#fff;color:#263238;cu` |
| `assets/delicare/css/app.css` | 2063 | #263238 | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ow3-chip.on{background:#263238;co` |
| `assets/delicare/css/app.css` | 2063 | #263238 | border-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ow3-chip.on{background:#263238;color:#fff;border-color:#263238}` |
| `assets/delicare/css/app.css` | 2070 | #3F5A17 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ow3-v.ok{background:#EFF5E5;color:#3F5A17;bo` |
| `assets/delicare/css/app.css` | 2141 | #4F6E1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.od-dev{color:#C2571A}.od-ok{color:#4F6E1F}` |
| `assets/delicare/css/app.css` | 2302 | #263238 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.dp-stats b{display:block;font-size:17px;color:#263238;ma` |
| `assets/delicare/css/app.css` | 2321 | #263238 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.dc-side-collapse:hover{background:#EFF5E5;color:#263238}` |
| `assets/delicare/css/app.css` | 2330 | #263238 | color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `.rt-res b{color:var(--text,#263238)}` |
| `assets/delicare/css/app.css` | 2364 | #3E5A12 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.rt-nb.a{background:#DDEDC4;color:#3E5A12}` |
| `assets/delicare/css/app.css` | 2367 | #3E5A12 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.rt-add{color:#3E5A12}.r` |
| `assets/delicare/css/app.css` | 2368 | #4F6B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.rt-up{color:#B42318}.rt-dn{color:#4F6B1F}` |
| `assets/delicare/css/app.css` | 2372 | #263238 | color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `art;gap:8px;font-size:14px;font-weight:400;color:var(--text,#263238)}` |
| `assets/delicare/css/app.css` | 2397 | #1E7A3A | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `5;color:#B45309}.rcv8 .rcv-pill.ok{background:#E7F5EC;color:#1E7A3A}` |
| `assets/delicare/css/app.css` | 2429 | #1E7A3A | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.rcv-dok{color:#1E7A3A;fo` |
| `assets/delicare/css/app.css` | 2462 | #4E6B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ks-chip.g{background:#EFF5E5;color:#4E6B1F;cu` |
| `assets/delicare/css/app.css` | 2466 | #1E7A3A | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ks-in{color:#1E7A3A}.k` |
| `assets/delicare/css/app.css` | 2644 | #5C6650 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `4px;border:0;border-radius:8px;background:transparent;color:#5C6650;fo` |
| `assets/delicare/css/app.css` | 2645 | #1F2A14 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.cf-type-b.on{background:#fff;color:#1F2A14;fo` |
| `assets/delicare/css/app.css` | 2662 | #3E4834 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `7F0;text-align:left;padding:10px 12px;font-weight:600;color:#3E4834;bo` |
| `assets/delicare/css/app.css` | 2666 | #1F2A14 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `us:6px;padding:7px 8px;min-height:36px;font-size:13px;color:#1F2A14;ba` |
| `assets/delicare/css/app.css` | 2671 | #5C6650 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `adius:999px;border:1px dashed #CDD3C3;background:#fff;color:#5C6650;fo` |
| `assets/delicare/css/app.css` | 2677 | #3E4834 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `isplay:flex;align-items:center;gap:8px;font-size:13px;color:#3E4834;ma` |
| `assets/delicare/css/app.css` | 2692 | #263238 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `i-steps li.on{border-color:#91AF42;background:#EFF5E5;color:#263238;fo` |
| `assets/delicare/css/app.css` | 2705 | #4F6A14 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ci-msg.ok{background:#EFF5E5;color:#4F6A14;ma` |
| `assets/delicare/css/app.css` | 2712 | #3F5A14 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `near.ck-green{background:#EFF5E5;border-color:#CFE0AE;color:#3F5A14}` |
| `assets/delicare/css/app.css` | 2746 | #5C7A28 | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.dc-tabbar .tb-ck:active{background:#5C7A28}.d` |
| `assets/delicare/css/app.css` | 2908 | #263238 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `block;min-width:58px;text-align:right;font-weight:700;color:#263238;pa` |
| `assets/delicare/css/app.css` | 2919 | #4F6B1F | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `ex; align-items: center; gap: 10px; font-size: 14px; color: #4F6B1F; f` |
| `assets/delicare/css/app.css` | 2936 | #567321 | outline | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `l-ib:focus-visible,.tl-send:focus-visible{outline:2px solid #567321;ou` |
| `assets/delicare/css/app.css` | 2944 | #2E6B12 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `hover{background:#EAEFE2}.aa-ib.on{background:#E9F3DF;color:#2E6B12}` |
| `assets/delicare/css/app.css` | 2949 | #567321 | border-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.tl-box:focus-within{border-color:#567321}` |
| `assets/delicare/css/app.css` | 2952 | #567321 | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `idth:38px;height:36px;border-radius:9px;border:0;background:#567321;co` |
| `assets/delicare/css/app.css` | 2960 | #263238 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.tl-pop.on{display:block}.tl-pop,.tl-pop .tl-li{color:#263238}.t` |
| `assets/delicare/css/app.css` | 2965 | #F3F6EE | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.tl-li:hover{background:#F3F6EE}.t` |
| `assets/delicare/css/app.css` | 2965 | #567321 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `hover{background:#F3F6EE}.tl-li.on{background:#EFF5E5;color:#567321;fo` |
| `assets/delicare/css/app.css` | 2971 | #263238 | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.tl-chips .on{background:#263238;co` |
| `assets/delicare/css/app.css` | 2971 | #263238 | border-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.tl-chips .on{background:#263238;color:#fff;border-color:#263238}` |
| `assets/delicare/css/app.css` | 2994 | #567321 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.af-chip b{min-width:0}.af-chip svg{flex:none;color:#567321}` |
| `assets/delicare/css/app.css` | 2996 | #567321 | border-top-color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `ht:16px;flex:none;border:2px solid #CFD8C3;border-top-color:#567321;bo` |
| `assets/delicare/css/app.css` | 3000 | #567321 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.af-lnk{border:0;background:none;padding:0;color:#567321;fo` |
| `assets/delicare/css/app.css` | 3019 | #2E6B12 | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `50%; margin-left: 10px; vertical-align: middle; background: #2E6B12; b` |
| `assets/delicare/css/app.css` | 3021 | #A12B1F | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.ac-hdot.bad { background: #A12B1F; b` |
| `assets/delicare/css/app.css` | 3046 | #5E8126 | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `er-radius:18px;color:#fff;background:linear-gradient(135deg,#5E8126 0%` |
| `assets/delicare/css/app.css` | 3046 | #46641A | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `8px;color:#fff;background:linear-gradient(135deg,#5E8126 0%,#46641A 10` |
| `assets/delicare/css/app.css` | 3056 | #5E8126 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `px;padding:10px;border-radius:14px;background:#EFF5E5;color:#5E8126}` |
| `assets/delicare/css/app.css` | 3059 | #F3F6EE | background | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `ter;padding:12px 6px;border:0;border-radius:14px;background:#F3F6EE}` |
| `assets/delicare/css/app.css` | 3081 | #263238 | color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `adius:10px;background:#EEF1E9;font:inherit;color:var(--text,#263238);t` |
| `assets/delicare/css/app.css` | 3183 | #5E8126 | color | Đổi | ghi đè sinh trong net.css (app.css không sửa) | `.dc-tabbar .tb-i.on .i{color:#5E8126;tr` |
| `assets/delicare/css/net.css` | 12 | #4F6B1F | --net-btn | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--net-btn:#4F6B1F;--` |
| `assets/delicare/css/net.css` | 12 | #3F5718 | --net-btn-h | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--net-btn:#4F6B1F;--net-btn-h:#3F5718;` |
| `assets/delicare/css/net.css` | 13 | #B84F06 | --net-orange | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--net-orange:#B84F06;--` |
| `assets/delicare/css/net.css` | 13 | #9A4205 | --net-orange-h | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--net-orange:#B84F06;--net-orange-h:#9A4205;` |
| `assets/delicare/css/net.css` | 14 | #55625A | --net-muted | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--net-muted:#55625A;--` |
| `assets/delicare/css/net.css` | 14 | #45514A | biến | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--net-muted:#55625A;--net-muted2:#45514A;` |
| `assets/delicare/css/net.css` | 15 | #263238 | --net-ink | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--net-ink:#263238;--` |
| `assets/delicare/css/net.css` | 15 | #1C2414 | --net-ink-strong | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--net-ink:#263238;--net-ink-strong:#1C2414;` |
| `assets/delicare/css/net.css` | 16 | #3F5A17 | --net-green-t | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--net-green-t:#3F5A17;--` |
| `assets/delicare/css/net.css` | 16 | #A84A06 | --net-orange-t | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--net-green-t:#3F5A17;--net-orange-t:#A84A06;--` |
| `assets/delicare/css/net.css` | 16 | #FFF1E3 | --net-orange-bg | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `-net-green-t:#3F5A17;--net-orange-t:#A84A06;--net-orange-bg:#FFF1E3;--` |
| `assets/delicare/css/net.css` | 16 | #A12B1F | --net-red-t | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `;--net-orange-t:#A84A06;--net-orange-bg:#FFF1E3;--net-red-t:#A12B1F;--` |
| `assets/delicare/css/net.css` | 16 | #2F5F8C | --net-blue-t | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `06;--net-orange-bg:#FFF1E3;--net-red-t:#A12B1F;--net-blue-t:#2F5F8C;--` |
| `assets/delicare/css/net.css` | 16 | #5A3F92 | --net-purple-t | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `1E3;--net-red-t:#A12B1F;--net-blue-t:#2F5F8C;--net-purple-t:#5A3F92;` |
| `assets/delicare/css/net.css` | 17 | #55625A | --net-chart-muted | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--net-chart-muted:#55625A;--` |
| `assets/delicare/css/net.css` | 17 | #D5DCCB | --net-line | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--net-chart-muted:#55625A;--net-line:#D5DCCB;--` |
| `assets/delicare/css/net.css` | 17 | #B9C2AE | --net-input-line | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `net-chart-muted:#55625A;--net-line:#D5DCCB;--net-input-line:#B9C2AE;--` |
| `assets/delicare/css/net.css` | 17 | #5F6B63 | --net-placeholder | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `net-line:#D5DCCB;--net-input-line:#B9C2AE;--net-placeholder:#5F6B63;--` |
| `assets/delicare/css/net.css` | 17 | #F3F6EE | --net-head-bg | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `-input-line:#B9C2AE;--net-placeholder:#5F6B63;--net-head-bg:#F3F6EE;` |
| `assets/delicare/css/net.css` | 19 | #55625A | --muted | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--muted:#55625A;--` |
| `assets/delicare/css/net.css` | 19 | #55625A | --dc-muted | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--muted:#55625A;--dc-muted:#55625A;--` |
| `assets/delicare/css/net.css` | 19 | #4F6B1F | --green-dark | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--muted:#55625A;--dc-muted:#55625A;--green-dark:#4F6B1F;--` |
| `assets/delicare/css/net.css` | 19 | #4F6B1F | --primary-dark | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `625A;--dc-muted:#55625A;--green-dark:#4F6B1F;--primary-dark:#4F6B1F;--` |
| `assets/delicare/css/net.css` | 19 | #3F5718 | --primary-hover | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--green-dark:#4F6B1F;--primary-dark:#4F6B1F;--primary-hover:#3F5718;--` |
| `assets/delicare/css/net.css` | 19 | #4F6B1F | --dc-green-dark | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `rimary-dark:#4F6B1F;--primary-hover:#3F5718;--dc-green-dark:#4F6B1F;` |
| `assets/delicare/css/net.css` | 20 | #55625A | --kpi-label | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--kpi-label:#55625A;--` |
| `assets/delicare/css/net.css` | 20 | #55625A | --kpi-sub | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `--kpi-label:#55625A;--kpi-sub:#55625A;` |
| `assets/delicare/css/net.css` | 30 | #36402B | color | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `):not(.primary):not(.orange):not(.ghost):not(.danger){color:#36402B;bo` |
| `assets/delicare/css/net.css` | 79 | #5E8126 | i | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `/* Trang chủ điện thoại: dải chào #F2F5EE trên #5E8126 (4` |
| `assets/delicare/css/net.css` | 80 | #4F6B1F | background | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `net body.dc-body .hm-hero{background:linear-gradient(135deg,#4F6B1F 0%` |
| `assets/delicare/css/net.css` | 80 | #3F5718 | background | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `-body .hm-hero{background:linear-gradient(135deg,#4F6B1F 0%,#3F5718 10` |
| `assets/delicare/css/net.css` | 82 | #5F6B63 | background | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `body.dc-body :is(.hm-root,.ckp-modal) .hm-ch .ci{background:#5F6B63}` |
| `assets/delicare/css/net.css` | 103 | #55625A | color | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `html.net body.dc-body .pl-grid td.cel-g{color:#55625A}` |
| `assets/delicare/css/net.css` | 104 | #55625A | color | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `html.net body.dc-body .dc-boot .text-muted{color:#55625A}` |
| `assets/delicare/css/net.css` | 105 | #A84A06 | color | Đổi | biến khối 1 / quy tắc viết tay net.css (NET-FIX-2.1) | `html.net body.dc-body .demo-ribbon{color:#A84A06}` |
| `assets/delicare/css/net.css` | 136 | #B84F06 | background | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `net body.dc-body .dc-toast.warn{background:var(--net-orange,#B84F06)}` |
| `assets/delicare/js/core/ui.js` | 872 | #29352D | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `if (t && t.t) { ctx.fillStyle = t.c \|\| '#29352D';` |
| `assets/delicare/js/core/ui.js` | 872 | #29352D | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `w : el.x + 6; ctx.fillStyle = px < el.x ? '#fff' : (t.c \|\| '#29352D'` |
| `assets/delicare/js/core/ui.js` | 879 | #29352D | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `; c.ctx.textAlign = 'center'; c.ctx.fillStyle = o.color \|\| '#29352D'` |
| `assets/delicare/js/core/ui.js` | 881 | #29352D | biểu đồ | Giữ | chữ / màu vẽ trên canvas biểu đồ (D-226 h) | `family = cs.fontFamily \|\| 'sans-serif', ink = cs.color \|\| '#29352D` |
| `assets/delicare/js/modules/account-create.js` | 73 | #2E4410 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `r;gap:6px;border:1px solid #B9CB9A;background:#F4F8EC;color:#2E4410;bo` |
| `assets/delicare/js/modules/account-create.js` | 78 | #4F6B1F | border-color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `in:0}.gp-g:hover{border-color:#B9CB9A}.gp-g.on{border-color:#4F6B1F;ba` |
| `assets/delicare/js/modules/account-create.js` | 79 | #4F6B1F | accent-color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.gp-g input{margin-top:3px;accent-color:#4F6B1F}` |
| `assets/delicare/js/modules/account-create.js` | 81 | #3A5115 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `34px;height:34px;border-radius:50%;background:#EEF4E4;color:#3A5115;fo` |
| `assets/delicare/js/modules/account-create.js` | 84 | #2E6B12 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `er;flex-wrap:wrap}.ac-un input{max-width:240px}.ac-ok{color:#2E6B12}.a` |
| `assets/delicare/js/modules/account-create.js` | 84 | #A12B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `un input{max-width:240px}.ac-ok{color:#2E6B12}.ac-bad{color:#A12B1F}` |
| `assets/delicare/js/modules/admin-org.js` | 208 | #4F6B1F | biểu đồ | Giữ | đường nối sơ đồ tổ chức (SVG) | `const col = q => (q.p.id === anchor.id ? '#4F6B1F' :` |
| `assets/delicare/js/modules/ai-assist.js` | 174 | #4F6B1F | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `.code === code) \|\| { code, name: code, short: code, color: '#4F6B1F'` |
| `assets/delicare/js/modules/ai-assist.js` | 337 | #4F6B1F | svg | Giữ | thuộc tính SVG của biểu tượng / hình bản đồ | `a-hidden="true"><line x1="20" y1="3" x2="20" y2="9" stroke="#4F6B1F" s` |
| `assets/delicare/js/modules/ai-assist.js` | 337 | #4F6B1F | svg | Giữ | thuộc tính SVG của biểu tượng / hình bản đồ | `B1F" stroke-width="2"/><circle cx="20" cy="3" r="2.5" fill="#4F6B1F"/>` |
| `assets/delicare/js/modules/ai-assist.js` | 337 | #4F6B1F | svg | Giữ | thuộc tính SVG của biểu tượng / hình bản đồ | `"7" y="9" width="26" height="22" rx="9" fill="#fff" stroke="#4F6B1F" s` |
| `assets/delicare/js/modules/ai-assist.js` | 337 | #1F2A1A | svg | Giữ | thuộc tính SVG của biểu tượng / hình bản đồ | `2"/><rect x="11" y="14" width="18" height="10" rx="5" fill="#1F2A1A"/>` |
| `assets/delicare/js/modules/ai.js` | 54 | #4F6B1F | style nội tuyến | Đổi | màu trong biểu thức JS (dùng cho style nội tuyến) → sửa tay ở 2.2 | `n class="ac-ring ${on ? '' : 'off'}" style="--c:${esc(c \|\| '#4F6B1F'` |
| `assets/delicare/js/modules/ai.js` | 54 | #1F2A1A | svg | Giữ | thuộc tính SVG của biểu tượng / hình bản đồ | `}"/><rect x="11" y="14" width="18" height="10" rx="5" fill="#1F2A1A"/>` |
| `assets/delicare/js/modules/ai.js` | 108 | #2E6B12 | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `n class="muted">–</span>' : '<b style="color:${v >= good ? '#2E6B12' :` |
| `assets/delicare/js/modules/ai.js` | 108 | #A12B1F | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `e="color:${v >= good ? '#2E6B12' : v >= warn ? '#8A5A00' : '#A12B1F'}"` |
| `assets/delicare/js/modules/ai.js` | 111 | #4F6B1F | svg | Giữ | thuộc tính SVG của biểu tượng / hình bản đồ | `ria-hidden="true"><polyline fill="none" stroke="${esc(c \|\| '#4F6B1F'` |
| `assets/delicare/js/modules/ai.js` | 176 | #4F6B1F | background | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `style="width:${Math.round(t.count / max * 100)}%;background:#4F6B1F"><` |
| `assets/delicare/js/modules/ai.js` | 204 | #A12B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `div>' : ''}${r.errorNote ? '<div class="small" style="color:#A12B1F">✕` |
| `assets/delicare/js/modules/ai.js` | 213 | #4F6B1F | style nội tuyến | Đổi | màu trong biểu thức JS (dùng cho style nội tuyến) → sửa tay ở 2.2 | `.round(z.count / maxT * 80)}px;background:${esc(d.color \|\| '#4F6B1F'` |
| `assets/delicare/js/modules/geo-pick.js` | 50 | #4F6B1F | svg | Giữ | thuộc tính SVG của biểu tượng / hình bản đồ | `x="250" cy="85" r="${r}" fill="rgba(79,107,31,.12)" stroke="#4F6B1F" s` |
| `assets/delicare/js/modules/geo-pick.js` | 50 | #4F6B1F | svg | Giữ | thuộc tính SVG của biểu tượng / hình bản đồ | `asharray="2 4"/>' : ''}<circle cx="250" cy="85" r="6" fill="#4F6B1F" s` |
| `assets/delicare/js/modules/geo-pick.js` | 50 | #1C2414 | svg | Giữ | thuộc tính SVG của biểu tượng / hình bản đồ | `16, 85 - r - 8)}" text-anchor="middle" font-size="12" fill="#1C2414">$` |
| `assets/delicare/js/modules/help.js` | 18 | #3A5115 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.hp-tabs button.on{background:#EEF4E4;color:#3A5115}` |
| `assets/delicare/js/modules/help.js` | 20 | #3A5115 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `26px;height:26px;border-radius:50%;background:#EEF4E4;color:#3A5115;fo` |
| `assets/delicare/js/modules/help.js` | 25 | #4F6B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `r-radius:50%;border:1px solid #C9D6B5;background:#fff;color:#4F6B1F;fo` |
| `assets/delicare/js/modules/help.js` | 27 | #4F6B1F | background | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `adding:5px 12px;cursor:pointer}.hl-tog button.on{background:#4F6B1F;co` |
| `assets/delicare/js/modules/help.js` | 27 | #4F6B1F | border-color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `hl-tog button.on{background:#4F6B1F;color:#fff;border-color:#4F6B1F}` |
| `assets/delicare/js/modules/hr-attendance.js` | 14 | #3F5A17 | style nội tuyến | Đổi | màu trong biểu thức JS (dùng cho style nội tuyến) → sửa tay ở 2.2 | `const SYM = { '✓': ['#eef6e8', '#3F5A17'],` |
| `assets/delicare/js/modules/hr-shift.js` | 62 | #3F5A17 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `(d, i) => '<th style="text-align:center;${d === t0 ? 'color:#3F5A17' :` |
| `assets/delicare/js/modules/hr-shift.js` | 65 | #3F5A17 | style nội tuyến | Đổi | màu trong biểu thức JS (dùng cho style nội tuyến) → sửa tay ở 2.2 | `r:${t.required == null ? '#6b756e' : t.short ? '#b42318' : '#3F5A17'}"` |
| `assets/delicare/js/modules/kho-work.js` | 30 | #435F17 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.kw-chip.on{background:#EFF5E5;border-color:#91AF42;color:#435F17;fo` |
| `assets/delicare/js/modules/kho-work.js` | 231 | #4F7A22 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `2}.ko-ca .td{color:#93500A;font-weight:600}.ko-ca .ok{color:#4F7A22;fo` |
| `assets/delicare/js/modules/kho-work.js` | 233 | #3F5F1D | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `size:13px;border:1px solid #D8E8C2;background:#F4F9EE;color:#3F5F1D}.k` |
| `assets/delicare/js/modules/kho-work.js` | 234 | #4C6A1C | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.ko-lk{border:0;background:none;padding:0;color:#4C6A1C;fo` |
| `assets/delicare/js/modules/kho-work.js` | 238 | #4F7A22 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `p:0;background:#fff;padding:10px 12px;text-align:left;color:#4F7A22;fo` |
| `assets/delicare/js/modules/kho-work.js` | 240 | #263238 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `ight:700;background:#E9EDE5;color:#59665D}.ko-st .cur{color:#263238;fo` |
| `assets/delicare/js/modules/label-queue.js` | 19 | #263238 | border | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `o-fill,minmax(190px,1fr));gap:10px}.lq-tag{border:2px solid #263238;bo` |
| `assets/delicare/js/modules/log-dispatch.js` | 25 | #4E6B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `-ca button.on{background:#EFF5E5;border-color:#91AF42;color:#4E6B1F}` |
| `assets/delicare/js/modules/log-dispatch.js` | 29 | #3F5A17 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.lp-cell.p{background:#EEF6E8;border-color:#B9D79E;color:#3F5A17}.l` |
| `assets/delicare/js/modules/log-plan.js` | 29 | #4E6B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `n,.gp-chip.on{background:#EFF5E5;border-color:#91AF42;color:#4E6B1F}.g` |
| `assets/delicare/js/modules/log-today.js` | 41 | #4E6B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `cas button.on{background:#EFF5E5;border-color:#91AF42;color:#4E6B1F}` |
| `assets/delicare/js/modules/log-today.js` | 43 | #4E6B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `-ca button.on{background:#EFF5E5;border-color:#91AF42;color:#4E6B1F}` |
| `assets/delicare/js/modules/log-trip.js` | 25 | #4E6B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `flt button.on{background:#EFF5E5;border-color:#91AF42;color:#4E6B1F}.g` |
| `assets/delicare/js/modules/log-trip.js` | 28 | #4E6B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `x 16px;margin-bottom:12px}.gv-now small{display:block;color:#4E6B1F;fo` |
| `assets/delicare/js/modules/log-trip.js` | 29 | #3B4A2A | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `;font-size:17px;margin:2px 0}.gv-now p{margin:0 0 8px;color:#3b4a2a}.g` |
| `assets/delicare/js/modules/log-trip.js` | 44 | #4E6B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `ize:13px;margin-top:6px;align-items:center}.gv-cks .y{color:#4E6B1F}` |
| `assets/delicare/js/modules/lot-tag.js` | 57 | #3F5A17 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `px;color:#59665D}.lt-seg button.on{background:#EFF5E5;color:#3F5A17;fo` |
| `assets/delicare/js/modules/lot-tag.js` | 60 | #263238 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `0px;padding:6px 12px;background:rgba(255,255,255,.92);color:#263238;fo` |
| `assets/delicare/js/modules/lot-tag.js` | 234 | #263238 | border | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `;gap:10px">' + shown.map(t => '<div style="border:2px solid #263238;bo` |
| `assets/delicare/js/modules/master-import.js` | 19 | #FFF1E3 | background | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `-weight:600;padding:3px 10px;border-radius:999px;background:#FFF1E3;co` |
| `assets/delicare/js/modules/master-import.js` | 19 | #9A4205 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `dding:3px 10px;border-radius:999px;background:#FFF1E3;color:#9A4205;bo` |
| `assets/delicare/js/modules/master-import.js` | 20 | #2F5F8C | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `#content .imp-env.t{background:#F4F8FB;color:#2F5F8C;bo` |
| `assets/delicare/js/modules/master-import.js` | 21 | #D5DCCB | border | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `in:0 0 12px;background:#fff;border:1px solid var(--net-line,#D5DCCB);b` |
| `assets/delicare/js/modules/master-import.js` | 22 | #1C2414 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `0px;min-width:0}#content .imp-next b.t{font-size:16px;color:#1C2414;di` |
| `assets/delicare/js/modules/master-import.js` | 23 | #F3F6EE | background | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `#content .imp table.dt tbody tr.gh td{background:#F3F6EE;pa` |
| `assets/delicare/js/modules/master-import.js` | 25 | #D5DCCB | border | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `x;padding:0;list-style:none;border:1px solid var(--net-line,#D5DCCB);b` |
| `assets/delicare/js/modules/master-import.js` | 26 | #55625A | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `tems:center;gap:9px;padding:11px 14px;font-weight:600;color:#55625A;bo` |
| `assets/delicare/js/modules/master-import.js` | 26 | #D5DCCB | border-right | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `ght:600;color:#55625A;border-right:1px solid var(--net-line,#D5DCCB);m` |
| `assets/delicare/js/modules/master-import.js` | 28 | #45514A | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `r;font-style:normal;font-size:13px;background:#E9EEE1;color:#45514A}` |
| `assets/delicare/js/modules/master-import.js` | 29 | #F3F6EE | background | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `#content .imp-steps li.on{background:#F3F6EE;co` |
| `assets/delicare/js/modules/master-import.js` | 29 | #1C2414 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `#content .imp-steps li.on{background:#F3F6EE;color:#1C2414}#c` |
| `assets/delicare/js/modules/master-import.js` | 29 | #4F6B1F | background | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `F3F6EE;color:#1C2414}#content .imp-steps li.on i{background:#4F6B1F;co` |
| `assets/delicare/js/modules/master-import.js` | 29 | #3F5A17 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `r:#fff}#content .imp-steps li.ok i{background:#DDE8CB;color:#3F5A17}` |
| `assets/delicare/js/modules/master-import.js` | 30 | #B9C2AE | border | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `p:8px;text-align:center;padding:38px 16px;border:2px dashed #B9C2AE;bo` |
| `assets/delicare/js/modules/master-import.js` | 31 | #4F6B1F | border-color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `#content .imp-drop.over{border-color:#4F6B1F;ba` |
| `assets/delicare/js/modules/master-import.js` | 31 | #F3F6EE | background | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `#content .imp-drop.over{border-color:#4F6B1F;background:#F3F6EE}#c` |
| `assets/delicare/js/modules/master-import.js` | 31 | #1C2414 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `ackground:#F3F6EE}#content .imp-drop b{font-size:17px;color:#1C2414}` |
| `assets/delicare/js/modules/master-import.js` | 32 | #D5DCCB | border-bottom | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `-n,5),minmax(0,1fr));border-bottom:1px solid var(--net-line,#D5DCCB)}` |
| `assets/delicare/js/modules/master-import.js` | 33 | #D5DCCB | border-right | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `div{padding:12px 16px;border-right:1px solid var(--net-line,#D5DCCB)}#` |
| `assets/delicare/js/modules/master-import.js` | 34 | #55625A | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `#content .imp-sum span{display:block;font-size:13px;color:#55625A}#c` |
| `assets/delicare/js/modules/master-import.js` | 34 | #1C2414 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `13px;color:#55625A}#content .imp-sum b{font-size:22px;color:#1C2414;fo` |
| `assets/delicare/js/modules/master-import.js` | 35 | #A12B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `#content .imp-sum .r b{color:#A12B1F}#c` |
| `assets/delicare/js/modules/master-import.js` | 35 | #A84A06 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `nt .imp-sum .r b{color:#A12B1F}#content .imp-sum .o b{color:#A84A06}` |
| `assets/delicare/js/modules/master-import.js` | 37 | #D5DCCB | border-top | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `px 16px;background:#fff;border-top:1px solid var(--net-line,#D5DCCB);b` |
| `assets/delicare/js/modules/master-import.js` | 40 | #55625A | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `#content .imp-old{text-decoration:line-through;color:#55625A}` |
| `assets/delicare/js/modules/master-import.js` | 41 | #4F6B1F | background | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `y:block;height:100%;width:35%;border-radius:99px;background:#4F6B1F;an` |
| `assets/delicare/js/modules/master-import.js` | 44 | #F3F6EE | background | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `#content .imp-ok{background:#F3F6EE;bo` |
| `assets/delicare/js/modules/master-import.js` | 48 | #3F5A17 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `#content .imp .good{color:#3F5A17}#c` |
| `assets/delicare/js/modules/master-import.js` | 48 | #A12B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `#content .imp .good{color:#3F5A17}#content .imp .bad{color:#A12B1F}#c` |
| `assets/delicare/js/modules/master-import.js` | 48 | #A84A06 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `ontent .imp .bad{color:#A12B1F}#content .imp b.orange{color:#A84A06}` |
| `assets/delicare/js/modules/master-import.js` | 57 | #F3F6EE | background | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `#content .imp .table.dt.dt-card tr.gh{background:#F3F6EE}#c` |
| `assets/delicare/js/modules/master-import.js` | 58 | #D5DCCB | border-bottom | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `content .imp-sum>div{border-bottom:1px solid var(--net-line,#D5DCCB)}#` |
| `assets/delicare/js/modules/my-tasks.js` | 114 | #263238 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `mt-meter div{font-size:13px;color:#6b7a70}.mt-meter b{color:#263238;fo` |
| `assets/delicare/js/modules/my-tasks.js` | 124 | #263238 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `nt-size:14px;border-bottom:1px solid #E8ECE5}.mt-dn b{color:#263238;fo` |
| `assets/delicare/js/modules/my-tasks.js` | 126 | #263238 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `ing:20px 10px;color:#6b7a70}.mt-empty b{display:block;color:#263238;fo` |
| `assets/delicare/js/modules/my-tasks.js` | 127 | #263238 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `or:var(--net-muted,#6b7a70)}.mt-facts b{display:block;color:#263238;fo` |
| `assets/delicare/js/modules/plan-days.js` | 26 | #4E6B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `ckground:#FAFBF8}.pl-grid td.cel-r{background:#EFF5E5;color:#4E6B1F;fo` |
| `assets/delicare/js/modules/purchase-plan.js` | 25 | #4F6B1F | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `const COL = ['#4F6B1F',` |
| `assets/delicare/js/modules/purchase-plan.js` | 44 | #A12B1F | --tx | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.g-todo{--c:#C8372A;--bg:#FDECEA;--tx:#A12B1F}.g` |
| `assets/delicare/js/modules/purchase-plan.js` | 44 | #3F8A1C | --c | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `}.g-doing{--c:#D69A12;--bg:#FFF4DA;--tx:#8A5A00}.g-done{--c:#3F8A1C;--` |
| `assets/delicare/js/modules/purchase-plan.js` | 44 | #2E6B12 | --tx | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `:#FFF4DA;--tx:#8A5A00}.g-done{--c:#3F8A1C;--bg:#E9F3DF;--tx:#2E6B12}.g` |
| `assets/delicare/js/modules/purchase-plan.js` | 44 | #4F6B1F | --c | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `853}.g-enough{--c:#E4E9DC;--bg:#fff;--tx:#9AA391}.g-sub{--c:#4F6B1F;--` |
| `assets/delicare/js/modules/purchase-plan.js` | 44 | #3A5115 | --tx | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `--bg:#fff;--tx:#9AA391}.g-sub{--c:#4F6B1F;--bg:#EEF4E4;--tx:#3A5115}` |
| `assets/delicare/js/modules/purchase-plan.js` | 47 | #3A5115 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.pp2-tabs button.on{color:#3A5115;fo` |
| `assets/delicare/js/modules/purchase-plan.js` | 47 | #4F6B1F | border-bottom-color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `button.on{color:#3A5115;font-weight:600;border-bottom-color:#4F6B1F}` |
| `assets/delicare/js/modules/purchase-plan.js` | 51 | #3A5115 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.pp2-tbl tr.grp td{background:#F7FAF1;font-weight:600;color:#3A5115;fo` |
| `assets/delicare/js/modules/purchase-plan.js` | 55 | #1C2414 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.pp2-cell b{font-size:14px;color:#1C2414}.p` |
| `assets/delicare/js/modules/purchase-plan.js` | 64 | #3F8A1C | color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `.pp3-ms .done{color:var(--net-green-t,#3F8A1C)}.` |
| `assets/delicare/js/modules/purchase-plan.js` | 64 | #A12B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `F;font-weight:600}.pp3-ms .error{border-color:#E7B2AB;color:#A12B1F}.p` |
| `assets/delicare/js/modules/purchase-plan.js` | 71 | #4F7A22 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.pp3-pill.g{background:#EEF6E7;color:#4F7A22}.p` |
| `assets/delicare/js/modules/purchase-plan.js` | 71 | #A12B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `:#EDF4FA;color:#3B6E9E}.pp3-pill.r{background:#FDECEA;color:#A12B1F}.p` |
| `assets/delicare/js/modules/purchase-plan.js` | 78 | #A12B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.pp3-note{font-size:12px;color:#5E6853}.pp3-od{color:#A12B1F;fo` |
| `assets/delicare/js/modules/purchase-plan.js` | 176 | #263238 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `ass="pp3-sf"><span>${foot}</span><span>Tổng <b style="color:#263238">$` |
| `assets/delicare/js/modules/purchase-plan.js` | 212 | #3A5115 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `itute \|\| r.isSubstitute ? '<div style="font-size:11px;color:#3A5115"` |
| `assets/delicare/js/modules/purchase-plan.js` | 351 | #3A5115 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `{num(n.requested)}</b>' : ''}<br>= Phải mua <b style="color:#3A5115">$` |
| `assets/delicare/js/modules/purchase-plan.js` | 389 | #A12B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `ass="num">${num(q)}${low ? '<div class="small" style="color:#A12B1F">d` |
| `assets/delicare/js/modules/purchase-plan.js` | 395 | #2E6B12 | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `ss="small" style="margin-top:6px;color:${total() === 100 ? '#2E6B12' :` |
| `assets/delicare/js/modules/purchase-plan.js` | 395 | #A12B1F | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `tyle="margin-top:6px;color:${total() === 100 ? '#2E6B12' : '#A12B1F'}"` |
| `assets/delicare/js/modules/purchase-slip-edit.js` | 340 | #3A5115 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `x;cursor:pointer}.se-seg button.on{background:#EFF5E5;color:#3A5115;fo` |
| `assets/delicare/js/modules/purchase-slip-edit.js` | 346 | #FFF1E3 | background | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.se-gi.has{font-weight:600}.se-gi.chg{background:#FFF1E3;bo` |
| `assets/delicare/js/modules/purchase-slip-edit.js` | 348 | #3A5115 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `se-gt tr.se-grp td{background:#F5F8EF;font-weight:600;color:#3A5115}.s` |
| `assets/delicare/js/modules/purchase-slip.js` | 38 | #3A5115 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `}.pm-tbl tr.grp td{background:#F5F8EF;font-weight:600;color:#3A5115;he` |
| `assets/delicare/js/modules/purchase-slip.js` | 39 | #37412F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.pm-tbl tr.sub td{background:#FCFDFB;color:#37412F}.p` |
| `assets/delicare/js/modules/purchase-slip.js` | 42 | #37412F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.dl-card .pm-dt>tbody>tr.sub>td{background:#FCFDFB;color:#37412F}.d` |
| `assets/delicare/js/modules/purchase-slip.js` | 46 | #A12B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `11px;color:var(--net-muted,#7A846F)}.pm-grid th.dh.tm{color:#A12B1F}.p` |
| `assets/delicare/js/modules/purchase-slip.js` | 49 | #1C2414 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.pm-cell b{font-size:13px;color:#1C2414;fo` |
| `assets/delicare/js/modules/purchase-slip.js` | 50 | #A12B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `g:0 6px;white-space:nowrap}.pm-t.s{background:#FDECEA;color:#A12B1F}.p` |
| `assets/delicare/js/modules/purchase-slip.js` | 50 | #3F8A1C | color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `round:#FFF4DA;color:#8A5A00}.pm-t.o{color:var(--net-green-t,#3F8A1C)}.` |
| `assets/delicare/js/modules/purchase-slip.js` | 55 | #3A5115 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `ter}.pm-dc.on{background:#EFF5E5;border-color:#91AF42;color:#3A5115;fo` |
| `assets/delicare/js/modules/purchase-slip.js` | 57 | #263238 | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `nter;flex-wrap:wrap;padding:12px 16px;font-weight:600;color:#263238;bo` |
| `assets/delicare/js/modules/purchase-slip.js` | 63 | #A12B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.pm-reason{font-size:12px;color:#A12B1F}.p` |
| `assets/delicare/js/modules/purchase-slip.js` | 63 | #A12B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `ight:40vh;overflow:auto;margin-top:8px;font-size:13px;color:#A12B1F}.p` |
| `assets/delicare/js/modules/purchase-weekly.js` | 30 | #3F8A1C | color | Giữ | giá trị dự phòng của var(--…) – chỉ hiện khi tắt lớp net | `fff;white-space:nowrap}.pw-info .ok{color:var(--net-green-t,#3F8A1C)}.` |
| `assets/delicare/js/modules/rpt.js` | 17 | #4F6B1F | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `const MEAL_C = { SANG: '#E3B04B', TRUA: '#4F6B1F',` |
| `assets/delicare/js/modules/rpt.js` | 18 | #4F6B1F | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `const MIX_C = ['#4F6B1F',` |
| `assets/delicare/js/modules/rpt.js` | 19 | #3F8A1C | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `const DOT = { good: '#3F8A1C',` |
| `assets/delicare/js/modules/rpt.js` | 77 | #4F6B1F | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `list = [it('Doanh thu', 'REVENUE', '#4F6B1F'),` |
| `assets/delicare/js/modules/rpt.js` | 77 | #2F855A | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `GS', '#C05621', true), it('Lợi nhuận gộp', 'GROSS_PROFIT', '#2F855A'),` |
| `assets/delicare/js/modules/rpt.js` | 82 | #4F6B1F | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `list = [it('Doanh thu', 'PL_EST_REVENUE', '#4F6B1F'),` |
| `assets/delicare/js/modules/rpt.js` | 82 | #2F855A | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `5621', true), it('Lãi gộp theo NVL', 'PL_EST_FOOD_MARGIN', '#2F855A'),` |
| `assets/delicare/js/modules/rpt.js` | 188 | #4F6B1F | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `? [{ name: 'Doanh thu', type: 'bar', color: '#4F6B1F',` |
| `assets/delicare/js/modules/rpt.js` | 190 | #2F855A | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `: amis ? [{ name: 'Biên lợi nhuận gộp', color: '#2F855A',` |
| `assets/delicare/js/modules/rpt.js` | 191 | #2F855A | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `ratio(A.C, A.R) }, { name: 'Biên lãi gộp theo NVL', color: '#2F855A',` |
| `assets/delicare/js/modules/sales.js` | 827 | #4F6B1F | biểu đồ | Giữ | chữ / màu vẽ trên canvas biểu đồ (D-226 h) | `0 ? '+' : '') + U.num(p, 2) + '%', c: p < 0 ? '#B42318' : '#4F6B1F' }` |
| `assets/delicare/js/modules/sales.js` | 834 | #5E7F22 | biểu đồ | Giữ | màu biểu đồ / canvas (D-226 h) | `: tc, colors: ['#8DBBE8', '#2F6FC4', '#2F6FC4', '#2F6FC4', '#5E7F22']` |
| `assets/delicare/js/modules/sales.js` | 835 | #29352D | biểu đồ | Giữ | chữ / màu vẽ trên canvas biểu đồ (D-226 h) | `legend: false, gaps, topText: i => ({ t: U.num(tc[i]), c: '#29352D' }` |
| `assets/delicare/js/modules/sales.js` | 843 | #29352D | biểu đồ | Giữ | chữ / màu vẽ trên canvas biểu đồ (D-226 h) | `t(-L[i].g, L[i].o, 1) + ' · ' + U.num(L[i].c) + ' đơn', c: '#29352D' }` |
| `assets/delicare/js/modules/sales.js` | 848 | #29352D | biểu đồ | Giữ | chữ / màu vẽ trên canvas biểu đồ (D-226 h) | `+ U.num(R[i].s) + ' suất · ' + U.num(R[i].c) + ' đơn', c: '#29352D' }` |
| `assets/delicare/js/modules/store-request.js` | 20 | #A12B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `input.input{min-height:36px}.sr-reason{font-size:12px;color:#A12B1F}';` |
| `assets/delicare/js/modules/waste.js` | 34 | #4F6B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `;cursor:pointer;white-space:nowrap;background:#EEF3E4;color:#4F6B1F}.h` |
| `assets/delicare/js/modules/waste.js` | 37 | #1E7A3A | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.vi{background:#E08A12}.hn-vbig.ok{background:#E7F5EC;color:#1E7A3A}.h` |
| `assets/delicare/js/modules/waste.js` | 37 | #1E7A3A | background | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `background:#E7F5EC;color:#1E7A3A}.hn-vbig.ok .vi{background:#1E7A3A}` |
| `assets/delicare/js/modules/waste.js` | 40 | #1E7A3A | border-top | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `t;border:1px solid var(--line,#E8ECE5);border-top:5px solid #1E7A3A;bo` |
| `assets/delicare/js/modules/waste.js` | 43 | #1E7A3A | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.hn-stg .sr{font-size:12.5px;font-weight:600;color:#1E7A3A}.h` |
| `assets/delicare/js/modules/waste.js` | 52 | #1E7A3A | border-left-color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `bad{border-left-color:#B42318}.hn-supc.ok{border-left-color:#1E7A3A}` |
| `assets/delicare/js/modules/waste.js` | 55 | #1E7A3A | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `.hn-bad{color:#B42318}.hn-warn{color:#B45309}.hn-good{color:#1E7A3A}` |
| `assets/delicare/js/modules/waste.js` | 56 | #4F6B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `d{border-right:0}.hn-seg button.on{background:#EEF3E4;color:#4F6B1F;fo` |
| `assets/delicare/js/modules/waste.js` | 57 | #4F6B1F | color | Đổi | khai báo CSS trong JS → var(--net-…,#cũ) | `00;padding:0 6px;border-radius:9px;background:#EEF3E4;color:#4F6B1F;ma` |
| `assets/scss/abstracts/_bs-custom.scss` | 48 | #297F00 | green | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `$green : #297F00;` |
| `assets/scss/components/ui/_ui-ribbon.scss` | 21 | #239132 | border-top | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `border-top: 0.625rem solid #239132;` |
| `assets/scss/layout/version-dark/_dark-global.scss` | 374 | #2A6729 | background-color | Giữ | trang mẫu / thư viện theme W3CRM – không thuộc ứng dụng | `background-color:#2a6729!im` |
