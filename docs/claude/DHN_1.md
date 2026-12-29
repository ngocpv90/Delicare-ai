# DHN-1 – Đơn hàng theo ngày: làm lại danh sách Ngày và bảng Tuần theo mockup đã duyệt

Anh giao 2026-12-29 21:56. Một phiên Claude Code, tự chạy theo D-126. Trạng thái: `TODO`.

**Điều kiện bắt đầu:** `KHT-FIX-3` đã xong mọi mục FIX3-0 → FIX3-5. Chưa xong thì dừng và báo, không làm song song (trùng `orderweek.js`, `OrderService.Week.cs`, hàm tính suất ngoài đăng ký).
**Bản gốc:** `product` nếu KHT-FIX-3 đã gộp; chưa gộp thì đúng commit cuối của `feat/KHT-FIX-3`. Nhánh mới `feat/DHN-1`, worktree mới `D:\Duan\Delicare\wt-dhn1`.
**Không push, không gộp, không triển khai** khi anh chưa ra lệnh riêng. Được commit trên nhánh.

## 1. Phạm vi

| Làm | Giữ nguyên, không vẽ lại |
|---|---|
| Danh sách chế độ **Ngày** (`sales.js`: `orderDay`, `odTool`, `odDraw`) | Trang chi tiết đơn `crm-order-detail` và mọi thao tác trên đó |
| Bảng chế độ **Tuần** (`order-week-table.js`) và Excel của bảng này | Khung Đổi số `APP.orderChange`, hộp Đổi menu `APP.owMenuDialog`, hộp Thêm đơn phát sinh `odExtra`, hộp Phê duyệt, hộp Chốt đơn theo ngày |
| Phần đọc `Order/GetDay`, `Order/GetWeekMeals`, `Order/ExportWeekMeals` | Bảng nguyên liệu của ngày, dải báo thiếu nguyên liệu, 4 bước Kế hoạch tuần |
| Một đường lưu số theo bữa (mục 4, DHN1-2) | Cách tính nhu cầu món, lựa chọn món, mua hàng, sản xuất, đối soát |

**Cấm sửa** `ProductionRules`, `MenuOptionRules`, `MealSplitRules`, `WeekPlanRules`, `WeekPlanService`. Thấy phải sửa thì dừng phần đó, ghi GAP.

## 2. Quyết định D-233 (chép nguyên vào DECISIONS.md)

Kiểm lại mọi nhánh trước khi ghi; số 233 đã có người dùng thì lấy số kế tiếp và sửa mọi chỗ nhắc.

### D-233 – Đơn hàng theo ngày: danh sách Ngày gõ số tại chỗ, bảng Tuần cùng kiểu, một thời điểm một nơi sửa số (anh chốt – 2026-12-29)

**Thay** D-178 (b, c, c2, d, e) và phần cột Tiến độ, Cần chú ý, nút Đổi số ở D-178 (g); D-227 (k, l) phần tab, thẻ số và hộp Hiển thị; D-211 (n) phần "sửa ở cả hai màn". **Giữ** D-165, D-170 về giờ chốt và duyệt; D-178 (f); D-227 (c, m, o, p); D-228; D-230; D-232.

