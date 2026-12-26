# Đề xuất: luồng Thực đơn tuần – PROPOSED, chờ anh duyệt

> Ngày soạn: 25/12/2026. Trạng thái: **ĐÃ DUYỆT 25/12/2026 – thành D-224 và ROADMAP mục TDM.** Tệp này chỉ giữ lý do; Claude Code làm theo D-224 và TDM.
> Căn cứ: đọc code nhánh `product` (`wt-product`) và tài liệu; **chưa chạy thử**. Chưa cấp số quyết định, chưa ghi ROADMAP / DECISIONS.
> Liên quan: D-207, D-209, D-196, D-181, D-191, D-212.

> **Cập nhật 25/12/2026 22:26:** anh đã duyệt giải pháp và mockup bản 5 (mục 5). D-224 **thay** các phần trùng ở mục 2, 3 và 4.

**Hướng đề xuất:** giữ nguyên khung luồng (lập menu → chọn 28 ô → COO công bố → đăng ký suất → mua hàng → sản xuất). Tuần đầu chạy bằng quy ước tay, sau ngày đầu sửa theo ba đợt.

## 1. Tuần đầu 28/12 – không sửa code

| Việc | Ai | Khi nào |
|---|---|---|
| Soạn sẵn 28 menu theo mã món | Kinh doanh, Bếp trưởng | Thứ Bảy 26/12 |
| Nhập menu, Gợi ý cả tuần, rà, gửi duyệt | Kinh doanh | Chủ nhật, ngay sau khi nạp xong đợt 3 |
| Duyệt & công bố | COO | Khoảng 13:00, muộn nhất 15:00 Chủ nhật |
| Sao lưu, **rồi mới** nạp đợt 4 | Quản trị | Sau khi công bố |
| Nhập suất và bấm Xác nhận từng đơn | Kinh doanh | 14:00–16:00 |
| Lập, duyệt, gửi phiếu mua | Kinh doanh, CEO | 16:00–19:00 |
| Bật lại job | Người giữ máy chủ | Trước 19:30 |

Quy ước tạm:
- Không đổi món có mặt ở hai bữa trong cùng ngày.
- Suất tăng sau khi đã đổi món: gửi thêm một yêu cầu đổi món.
- Giá suất chuẩn để trống; COO xem tỷ lệ chi phí khi duyệt.

Dự phòng: 13:30 chưa đủ menu thì lập tối thiểu 4 menu (2 cho Trưa / Tối, 2 cho Sáng / Đêm), chấp nhận lặp.

## 2. Sửa sau ngày đầu

### Đợt 1 – Đúng số
| Điểm | Hiện tại | Đề xuất | Phương án khác |
|---|---|---|---|
| Đổi món sai số | Yêu cầu không lưu bữa, giữ số suất lúc gửi (`MenuChangeRequestService.Cell.cs:127`, `ProductionRules.cs:179`) | Lưu bữa và menu; đổi cho mọi khách thì áp toàn bộ suất. **Có thể cần thêm cột – GAP, chờ anh** | Chặn đổi món có ở hai bữa: sửa ít, không xử lý được suất tăng |
| Đổi món khi đã có phiếu mua | Màn đổi món không báo | Hiện cảnh báo và nguyên liệu lệch, như khi sửa công thức | – |

### Đợt 2 – Không tắc
| Điểm | Hiện tại | Đề xuất | Phương án khác |
|---|---|---|---|
| COO chưa duyệt khi quá hạn | Hạn Thứ Năm chỉ là nhãn (`MenuService.Week.cs:95`) | Nhắc 09:00 Thứ Sáu; 15:00 chuyển CEO duyệt thay | Tự công bố; hoặc chỉ nhắc |
| Ngày nghỉ, bữa không phục vụ | Vẫn phải đủ 28 ô (`MenuService.WeekSet.cs:228`) | Đánh dấu "Không phục vụ" trên ô, chặn nhập suất vào ô đó | Danh mục ngày lễ chung |

