# UAT-FULL-4 – FIN-ACC (uat.fin-acc) – 18/12/2026

**Kết luận vai:** Một phần – E23 3 màn Kế toán (ACC-UI-1) mở 2,0 s; Bảng kê tạm tính 0 đ cho khách có đơn (ACC4-E23-1).

**Nhận thêm việc của vai cũ (D-202):** chốt đối soát (kế toán)

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **21** mục / mong đợi 21 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Bảng điều hành · Hao hụt & nhà cung cấp · Khách hàng · Hợp đồng · Đơn hàng theo ngày · Đối soát suất ăn · Phản ánh khách hàng · Chứng từ kế toán · Bảng kê thanh toán · Chốt sổ tháng · Đơn mua hàng · Nhà cung cấp · Tình trạng kho · Chứng từ kho · Kế hoạch sản xuất · Sổ sản xuất · Sổ giao hàng · Chấm công · Danh mục · Kho tri thức
- Trang đầu: [083-fin-acc-trang-dau-1366.png](img/flow/083-fin-acc-trang-dau-1366.png), [083-fin-acc-trang-dau-390.png](img/flow/083-fin-acc-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/wf-inbox` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/task-board` | Không có màn này (mã màn không tồn tại) → về Trang chủ |

## Các bước luồng đã chạy

| # | Bước | Thao tác | Kết quả | Đánh giá | Ảnh |
|---|---|---|---|---|---|
| 46 | E23 | Sau git merge main 1294e363 (ACC-UI-1) + build + chạy lại API 5194. 21 mục menu (đúng UAT_ROLES). Bảng kê thanh toán 12/2026 (2,0 s): tab Chờ đối soát 16 khách / 389 đơn (tạm tính), Sẵn sàng 7, Chờ khách 1, Đã xác nhận 1; Chứng từ kế toán (2,0 s): 1.362 chứng từ, 379 cần xử lý theo 4 nguyên nhân, Tải Excel AMIS (983); Chốt sổ tháng: 0/6 điều kiện, không có nút Khóa kỳ với fin-acc; Sổ sản xuất › mẻ › Nguyên liệu & xuất kho: Chi phí NL dự kiến 3.342.935 ₫ = 2.050 ₫/suất (giá thành chuẩn công thức) | Đạt (có vấn đề): khách KHB-00356 của E01 chưa có trong bảng kê (đơn 19–20/12 chưa tới ngày ăn – đúng tách). Nhiều khách thật “Chờ đối soát · 18–109 đơn” nhưng suất / tiền tạm tính = 0 (SGC 109 đơn → 0 đ). Tab “Tất cả 25” nhưng danh sách hiện >100 khách (cả “Không phát sinh”). Mã chưa có trên AMIS hiện hai kiểu “thành phẩm TP0002 (270) · TP0002 (12)”. Mẻ SANG6H-07 Trứng luộc Đã đóng gói nhưng Xuất NL = 0 / 1.631 quả (chưa xuất kho) → giá thành thực tế không có | Có vấn đề | [068-fin-acc-e23-bang-ke-1366](img/flow/068-fin-acc-e23-bang-ke-1366.png), [069-fin-acc-e23-bk-cho-doi-soat-1366](img/flow/069-fin-acc-e23-bk-cho-doi-soat-1366.png), [070-fin-acc-e23-chung-tu-1366](img/flow/070-fin-acc-e23-chung-tu-1366.png), [071-fin-acc-e23-chot-so-1366](img/flow/071-fin-acc-e23-chot-so-1366.png) |

## Vấn đề của vai

| Mã | Mức | Màn | Mô tả | Nghi nguyên nhân | Mã cũ |
|---|---|---|---|---|---|
| ACC4-E23-1 | 🟡 | Bảng kê thanh toán | Tab Chờ đối soát: nhiều khách thật "Chờ đối soát · 18–109 đơn" nhưng suất / tiền tạm tính = 0 (SGC 109 đơn → 0 đ); tab "Tất cả 25" nhưng danh sách hiện > 100 khách (cả "Không phát sinh"). | Tạm tính chỉ cộng suất đã nhận; đếm tab khác danh sách. | ACC3-E23-2 |
| ACC4-E23-2 | ⚪ | Chứng từ kế toán | Nguyên nhân "Mã chưa có trên AMIS" liệt kê 2 kiểu cùng mã: "thành phẩm TP0002 (270) · TP0002 (12)". | Nhãn mã theo loại chứng từ. |  |