| # | Đã chốt |
|---|---|
| (a) Mở màn | Mở từ menu là **ngày mai**. Có `date` trên địa chỉ thì theo `date`. |
| (b) Thanh ngày | Trái: tên ngày, bấm để chọn ngày bất kỳ. Giữa: 7 ngày của tuần, ô xanh trượt tới ngày đang xem, chấm là hôm nay, ‹ › đổi tuần, phím ← → đổi ngày. Phải: đồng hồ giờ chốt; dưới 30 phút đổi cam, đếm từng giây. Không có nút Hôm nay, Ngày mai. |
| (c) Danh sách Ngày | Tổng cả ngày ở đầu bảng, tách theo món. Mỗi khách một dòng tổng từng bữa, bấm để gập. Mỗi điểm giao: số suất từng bữa, dưới số là **tên món chính**. Có Thu gọn tất cả, Mở tất cả. |
| (d) Sửa số | Trước 20:00 hôm trước: gõ thẳng vào ô, Enter hoặc rời ô là lưu, có Hoàn tác. 20:00 – 23:59: bấm số mở khung Đổi số đang có, phải có lý do và duyệt (D-165). Từ 00:00 ngày ăn: chỉ xem. |
| (e) Một thời điểm một nơi sửa | Tuần **chưa qua mốc chốt tuần** (20:00 Thứ Sáu tuần trước): danh sách Ngày **chỉ xem**, có nút **Sửa ở Kế hoạch tuần** mở đúng tuần, bước 2. Qua mốc đó: gõ số ở danh sách Ngày. Lý do: sửa trước mốc làm kế hoạch đã duyệt phải trình lại (D-228 g). |
| (f) Lọc | Một ô tìm và một ô **Tình trạng**: Tất cả, Chưa xong, Chưa có số, Chưa xác nhận, Chờ duyệt, Đã xác nhận, Đang nấu, Đã giao, Khác thực đơn chính, Đơn phát sinh, Đã hủy. Chỉ hiện mục có số. Lọc hoặc tìm thì bảng tự mở ra. |
| (g) Không có ô tích | Bỏ chọn nhiều bằng ô tích, bỏ hộp Hiển thị, bỏ khối Cần xử lý. Xác nhận nhiều đơn: lọc Chưa xác nhận → **Xác nhận cả n đơn**. |
| (h) Khác thực đơn chính | Trưa, Tối: ăn menu khác menu chính. Sáng, Đêm: chỉ tính menu riêng ngoài thực đơn tuần; **Lựa chọn 1 – 5 của tuần không tính là khác**. |
| (i) Màu, dùng chung với Kế hoạch tuần | Cam: khác thực đơn chính. Số nghiêng xám: chưa xác nhận. Tím: phát sinh. Đỏ: chưa có số, chưa có món. Xanh dương: chờ duyệt. Luôn kèm chữ, không chỉ dùng màu. |
| (k) Bảng Tuần | **Chỉ xem.** Thanh tuần cùng kiểu thanh ngày, bên phải là tổng suất, tăng giảm so tuần trước, biểu đồ 7 ngày. Hai tab: **Theo khách hàng** (mở sẵn, khách gập) và **Theo món**. Tổng cả tuần ở đầu bảng, đủ 5 lựa chọn Sáng, Đêm. Một nút Lọc gồm bữa và tình trạng. |
| (l) Tổng tuần | Là mọi đơn của tuần, ghi rõ "Gồm n ngoài đăng ký". Trừ phần đó phải bằng số ở bước 2 và bước 4 của Kế hoạch tuần. Cùng một hàm với D-232 (n). |
| (m) Từ Tuần sang Ngày | Bấm số của điểm giao mở màn Ngày đúng ngày, tới đúng dòng điểm giao. Bấm tên ngày mở ngày đó. Bấm số ở hàng tổng mở hộp danh sách khách, điểm giao đang có. |

Mockup: `docs/frontend-handoff/assets/don-hang-theo-ngay-v4/index.html`. Mockup lệch bảng trên thì theo bảng.

## 3. Mockup