### Đợt 3 – Đỡ thao tác
| Điểm | Hiện tại | Đề xuất | Phương án khác |
|---|---|---|---|
| Khách có menu riêng | Menu thêm không chép sang tuần sau (`OrderService.Week.cs:556-587`) | Nút "Lấy menu riêng tuần trước", xem rồi lưu | Khai menu cố định theo khách |
| Đổi cả menu sau công bố | Chỉ đổi từng món (`MenuService.Week.cs:360`) | "Đổi menu ngày này", COO duyệt một lần; làm sau đợt 1 | Mở lại cả tuần đã công bố |
| Trần giá | Chưa bật; cảnh báo dùng ba loại giá bán (`MenuService.Set.cs:44`, `SupplierMaterialService.Cost.cs:82`) | Một giá suất chuẩn cho mọi cảnh báo chung; giá khách chỉ khi xem từng khách | Dùng giá hợp đồng thấp nhất |
| Lặp món | Thiếu menu thì gợi ý lặp một cặp; món chính chỉ so trong tuần (`MenuService.WeekSet.cs:217-229, 484`) | Xoay đều; so với cuối tuần trước; chỉ cảnh báo | – |

## 3. Chờ anh quyết

| # | Câu hỏi | Đề xuất | Anh duyệt |
|---|---|---|---|
| 1 | Người trực và người thay COO, CEO Chủ nhật 27/12 | Chốt tên trong Thứ Bảy 26/12 | ☐ |
| 2 | Nạp đợt 1–3 từ tối Thứ Bảy | Có, nếu tệp thật qua hết kiểm tra | ☐ |
| 3 | Đợt 1 làm trước hay sau 28/12 | Ngay sau ngày đầu | ☐ |
| 4 | CEO duyệt thay COO từ 15:00 Thứ Sáu | Đồng ý | ☐ |
| 5 | Đánh dấu "Không phục vụ" trên ô | Đồng ý | ☐ |
| 6 | Bốn giá suất chuẩn Sáng / Trưa / Tối / Đêm | Đặt sau tuần đầu | ☐ |
| 7 | Phương án đề xuất ở đợt 1–3 | Đồng ý | ☐ |

Khi anh duyệt: soạn quyết định và task ROADMAP; đợt 2 và 3 làm mockup cho anh xem trước.

## 4. Cách lên thực đơn cho tuần – bổ sung 25/12/2026 (đã thay bằng D-224)

Anh nêu: vấn đề nằm ở cách lên thực đơn cho tuần. Nhận định: hệ thống xếp theo **tên menu**, chưa xếp theo **món** (`MenuService.WeekSet.cs:469-504`). Cột hậu quả là suy đoán, cần xác nhận với thực tế.

| # | Vấn đề | Hậu quả |
|---|---|---|
| 1 | Chỉ tránh trùng menu; trùng món chính chỉ cảnh báo sau khi xếp | Hai menu khác tên vẫn có thể cùng món chính |
| 2 | Không xét món phụ, rau, canh, nguyên liệu chính, cách nấu | Nhiều ngày liền cùng một loại thịt hoặc một cách nấu |
| 3 | Cần 28 menu mới đủ một tuần không lặp; thiếu thì lặp một cặp | Phải nuôi danh sách menu rất dài |
| 4 | Bếp trưởng chỉ được xem, không có bước góp ý | Thực đơn có thể vượt sức bếp mà COO không biết |
| 5 | Gợi ý không xét hàng tồn, số suất, chi phí cả tuần | Sửa tay nhiều, dễ lệch chi phí |

| Phương án | Ưu | Nhược |
|---|---|---|
| **A. Giữ menu, sửa cách gợi ý (đề xuất):** tránh trùng món chính và nguyên liệu chính, xoay đều khi thiếu, thêm bước Bếp trưởng xem trước COO | Giữ phần đã làm, sửa ít nhất | Vẫn phải lập danh sách menu |
| B. Chỉ chọn món chính cho từng ô, hệ thống ghép rau, canh, món phụ | Ít việc nhất, không cần 28 menu | Làm lại màn và quy tắc ghép món |
| C. Khung 4 tuần xoay vòng | Nhanh, dễ mua hàng | Dễ nhàm; đã bỏ ở D-207 |

