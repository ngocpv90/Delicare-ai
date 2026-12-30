# KHT-FIX-3 – Kế hoạch tuần: làm đúng mockup đã duyệt, chia suất bữa Sáng và Đêm, sửa số liệu bước 4

Anh giao 2026-12-29 20:46. Một phiên Claude Code, tự chạy theo D-126. Trạng thái: `TODO`.

**Bản gốc:** `product` mới nhất (server đang chạy b2456963). Nhánh mới `feat/KHT-FIX-3`, worktree mới `D:\Duan\Delicare\wt-khtfix3`.
**Không push, không gộp, không triển khai** khi anh chưa ra lệnh riêng. Được commit trên nhánh.

## 1. Vì sao có task này

Bước 4 trên product thiếu phần lớn so với mockup đã duyệt mà vẫn được ghi DONE. Các chỗ hở:

1. `YCD_DOI_CHIEU.md` (27/12) ghi các dòng 78, 79, 84–87, 89–91, 95–97, 101, 103–105, 107 là "Thêm" hoặc "Đổi". Task YCD-4 lại ghi "chỉ thêm 4 điểm, giữ mọi phần cũ", trong khi phần cũ chưa từng được làm. Không ai mở lại bảng để đóng từng dòng.
2. U19, U31 chỉ thử số tổng, nút trình, nút duyệt và tràn ngang. Không có dòng nào so màn thật với mockup.
3. U19.6 thấy cảnh báo "tiền tính theo 1.800 suất, đăng ký có 800 suất" nhưng ghi **Đạt**, vì coi hiện cảnh báo là đúng.
4. Bảng đối chiếu quyết định ghi "Có bằng chứng" khi có test liên quan, kể cả khi test không chứng minh phần giao diện.

Mục 6 sửa cách kiểm để không lặp lại.

## 2. Quyết định D-232 (chép nguyên vào DECISIONS.md)

### D-232 – Bữa Sáng, Đêm chia suất theo lựa chọn ở bước 2; bước 4 theo đúng mockup, một nguồn số (anh chốt – 2026-12-29)

**Sửa** D-229 (a, g, h, o). **Bổ sung** D-227 (c), D-228 (f, i). Phần khác giữ nguyên.

| # | Đã chốt |
|---|---|
| (a) Số lựa chọn mở sẵn | Tuần mới: **Sáng 3, Đêm 2**. Bấm **+ Thêm lựa chọn** tới tối đa 5. Lựa chọn thêm có nút **−** đỏ để bỏ. Tuần nhân bản giữ số lựa chọn của tuần nguồn. Trưa, Tối không đổi. |
| (b) Chia suất ở bước 2 | Mỗi dòng bữa Sáng, Đêm của điểm giao mở được khung chia suất: hàng là lựa chọn, cột là ngày. Lựa chọn 1 tự nhận phần còn lại. Khách ăn trọn một lựa chọn khác thì lựa chọn đó tự nhận. Mặc định mọi khách vẫn ăn Lựa chọn 1. |
| (c) Hiện bao nhiêu lựa chọn | Mở sẵn theo (a). Điểm đang có suất ở lựa chọn 4, 5 thì tự hiện. Chỉ thêm được lựa chọn mà bước 1 đã có; hết thì ẩn nút thêm. Ngày lựa chọn chưa có món thì không nhập được, ghi "Chưa có món". |
| (d) Chia vượt tổng | Báo lỗi ngay trong khung, không lưu. |
| (e) Đổi tổng suất | Giữ D-227 (c), một quy tắc cho mọi đường nhập. Giảm dưới số đã chia thì các lựa chọn khác giảm theo tỉ lệ, phần lẻ vào Lựa chọn 1, có thông báo và Hoàn tác. |
| (f) Dồn suất | Icon ở mỗi lựa chọn: dồn cả tuần (điện thoại: từng ngày) vào lựa chọn đó. Bỏ qua ngày chưa có món và nói rõ. |
| (g) Bỏ ô tích ở bước 2 | Bỏ cột ô tích, ô chọn cả bảng, thanh "Đã chọn n điểm giao". Gửi khách và tải phiếu chạy theo bộ lọc đang chọn. Xác nhận thay khách làm ở từng dòng. |
| (h) Đổi menu là icon | Icon ⇄ như bước 3, ở dòng khách và dòng điểm giao, có tên khi rê chuột và khi dùng bàn phím, có nhãn cho trình đọc màn hình. Không dùng nút chữ. |
| (i) Khách thấy gì | Phiếu Excel của bữa Sáng, Đêm có đủ các lựa chọn đã có món, kể cả khi điểm chưa chia. Tin Zalo ghi số từng lựa chọn khi điểm có chia. |
| (k) Một kiểu lập | Bỏ hai kiểu Theo menu và Từng món cho **mọi tuần lập mới**, kể cả tuần nhân bản. Tuần cũ còn Nháp thì chuyển sang bảng nhiều lựa chọn. Tuần cũ đã gửi duyệt, đã công bố, đang chạy, đã qua thì giữ nguyên để tra soát. |
| (l) Giá thành bước 1 | Sáng, Đêm: giá thành và FC **riêng từng lựa chọn, từng ngày**, không cộng gộp. Món chưa có giá thì ghi "thiếu giá n món", không hiện FC. FC cả tuần tính theo số suất. |
| (m) Bước 4 | Theo đúng mockup `ke-hoach-tuan` và `dinh-luong-mon`: dải duyệt, 5 thẻ có so tuần trước, biểu đồ từng ngày, Cần chú ý nêu từng chỗ, bảng Kế hoạch cả tuần, tab Theo khách hàng và Theo menu riêng nhau. |
| (n) Một nguồn số | Mọi số ở bước 4 lấy từ **đúng tập suất đang hiện ở bước 2**. Suất ngoài đăng ký (đơn phát sinh, đơn trùng, điểm hoặc khách đã ngừng, hết hợp đồng) không cộng vào thẻ; hiện một dòng riêng có số suất, tiền, lý do và mở xem được từng đơn. |
| (o) Tuần chạy mà chưa duyệt | Ghi đỏ "Đang chạy, chưa duyệt kế hoạch", không có dấu ✓, ẩn nút Trình duyệt. Vẫn mua, nấu, giao theo D-228 (i). |

