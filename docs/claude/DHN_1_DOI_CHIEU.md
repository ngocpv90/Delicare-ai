# DHN-1 – Đối chiếu màn Đơn hàng theo ngày

Chụp 30/12/2026, bản sao dữ liệu tuần 53, mã `305ed161` (trước khi sửa). Ảnh màn cũ: `D:\Duan\Delicare\DHN-1-anh\man-cu` (33 ảnh: 16:52, 19:48, 20:52 × Kinh doanh, Trưởng phòng Kinh doanh, COO, Trưởng bếp chỉ xem × Ngày, Tuần).

## Phần 1. Mọi phần tử của màn cũ, chuyển đi đâu

### 1a. Chế độ Ngày

| # | Phần tử cũ | Màn mới |
|---|---|---|
| 1 | Tên màn, nút **?** hướng dẫn, đường dẫn trang | Giữ (khung chung) |
| 2 | Nút Ngày / Tuần | Giữ |
| 3 | Nhãn "Tự chốt 20:00 · còn n giờ" | Đồng hồ bên phải thanh ngày (b) |
| 4 | Nhãn "Đã chốt 20:00 · sửa phải xin duyệt đến 23:59 (còn …)" | Đồng hồ cam "Đã chốt, sửa phải duyệt · Còn … để gửi duyệt" (b, d) |
| 5 | Nhãn "Đã quá thời gian thay đổi" | "Đã khóa số · Cần thêm suất: Thêm đơn phát sinh" (d) |
| 6 | Nhãn "Đã giao xong" | "Đã giao · Chỉ xem" |
| 7 | Nhãn đỏ "Quá giờ chốt – còn n đơn chưa chốt" | Dòng đỏ cạnh đồng hồ, giữ số đơn |
| 8 | Nút Thêm đơn phát sinh | Giữ, hộp không đổi |
| 9 | Nút "Mở Đăng ký suất tuần" | Nút ⋯ → "Mở Kế hoạch tuần" (mục 4, DHN1-3.5) |
| 10 | Nút Xuất Excel | Nút ⋯ → Xuất Excel; giữ các cột, thêm tên món chính |
| 11 | Nút Chốt đơn theo ngày (người có quyền duyệt) | Nút ⋯, cùng điều kiện quyền |
| 12 | Dải thiếu nguyên liệu: chữ, "Xem nguyên liệu", "Lập phiếu mua", "Phải gửi NCC trước …" | Giữ nguyên chỗ, nguyên hàm `APP.materialGap.band` |
| 13 | Tab Cần xử lý | Lọc Tình trạng: **Chưa xong** (f, g); `tab=need` vẫn chạy |
| 14 | Tab Chờ duyệt | Lọc Chờ duyệt; `tab=appr` vẫn chạy |
| 15 | Tab Đơn phát sinh | Lọc Đơn phát sinh; `tab=extra` vẫn chạy |
| 16 | Tab Đã hủy | Lọc Đã hủy; `tab=cancel` vẫn chạy |
| 17 | Tab Tất cả | Lọc Tất cả (mặc định) |
| 18 | Tab Nguyên liệu, số "thiếu n" | Nút ⋯ → Nguyên liệu của ngày (kèm số thiếu); `tab=nl` vẫn chạy |
| 19 | Ô tìm khách, điểm giao, số đơn | Giữ, vẫn tìm được số đơn |
| 20 | Nút "✕ 1 điểm giao" khi mở từ Kế hoạch tuần (`loc`) | Giữ, đặt cạnh ô tìm |
| 21 | ‹ Ngày trước, › Ngày sau | Thanh 7 ngày, phím ← → (b); ‹ › đổi tuần |
| 22 | Ô chọn ngày, chữ hôm nay / ngày mai / hôm qua | Tên ngày bên trái, bấm để chọn (b) |
| 23 | Lọc Khách hàng (nhiều khách) | Bỏ theo (f): một ô tìm. `customer=` trên địa chỉ vẫn lọc đúng khách |
| 24 | Lọc Tiến độ | Lọc Tình trạng (f) |
| 25 | Lọc Menu: Có menu thêm | Lọc "Khác thực đơn chính" (f, h) |
| 26 | Lọc Menu: Vượt FC theo giá khách | Bỏ theo (f): danh sách tình trạng đã chốt không có mục này. Cảnh báo vẫn hiện ở cột Tình trạng |
| 27 | Tổng suất ngày, chú thích (điểm có đơn, thành tiền, so tuần trước) | Tổng cả ngày ở đầu bảng (c); chú thích chuyển sang rê chuột số tổng |
| 28 | Ô tích từng dòng, ô tích cả bảng | Bỏ theo (g) |
| 29 | Thanh "Đã chọn n đơn": Xác nhận n đơn | Lọc Chưa xác nhận → "Xác nhận cả n đơn" (g) |
| 30 | Thanh "Đã chọn n đơn": Xuất Excel dòng đã chọn, Bỏ chọn | Bỏ theo (g). Xuất Excel theo bộ lọc đang xem vẫn có |
| 31 | Dòng khách: tên, số điểm giao, tổng từng bữa, bấm gập | Giữ, bố cục mới; thêm "n điểm chưa xong" khi gập (c) |
| 32 | Tên điểm giao, "Từ đăng ký suất tuần · số đơn" | Tên điểm giao; số đơn chuyển sang rê chuột và trang chi tiết đơn |
| 33 | "Đơn phát sinh · số đơn · lý do" | Chữ tím "Đơn phát sinh", số đơn và lý do ở rê chuột (i) |
| 34 | "Gợi ý tuần gần nhất", "Chưa gửi khách", "Chờ khách", "Chưa có số" | Dưới ô trống: "Tuần trước n", "Gợi ý n"; trạng thái gửi khách ở rê chuột cột Tình trạng |
| 35 | Liên kết "Xem cả tuần" | Biểu tượng lịch cạnh tên điểm giao |
| 36 | "▸ Menu: …" mở bảng con: từng lựa chọn, món, số, FC | Tên món chính và số từng lựa chọn nằm ngay dưới số suất (c); đủ món và FC ở rê chuột |
| 37 | Nút Đổi menu trong bảng con | Biểu tượng Đổi menu cạnh tên điểm giao, cùng hộp |
| 38 | Nút "+ Thêm / đổi menu" (khi tắt Kế hoạch tuần) | Cùng biểu tượng Đổi menu, mở đúng chỗ cũ khi tắt Kế hoạch tuần |
| 39 | Câu "Đã qua giờ chốt – đổi menu dùng Đổi số / Đổi món" | Hết biểu tượng Đổi menu; đồng hồ đã nói rõ trạng thái |
| 40 | Cột Sáng, Trưa, Tối, Đêm, Tổng; chia lựa chọn khi rê chuột | Giữ; số là ô nhập, nút hoặc chữ theo giờ (d, e) |
| 41 | Cột Tiến độ: 5 chấm, "Đã xác nhận", "Đã chốt tuần · sửa tới 20:00", "Đã chốt", "Đang nấu", "Đã giao", "Đã đối soát", "Chưa có đơn", "Đã hủy" | Chữ ở cột Tình trạng (thay D-178 g); "sửa tới 20:00" nằm ở đồng hồ |
| 42 | Cột Cần chú ý: "Chưa có số", "Chưa có số – 18:00 đã nhắc" | Đỏ "Chưa có số" (thêm "đã nhắc 18:00") |
| 43 | "Không có đơn (đã chốt)" | "Không có đơn" |
| 44 | "Chưa xác nhận" + nút Xác nhận | Giữ ở cột Tình trạng |
| 45 | "Sửa sau chốt / Thêm đơn sau chốt / Lệch số – chờ duyệt", "(bạn là người gửi – người khác duyệt)" + nút Duyệt | "Chờ duyệt trưa 380 → 350" + nút Duyệt; người gửi thấy "Người khác duyệt" |
| 46 | "Hết hạn duyệt" | Giữ ở cột Tình trạng |
| 47 | "Bot đã từ chối" (đỏ) | Giữ ở cột Tình trạng |
| 48 | "Lệch ±n% so tuần trước" | "Tăng / Giảm n % so tuần trước" dưới số tổng |
| 49 | "Vượt FC theo giá khách (n menu)" | "Vượt FC" ở cột Tình trạng, chi tiết ở rê chuột |
| 50 | "Có menu thêm" | Chữ cam tên món khác thực đơn chính (h, i) |
| 51 | "Sáng, Trưa chưa có món" (đỏ) | "Chưa có món" đỏ dưới đúng bữa |
| 52 | Nút Đổi số | Trước 20:00 gõ thẳng vào ô; 20:00 – 23:59 bấm số mở khung Đổi số (d) |
| 53 | Nút Nhập số (điểm chưa có đơn) | Gõ thẳng vào ô trống; sau 20:00 bấm ô mở khung cũ |
| 54 | Bấm dòng mở chi tiết đơn, ‹ n / N › theo danh sách lọc | Bấm tên hoặc dấu › cuối dòng; ‹ n / N › giữ |
| 55 | Dòng "Tổng ngày" / "Tổng n dòng đang lọc" cuối bảng | Lên đầu bảng, tách theo món (c) |
| 56 | "Không có khách có hợp đồng hiệu lực cho ngày này", "Không có dòng phù hợp" | Giữ hai câu báo trống |

