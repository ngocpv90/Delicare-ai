# UAT-FULL-3 – OPS-KSTORE (uat.ops-kstore) – 14/12/2026

**Kết luận vai:** Một phần – nhận dư NL đạt; cơm dư đã nấu mất (🟠); Việc của tôi trống

## Quét màn (3.Z)

- Đăng nhập form thật: 1265 ms
- Menu: 10 màn; mở chậm > 3 s: hr-my 16242 ms; bị chặn dù có trên menu: không có; chữ kỹ thuật (bộ lọc nhanh): không có.
- Trang đầu / Việc của tôi (1366 · 820 · 390): [001-ops-kstore-viec-cua-toi-1366](img/ops-kstore/001-ops-kstore-viec-cua-toi-1366.png), [002-ops-kstore-viec-cua-toi-820](img/ops-kstore/002-ops-kstore-viec-cua-toi-820.png), [003-ops-kstore-viec-cua-toi-390](img/ops-kstore/003-ops-kstore-viec-cua-toi-390.png) – chuông 3.

| Màn | Giờ mở (ms) | Ảnh |
|---|---|---|
| Việc của tôi (hr-my) | 16242 | [004-ops-kstore-hr-my-1366](img/ops-kstore/004-ops-kstore-hr-my-1366.png) |
| Hao hụt & nhà cung cấp (dash-waste) | 1410 | [005-ops-kstore-dash-waste-1366](img/ops-kstore/005-ops-kstore-dash-waste-1366.png) |
| Nguyên liệu (scm-ingredient) | 1088 | [006-ops-kstore-scm-ingredient-1366](img/ops-kstore/006-ops-kstore-scm-ingredient-1366.png) |
| Việc kho hôm nay (scm-today) | 2371 | [007-ops-kstore-scm-today-1366](img/ops-kstore/007-ops-kstore-scm-today-1366.png) |
| Tình trạng kho (scm-inv-balance) | 1134 | [008-ops-kstore-scm-inv-balance-1366](img/ops-kstore/008-ops-kstore-scm-inv-balance-1366.png) |
| Chứng từ kho (scm-docs) | 1103 | [009-ops-kstore-scm-docs-1366](img/ops-kstore/009-ops-kstore-scm-docs-1366.png) |
| Kế hoạch sản xuất (prod-plan) | 1298 | [010-ops-kstore-prod-plan-1366](img/ops-kstore/010-ops-kstore-prod-plan-1366.png) |
| Sổ sản xuất (prod-book) | 1168 | [011-ops-kstore-prod-book-1366](img/ops-kstore/011-ops-kstore-prod-book-1366.png) |
| Kho tri thức (knowledge) | 1067 | [012-ops-kstore-knowledge-1366](img/ops-kstore/012-ops-kstore-knowledge-1366.png) |
| Hướng dẫn sử dụng (user-guide) | 1122 | [013-ops-kstore-user-guide-1366](img/ops-kstore/013-ops-kstore-user-guide-1366.png) |

## Các bước đã chạy