## 3. Mockup

| Phần | Tệp trong `docs/frontend-handoff/assets/` |
|---|---|
| Bước 2, chia suất Sáng và Đêm | `buoc-2-chia-suat/index.html` (mới, chép từ repo chính) |
| Bước 1 | `thuc-don-nhieu-lua-chon/index.html`, số lựa chọn mở sẵn theo D-232 (a) |
| Bước 4 | `dinh-luong-mon/index.html` › Kế hoạch tuần › bước 4; phần không vẽ ở đó theo `ke-hoach-tuan/index.html` |
| Đầu trang, thanh 4 bước | `ke-hoach-tuan-gon/index.html` |

Mockup lệch quyết định thì theo quyết định. Không tự thiết kế khác, không tự bỏ phần nào.

## 4. Việc cần làm

### FIX3-0 Rà lại toàn bộ 4 bước (làm trước)
- Mở **màn thật** và mockup, rà lại mọi dòng "Thêm", "Đổi" của `YCD_DOI_CHIEU.md` (111 dòng) và các phần tử ở 4 mockup trên. Mỗi dòng: Đã có / Thiếu / Sai, kèm ảnh. Không suy ra từ code.
- Dòng nào Thiếu hoặc Sai thì **làm luôn trong task này**, trừ dòng trái với quyết định sau (ghi số quyết định).
- Đã biết còn thiếu ngoài bước 4: nút Chép số tuần gần nhất ở cấp tuần (dòng 16), phần "Bếp nấu" cuối bảng bước 2 (dòng 37).

### FIX3-1 Bước 1
1. `MenuService.Options.cs` `LcDefaultOptions`: SANG 5 → 3, DEM 3 → 2.
2. D-232 (k): `CreateWeek` (COPY đang giữ kiểu tuần nguồn), `ChangeWeekMode`, hộp lập tuần, bộ lọc và nhãn kiểu lập. Chuyển tuần Nháp cũ: Sáng, Đêm mỗi dòng món thành một lựa chọn, đồ uống thành đồ uống cả ngày; Trưa, Tối vào menu chính đúng dòng theo nhóm món. Không mất món, không mất suất đã nhập.
3. D-232 (l): giá thành, FC từng lựa chọn; "thiếu giá n món"; FC tuần theo suất.
4. **Lỗi thành tiền:** `RemoveOption` chuyển suất về Lựa chọn 1 nhưng không tính lại `LineAmount`, `Amount` của dòng và tổng đơn. Sửa bằng hàm tính tiền dùng chung.

