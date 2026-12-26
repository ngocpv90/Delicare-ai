# NET-2 – bảng phủ 52 màn chưa sửa bố cục (NET-1.6 + NET-2 A / B / C, 25/12/2026)

> Đo bằng bật / tắt `#content[data-net]` trên cùng trang đã tải (QĐ: lượt audit gốc chụp phải lúc "Đang tính…"). Dòng = số dòng bảng / việc / cảnh báo thấy trọn không cuộn (trước → sau), 1366 · 820 · 390. «0→0» ở màn dạng thẻ / biểu đồ: không có dòng bảng để đếm. Ảnh đặt cạnh nhau trước | sau, để ngoài repo (`D:\Duan\Delicare\NET-1-anh\net2-work`). «→ X»: mã cũ, ứng dụng chuyển sang màn X.

Cột đạt chung cho mọi dòng (net-audit admin + 12 vai UAT, 390 / 820 / 1366; đo tràn 320 / 1024 / 1920): **chữ < 4,5:1 = 0 · đổi cỡ chữ / nút / ô nhập = 0** (trừ nút về cỡ chuẩn đã ghi ở `net-coverage.mjs` ACCEPT) **· nút lệch hàng = 0 · tràn ngang 320 → 1920 = 0 · lỗi JS = 0**.