| # | Bước | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|
| 1 | E17 OPS-KSTORE: Việc của tôi sau khi bếp giao dư | Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. CỦA RIÊNG TÔI | Đạt | [113-ops-kstore-e17-kstore-viec-cua-toi-1366](img/flow/113-ops-kstore-e17-kstore-viec-cua-toi-1366.png), [114-ops-kstore-e17-kstore-viec-cua-toi-390](img/flow/114-ops-kstore-e17-kstore-viec-cua-toi-390.png) |
| 2 | E17 OPS-KSTORE: Việc kho hôm nay | 5928 ms · Trang chủ › Quản lý Kho › Việc kho hôm nay Việc kho hôm nay? Lập phiếu xuất XUẤT Xuất cho bếp 5 Nhận dư & hạn giữ 42 Cuối ngày Việc khác 2 Đã xong 98 Người làm: Kho bảo quản cấp trước · Nhân viên kho xuất phần thiếu Phiếu xuất bổ sung / khác hôm nay Số phiếu Loại Mẻ / lý do Hàng xuất Trạng thái PX-261214-0062 15:33 · Administrator (admin) Khác [DEMO] mẫu thử QC [DEMO] Rau cải DEMOKX7859RC (sơ chế) 0,5 [DEMO] kg KX7859 Nháp PX-261214-0061 15:33 · Administrator (admin) Bổ sung ME-280713-TRUA-02 [DEMO] Cơm trắng DEMOKX7859COM [DEMO] rơi vãi khi nấu [DEMO] Rau cải DEMOKX7859RC (sơ chế) 1 | Đạt | [115-ops-kstore-e17-kstore-viec-kho-1366](img/flow/115-ops-kstore-e17-kstore-viec-kho-1366.png), [116-ops-kstore-e17-kstore-viec-kho-390](img/flow/116-ops-kstore-e17-kstore-viec-kho-390.png) |
| 3 | E17 OPS-KSTORE: Nhận dư mẻ ME-261214-TOI-05 – Gạo Nhật 10 kg "Chưa động tới – trả về Kho" (dòng 6 kg cơm đã nấu không có trong hộp) | Đã nhận dư 1 mặt hàng vào kho bảo quản (GD-261214-0045) · trả về Kho: CK-261214-0001 | Đạt | [121-ops-kstore-e17-sau-nhan-du-1366](img/flow/121-ops-kstore-e17-sau-nhan-du-1366.png), [122-ops-kstore-e17-sau-nhan-du-390](img/flow/122-ops-kstore-e17-sau-nhan-du-390.png) |
| 4 | 3.Z quyền âm: dán URL 14 màn nhạy cảm không có trong menu | Tất cả bị chặn (adm-user:chặn, adm-usergroup:chặn, acc-voucher:chặn, crm-billing:chặn, scm-po:chặn, scm-purchase:chặn, prod-kitchen-today:chặn, dash-exec:chặn, wf-inbox:chặn, hr-attendance:chặn, crm-contract:chặn, qc-inspection:chặn, log-route:chặn, int-outbound:chặn) | Đạt |  |
| 5 | OPS-KSTORE 3.5 A Việc của tôi (hr-my) | 16536 ms · nút: ? · Trang chủ › Nhân sự › Việc của tôi Việc của tôi? Việc cần làm theo vai trò của bạn – mỗi thẻ làm xong ngay tại chỗ; phần cá nhân (chấm công, ca, đơn nghỉ, chuyến giao, Telegram) ở dưới. CỦA RIÊNG TÔI | Đạt | [272-ops-kstore-ops-kstore-hr-my-1366](img/flow/272-ops-kstore-ops-kstore-hr-my-1366.png) |
| 6 | E22 OPS-KSTORE – Việc của tôi + Việc kho hôm nay › Đang giữ sau LotExpiry 00:15 | Việc của tôi KHÔNG có thẻ nào (chỉ "CỦA RIÊNG TÔI"), mở 16 s (G3-HN-1). Việc kho hôm nay › Đang giữ (11): LO-261209-BQ-03/04 "Quá hạn giữ 105 giờ", Bánh dầy 0,1 Cái "Quá hạn giữ 72 giờ", LO-261210-BQ-01… – chỉ có nút Đề xuất hủy từng dòng; ô kho liệt kê 55 kho [DEMO]. KSTORE-E22-1 còn (→ KSTORE3-E15-1). | KHÔNG ĐẠT | [307-ops-kstore-e22-kstore-viec-cua-toi-1366](img/flow/307-ops-kstore-e22-kstore-viec-cua-toi-1366.png), [308-ops-kstore-e22-kstore-viec-cua-toi-390](img/flow/308-ops-kstore-e22-kstore-viec-cua-toi-390.png), [309-ops-kstore-e22-kstore-dang-giu-1366](img/flow/309-ops-kstore-e22-kstore-dang-giu-1366.png) |

## Vấn đề của vai (0)

Không có.