### FIX3-2 Bước 2
1. Màn theo mockup, đủ máy tính, máy tính bảng, điện thoại. D-232 (a → h).
2. Dữ liệu tuần trả đủ các lựa chọn, món và số suất, kể cả lựa chọn 0 suất. Hiện `OrderService.Week.cs` `BuildWeekAsync` chỉ trả lựa chọn đã có suất.
3. **Lưu một lần:** `SaveWeekDayAsync` đang thêm dòng mới ở một giao dịch, giảm dòng cũ ở giao dịch sau. Lần sau lỗi thì tổng suất dư. Gộp một giao dịch: được hết hoặc không đổi gì.
4. Máy chủ kiểm: tổng các lựa chọn = tổng bữa; lựa chọn có món ngày đó; hai người sửa cùng lúc không đè mất số.
5. Giữ nguyên: 5 tab, Nguyên liệu, bộ lọc, trạng thái, chi tiết điểm giao, Hoàn tác, khóa giờ chốt, duyệt Trưa và Tối của D-230.

### FIX3-3 Phiếu Excel và Zalo
1. D-232 (i). Đọc phiếu gửi lại đúng từng lựa chọn; tổng bữa khác số đã gửi thì báo rõ cũ → mới. Phiếu mẫu cũ đã gửi khách vẫn đọc được.
2. Tin Zalo: điểm có chia ghi thêm từng lựa chọn. Khách trả lời tổng mới thì chia theo D-227 (c).

### FIX3-4 Bước 4
1. **Lề:** vùng `#wp4` đang không có lề, ba tab Tổng hợp, Yêu cầu đặc biệt, Lịch sử duyệt dính sát khung. Lề 16px, điện thoại 8px, thẳng hàng với tab.
2. **Một nguồn số** D-232 (n). Hiện `Portions` lấy từ đăng ký tuần, còn doanh thu và giá vốn lấy từ `GetWeekMargin` tính trên mọi đơn. Product tuần 53: 93.936 suất trên thẻ, 216.033 suất trong tiền. Viết một hàm dùng chung cho thẻ, biểu đồ, bảng, tab Theo khách, Theo menu, danh sách tuần, xuất Excel và ảnh chụp khi trình duyệt.
3. Dòng **Ngoài đăng ký**: số suất, doanh thu, nguyên liệu, chia theo lý do, mở xem được danh sách đơn. Chỉ xem; **không sửa, không xóa đơn**.
4. Dải duyệt Kinh doanh trình → COO → Tổng giám đốc.
5. 5 thẻ: Tổng suất, Doanh thu, Nguyên liệu, FC cả tuần, Lãi. Tiền ghi gọn theo triệu, rê chuột thấy số đủ. Có so tuần trước; tuần trước không có số thì ghi "chưa có số tuần trước". Dòng "Khách đã chốt n % số suất".
6. Biểu đồ doanh thu, nguyên liệu từng ngày, nhãn FC.
7. Cần chú ý: từng điểm giao, ngày, bữa, món vượt FC, vượt bao nhiêu tiền, nặng nhất trước, tối đa 4 mục và "Còn n mục"; suất chưa có món; yêu cầu đặc biệt chưa quyết có nút Xem.
8. Bảng **Kế hoạch cả tuần**: đủ 4 bữa × 7 ngày + Cả tuần, dòng suất và menu, Tổng suất, Doanh thu, Nguyên liệu, FC, Lãi. Sáng, Đêm tách theo lựa chọn; định lượng khác chuẩn có dòng riêng.
9. Ô thử chi phí đặt cuối bảng; lãi còn lại = lãi − chi phí × **đúng số suất trên thẻ**.
10. Tab Theo khách hàng: khách → điểm giao, có FC và lãi. Tab Theo menu: từng menu, từng ngày, giá thành mỗi suất. Hai tab đang hiện cùng một nội dung.
11. Trạng thái D-232 (o), cả ở danh sách tuần và thanh 4 bước.
12. Thực đơn chưa công bố: bảng suất tạm tính, chưa hiện tiền. Vai không có quyền tiền: không trả tiền trong dữ liệu (D-228 l).

### FIX3-5 Đơn trùng
Rà mọi đường tạo đơn tuần, xem có đường nào sinh hai đơn tuần (không phải đơn phát sinh) cho cùng điểm giao, cùng ngày, gồm bấm đúp và hai người cùng lúc. Có thì chặn ở máy chủ và thêm test. Bước 2 chỉ lấy đơn tạo sớm nhất, còn mua và nấu có thể tính cả hai: ghi rõ kết quả rà. Không đụng dữ liệu đã có.

## 5. Số tính tay bắt buộc đúng

**A. Tiền bước 4.** Một điểm, Sáng T2, giá 20.000 ₫. Lựa chọn 1: 170 suất × 8.000 ₫; Lựa chọn 2: 80 × 9.000 ₫; Lựa chọn 3: 50 × 10.000 ₫; đồ uống 4.000 ₫ mỗi suất, tách riêng khỏi ba giá trên.