| Nhóm | Màn | Dòng 1366 | Dòng 820 | Dòng 390 | Bố cục | Kết quả | Ảnh trước \| sau |
|---|---|---:|---:|---:|---|---|---|
| NET-1.6 Kế toán (đầu trang B) | Đối soát suất ăn `crm-reconciliation` | 0→0 | 0→0 | 0→0 | đầu trang B, khối gọn (màn dạng bảng điều khiển, không có bảng dòng) | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/crm-reconciliation-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/crm-reconciliation-cmp-820.png) [390](../../../../NET-1-anh/net2-work/crm-reconciliation-cmp-390.png) |
| NET-1.6 Kế toán (đầu trang B) | Bảng kê thanh toán `crm-billing` | 7→7 | 7→7 | 0→0 | đầu trang B; bảng khuôn (NET-1.3) tiêu đề cột đứng yên | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/crm-billing-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/crm-billing-cmp-820.png) [390](../../../../NET-1-anh/net2-work/crm-billing-cmp-390.png) |
| NET-1.6 Kế toán (đầu trang B) | Chứng từ kế toán `acc-voucher` | 0→0 | 0→0 | 0→0 | đầu trang B: thanh tiến độ + tab giữ, thông báo một dòng, nhóm nguyên nhân gọn | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/acc-voucher-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/acc-voucher-cmp-820.png) [390](../../../../NET-1-anh/net2-work/acc-voucher-cmp-390.png) |
| NET-1.6 Kế toán (đầu trang B) | Kỳ kế toán `acc-period` | 0→0 | 0→0 | 0→0 | đầu trang B, khối gọn | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/acc-period-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/acc-period-cmp-820.png) [390](../../../../NET-1-anh/net2-work/acc-period-cmp-390.png) |
| NET-1.6 Kế toán (đầu trang B) | Mã AMIS `acc-amis-code` | 0→0 | 0→0 | 0→0 | đầu trang B, khối gọn | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/acc-amis-code-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/acc-amis-code-cmp-820.png) [390](../../../../NET-1-anh/net2-work/acc-amis-code-cmp-390.png) |
| NET-1.6 Kế toán (đầu trang B) | Đối chiếu AMIS (→ Kỳ › tab đối chiếu) `acc-amis-recon` | 8→8 | 8→8 | 1→1 | đầu trang B | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/acc-amis-recon-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/acc-amis-recon-cmp-820.png) [390](../../../../NET-1-anh/net2-work/acc-amis-recon-cmp-390.png) |
| NET-1.6 Kế toán (đầu trang B) | Giá thành thực tế (→ Bảng điều hành) `cost-actual` | 0→0 | 1→4 | 0→0 | ô chỉ số tách rời (C) | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/cost-actual-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/cost-actual-cmp-820.png) [390](../../../../NET-1-anh/net2-work/cost-actual-cmp-390.png) |
| NET-1.6 Kế toán (đầu trang B) | Giá thành chuẩn (→ Bảng điều hành) `cost-standard` | 0→0 | 1→4 | 0→0 | ô chỉ số tách rời (C) | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/cost-standard-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/cost-standard-cmp-820.png) [390](../../../../NET-1-anh/net2-work/cost-standard-cmp-390.png) |
| NET-2 B Kế hoạch | Thực đơn tuần `menu-menu` | 9→9 | 7→7 | 1→1 | đầu trang B, thông báo một dòng | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/menu-menu-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/menu-menu-cmp-820.png) [390](../../../../NET-1-anh/net2-work/menu-menu-cmp-390.png) |
| NET-2 B Kế hoạch | Đăng ký suất tuần – danh sách `crm-order-week` | 8→8 | 8→8 | 1→1 | đầu trang B | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/crm-order-week-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/crm-order-week-cmp-820.png) [390](../../../../NET-1-anh/net2-work/crm-order-week-cmp-390.png) |
| NET-2 B Kế hoạch | Đăng ký suất tuần – trang tuần (MẪU B) `crm-order-week?week=2028-07-10` | 7→8 | 14→17 | 0→0 | ‹ Danh sách cùng hàng 4 ô chỉ số; tiêu đề cột ngày 2 dòng; sửa lỗi ① ② | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/crm-order-week-week-2028-07-10-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/crm-order-week-week-2028-07-10-cmp-820.png) [390](../../../../NET-1-anh/net2-work/crm-order-week-week-2028-07-10-cmp-390.png) |
| NET-2 B Kế hoạch | Đơn hàng theo ngày `crm-order` | 11→11 | 13→13 | 1→1 | đầu trang B | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/crm-order-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/crm-order-cmp-820.png) [390](../../../../NET-1-anh/net2-work/crm-order-cmp-390.png) |
| NET-2 B Kế hoạch | Mua hàng `scm-purchase` | 10→10 | 13→13 | 2→2 | đầu trang B | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/scm-purchase-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/scm-purchase-cmp-820.png) [390](../../../../NET-1-anh/net2-work/scm-purchase-cmp-390.png) |
| NET-2 B Kế hoạch | Kế hoạch sản xuất `prod-plan` | 1→1 | 1→1 | 1→1 | đầu trang B (dữ liệu dev trống tuần này) | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/prod-plan-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/prod-plan-cmp-820.png) [390](../../../../NET-1-anh/net2-work/prod-plan-cmp-390.png) |
| NET-2 B Kế hoạch | Kế hoạch xe `log-plan` | 8→8 | 8→8 | 3→3 | đầu trang B | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/log-plan-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/log-plan-cmp-820.png) [390](../../../../NET-1-anh/net2-work/log-plan-cmp-390.png) |
| NET-2 B Kế hoạch | Phân ca `hr-shift-assign` | 4→6 | 9→11 | 0→0 | ô chỉ số tách rời, khối gọn | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/hr-shift-assign-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/hr-shift-assign-cmp-820.png) [390](../../../../NET-1-anh/net2-work/hr-shift-assign-cmp-390.png) |
| NET-2 B Kế hoạch | Chấm công `hr-attendance` | 0→0 | 0→0 | 0→0 | ô chỉ số tách rời; bỏ dòng phụ lặp tên màn | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/hr-attendance-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/hr-attendance-cmp-820.png) [390](../../../../NET-1-anh/net2-work/hr-attendance-cmp-390.png) |
| NET-2 B Kế hoạch | Đề nghị mua (→ Mua hàng) `scm-pr` | 10→10 | 13→13 | 2→2 | như Mua hàng | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/scm-pr-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/scm-pr-cmp-820.png) [390](../../../../NET-1-anh/net2-work/scm-pr-cmp-390.png) |
| NET-2 B Kế hoạch | Nhu cầu nguyên liệu (→ Suất tuần › Nguyên liệu) `scm-requirement` | 4→5 | 7→9 | 0→0 | đầu trang B | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/scm-requirement-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/scm-requirement-cmp-820.png) [390](../../../../NET-1-anh/net2-work/scm-requirement-cmp-390.png) |
| NET-2 C Điều hành | Phê duyệt `wf-inbox` | 0→0 | 0→0 | 0→0 | 4 ô chỉ số tách rời, có biểu tượng | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/wf-inbox-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/wf-inbox-cmp-820.png) [390](../../../../NET-1-anh/net2-work/wf-inbox-cmp-390.png) |
| NET-2 C Điều hành | Bảng điều hành `dash-exec` | 0→0 | 0→0 | 0→0 | 9 ô tách rời (3 × 3; ≥ 1600 px 5 + 4 – D-219 k), khối gọn | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/dash-exec-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/dash-exec-cmp-820.png) [390](../../../../NET-1-anh/net2-work/dash-exec-cmp-390.png) |
| NET-2 C Điều hành | Hao hụt & NCC `dash-waste` | 0→0 | 0→0 | 0→0 | ô chỉ số tách rời, khối gọn | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/dash-waste-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/dash-waste-cmp-820.png) [390](../../../../NET-1-anh/net2-work/dash-waste-cmp-390.png) |
| NET-2 C Điều hành | Chỉ số ngày (→ Bảng điều hành) `kpi-daily` | 0→0 | 0→0 | 0→0 | như Bảng điều hành | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/kpi-daily-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/kpi-daily-cmp-820.png) [390](../../../../NET-1-anh/net2-work/kpi-daily-cmp-390.png) |
| NET-2 C Điều hành | Giá vốn suất (→ Bảng điều hành) `cost-meal` | 0→0 | 1→4 | 0→0 | như Bảng điều hành | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/cost-meal-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/cost-meal-cmp-820.png) [390](../../../../NET-1-anh/net2-work/cost-meal-cmp-390.png) |
| NET-2 C Điều hành | Lãi lỗ (→ Trang chủ) `dash-pl` | 6→9 | 6→6 | 4→5 | như Trang chủ | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/dash-pl-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/dash-pl-cmp-820.png) [390](../../../../NET-1-anh/net2-work/dash-pl-cmp-390.png) |
| NET-2 C Điều hành | Bản tin sáng (→ Trang chủ) `ai-ban-tin-sang` | 6→9 | 6→6 | 4→5 | như Trang chủ | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/ai-ban-tin-sang-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/ai-ban-tin-sang-cmp-820.png) [390](../../../../NET-1-anh/net2-work/ai-ban-tin-sang-cmp-390.png) |
| NET-2 C Điều hành | Bản tin chiều (→ Trang chủ) `ai-ban-tin-chieu` | 6→9 | 6→6 | 4→5 | như Trang chủ | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/ai-ban-tin-chieu-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/ai-ban-tin-chieu-cmp-820.png) [390](../../../../NET-1-anh/net2-work/ai-ban-tin-chieu-cmp-390.png) |
| NET-2 C Điều hành | Bản tin kho (→ Trang chủ) `ai-ban-tin-kho` | 6→9 | 6→6 | 4→5 | như Trang chủ | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/ai-ban-tin-kho-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/ai-ban-tin-kho-cmp-820.png) [390](../../../../NET-1-anh/net2-work/ai-ban-tin-kho-cmp-390.png) |
| NET-2 C Điều hành | Bản tin bếp (→ Trang chủ) `ai-ban-tin-bep` | 6→9 | 6→6 | 4→5 | như Trang chủ | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/ai-ban-tin-bep-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/ai-ban-tin-bep-cmp-820.png) [390](../../../../NET-1-anh/net2-work/ai-ban-tin-bep-cmp-390.png) |
| NET-2 C Điều hành | Bản tin kinh doanh (→ Trang chủ) `ai-ban-tin-kd` | 6→9 | 6→6 | 4→5 | như Trang chủ | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/ai-ban-tin-kd-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/ai-ban-tin-kd-cmp-820.png) [390](../../../../NET-1-anh/net2-work/ai-ban-tin-kd-cmp-390.png) |
| NET-2 C Điều hành | Chi phí trợ lý (→ Trợ lý › Sử dụng) `ai-cost` | 4→4 | 9→9 | 0→0 | khuôn danh sách NET-1.3 (màn quản trị) – không áp C | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/ai-cost-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/ai-cost-cmp-820.png) [390](../../../../NET-1-anh/net2-work/ai-cost-cmp-390.png) |
| NET-2 C Điều hành | Báo cáo ngày (→ Trang chủ) `ai-bao-cao-ngay` | 6→9 | 6→6 | 4→5 | như Trang chủ | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/ai-bao-cao-ngay-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/ai-bao-cao-ngay-cmp-820.png) [390](../../../../NET-1-anh/net2-work/ai-bao-cao-ngay-cmp-390.png) |
| NET-2 C Điều hành | Trợ lý `ai-bot-tro-ly` | 0→0 | 0→0 | 0→0 | khối gọn | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/ai-bot-tro-ly-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/ai-bot-tro-ly-cmp-820.png) [390](../../../../NET-1-anh/net2-work/ai-bot-tro-ly-cmp-390.png) |
| NET-2 C Điều hành | Trang chủ (MẪU C) `home` | 6→9 | 6→6 | 1→2 | ô chỉ số tách rời, cảnh báo / việc mỗi dòng một hàng, Việc được giao lên đầu | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/home-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/home-cmp-820.png) [390](../../../../NET-1-anh/net2-work/home-cmp-390.png) |
| NET-2 C Điều hành | Chỉ số tháng (→ Bảng điều hành) `kpi-monthly` | 0→0 | 0→0 | 0→0 | như Bảng điều hành | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/kpi-monthly-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/kpi-monthly-cmp-820.png) [390](../../../../NET-1-anh/net2-work/kpi-monthly-cmp-390.png) |
| NET-2 C Điều hành | Giao việc `wf-task` | 0→0 | 0→0 | 0→0 | khối gọn (dữ liệu: không việc giao cho admin) | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/wf-task-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/wf-task-cmp-820.png) [390](../../../../NET-1-anh/net2-work/wf-task-cmp-390.png) |
| NET-2 A Hiện trường | Việc kho hôm nay (MẪU A) `scm-today` | 9→9 | 9→9 | 3→3 | dòng 40 px (máy dùng chuột), nút Quét tìm lô về cỡ chuẩn | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/scm-today-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/scm-today-cmp-820.png) [390](../../../../NET-1-anh/net2-work/scm-today-cmp-390.png) |
| NET-2 A Hiện trường | Kho bảo quản (→ Việc kho › Nhận dư) `scm-kstore` | 2→2 | 2→2 | 1→1 | như Việc kho | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/scm-kstore-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/scm-kstore-cmp-820.png) [390](../../../../NET-1-anh/net2-work/scm-kstore-cmp-390.png) |
| NET-2 A Hiện trường | Sơ chế (→ Việc kho › Sơ chế) `scm-prep` | 7→7 | 6→6 | 0→0 | như Việc kho | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/scm-prep-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/scm-prep-cmp-820.png) [390](../../../../NET-1-anh/net2-work/scm-prep-cmp-390.png) |
| NET-2 A Hiện trường | Nhận hàng (→ Chứng từ kho › Nhập) `scm-gr` | 9→9 | 11→11 | 1→1 | dòng 40 px | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/scm-gr-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/scm-gr-cmp-820.png) [390](../../../../NET-1-anh/net2-work/scm-gr-cmp-390.png) |
| NET-2 A Hiện trường | Xuất kho (→ Chứng từ kho › Xuất) `scm-issue` | 8→8 | 9→9 | 1→1 | dòng 40 px | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/scm-issue-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/scm-issue-cmp-820.png) [390](../../../../NET-1-anh/net2-work/scm-issue-cmp-390.png) |
| NET-2 A Hiện trường | Xuất cho bếp (KHO-FIX-2 bản 4) `scm-today?tab=out` | 1→1 | 1→1 | 0→0 | GIỮ bố cục / thao tác; chỉ màu + khoảng cách | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/scm-today-tab-out-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/scm-today-tab-out-cmp-820.png) [390](../../../../NET-1-anh/net2-work/scm-today-tab-out-cmp-390.png) |
| NET-2 A Hiện trường | Bếp hôm nay `prod-kitchen-today` | 1→1 | 1→1 | 0→0 | bỏ khoảng hở 72 px giữa 2 khối | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/prod-kitchen-today-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/prod-kitchen-today-cmp-820.png) [390](../../../../NET-1-anh/net2-work/prod-kitchen-today-cmp-390.png) |
| NET-2 A Hiện trường | Mẻ nấu (→ Bếp hôm nay › Theo giờ) `prod-batch` | 1→1 | 1→1 | 0→0 | như Bếp hôm nay | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/prod-batch-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/prod-batch-cmp-820.png) [390](../../../../NET-1-anh/net2-work/prod-batch-cmp-390.png) |
| NET-2 A Hiện trường | Chia suất & đóng gói `log-packing-order` | 1→1 | 1→1 | 1→1 | thông báo một dòng, dòng 40 px | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/log-packing-order-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/log-packing-order-cmp-820.png) [390](../../../../NET-1-anh/net2-work/log-packing-order-cmp-390.png) |
| NET-2 A Hiện trường | Ghi theo ca `qc-record` | 3→3 | 5→5 | 1→1 | giữ nút ô lớn qs-c (không đổi cỡ) | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/qc-record-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/qc-record-cmp-820.png) [390](../../../../NET-1-anh/net2-work/qc-record-cmp-390.png) |
| NET-2 A Hiện trường | Kiểm hàng nhập (→ Sổ ATTP › Nhập) `qc-inspection` | 1→1 | 5→5 | 0→0 | khuôn danh sách | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/qc-inspection-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/qc-inspection-cmp-820.png) [390](../../../../NET-1-anh/net2-work/qc-inspection-cmp-390.png) |
| NET-2 A Hiện trường | Kết quả kiểm theo ca (→ Ghi theo ca) `qc-checklist-result` | 3→3 | 5→5 | 1→1 | như Ghi theo ca | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/qc-checklist-result-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/qc-checklist-result-cmp-820.png) [390](../../../../NET-1-anh/net2-work/qc-checklist-result-cmp-390.png) |
| NET-2 A Hiện trường | Nhiệt độ (→ Ghi theo ca › Nhiệt độ) `qc-temperature` | 0→0 | 0→0 | 0→0 | như Ghi theo ca | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/qc-temperature-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/qc-temperature-cmp-820.png) [390](../../../../NET-1-anh/net2-work/qc-temperature-cmp-390.png) |
| NET-2 A Hiện trường | Vệ sinh khay (→ Ghi theo ca › Khay) `qc-cleaning` | 0→0 | 0→0 | 0→0 | như Ghi theo ca | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/qc-cleaning-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/qc-cleaning-cmp-820.png) [390](../../../../NET-1-anh/net2-work/qc-cleaning-cmp-390.png) |
| NET-2 A Hiện trường | Chuyến của tôi `log-my-trip` | 0→0 | 0→0 | 0→0 | thông báo một dòng (admin không có chuyến – xem vai tài xế ở 1.7) | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/log-my-trip-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/log-my-trip-cmp-820.png) [390](../../../../NET-1-anh/net2-work/log-my-trip-cmp-390.png) |
| NET-2 A Hiện trường | Của tôi (→ Trang chủ) `hr-my` | 6→9 | 6→6 | 4→5 | như Trang chủ | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/hr-my-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/hr-my-cmp-820.png) [390](../../../../NET-1-anh/net2-work/hr-my-cmp-390.png) |
| NET-2 A Hiện trường | Kết quả vệ sinh (→ Sổ ATTP › Khay) `qc-cleaning-result` | 1→1 | 5→5 | 0→0 | khuôn danh sách | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/qc-cleaning-result-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/qc-cleaning-result-cmp-820.png) [390](../../../../NET-1-anh/net2-work/qc-cleaning-result-cmp-390.png) |
| NET-2 A Hiện trường | Lô hàng (→ Tình trạng kho › Theo lô) `scm-lot` | 8→8 | 11→11 | 0→0 | nút «Tìm» ô quét lô hết lệch (32 → theo ô nhập) | ✓ đạt | [1366](../../../../NET-1-anh/net2-work/scm-lot-cmp-1366.png) [820](../../../../NET-1-anh/net2-work/scm-lot-cmp-820.png) [390](../../../../NET-1-anh/net2-work/scm-lot-cmp-390.png) |