Mở tệp trên, thử đủ 3 nút giờ ở đầu trang, cả hai chế độ, các cỡ 1440, 1366, 820, 390, 320. Chép mockup từ repo chính `D:\Duan\Delicare\Delicare-ai\docs\frontend-handoff\assets\don-hang-theo-ngay-v4\`. Số liệu trong mockup là minh họa. Không tự thiết kế khác, không tự bỏ phần nào.

Mockup chưa vẽ, bắt buộc có:
- (e): ngày thuộc tuần chưa chốt thì ô số là chữ, bên phải thanh ngày ghi "Sửa ở Kế hoạch tuần" kèm nút.
- Dải báo thiếu nguyên liệu (`APP.materialGap.band`) giữ đúng chỗ hiện nay, chỉ hiện khi có thiếu.
- Các cảnh báo `NO_DISH`, `FC_OVER`, `APPROVAL_EXPIRED`, `BOT_REFUSED`, `DEVIATION`, "Quá giờ chốt, còn n đơn chưa chốt": ghi ngắn ở cột Tình trạng hoặc cạnh đồng hồ. Không được mất cảnh báo nào đang có.
- Người chỉ có quyền xem: không có ô nhập, không có nút thao tác.

## 4. Việc cần làm

### DHN1-0 Chụp trước khi sửa
Chụp màn thật hiện tại, hai chế độ, ba khung giờ, 4 vai (Kinh doanh, Trưởng phòng Kinh doanh, COO, vai chỉ xem). Liệt kê **mọi** nút, liên kết, nhãn, cảnh báo đang có vào `docs/claude/DHN_1_DOI_CHIEU.md`. Mỗi dòng ghi: chuyển đi đâu ở màn mới, hoặc bỏ theo mục nào của D-233. Không có dòng nào bị bỏ mà không ghi.

### DHN1-1 Dữ liệu màn Ngày
`Order/GetDay` hiện chưa đủ. Thêm trường vào model trả về, **không thêm bảng, cột**:
1. Mỗi bữa của điểm giao: `ContractMealId`, số cùng thứ tuần trước **theo bữa** (hiện chỉ có theo cả điểm).
2. Điểm chưa có đơn: danh sách bữa theo hợp đồng để hiện ô nhập từng bữa.
3. Mỗi lựa chọn: cờ khác thực đơn chính theo D-233 (h). Dùng lại điều kiện của `MenuOptionNeedsApproval`, không viết điều kiện mới; menu chính (lựa chọn nhỏ nhất) luôn là không khác. Tên món chính lấy từ `MainText`.
4. Tuần đã qua mốc chốt chưa: `IsWeekLocked`.
5. Số chờ duyệt của đơn: bữa nào, số cũ, số đề nghị. Dùng lại cách đọc của `PendingChangesAsync`.

### DHN1-2 Lưu số ngay trong bảng
1. Thêm một lệnh mỏng (đề nghị `Order/SaveDayMeal`): điểm giao, ngày, `ContractMealId`, số mới, số cũ đang thấy. Bên trong gọi **hàm lõi `SaveWeek`** với `ListMealTotal`, để dùng chung cách chia D-227 (c).
2. **Không** gọi `SaveWeekManual`: hàm đó khóa khi kế hoạch tuần đang chờ duyệt, sẽ chặn cả sửa số ngày mai (D-228 i nói vẫn chạy theo số hiện có).
3. **Không** gửi tổng cả ngày (`SaveWeekTotals`): D-211 (l) cấm tự chia tổng ngày cho các bữa.
4. Máy chủ kiểm: quyền Sửa `crm-order`; tuần đã qua mốc chốt (D-233 e); chưa quá 20:00 hôm trước; số cũ còn khớp, lệch thì báo "Số vừa được người khác đổi thành n" và tải lại; đơn không có yêu cầu đang chờ duyệt.
5. Đơn **phát sinh**: không gõ tại chỗ. Bấm số mở khung Đổi số đang có.
6. Kết quả có cảnh báo hoặc phải duyệt thì báo đúng như vậy, không báo "Đã lưu". Lưu lỗi thì trả số cũ, báo lý do.
7. Hoàn tác phải trả đúng số **từng lựa chọn** trước khi sửa, không chỉ tổng bữa. Quá giờ chốt thì Hoàn tác hết hiệu lực và nói rõ.
8. Sau khi lưu giữ vị trí cuộn và ô đang chọn; Enter xuống điểm giao kế tiếp cùng bữa.
9. Sửa số không tự đổi tình trạng xác nhận khác với cách `SaveWeek` đang làm.

### DHN1-3 Màn Ngày
1. Làm theo D-233 (a → i) và mockup.
2. Đồng hồ theo giờ máy chủ, không theo giờ máy người dùng. Tới 20:00 tự chuyển sang trạng thái đã chốt và tải lại, không cần mở lại trang.
3. Mở mặc định là ngày mai nên rà các liên kết đang ngầm hiểu là hôm nay: ô số và nút "Xem tất cả" ở `dashboard.js`, link `crm-order?tab=nl` không kèm ngày ở `purchase-slip.js`. Thêm ngày để kết quả giữ như cũ.
4. Địa chỉ cũ vẫn chạy: `date` (gồm `tomorrow`), `loc`, `customer`, `id`, `mode=week`. `tab=need` → lọc Chưa xong; `tab=appr` → Chờ duyệt; `tab=extra` → Đơn phát sinh; `tab=cancel` → Đã hủy; `tab=nl` → bảng nguyên liệu của ngày.
5. Nút ⋯: Xuất Excel, Nguyên liệu của ngày, Mở Kế hoạch tuần, Chốt đơn theo ngày (đúng quyền). Bỏ chữ "Đăng ký suất tuần" trên màn này.
6. ‹ n / N › ở trang chi tiết đơn vẫn chạy theo danh sách đang lọc.

### DHN1-4 Bảng Tuần
1. Làm theo D-233 (h → m) và mockup. Sửa `GetWeekMeals`: cờ khác thực đơn chính theo cùng hàm với DHN1-1; trả tên món chính ở **từng ô điểm giao** (hiện xóa danh sách món nên màn hiện "Thực đơn tuần" hoặc "Lựa chọn 2"); trả đủ 5 lựa chọn.
2. Thêm suất **ngoài đăng ký** (cả tuần), dùng đúng hàm của FIX3-4. Không viết hàm thứ hai.
3. Thêm số chờ duyệt để hiện "Chờ duyệt n" dưới số, cả khi khách đang gập.
4. Khách đang gập vẫn thấy: số nghiêng khi có điểm chưa xác nhận, "Chưa có số", "Chờ duyệt". `GetWeekMeals` chỉ đọc đơn đã có, nên điểm **chưa có đơn** phải được bổ sung theo hợp đồng còn hiệu lực, cùng cách của `GetDay`.
5. Theo món: bữa có suất mà chưa có món thì ghi dưới bảng "Chưa tính n suất vì bữa chưa có món: …".
6. Lọc Khác thực đơn chính: mọi con số chỉ còn suất khác thực đơn (D-227 l).
7. Điện thoại: chọn một ngày, hiện cột ngày đó và cột Cả tuần.
8. Địa chỉ cũ `tab=bua` mở Theo khách hàng. Bỏ lựa chọn cũ lưu trên máy (`dc.orderWeek.show`).

### DHN1-5 Excel và in
1. Excel bảng Tuần còn 2 trang: Theo khách hàng (tổng từng bữa ở đầu, có tên món chính) và Theo món. Cùng bộ lọc, cùng số với màn. Không ghi "(menu khác)" cho Lựa chọn 2 – 5 của Sáng, Đêm.
2. In A3 ngang: in đủ mọi khách, kể cả đang gập.
3. Excel màn Ngày: giữ các cột đang có, thêm tên món chính từng bữa.

## 5. Số tính tay bắt buộc đúng

**A. Gõ số.** Bữa Sáng đang 170 / 80 / 50, tổng 300, tuần đã qua mốc chốt, trước 20:00:

| Thao tác | Kết quả |
|---|---|
| Gõ 350 | 220 / 80 / 50 |
| Gõ 100 | 1 / 61 / 38 |
| Gõ 100 rồi Hoàn tác | 170 / 80 / 50 |
| Điểm ăn trọn Lựa chọn 3, 200 → 260 | 0 / 0 / 260 |
| Cùng ô, người khác vừa đổi thành 320 | Không lưu, báo số mới 320 |
| Kế hoạch tuần đang chờ duyệt, tuần đã qua mốc chốt | Vẫn lưu được |
| Ngày thuộc tuần chưa qua mốc chốt | Không có ô nhập; gọi thẳng máy chủ cũng bị từ chối |
| Gọi máy chủ lúc 20:00:00 | Bị từ chối, màn mở khung Đổi số |

**B. Tổng tuần.** Hai điểm giao, mỗi điểm 100 suất Trưa mỗi ngày, T2 → T7. Thêm một đơn phát sinh 30 suất Thứ Ba:

| Chỗ xem | Số |
|---|---|
| Tổng tab Tuần | **1.230**, ghi "Gồm 30 ngoài đăng ký" |
| Bước 2 và thẻ bước 4 Kế hoạch tuần | **1.200** |
| Màn Ngày Thứ Ba | **230** |

**C. Khác thực đơn chính.** Sáng chia 170 / 80 / 50, Trưa 40 suất Menu phụ 1: lọc Khác thực đơn chính ra đúng **40** suất.

## 6. Cách kiểm, bắt buộc

1. `DHN_1_DOI_CHIEU.md` có thêm bảng phần tử: phần tử · ảnh mockup · ảnh màn thật · Đạt / Không đạt. **Thiếu một phần tử là chưa xong.** Test hay code không thay được ảnh.
2. **Tự mở từng ảnh để xem.** Cỡ 1440, 1366, 820, 390, 320. Xem lề, thẳng cột, chữ bị cắt, tràn ngang.
3. **Dữ liệu thật tuần 53** trên bản sao DB: tên khách dài, nhiều điểm giao. Đo thời gian mở màn trước và sau, không được chậm hơn quá 10%.
4. **Dữ liệu xấu:** hai đơn trùng điểm trùng ngày, điểm đã ngừng, khách hết hợp đồng, bữa chưa có món, 5 lựa chọn, tuần kiểu cũ, đơn chờ duyệt, đơn hết hạn duyệt, đã hủy.
5. **Cân số tự động:** tổng Tuần = Σ 7 ngày = Σ khách = Σ điểm giao = Σ bữa; mỗi ngày của Tuần = tổng màn Ngày; tổng Tuần − ngoài đăng ký = bước 2 = thẻ bước 4; màn = Excel. Lệch một số là Không đạt.
6. **Kế hoạch tuần không đổi:** chụp số của cả 4 bước trước và sau khi sửa code trên cùng dữ liệu, phải giống hệt. Chạy lại U1 → U31 và bộ kiểm KHT-FIX-3.
7. **Đi qua mọi đường dẫn vào màn:** Kế hoạch tuần (ô ngày khóa, tên ngày, Đơn hàng cả tuần), Việc của tôi, thông báo, phiếu mua, Bảng điều hành, hồ sơ khách.
8. Làm thật qua giao diện, đúng vai: gõ số → sản xuất, mua, chia suất, giao, đối soát nhận đúng số mới. Sau 20:00: đổi số → duyệt → số mới. Người gửi không tự duyệt.
9. Giả đồng hồ máy chủ ở 19:29, 19:31, 19:59:59, 20:00, 23:59:59, 00:00 và quanh mốc Thứ Sáu 20:00.
10. Dùng được bằng bàn phím và trình đọc màn hình: thanh ngày, ô số, icon Đổi menu, Xem cả tuần.
11. Xanh: `dotnet test` (cập nhật `MktWeekMealsTests`), `ng build`, full-flow, `responsive-audit`, `net-audit`, cú pháp JS, SQL Server 2022. Lượt cuối chạy trọn trên **cùng một commit**.

## 7. Bàn giao

- Ảnh màn thật và mockup đặt cạnh nhau: `D:\Duan\Delicare\DHN-1-anh`. Chat đối chiếu từng ảnh rồi mới đề nghị anh cho triển khai.
- Cập nhật DECISIONS (D-233), ROADMAP, PROGRESS, BUSINESS_RULES, BUSINESS_FLOW_MAP, HDSD Kinh doanh. Ghi chú "sửa bởi D-233" ở D-178, D-211 (n), D-227.
- Báo cáo cuối: từng mục DHN1-0 → DHN1-5 Đạt / Không đạt / Chưa chạy, commit, việc còn lại. Còn mục chưa đạt thì ghi `PARTIAL`, **không ghi DONE**.

## 8. Giới hạn

- Phát sinh vấn đề: nêu 3 cách, chọn cách tốt nhất, làm luôn, ghi "Quyết định tự chọn". **Không tự bỏ phần tử của mockup, không tự đổi quyết định.**
- Không thêm bảng, cột; cần thì ghi GAP PROPOSED. Không xóa dữ liệu, không thao tác trên product. Không đọc hay ghi khóa, mật khẩu, `.env`.
- Nút "Sửa số suất" ở trang chi tiết đơn giữ như cũ, kể cả tuần chưa chốt. Ghi vào GAP để anh quyết sau, không tự khóa.
- Không đụng worktree của phiên khác.