| Suất | Doanh thu | Nguyên liệu | FC | Lãi |
|---|---|---|---|---|
| 300 | 6.000.000 | 1.360.000 + 720.000 + 500.000 + 1.200.000 = **3.780.000** | **63 %** | **2.220.000** |

Thêm một đơn phát sinh 50 suất: bốn số trên **không đổi**; dòng Ngoài đăng ký hiện 50 suất, doanh thu 1.000.000. Thử chi phí 1.000 ₫ mỗi suất: lãi còn lại **1.920.000**.

**B. Đổi tổng.** Đang 170 / 80 / 50:

| Thao tác | Kết quả |
|---|---|
| Tổng 300 → 350 | 220 / 80 / 50 |
| Tổng 300 → 100 | 1 / 61 / 38 |
| Chia Lựa chọn 2 = 999 | Báo lỗi, giữ 170 / 80 / 50 |
| Khách ăn trọn Lựa chọn 3, 200 → 260 | 0 / 0 / 260 |
| Bỏ Lựa chọn 5 đang 30 suất | 30 suất về Lựa chọn 1, tổng suất và thành tiền không đổi |

**C. Lưu lỗi giữa chừng.** Ép lỗi ở bước giảm dòng cũ: đơn giữ nguyên mọi dòng, tổng 300.

## 6. Cách kiểm, bắt buộc

1. **Bảng phần tử:** tệp `docs/claude/KHT_FIX_3_DOI_CHIEU.md`. Mỗi phần tử của mockup một dòng: phần tử · ảnh mockup · ảnh màn thật · số trên màn · Đạt / Không đạt. **Thiếu một phần tử là chưa xong.** Có test, có code hoặc "cảnh báo đã hiện" không thay được ảnh.
2. **Tự mở từng ảnh để xem**, không chỉ tìm chữ trên trang. Cỡ 1440, 1366, 820, 390. Kiểm thêm lề, thẳng hàng, chữ bị cắt, tràn ngang.
3. **Cân số tự động** ở bước 4, sai một phép là Không đạt: thẻ suất = tổng bước 2 = Σ 7 ngày = Σ khách = Σ điểm giao = Σ menu; doanh thu, nguyên liệu và lãi cũng vậy; thẻ và bảng cùng số.
4. **Dữ liệu thử phải xấu như thật:** cùng một tuần có đơn phát sinh, hai đơn trùng điểm trùng ngày, điểm giao đã ngừng, khách hết hợp đồng, món chưa có giá, điểm chia 5 lựa chọn, điểm ăn trọn Lựa chọn 3, tuần kiểu cũ. Chạy trên bản sao DB.
5. **Cảnh báo lệch số là Không đạt.** Muốn coi là đúng phải có quyết định của anh.
6. Làm qua giao diện, đúng vai: Kinh doanh lập → chia suất → gửi phiếu → đọc phiếu → COO → Tổng giám đốc → mua → nấu → chia suất → giao → đối soát. Mua, nấu, chia, đối soát khớp số tính tay theo từng lựa chọn.
7. Chạy lại U1 → U31, sửa mong đợi cũ trái D-232 (U1: Sáng 3, Đêm 2). Sửa `NlcPlanTests`, `NlcScreenTests`, `nlc-6-flow.mjs`. Xanh: `dotnet test`, `ng build`, full-flow, `responsive-audit`, `net-audit`, cú pháp JS, SQL Server 2022.
8. Lượt cuối chạy trọn trên **cùng một commit**.

## 7. Bàn giao

- Ảnh màn thật và mockup đặt cạnh nhau: `D:\Duan\Delicare\KHT-FIX-3-anh`. Chat đối chiếu lại rồi mới đề nghị anh cho triển khai.
- Cập nhật DECISIONS (D-232), ROADMAP, PROGRESS, BUSINESS_RULES, BUSINESS_FLOW_MAP, HDSD, `YCD_DOI_CHIEU.md` (đóng từng dòng).
- Báo cáo cuối: từng mục FIX3-0 → FIX3-5 Đạt / Không đạt / Chưa chạy, commit, việc còn lại. Còn mục nào chưa đạt thì ghi `PARTIAL`, **không ghi DONE**.

## 8. Giới hạn

- Phát sinh vấn đề: nêu 3 cách, chọn cách tốt nhất, làm luôn, ghi "Quyết định tự chọn". **Không được tự bỏ phần tử của mockup, không tự đổi quyết định.**
- Không thêm bảng, cột; cần thì ghi GAP PROPOSED. Không xóa dữ liệu. Không đọc hay ghi khóa, mật khẩu, `.env`.
- Không làm nhóm món "Món kèm sáng, đêm" và gợi ý món kèm theo cặp: chưa chốt.
- Không đụng worktree của phiên khác.