## NET-1.7 – đo theo vai (net-audit, menu của từng vai + từng tab, 390 / 820 / 1366)

| Vai | Lượt đo | Chữ < 4,5:1 | Đổi cỡ (ngoài nút về cỡ chuẩn) | Nút lệch | Lỗi JS |
|---|---:|---:|---:|---:|---:|
| admin (K + B, cả menu quản trị) | 174 | 0 | 0 | 0 | 0 |
| uat.sal-sales | 354 | 0 | 0 | 0 | 0 |
| uat.sal-head | 363 | 0 | 0 | 0 | 0 |
| uat.ceo-coo | 450 | 0 | 0 | 0 | 0 |
| uat.ops-wh | 153 | 0 | 0 | 0 | 0 |
| uat.ops-scm-head | 219 | 0 | 0 | 0 | 0 |
| uat.ops-kit | 159 | 0 | 0 | 0 | 0 |
| uat.ops-kit-head | 171 | 0 | 0 | 0 | 0 |
| uat.ops-log | 180 | 0 | 0 | 0 | 0 |
| uat.ops-drv | 12 | 0 | 0 | 0 | 0 |
| uat.fin-acc | 240 | 0 | 0 | 0 | 0 |
| uat.fin-hr | 36 | 0 | 0 | 0 | 0 |
| **Tổng** | **2511** | **0** | **0** | **0** | **0** |

