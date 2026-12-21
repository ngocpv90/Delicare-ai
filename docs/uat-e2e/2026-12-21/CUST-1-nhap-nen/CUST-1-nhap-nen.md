# CUST-1 – nhập khách hàng từ Excel đường chạy nền (> 200 khách) trên DB dev (21/12/2026)

Đóng mục "chưa có test / chạy thử file > 200 khách" của CUST-1.B + C. Người làm: **uat.sal-sales** (NV kinh doanh). File dựng từ chính mẫu tải về `Customer/ImportTemplate`, 250 khách [DEMO] (150 doanh nghiệp có 1 người liên hệ + 100 cá nhân, mỗi khách 1 điểm giao). Ngưỡng nền `CustomerImport:BackgroundThreshold` = 200.

| # | Lượt | Kiểm tra | Xác nhận | Kết quả |
|---|---|---|---|---|
| 1 | File lượt 1 – người nhận DN **không** ở sheet Người liên hệ | 100 hợp lệ · 150 lỗi "Người nhận … chưa có ở sheet Nguoi_lien_he" | Chỉ hợp lệ → 100 ≤ 200 → nhập đồng bộ 1,3 s, tạo 100 | ✓ đúng luật |
| 2 | File lượt 2 – người nhận đúng tên, **SĐT nhận khác SĐT người liên hệ** | **250 hợp lệ** (sai – trước bản sửa) | Nền: Queued → Running → Done 1,2 s · **tạo 100, lỗi 150** "SĐT người nhận không khớp người liên hệ" | ✗ **lỗi tìm ra**: Kiểm tra chỉ khớp tên, Xác nhận (`CustomerService.Save`) khớp cả SĐT |
| 3 | Sửa: bước Kiểm tra dùng cùng luật với lúc ghi (tên + SĐT nếu có); test `Recipient_phone_must_match_contact_at_validate_like_save` | Kiểm lại file lượt 2: **150 lỗi tại cột SĐT nhận** (có SĐT đúng của người liên hệ) | – | ✓ |
| 4 | File lượt 3 – SĐT nhận DN = SĐT người liên hệ | 250 hợp lệ (0,2 s) | Nền: Queued → Running → Done **4,6 s**, tạo 250 · DB: 250 khách, 150 liên hệ, 250 điểm giao · `ImportCustomerIds` = 250 | ✓ |
| 5 | Dọn dữ liệu: nhập lại 3 file chế độ **Cập nhật** với Trạng thái = Ngừng hoạt động | 100 / 100 / 250 hợp lệ | 100 + 100 đồng bộ, 250 **nền** – cập nhật hết | ✓ 450 khách [DEMO] = Ngừng hoạt động (Xóa bị ReferenceGuard chặn vì đã có liên hệ / điểm giao – đúng luật) |

**Còn lại:** hàng đợi nền nằm trong bộ nhớ API (khởi động lại API khi đang chạy → lượt nhập dừng, xem Lịch sử nhập; chạy nhiều bản API cần hỏi đúng bản đã nhận file) – như đã ghi ở CUST-1.B + C, chưa đổi.
