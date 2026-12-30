# PORTAL-BV-1 – Đối chiếu trước khi sửa và so mockup

Nền so sánh: `origin/product` `1610d2e5`. Ảnh: `D:\Duan\Delicare\PORTAL-BV-1-anh` (`truoc`, `mockup`, `may-tinh`, `dien-thoai`).

## 1. Chỗ khác mô tả trong PORTAL_BV_1.md

| Mô tả | Thực tế trong mã | Cách xử lý |
|---|---|---|
| Dùng CKEditor có sẵn trong `package.json` nếu giấy phép cho phép | CKEditor 5 là GPL v2 trở lên hoặc bản trả phí | Dùng Tiptap (MIT), xem D-234 |
| Màn Nội dung trang khách đang ẩn khỏi menu | Đúng: `Ui6HiddenLinks` và `GOLIVE1_retail_off.sql` cùng ẩn | Bỏ ẩn đúng một màn này ở cả hai nơi; Đơn khách lẻ, Sản phẩm bán lẻ vẫn ẩn |
| `/tin-tuc/<slug>` là đường dẫn thật | Trang khách dùng đường dẫn có `#` | `/tin-tuc/<slug>` mở được và chuyển thành `/#/tin-tuc/<slug>` ngay ở trang vào |
| Tạm ngừng bán lẻ | Bố cục trang khách thay toàn bộ nội dung bằng màn Tạm ngừng | Tách riêng mục Tin tức, đặt hàng vẫn chặn |
| Tên người gửi | Hệ thống ghép thêm tên đăng nhập sau họ tên | Màn duyệt chỉ hiện họ tên như mockup |

## 2. Bảng phần tử

| Mockup | Phần tử | Ảnh màn thật | Kết quả |
|---|---|---|---|
| 1 | Dải trên cùng: giờ nhận đơn, Giới thiệu, Chính sách, Tin tức và công bố, số gọi | `1-bai-1440` | Đạt |
| 1 | Đường dẫn trang, tiêu đề, dòng chuyên mục và ngày | `1-bai-1440` | Đạt |
| 1 | Nội dung: hai dòng tên căn giữa, 4 đầu mục lớn, đoạn văn | `1-bai-1440` | Đạt. Câu chữ theo tệp Word nguồn, không theo chữ minh họa của mockup |
| 1 | Tệp đính kèm (3): nhãn PDF, tên, số trang, dung lượng, Xem, Tải về, Chỉ xem | `1-bai-1440` | Đạt |
| 1 | Chân trang, cột Về chúng tôi có Tin tức và công bố | `1-bai-1440` | Đạt. Giữ các cột sẵn có |
| 2 | Ảnh giữa bài, danh sách, trích dẫn nền xanh, bảng | `2-bai-khac-1440` | Đạt |
| 3 | Nút lọc Tất cả và chuyên mục | `3-tin-tuc-1440` | Đạt. Chuyên mục chưa có bài thì không hiện (BV1-5.1) |
| 3 | Dòng chuyên mục và ngày, tiêu đề, tóm tắt, số tệp, ảnh đại diện bên trái | `3-tin-tuc-1440` | Đạt |
| 4 | Điện thoại: nút quay lại, tiêu đề 24, nội dung, tệp | `1-bai-390`, `1-bai-320` | Đạt |
| 5 | Xem trang khách, Viết bài mới, 6 tab, tìm, hai ô lọc, Quản lý chuyên mục | `5c-chuyen-muc-1440` | Đạt. Nhân viên Kinh doanh chỉ thấy tab Bài viết theo bảng quyền |
| 5 | Bảng 6 cột, nhãn trạng thái, Sửa, Xem | `5b-hai-nhan-1440` | Đạt. Thêm nút Ẩn, Hiện cho người duyệt |
| 6 | Viết bài, nhãn Nháp, Xem trước, Lưu nháp, Gửi duyệt | `6-viet-bai-1440` | Đạt. Thêm Xóa nháp trong nút ⋯ |
| 6 | Tiêu đề, thanh công cụ, vùng soạn | `6-viet-bai-1440` | Đạt. Thêm Căn phải, Làm lại |
| 6 | Tệp: tên hiển thị, quyền, Lên, Xóa, Thêm tệp | `6-viet-bai-1440` | Đạt |
| 6 | Chuyên mục, Ngày đăng, Tóm tắt, Ảnh đại diện | `6-viet-bai-1440` | Đạt. Ô ngày hiện theo ngôn ngữ của trình duyệt, như các màn khác |
| 7 | Duyệt bài, Chờ duyệt, bài đúng như khách thấy | `7-duyet-bai-1440` | Đạt. Tệp ghi rõ quyền thay cho nút Tải về |
| 7 | Khung Duyệt: ai gửi, lúc nào, Duyệt và đăng, Trả lại | `7-duyet-bai-1440` | Đạt. Thêm ô Lý do trả lại (bắt buộc) |
| 8 | Quay lại bài, tên tệp, dòng chỉ cho xem, chuyển trang, thu phóng, chữ mờ | `8-xem-tep-1440`, `8-xem-tep-390` | Đạt. Thêm phần trăm thu phóng |

Màn không có trong mockup: hai người cùng sửa (`6e`), bị trả lại (`6f`), phần thay đổi (`7c`), không tìm thấy bài, lỗi tải, tạm ngừng (`9-…`).