Không đăng nhập được trên DB dev (tài khoản chưa có / sai mật khẩu chung) → chưa đo: `uat.ops-kstore`, `uat.ops-plan`, `uat.kit-plan`, `uat.wh-scm`. Màn của các vai này đã được đo qua admin, ops-wh, ops-kit, ops-kit-head.

**Tràn ngang 320 / 1024 / 1920** (52 màn + trang tuần + Xuất cho bếp, admin): lần 1 có 3 chỗ (Đơn hàng theo ngày 320, Nhu cầu NL 320 – có sẵn; Chứng từ kho › Nhập 1920 – do NET-1.3) → sửa ở 2cc8a310 → lần 2: **0**.

**responsive-audit** (7 vai, 16 màn + trang tuần, 390 / 820 / 1180 / 1440): 104 lượt, 1 lỗi «Lớp nổi che nút» (Bảng kê thanh toán 820 – thanh chọn nhiều dính đáy nằm dưới thanh tab, có sẵn) → sửa → đo lại mọi vai: **0**.

**responsive-audit các cỡ còn lại** (320 / 768 / 1024 / 1200 / 1920, 7 vai, 23 màn + trang tuần): 76 lượt · **0 lỗi** → đủ 7 cỡ 320 / 390 / 768 / 1024 / 1200 / 1366 (net-audit) / 1920 + 820 / 1180 / 1440.