### 1b. Chế độ Tuần

| # | Phần tử cũ | Màn mới |
|---|---|---|
| 57 | Mở Đăng ký suất tuần | Nút ⋯ → Mở Kế hoạch tuần |
| 58 | Xuất Excel (khóa khi không có quyền) | Giữ, 2 trang |
| 59 | In bảng tuần | Nút ⋯ → In bảng tuần |
| 60 | Thẻ Tổng suất tuần, tuần trước, gồm phát sinh | Bên phải thanh tuần: tổng, "Gồm n ngoài đăng ký", tăng giảm, biểu đồ 7 ngày (k, l) |
| 61 | Thẻ Khách · điểm giao | Bỏ theo (k); số điểm giao ở từng khách, số khách ở hàng Cộng (rê chuột) |
| 62 | Thẻ Bữa có suất nhưng chưa có món | Đỏ "Chưa có món" ở đúng ô; tab Theo món ghi "Chưa tính n suất vì bữa chưa có món: …" |
| 63 | Thẻ Suất chưa xác nhận | Số nghiêng xám ở ô; lọc Chưa xác nhận kèm số điểm |
| 64 | Tab Bữa và món | Tổng cả tuần ở đầu tab Theo khách hàng (k); `tab=bua` mở Theo khách hàng |
| 65 | Tab Theo món, Theo khách hàng | Giữ |
| 66 | Ô tìm | Giữ |
| 67 | ‹ Tuần n › và lịch chọn tuần | Thanh tuần cùng kiểu thanh ngày; bấm tên tuần mở lịch tuần cũ |
| 68 | Lọc bữa, lọc khách hàng | Một nút Lọc gồm bữa và tình trạng; tìm khách bằng ô tìm (k) |
| 69 | Hộp Hiển thị: Chỉ menu khác mặc định | Lọc "Khác thực đơn chính" (g, h) |
| 70 | Hộp Hiển thị: Gồm suất chưa xác nhận, Hiện đủ món, Về mặc định, Xong | Bỏ theo (g); đủ món ở rê chuột |
| 71 | Tên ngày bấm mở ngày; "Đã chốt / Còn sửa được" | Giữ: "Đã giao", "Đã khóa số", "Đã chốt", "Chốt 20:00 tối nay", "Đang mở" |
| 72 | "Không phục vụ" | Giữ dưới tên ngày |
| 73 | Bấm số suất → hộp danh sách khách, điểm giao, nút Mở chi tiết ngày | Bấm số ở hàng tổng mở đúng hộp này (m) |
| 74 | "gồm n phát sinh" | Giữ, chữ tím |
| 75 | "+n menu khác · n suất" | Bỏ giới hạn 3 menu: hiện đủ 5 lựa chọn (k) |
| 76 | Vạch xanh / vạch cam, chú thích dưới bảng | Chữ cam, số nghiêng xám; chú thích mới dưới bảng (i) |
| 77 | "Số phần món = số suất × …" | Giữ ở rê chuột tên cột Món ăn |
| 78 | Điện thoại: chọn một ngày | Giữ, thêm cột Cả tuần |