Phương án A thay dòng "Lặp món" ở đợt 3 mục 2. Nếu vướng chính là lập menu mất công thì xem lại phương án B.

| # | Câu hỏi | Đề xuất | Anh duyệt |
|---|---|---|---|
| 8 | Cách lên thực đơn tuần: A, B hay C | A | ☐ |
| 9 | Thêm bước Bếp trưởng xem trước khi gửi COO | Có | ☐ |

## 5. Quyết định và task

**Đã ghi chính thức 25/12/2026** theo lệnh anh: quyết định ở `DECISIONS.md` **D-224**, task ở `ROADMAP.md` mục **TDM** (TDM-0 → TDM-8). Hai chỗ đó là bản dùng; tệp này chỉ giữ lý do.

## 7. Rà lại các vấn đề đã nêu

| # | Vấn đề | Sau giải pháp | Xử lý |
|---|---|---|---|
| 1 | Nút lập tuần tạo ngay, chỉ theo thứ tự | Hết | TDM-2, 3 |
| 2 | Lập được tuần đã qua | Hết | TDM-2 |
| 3 | Bắt đủ 28 ô, kể cả ngày nghỉ | Hết | TDM-2 |
| 4 | Trần giá chặn lưu, cần 4 giá suất chuẩn | Hết, không cần đặt 4 giá nữa | TDM-2 |
| 5 | Cần 28 menu mới đủ tuần | Hết với kiểu Từng món | TDM-3 |
| 6 | Đổi món nhầm bữa, sai số suất | Không tự hết | TDM-1 |
| 7 | Tin gửi khách còn tên món cũ | Không tự hết | TDM-1 |
| 8 | Đổi món không báo đã có phiếu mua | Không tự hết | TDM-1 |
| 9 | Bữa trống có suất | Mới phát sinh | TDM-4 |
| 10 | Đường duyệt cũ bỏ qua cảnh báo | Còn | TDM-2 |
| 11 | Tỷ lệ FC tính theo ba loại giá | Còn | **Đề xuất:** cảnh báo chung dùng giá hợp đồng bình quân; giá khách chỉ khi xem từng khách |
| 12 | Gợi ý theo menu lặp một cặp; không so tuần trước | Còn một phần | **Đề xuất:** xoay đều; so món chính với cuối tuần trước |
| 13 | Quá hạn COO chưa duyệt | Còn | **Đề xuất:** nhắc 09:00 Thứ Sáu, 15:00 CEO duyệt thay |
| 14 | Bếp trưởng không góp ý trước khi duyệt | Còn | **Đề xuất:** báo Bếp trưởng khi gửi duyệt, góp ý trong nửa ngày, không chặn |
| 15 | Menu riêng của khách không chép sang tuần sau | Còn | **Đề xuất:** nút Lấy menu riêng tuần trước, làm sau khi thử trọn tuần |
| 16 | Đổi cả menu của một bữa sau công bố | Còn với kiểu Theo menu | **Đề xuất:** làm sau khi thử trọn tuần |
| 17 | Lập trước nhiều tháng, công thức và giá có thể đổi | Mới phát sinh | **Đề xuất:** Thứ Tư kiểm lại tuần sau, báo món mất công thức hoặc vượt FC |
| 18 | Hướng dẫn nạp chưa có bước lập thực đơn 28/12 | Còn, gấp | Làm tay theo mục 1 |

Anh đã đồng ý các dòng ghi **Đề xuất** (11 – 17) lúc 22:29: dòng 11 – 14, 17 làm ở TDM-2 và TDM-4; dòng 15 là TDM-7, dòng 16 là TDM-8.