## NET-FIX-1 – ô chỉ số tách rời (D-219 k, 25/12/2026) – 26 màn nhóm B · K · C

> Thay câu "gom một dải" của NET-2. Đo bằng `tools/ui-check/kpi-tiles.mjs`: đổi `net.css` cũ / mới trên cùng trang đã tải. Dòng = số dòng bảng thấy trọn ở 1366 × 768, trước → sau. Ảnh trước | sau 1920 / 1366 / 820 / 390 để ngoài repo: `D:\Duan\Delicare\NET-1-anh\net-fix-1\index.html`.

| Nhóm | Màn | Ô chỉ số (1920 · 1366 · 820 · 390) | Dòng 1366 | Kết quả |
|---|---|---|---:|---|
| B | `menu-menu` · `crm-order` · `prod-plan` | không có | 9→9 · 9→9 · 1→1 | ✓ |
| B | `crm-order-week` | danh sách: không có · trang tuần: 4 · 4 · 2+2 · 2+2 | 8→8 · 8→8 | ✓ |
| B | `scm-purchase` | danh sách: không có · chi tiết phiếu: 4 · 4 · 2+2 · 2+2 | 10→10 · 2→2 | ✓ |
| B | `log-plan` | danh sách: không có · chi tiết kế hoạch: 4 · 4 · 2+2 · 2+2 | 8→8 · 0→0 | ✓ |
| B | `hr-shift-assign` | 4 · 4 · 2+2 · 2+2 | 6→6 | ✓ |
| B | `hr-attendance` | 4 · 4 · 2+2 · 2+2 (Sổ chấm công: 2 ô) | 0→0 (dạng cột thẻ) | ✓ |
| K | `crm-reconciliation` · `crm-billing` · `acc-voucher` · `acc-period` | không có | – | ✓ |
| K | `acc-amis-code` | 4 · 4 · 2+2 · 2+2 | – | ✓ |
| C | `dash-exec` Tổng quan | 5+4 · 3+3+3 · 3+3+3 · 2+2+2+2+1 (ô cuối đủ hàng); vai không có ô Lệch gợi ý: 4+4 · 4+4 · 2×4 · 2×4 | – | ✓ |
| C | `dash-exec` Giá vốn & lãi gộp | 4 · 4 · 2+2 · 2+2 | – | ✓ |
| C | `wf-inbox` | 4 · 4 · 2+2 · 2+2 | – | ✓ |
| C | `home` và 7 mã mở ra Trang chủ (`dash-pl`, `ai-ban-tin-sang` / `-chieu` / `-kho` / `-bep` / `-kd`, `ai-bao-cao-ngay`) | 3 · 3 · bản điện thoại không có ô (≤ 820) | – | ✓ |
| C | `dash-waste` · `ai-bot-tro-ly` · `wf-task` | không có (`dash-waste` dùng khối riêng) | – | ✓ |
