---
screens: [ai-agents?tab=overview, ai-agents?tab=chat, ai-agents?tab=tasks, ai-agents?tab=flow, ai-agents?tab=schedule, ai-agents?tab=log, ai-agents?tab=usage]
roles: []
updated: 2026-12-03
---
# 15 – Trợ lý AI (agent)

> **Từ AI-28 (D-214, D-215 – 23/12/2026): chỉ còn MỘT trợ lý.** Người dùng thấy một **Trợ lý** (màn `#/ai-bot-tro-ly` + nút robot trên mọi màn), **không chọn agent**. 13 mã cũ (VIVI, WH, KITCHEN…) nay là **13 mảng việc**: máy chủ tự nạp chỉ dẫn + công cụ của mảng cần dùng. Câu trả lời chỉ dùng dữ liệu **bạn** được xem (đúng ma trận quyền của bạn – không còn "quyền agent"). Xem mục **1a**. Các mục dưới còn nhắc "agent" là tên mảng việc / tài khoản dịch vụ ghi đề xuất.

Viết theo code AI-1 … AI-26 (D-133, D-138, D-153, cập nhật 03/12/2026). Trợ lý AI gồm 13 agent; **đợt 1 bật 5 agent chỉ đọc**: Trợ lý điều hành (mã VIVI – trước đây gọi "Vivi"), WH (kho), KITCHEN (bếp), QA (ATTP), KNOW (thủ thư tri thức). Agent trả lời bằng số liệu lấy thẳng từ DELI-CARE (cùng cách tính với màn hình) và kho tri thức; **đợt 1 agent không ghi gì vào nghiệp vụ** (chỉ ghi nhật ký vào kho tri thức 96 / 97 / 98).

## 1. Bạn là ai

- **FIN-IT** (AI-28.9b, D-215 h): thấy **Quản trị hệ thống › Vận hành trợ lý** đủ 6 tab (kể cả chi phí); **bật / tắt mảng việc**, bật / tắt việc theo lịch, đặt hạn mức. **CEO**: không vào Quản trị – mở **Báo cáo ngày** từ ⋯ của màn Trợ lý, xem **Chi phí & hạn mức** bằng link (thông báo chi phí); **CEO / COO** giữ tab **Luồng liên phòng** (mở bằng link – điều kiện giao việc toàn công ty). COO thôi các tab quản lý.
- **Trưởng bộ phận / người xác nhận lệnh agent:** việc trợ lý sinh ra ở **Trang chủ › Việc được giao** / **Giao việc**; quyền "Giao xử lý câu hỏi trợ lý" (`ai-tasks`) không mở màn Vận hành trợ lý.
- **Người có quyền "Trợ lý"** (tên cũ "Dùng Trợ lý AI"; mục **Trợ lý** ngay trên Phê duyệt – D-215 a) (mặc định Ban GĐ + trưởng bộ phận; Quản trị cấp thêm ở Phân quyền › Trang chủ › Trợ lý): hỏi Trợ lý bằng **khung chat trên web** (nút robot – mục 2b). Bot Trợ lý Telegram đã ngừng (D-208).
- Người không có quyền mục nào của Vận hành trợ lý: không thấy mục, mở link → "chưa được cấp quyền" (link cũ của tab Chat → màn Trợ lý).

## 1a. Trợ lý – hỏi bằng lời thường (AI-28, D-214, D-215)

- **Mở:** menu **Phê duyệt › Trợ lý** (`#/ai-bot-tro-ly`) hoặc nút robot góc phải dưới mọi màn. Cần quyền **Dùng Trợ lý AI** (mục `ai-bot-tro-ly` trên ma trận quyền). Không có quyền → không thấy nút; gõ câu hỏi qua đường khác cũng bị máy chủ từ chối, không tốn token.
- **Hỏi:** gõ câu hỏi (Enter gửi, Shift+Enter xuống dòng) hoặc bấm câu hỏi nhanh (⚡ – 0 token). Câu gõ **trùng câu nhanh** cũng trả lời ngay không dùng AI. Câu hỏi gửi kèm màn đang xem (dòng **Đang xem: …**), ngày, bộ lọc, chứng từ đang mở.
- **Trả lời:** thẻ có kết luận, số liệu, nguồn + giờ; 👍 / 👎, sao chép. Số liệu lấy từ hệ thống bằng **quyền của bạn** – màn nào bạn không xem được thì trợ lý cũng không đọc. Trợ lý **không đọc** Hồ sơ cá nhân và thư mục BOD, kể cả khi bạn có quyền.
- **Model:** câu tra cứu dùng model cơ bản (rẻ); câu phân tích / so sánh / nhiều nguồn, hoặc khi model cơ bản thấy khó → tự chuyển model mạnh (giữ kết quả đã đọc). Bấm **Phân tích kỹ hơn** để hỏi thẳng bằng model mạnh. Model cao nhất chỉ dành cho người có quyền **Sửa** mục Trợ lý.
- **Lệnh ghi** (vd giữ lô, đổi kế hoạch): trợ lý chỉ **đề xuất**; người có quyền xác nhận ở **Phê duyệt › Lệnh của agent** mới có hiệu lực.
- **⋯ (Thêm)** cạnh ô hỏi: **Cuộc trò chuyện mới**, **Các cuộc trò chuyện**, **Đọc to câu trả lời**, % hạn mức tháng bạn đã dùng (khi có hạn mức); người có quyền Báo cáo sử dụng trợ lý (mặc định CEO) thêm **Báo cáo sử dụng ngày**; FIN-IT thêm **Vận hành trợ lý**. Dòng dưới ô hỏi: *Trợ lý có thể nhầm, hãy kiểm lại số quan trọng. Câu hỏi được lưu theo quy định công ty.*
- **Trợ lý chưa sẵn sàng** (máy chủ chưa cấu hình khóa model / toolgateway dừng): ô hỏi tự do khóa, ghi lý do bằng tiếng Việt; **Hỏi nhanh** vẫn dùng được.

## 1b. Trợ lý phân tích tệp Excel (AI-29, D-216)

- **Ai dùng:** người có quyền **Trợ lý phân tích tệp** (mục `ai-phan-tich-tep` trên ma trận quyền – mặc định **CEO, COO**; CEO cấp thêm). Không có quyền → không thấy nút 📎; máy chủ cũng chặn.
- **Đính tệp:** bấm 📎 cạnh ô hỏi (điện thoại: **⋯ › Đính tệp Excel, CSV**) hoặc kéo thả tệp vào khung Trợ lý. Nhận **.xlsx** và **.csv**, tối đa **20 MB** (`Agent:Files:MaxFileSizeMb`). Không nhận: .xls cũ (mở bằng Excel, lưu thành .xlsx), tệp có macro, tệp đặt mật khẩu, tệp hỏng / đổi đuôi.
- **Thẻ tệp:** tên tệp · "N sheet, M dòng" · ✕ bỏ tệp. Dòng báo dưới thẻ: cột bị che (số điện thoại, CCCD, email, số tài khoản, địa chỉ… – trợ lý không đọc), **tệp chỉ mình bạn xem được, tự xóa sau 7 ngày** (`Agent:Files:RetentionDays`). Tệp có cột **lương / thu nhập / phụ cấp** → hộp hỏi: chỉ khi bạn bấm **Cho phép dùng** trợ lý mới dùng các cột này.
- **3 nút – máy chủ tính, không dùng AI (0 token):**
  1. **Kiểm lỗi trong tệp:** công thức lỗi (#DIV/0!…), tổng SUM bỏ sót dòng, công thức khác các dòng cùng cột, số gõ tay đè công thức, số lưu dạng chữ (Excel không cộng), dòng trùng, dòng tổng không khớp chi tiết, thành tiền ≠ số suất × đơn giá, ngày khác tháng của tệp, đơn giá khác giá trên đơn hàng (khi ghép được khách và bạn có quyền **Đối soát suất ăn**).
  2. **Đối soát doanh thu:** so tệp với **Đối soát suất ăn** của hệ thống theo khách × ngày (cần quyền Đối soát suất ăn). Số lệch tách theo thứ tự cố định: lỗi cộng ô tổng → thành tiền ≠ suất × giá → ngày thiếu trong tệp (đối soát đã chốt) → dòng thừa → số suất → đơn giá → đối soát chưa chốt → đơn bù; phần còn lại ghi **Chưa giải thích được**. Luôn đúng: *tổng các nguyên nhân + chưa giải thích = số lệch*. Tên khách trong tệp gần giống tên hệ thống → trợ lý **hỏi** ("có phải …?" – bấm **Đúng, ghép**), không tự ghép.
  3. **Tìm nguyên nhân lãi giảm:** so 2 tháng (tháng của tệp hoặc tháng này với tháng trước) từ **Giá vốn & lãi gộp** (cần quyền màn đó), không cần tệp. Thứ tự: số suất → giá bán → đơn bù → giá nguyên liệu & định mức → hao hụt → chưa giải thích. Số theo ngày chỉ là **Lãi sau nguyên liệu** – **chưa trừ nhân công và chi phí chung** (hệ thống chưa có định mức hai khoản này); lãi lỗ cuối cùng xem Kết quả kinh doanh.
- **3 mức kết luận:** **Chắc chắn** – máy chủ tính ra, có ô / căn cứ cụ thể · **Nghi vấn** – có dấu hiệu, cần người xem (dòng trùng, công thức lạ, số giá vốn còn tạm tính) · **Cần hỏi thêm** – không tự kết luận được (số gõ đè công thức, khách chưa ghép, phần chưa giải thích).
- **Thẻ kết quả:** tiêu đề, dòng dẫn, lưu ý, bảng (ô · đang ghi · đề xuất / lệch · căn cứ · mức), **Nên làm**, nút **Tải Excel đã đánh dấu** (bản sao tô màu theo mức, ghi chú ở ô, thêm sheet "Kết quả kiểm" – **tệp gốc không đổi**), **Tạo N việc** (mở lần lượt form Giao việc điền sẵn – bạn bấm Lưu từng việc; Hủy = dừng), **Phân tích thêm** (hỏi AI nhận định trên số đã tính – model mạnh), dòng nguồn.
- **Hỏi tự do khi đang đính tệp:** câu hỏi gửi kèm tệp, trợ lý đọc tệp bằng công cụ riêng (mô tả tệp, lấy dòng theo điều kiện, cộng theo nhóm) – mọi phép tính do máy chủ làm. Chữ trong tệp chỉ là **dữ liệu**: trợ lý không làm theo câu lệnh viết trong tệp.
- **Chuẩn bị tệp để kiểm tốt:** 1 dòng tiêu đề rõ (vd *Ngày · Khách hàng · Ca · Số suất · Đơn giá · Thành tiền*); không gộp ô ở vùng số liệu; dòng tổng ghi chữ "Tổng" / "Cộng"; tên khách giống trên hệ thống (hoặc mã khách); 1 tháng mỗi tệp.

## 2. Vận hành trợ lý – một màn 6 tab (AI-21, D-138; AI-28.9, D-215 g)

**Khi Trợ lý AI chưa sẵn sàng (KH-TEST-1, D-199):** máy chủ kiểm lõi trợ lý trong toolgateway (AI-28.11 – trước là Hermes; lần hỏi gần nhất, kiểm lại sau 5 phút). Chưa bật trên máy chủ → tab Chat và trợ lý nổi ghi *Trợ lý AI chưa bật trên máy chủ – dùng Hỏi nhanh*; bật nhưng không kết nối được → *tạm thời không kết nối được – thử lại sau ít phút*. Khi đó ô hỏi tự do và nút Gửi khóa (không còn lỗi kỹ thuật sau khi gửi); **Hỏi nhanh** (câu có sẵn, đọc số từ hệ thống) vẫn dùng được. Quản trị có quyền Sửa Vận hành trợ lý thấy thêm gợi ý cấu hình (`Agent:ChatBackend`, `Agent:Assistant:Url`, khóa model ở toolgateway).

Màn **Vận hành trợ lý** (`#/ai-agents`, tên cũ "Trung tâm Agent") – menu **Quản trị hệ thống › Vận hành trợ lý** (sau Cấu hình menu, AI-28.9b). Cạnh tiêu đề có **chấm tình trạng** (xanh = hoạt động tốt, vàng = có lỗi 24 giờ, đỏ = mất kết nối – rê chuột xem chi tiết). Link cũ `#/ai-agent-log`, `#/ai-schedule`, `#/ai-flow`, `#/ai-cost` tự chuyển sang tab; **tab Giao việc đã bỏ** – việc trợ lý sinh ra là việc được giao, theo dõi / giao / xem lại ở **Trang chủ › Việc được giao** và màn **Giao việc** (`#/wf-task`; link cũ `#/ai-tasks`, `?tab=tasks` tự chuyển sang). Tab hiện theo quyền Xem của mục tương ứng:

| Tab | Đường dẫn | Quyền (mục) | Dùng để |
|---|---|---|---|
| Tổng quan | `ai-agents?tab=overview` | `ai-agents` (CEO, COO, FIN-IT) | **7 chỉ số** (Câu hỏi – nhanh / AI, Trả lời được, Ngoài quyền, Hài lòng, Phản hồi, Model cơ bản – % câu AI tự xong không cần model mạnh, Chi phí kỳ + % ngân sách tháng); bảng **Mảng việc** 13 mảng (câu hỏi, câu AI, trả lời được, chi phí, tình trạng) – nhấp dòng mở khung chi tiết; Cần cải thiện, Hỏi nhiều nhất – mục 2a |
| Luồng liên phòng | `ai-agents?tab=flow` | `ai-flow` (CEO, COO, FIN-IT) | 12 bước QT-SX-01 của 1 ngày (mục 4b) |
| Lịch chạy | `ai-agents?tab=schedule` | `ai-schedule` | Việc theo giờ của từng agent, lần chạy gần nhất, công tắc bật / tắt (quyền Sửa) |
| Nhật ký | `ai-agents?tab=log` | `ai-agent-log` | Mọi lần trợ lý lấy dữ liệu: giờ, **mảng**, người hỏi, **chức năng** (tên nghiệp vụ; IT có quyền Sửa thấy thêm tên kỹ thuật), kết quả, thời gian, số dòng. Lọc **Mảng / Phòng ban / Người hỏi** / kết quả / từ – đến ngày |
| Chi phí & hạn mức | `ai-agents?tab=usage` | `ai-cost` – **chỉ CEO, COO, FIN-IT** (đổi ngân sách: quyền **Sửa** – CEO, FIN-IT) | Khung **Ngân sách AI** (đang áp dụng, ngưỡng cảnh báo / chặn, nút **Đổi ngân sách**, lịch sử đổi); chi phí tháng (chọn tháng): % ngân sách, dự báo cuối tháng, tháng trước, bình quân / lượt, token; biểu đồ theo ngày + theo mảng việc; bảng theo mảng việc, **theo kênh**, **theo mô hình**, **theo người hỏi** |
| Báo cáo ngày | `ai-agents?tab=day` | `ai-bao-cao-ngay` – **Báo cáo sử dụng trợ lý**, mặc định **chỉ CEO** (CEO cấp thêm trên ma trận quyền) | Sử dụng trợ lý 1 ngày (‹ › đổi ngày): lượt hỏi AI, câu hỏi nhanh, chi phí, số người dùng; **câu cần xem** (Nhạy cảm / Ngoài quyền / Ngoài việc – máy phân loại, có thể nhầm, không phải kết luận vi phạm); theo phòng ban. Mở nhanh từ ⋯ của màn Trợ lý (kèm số câu cần xem của hôm qua) |
| Chi tiết agent | `ai-agents?code=WH` | `ai-agents` | Mục đích, công cụ (màn kiểm quyền), thư mục tri thức, lịch chạy, hoạt động gần đây |

**Trợ lý nổi:** nút robot góc phải dưới có trên **mọi màn** cho người có quyền "Dùng Trợ lý AI" – mục 2b.

Người không thuộc CEO / COO / FIN-IT **không thấy** chỉ số / cột Chi phí và tab Chi phí & hạn mức; gọi API chi phí bị từ chối (403). Màn hẹp (điện thoại): các khung xếp dọc, thanh tab vuốt ngang.

## 2a. Tổng quan – giám sát hỏi đáp (AI-26, D-153)

- **Chọn kỳ** ở đầu trang: **Hôm nay / 7 ngày / 30 ngày** (áp cho 7 chỉ số, bảng Mảng việc, Cần cải thiện, Hỏi nhiều nhất).
- **Bảng Mảng việc:** 13 mảng của một trợ lý; Tình trạng: **Tốt** / **n lỗi** (lỗi 24 giờ) / **Phản hồi chậm** / **Thiếu dữ liệu** (trả lời được < 80 %) / **Chưa bật**. **Nhấp dòng** (điện thoại: chạm) → khung chi tiết (mảng có lỗi mở thẳng tab Lỗi & cảnh báo); trong khung có công tắc Bật / Tắt (quyền Sửa).
- **Không còn** dải sức khỏe, ô robot, nhóm "Cần xử lý hôm nay" (AI-28.9): tình trạng chung = chấm cạnh tiêu đề; lỗi xem ở cột Tình trạng; số câu cần xem ở tab Báo cáo ngày (số trên tab).
- **7 chỉ số:** **Câu hỏi** (n nhanh – không dùng AI, m AI) · **Trả lời được** · **Ngoài quyền** · **Hài lòng** (% 👍) · **Phản hồi** trung bình · **Model cơ bản** (% câu AI model cơ bản tự xong, không chuyển model mạnh) · **Chi phí** kỳ (chỉ người có quyền Chi phí & hạn mức). Cách tính kết quả từng câu: BUSINESS_RULES › AI-26.
- **Số trên tab:** Luồng liên phòng = số bước Cần chú ý / Có vấn đề hôm nay; Báo cáo ngày = số câu cần xem của hôm qua.
- **Cần cải thiện:** câu bị chê 👎, thiếu dữ liệu hoặc lỗi + lý do. **Giao xử lý** (quyền Sửa Giao việc) → tạo việc "Cải thiện câu trả lời: …" hạn 7 ngày cho nhóm IT – hiện ở **Trang chủ › Việc được giao** / màn **Giao việc**.
- **Hỏi nhiều nhất:** 5 câu hỏi lặp nhiều nhất trong kỳ (gộp câu giống nhau bỏ dấu câu / hoa thường).
- **Ai thấy câu hỏi của ai:** người có quyền **Nhật ký agent** thấy câu hỏi của mọi người; người khác chỉ thấy **câu của chính mình** (màn ghi rõ). Câu hỏi theo lịch (và câu hỏi qua bot cũ trước 21/12/2026) không lưu nội dung – hiện "Câu hỏi qua bot – không lưu nội dung".

**Khung chi tiết agent** (mở thẳng: `#/ai-agents?tab=overview&agent=WH&dtab=err`): đầu khung có tình trạng, lần gần nhất, công tắc **Bật / Tắt** (quyền Sửa Trung tâm Agent), nút **💬 Chat**, **✕**. 4 tab:

| Tab | Nội dung |
|---|---|
| Lịch sử hỏi đáp | 30 ngày: giờ, câu hỏi, kết quả (Trả lời được / Thiếu dữ liệu / Ngoài quyền / Lỗi), 👍 / 👎, người hỏi · kênh (Web / Khung trợ lý / Bot / Theo lịch) · số giây. Lọc **Tất cả · 👎 · Thiếu dữ liệu · Lỗi · Ngoài quyền**, ô tìm câu hỏi / người hỏi, 20 dòng / trang. Bấm 1 dòng → trích câu trả lời, chức năng đã gọi (tên nghiệp vụ), **Mở cuộc trò chuyện** (câu của chính mình), **Giao xử lý** |
| Tình hình | Chỉ số hôm nay, biểu đồ lượt hỏi 7 ngày, chức năng được gọi nhiều + số lỗi |
| Lỗi & cảnh báo | Lượt lỗi 24 giờ, giờ + câu hỏi + lý do |
| Cấu hình | Chỉ xem: mô hình, ai được hỏi, việc làm, dữ liệu được xem (tên màn), lệnh ghi, lịch tự động, kênh |

**Cảnh báo IT:** một agent lỗi **≥ 3 lượt trong 60 phút** hoặc phản hồi trung bình **> 15 giây trong 30 phút** (≥ 3 lượt) → hệ thống gửi thông báo "🩺 Agent cần kiểm tra" tới người có quyền **Thêm Nhật ký tích hợp** (FIN-IT), **1 lần / sự cố**, kèm đường dẫn khung chi tiết (nút mở khi IT đặt `Agent:WebBaseUrl`). Ngưỡng: `Agent:AlertErrorCount`, `AlertErrorWindowMinutes`, `AlertSlowSeconds`, `AlertSlowWindowMinutes`, `AlertSlowMinTurns` (0 = tắt). Kiểm mỗi 5 phút cùng vòng cảnh báo AgentEventPump (AppDelicare.Job).

## 2b. Trợ lý nổi trên mọi màn (AI-26, D-153 e)

- **Ai thấy:** người có quyền **"Dùng Trợ lý AI"** (Phân quyền › Trung tâm Agent › Dùng Trợ lý AI). Không có quyền → không có nút robot.
- **Nút robot** góc phải dưới: rê chuột sáng lên + chú thích "Hỏi trợ lý · N việc cần chú ý"; **chấm đỏ** = số việc cần chú ý ở Giao việc (việc gấp, không có thì việc đang mở – người có quyền Giao việc).
- **Bấm** → khung chat bên phải (đè lên nội dung, không chuyển màn). **Không chọn agent** (AI-28): máy chủ ưu tiên mảng việc của màn đang xem (vd Tồn kho → Kho, Mẻ nấu → Bếp) và 3 câu nhanh của màn. Dòng **📍 Đang xem: <màn>** – câu hỏi gửi kèm màn + bản ghi đang mở để agent hiểu ngữ cảnh.
- **Kéo mép trái** khung: rộng **420 px ↔ 50 % màn hình**; độ rộng được nhớ cho lần sau (trên trình duyệt này).
- **⤢ Mở rộng** → sang màn **Trợ lý**, **tiếp tục đúng cuộc trò chuyện**. **✕** hoặc **Esc** đóng khung – cuộc trò chuyện **giữ nguyên** (mở lại vẫn còn). **＋** = cuộc trò chuyện mới.
- Khung **không che nút Lưu**: mở hộp thoại / ngăn chi tiết thì khung và nút robot tạm ẩn, đóng hộp thoại thì hiện lại. **Điện thoại:** khung chiếm toàn màn hình.
- Cuộc trò chuyện giữ trong phiên trình duyệt (đóng tab trình duyệt là hết); máy chủ lưu câu hỏi + trích câu trả lời cho giám sát (mục 2a).

## 2d. Hỏi bằng giọng nói 🎤 và Đọc to 🔈 (AI-27, D-160)
Có ở **trợ lý nổi** và tab **Chat với agent**. Dùng nhận / đọc giọng nói có sẵn của trình duyệt – không cài thêm gì, không tốn phí.
- **Hỏi bằng giọng nói:** bấm nút tròn **🎤** cạnh nút Gửi (máy tính: **Ctrl + Space** khi đang ở ô hỏi) → nút chuyển đỏ, dưới ô hiện **Đang nghe… m:ss**. Nói câu hỏi bằng tiếng Việt – chữ hiện ngay trong ô (nghiêng mờ khi đang nghe), chữ đã gõ trước đó được giữ nguyên. **Nói xong tự dừng** (im khoảng 2 giây, tối đa 60 giây) hoặc bấm **■** để dừng.
- Nói xong **không tự gửi**: dòng **✓ Đã chuyển giọng nói thành chữ – sửa nếu cần rồi Gửi**. Sửa chữ nếu nhận sai rồi bấm **Gửi** (Enter). Muốn gửi luôn: tích **Tự gửi khi nói xong** (nhớ trên máy này). Tin đã gửi bằng giọng nói có nhãn nhỏ **🎤 nói**.
- **Đọc to:** nút **🔈 Đọc to** ở đầu khung (trợ lý nổi: chỉ biểu tượng 🔈) – mặc định tắt, bật một lần thì nhớ trên máy. Khi bật, câu trả lời mới được đọc bằng giọng tiếng Việt của máy, **chỉ phần chữ chính** (không đọc bảng, khối số liệu, nguồn, câu gợi ý). Trong thẻ trả lời có nút **⏸ Đang đọc… bấm để dừng**; bấm 🎤, gửi câu mới hoặc đóng khung cũng dừng đọc. Máy không có giọng tiếng Việt → thay bằng **🔇 Chưa có giọng Việt** (cài giọng tiếng Việt cho Windows / điện thoại hoặc dùng Chrome / Edge).
- **Không thấy nút 🎤:** trình duyệt không hỗ trợ nhận giọng nói (vd Firefox) – dùng Chrome / Edge / Safari; vẫn gõ chữ bình thường.
- **Chưa được dùng micro** (nút 🎤 mờ + dòng cam): bấm biểu tượng **🔒** cạnh địa chỉ trang → **Micro** → **Cho phép**, rồi thử lại. Micro chỉ chạy khi mở hệ thống bằng **https** (hoặc localhost) – máy UAT trong mạng nội bộ: **https://<IP máy UAT>:4443** (cài chứng chỉ gốc theo HDSD Nhân sự 4.3b).
- **Riêng tư:** Chrome / Edge gửi âm thanh lên dịch vụ nhận giọng nói của trình duyệt (Google / Microsoft) để chuyển thành chữ. **Hệ thống DeliCare không ghi âm, không lưu âm thanh** – chỉ lưu chữ câu hỏi như khi gõ (và đánh dấu "nói" để thống kê). Không nói thông tin nhạy cảm (mật khẩu, số tài khoản) vào micro.

## 2c. Câu trả lời dạng thẻ, 👍 / 👎 (AI-26, D-153 a, f, g)

- Agent xưng **"em"**, gọi người hỏi **"anh / chị"**.
- Câu trả lời trên web là **thẻ**: tiêu đề có icon + nhãn kết luận (**✅** ổn / **⚠** cần chú ý / **❌ Chưa đủ dữ liệu để kết luận**), ô chỉ số, danh sách có icon, bảng nhỏ, ô gợi ý / cảnh báo, **nút câu hỏi tiếp theo** (bấm là hỏi luôn). Chân thẻ: **📎 nguồn · giờ cập nhật**, **👍 / 👎**, **⧉ sao chép**.
- **An toàn:** nội dung chỉ hiện chữ / định dạng – mọi HTML / mã (`<script>`…) trong câu trả lời hiện thành chữ, không chạy. Chi tiết kỹ thuật (tên chức năng, tên trường dữ liệu, mã lượt) **không hiện**; người có quyền Sửa Trung tâm Agent có thêm mục **Chi tiết kỹ thuật** (mã lượt, thời gian, kết quả) để IT tra.
- **👍 / 👎:** chỉ người hỏi đánh giá câu của mình; 👎 hỏi **lý do ngắn (không bắt buộc, ≤ 200 ký tự, không ghi số điện thoại hay thông tin cá nhân)**; bấm lại để bỏ / đổi. Câu bị 👎 vào **Câu hỏi cần cải thiện**.
- **Bot Zalo** (khách) nhận bản rút gọn: ≤ 6 dòng chữ + emoji, dòng cuối "📎 nguồn · giờ".

## 3. Agent làm gì (đợt 1 – 4)

| Agent | Hỏi được gì | Theo lịch |
|---|---|---|
| Trợ lý điều hành (VIVI) | Bảng điều hành trong ngày, KPI 7 ngày, sự cố hôm nay, việc **bạn** đang chờ duyệt, cảnh báo, tiến độ bếp, kế hoạch, phản ánh | 07:00 bản tin sáng, 17:00 báo cáo cuối ngày (đồng thời ghi kho thư mục 10), mỗi 5 phút lấy sự kiện mới |
| WH | Tồn kho, dưới tối thiểu, lô sắp hết hạn, nhu cầu nguyên liệu 7 ngày, truy xuất lô | 05:30 báo cáo kho |
| KITCHEN | Tiến độ bếp theo mẻ / công đoạn, kế hoạch, thực đơn tuần, hao hụt, nhiệt độ | 10:00 tiến độ trước giờ giao trưa |
| QA | Truy xuất lô / mẻ, nhiệt độ ngoài ngưỡng, phản ánh, lô tạm giữ | 08:30 rà nhiệt độ, cảnh báo, phản ánh quá hạn |
| KNOW | Tìm SOP / hướng dẫn / tiền lệ trong kho tri thức (luôn nêu nguồn + ngày hiệu lực) | Thứ Hai 22:00 rà ghi chú quá hạn rà soát |
| SALES | Đơn suất ngày mai, khách chưa chốt, phản ánh khách; **đề xuất đổi số suất** (`propose_order_change`) | – |
| PROC | Kế hoạch mua (phải đặt hôm nay, quá hạn, chờ duyệt, chưa gửi NCC), thiếu hụt 7 ngày, tồn; **đề xuất phiếu mua** ngoài kế hoạch (`propose_purchase_order` – xác nhận xong lập phiếu mua chờ duyệt ở Phê duyệt › Phiếu mua, giá theo Bảng giá NCC) | – |
| LOG | Bảng điều phối giao hàng trong ngày; **đề xuất chuyển điểm giao** (`propose_route`), **ghi đến / giao tại điểm dừng** (`propose_delivery_event`) | – |
| HR | Chấm công ngày (chưa vào ca, muộn, vắng); **đề xuất đơn nghỉ / đổi ca / bổ sung chấm công** (`propose_leave`, `propose_shift_swap`, `propose_attendance_fix`) | 07:15 người chưa vào ca |
| PLAN (đợt 3) | Kế hoạch sản xuất 7 ngày, thực đơn tuần, nhu cầu / thiếu hụt nguyên liệu, giá vốn & lãi gộp; **đề xuất tính lại kế hoạch ngày** (`propose_production_plan` – như nút Tính lại kế hoạch), **đề xuất đổi món** trên thực đơn đã công bố (`propose_menu_change` – yêu cầu đổi món đi tiếp như web: tự duyệt khi đủ 4 điều kiện, còn lại chờ duyệt đổi món) | 20:40 tóm tắt thiếu hụt sau MRP |
| PKG (đợt 3) | Hộp / khay khách đang giữ, quá hạn trả, tỷ lệ thất thoát, lô vệ sinh trong ngày; **đề xuất ghi khách trả hộp** (`propose_container_return`), **ghi 1 bước vệ sinh khay** (`propose_cleaning_step`, đúng thứ tự 6 bước VS-KHAY), **ghi hộp thất thoát** (`propose_container_loss_charge`) | 16:00 khách giữ hộp quá hạn / vượt ngưỡng |
| CSKH (đợt 4) | **Khách hàng** hỏi qua Zalo OA DELI-CARE: đơn suất và thực đơn của **chính khách đó**, hướng dẫn chung (ghi chú công khai). Khách xác nhận đơn / báo số suất, báo thiếu suất, phản ánh → **đề xuất** chờ KD / CSKH / điều phối xác nhận; đổi món theo danh sách gợi ý | – |
| ACC (đợt 3) | **Chỉ đọc:** chứng từ kế toán tháng, đối chiếu AMIS, giá vốn & lãi gộp, hộp khay khách giữ. Không lập / sửa / xuất chứng từ, không thay MISA. Đề xuất duy nhất: ghi hộp thất thoát của khách vượt ngưỡng (`propose_container_loss_charge`) – bảng kê thanh toán tự tính phí theo cấu hình | Ngày 2 hằng tháng 08:30 tóm tắt lệch AMIS + khách vượt ngưỡng hộp |

Đợt 2 các agent cũ có thêm lệnh ghi: WH – lập phiếu nhập theo đơn mua (`propose_goods_receipt`), phiếu xuất cho lệnh SX (`propose_issue`), phiếu kiểm kê (`propose_stock_count`); KITCHEN – ghi bắt đầu / xong / nhiệt độ lõi / lưu mẫu của mẻ (`propose_batch_event`); QA – kết luận QC nhận hàng (`propose_qc_result`), giữ lô (`propose_hold_lot`).

Người xác nhận lệnh đợt 3: tính lại kế hoạch – quyền Sửa Kế hoạch sản xuất; đổi món – quyền Sửa Thực đơn tuần; trả hộp / thất thoát – quyền Thêm Sổ hộp khay (giao vận / điểm phát); bước vệ sinh – quyền Thêm màn Vệ sinh hộp / khay (bếp / QA).

**Lệnh ghi (2 pha):** agent chỉ **đề xuất** – không ghi gì. Đề xuất vào **Phê duyệt › Lệnh của agent** (hạn xác nhận 15 phút), hiện bản xem trước (dòng, số tiền, cảnh báo). Người xác nhận phải tự có quyền làm đúng thao tác đó trên web (vd lập phiếu nhập cần quyền Thêm Phiếu nhập kho). Xác nhận → hệ thống chạy **đúng thao tác web** dưới tên người xác nhận, mọi quy tắc nghiệp vụ áp lại (lỗi → không ghi, báo người xác nhận); chứng từ sau đó đi tiếp luồng duyệt như lập tay (vd đơn nghỉ chờ duyệt nghỉ, sửa đơn sau giờ chốt cần duyệt quá giờ chốt).

**Agent chỉ thấy những gì bạn được thấy:** mỗi lời hỏi kiểm **quyền của agent ∩ quyền của bạn** trên màn tương ứng (vd hỏi tồn kho cần quyền Xem Tồn kho). Không có quyền → agent trả lời "không có quyền xem …".

## 4. Bật / tắt agent

1. **Điều hành › Trung tâm Agent** (tab Tổng quan) → nhấp ô robot / dòng agent → khung chi tiết → công tắc **Bật / Tắt** ở đầu khung.
2. Tắt: hộp xác nhận → **Tắt agent**. Có hiệu lực **ngay** từ lời gọi sau (chat không trả lời bằng agent đó, lịch của agent dừng). Job lõi (khóa đơn, MRP, bản tin sáng…) vẫn chạy đúng giờ.
3. Bật lại: gạt công tắc – không cần xác nhận.
4. Thẻ ghi "máy chủ chưa có khóa agent": IT cần đặt biến môi trường `AGENT_KEY_<MÃ>` trên server (`app-delicare-agents/README.md`).

## 4b. Cảnh báo chủ động và Luồng liên phòng (AI-11, AI-21)

- **Cảnh báo chủ động:** khi có sự kiện (sự cố, cảnh báo, job xong, phản ánh…), agent nhận xét và đưa phương án rồi gửi **1 thông báo** tới người **có quyền Thêm** trên màn liên quan (kể cả người chưa từng liên kết bot). Mỗi sự kiện chỉ gửi 1 lần.
- **Tab Luồng liên phòng:** 12 bước quy trình QT-SX-01 của ngày đang chọn (‹ › đổi ngày, nút Hôm nay): 1 Nhận & chốt đơn · 2 Thực đơn · 3 Đổi món chờ khách · 4 Kế hoạch sản xuất · 5 Nguyên liệu & thiếu hụt · 6 Mua hàng (PO) · 7 Sản xuất · 8 An toàn thực phẩm · 9 Giao vận · 10 Thu hồi hộp khay · 11 Phản ánh khách · 12 Báo cáo cuối ngày. Trạng thái **tính từ dữ liệu** lúc mở màn: **Đạt** / **Đang chạy** / **Cần chú ý** / **Có vấn đề** / **Chờ dữ liệu** (vd bước 1 ngày mai chưa có đơn → Có vấn đề; có đơn chưa xác nhận → Cần chú ý; đơn đã khóa → Đạt kèm số suất; bước 4 đơn đã khóa mà chưa có kế hoạch → Có vấn đề).
- Bấm 1 bước → khung bên phải: ghi chú, **chuỗi xử lý** (sự kiện → agent đọc → đề xuất → người duyệt → kết quả → thông báo theo mã tương quan; việc đã giao; lần kiểm tra), nút **Mở màn …** (nếu bạn có quyền màn đó), **Hỏi agent**, **Xem việc đã sinh**.
- Bước **Có vấn đề / Cần chú ý** của hôm nay và ngày mai **tự sinh việc** ở tab Giao việc cho agent phòng đó (trừ bước 5, 8, 11 – đã có việc từ cảnh báo kho / ATTP / phản ánh).
- **Lịch chạy:** người có quyền Sửa Lịch chạy (CEO, COO, FIN-IT) bật / tắt từng việc ở cột Trạng thái; tệp `app-delicare-agents/schedules.json` được ghi lại, Hermes đọc lại khi sinh cron.

## 4d. Việc trợ lý sinh ra (AI-21, D-138 d → AI-28.9)

> **AI-28.9 (D-215 g):** tab Giao việc của màn Vận hành trợ lý đã bỏ. Việc trợ lý sinh ra là **việc được giao** (WorkTask) – nhận / làm xong / hủy / nhắc ở **Trang chủ › Việc được giao** và màn **Giao việc** (`#/wf-task`, lọc nguồn "Trợ lý"). Quy tắc dưới đây (nguồn việc, tự đóng) giữ nguyên.

- Mỗi thẻ việc: tiêu đề + mức (**Cần xử lý ngay** đỏ / **Cần chú ý** vàng), chi tiết, **Việc nên làm (agent đề xuất)**, Nguồn, Phụ trách (theo vai trò), Hạn, **Tự đóng khi …**, nhãn agent; nút **Mở chứng từ ↗** (màn nguồn), **Hỏi agent** (mở Chat đúng agent với câu hỏi sẵn), **Đã xử lý** (quyền Sửa Giao việc).
- Việc đến từ: (1) **cảnh báo đang mở** (nguyên liệu dưới định mức, lô cận hạn, lô tạm giữ, QC đầu vào chờ, nhiệt độ ngoài ngưỡng, phản ánh, ca thiếu người, khay sạch thiếu, chuyến chưa đủ hàng…), (2) **bước luồng kẹt**, (3) việc agent ghi ở kho tri thức 98 Công việc. **Chỉ hiện việc của màn bạn được Xem**; "Chỉ việc tôi phụ trách" = màn bạn có quyền Thêm.
- **Tự đóng:** nguồn hết điều kiện (vd phản ánh đã xử lý, tồn đã đủ) → việc chuyển sang **Đã xử lý hôm nay** với nhãn **Tự đóng**, không cần bấm. Nguồn có lại trong ngày → việc mở lại.
- **Đã xử lý:** ghi chú ngắn (đã làm gì) → lưu vào **kho tri thức › 98 Công việc › _so-viec › <ngày>** (người, giờ, ghi chú). Việc đã bấm Đã xử lý không mở lại trong ngày.
- **Yêu cầu duyệt không nằm ở Giao việc:** thẻ "N yêu cầu chờ anh / chị duyệt" dẫn sang **Phê duyệt**.

## 4c. Chi phí Trợ lý AI và chat trên web (AI-13, AI-14)

- **Chi phí Trợ lý AI tháng** (chỉ CEO / COO / FIN-IT): nhóm **Chi phí AI · tháng MM/yyyy** trên Tổng quan (đã dùng / ngân sách, thanh % có vạch mốc ngày, so tháng trước) + khung chi tiết (dự báo cuối tháng, tháng trước, bình quân / lượt, theo agent) + tab **Sử dụng & chi phí**. Chưa có lượt nào báo chi phí → "Chưa có dữ liệu chi phí" (không phải lỗi). Từ AI-28: token lấy từ `usage` thật của API model (vào · ghi đệm · đọc đệm · ra), nhân đơn giá `Agent:Pricing`, quy VND theo `Agent:UsdToVnd`.
- **Ngân sách** `Agent:MonthlyBudget` (VND / tháng, IT đặt). Chạm **`Agent:CostAlertPct` % (mặc định 80 %)** và **100 %** → hệ thống gửi 1 thông báo "💰 Chi phí Trợ lý AI" tới người có quyền Thêm Trung tâm Agent (CEO, COO, FIN-IT) – mỗi ngưỡng mỗi tháng 1 lần. Chưa đặt ngân sách → thẻ ghi "Chưa đặt ngân sách", không cảnh báo.
- **Chat trên web:** từ AI-28 là màn **Trợ lý** (mục 1a) – tab Chat của Trung tâm Agent đã bỏ (link cũ tự chuyển sang màn Trợ lý). Trợ lý dùng **quyền của bạn**; đề xuất ghi vẫn chờ người có quyền xác nhận ở Phê duyệt › Lệnh của agent.
## 4c.1 Giới hạn chi phí AI – dừng chat khi hết ngân sách (AI-25.7, D-151)

- **Chi phí thật theo mô hình:** mỗi lượt máy chủ lấy số token thật của API model (AI-28; trước là Hermes báo); máy chủ nhân với **đơn giá của mô hình** trong cấu hình `Agent:Pricing` (USD / 1 triệu token, vd Sonnet 5.5: 2 / 10, Haiku 5.5: 0,10 / 0,50) rồi quy VND. Mô hình chưa có đơn giá → lượt đó ghi "Chưa rõ" giá. Khung Ngân sách AI ghi số lượt tính theo mỗi cách.
- **Mô hình theo bậc (AI-28.5, D-214 g):** tra cứu → Claude Haiku 5.5 (`Agent:Assistant:DefaultModel`); phân tích / khó → Claude Sonnet 5.5 (`StrongModel`); cao nhất (Claude Opus 5.5 – `TopModel`) chỉ khi người có quyền chọn. Mảng việc Haiku chưa đạt nghiệm thu ghi ở `Agent:Assistant:StrongAreas` → dùng thẳng Sonnet.
- **Ngưỡng:** chạm **80 %** ngân sách → thông báo CEO / FIN-IT 1 lần / tháng. Chạm **`Agent:BudgetHardStopPct` % (mặc định 100 %)** → **dừng chat AI**: chat trên web, bot Zalo trả "Đã dùng hết ngân sách AI tháng này – liên hệ quản trị"; hệ thống gửi thông báo "… – ĐÃ DỪNG chat AI".
- **Vẫn chạy khi dừng chat AI:** Hỏi nhanh (không dùng AI), bản tin theo mẫu, cảnh báo theo mẫu, việc theo lịch, mọi job nghiệp vụ. Bản tin / cảnh báo bật "nhận xét AI" chỉ bỏ phần nhận xét.
- **Mở lại:** Trung tâm Agent › **Sử dụng & chi phí** › **Đổi ngân sách** (quyền Sửa mục Sử dụng & chi phí – CEO, FIN-IT) → nhập ngân sách mới + lý do → **Lưu**. Có hiệu lực ngay (chậm tối đa ~20 giây), áp dụng cho các tháng sau đến khi đổi lại; mỗi lần đổi ghi nhật ký thay đổi (ai, lúc nào, từ → đến, lý do). Ngân sách mới vẫn thấp hơn số đã dùng → vẫn dừng, màn báo rõ.
- **Theo dõi:** tab Sử dụng & chi phí có bảng **theo kênh** (Chat trên web / Bot Telegram – chỉ lượt trước 21/12/2026, đã bỏ theo D-208 / Zalo khách hàng / Việc theo lịch), **theo mô hình**, **theo người hỏi** (20 người dùng nhiều nhất); các lượt trước AI-25.7 ghi "Chưa rõ".

- **Máy chủ (AI-28.11):** câu hỏi AI trên web, bản tin có nhận xét AI, cảnh báo phân tích chạy trong container **toolgateway** (lõi trợ lý – khóa model chỉ ở đây). Hermes chỉ còn cho bot Zalo khách (CSKH) và chỉ khi anh xác nhận gỡ hẳn mới bỏ. Đường lui: `Agent:ChatBackend` (ToolGateway · Hermes · Off) – IT xem `deploy/README.md` mục 13.

## 4c.2 Hạn mức theo phòng ban / người dùng và báo cáo ngày (AI-28.8, D-214 i, D-215 h)

- **Đặt hạn mức:** Trung tâm Agent › **Sử dụng & chi phí** › khung **Hạn mức phòng ban** › **Đặt hạn mức** (chọn phòng ban, nhập số tiền / tháng, lý do) hoặc nút **Đặt** ở từng dòng; **Theo người dùng** để đặt riêng cho một người. Nhập **0** = bỏ hạn mức. Quyền: Sửa mục Sử dụng & chi phí (CEO, FIN-IT). Mỗi lần đặt ghi nhật ký thay đổi.
- **Phòng ban của người hỏi** = phòng ban của nhân viên gắn với tài khoản. Tài khoản chưa gắn nhân viên hoặc nhân viên thuộc nhiều phòng → nhóm **Chưa rõ phòng ban**. Việc theo lịch không tính vào hạn mức của ai.
- **Khi chạm mức:** từ **80 %** (`Agent:Quota:WarnPct`) người hỏi nhận 1 thông báo / tháng; từ **100 %** trợ lý chỉ dùng **model cơ bản** (không "Phân tích kỹ hơn") + câu hỏi nhanh vẫn dùng bình thường; **chặn hẳn** câu hỏi AI chỉ khi IT bật `Agent:Quota:HardBlock`. **Tháng đầu** đặt hạn mức chỉ cảnh báo. Người hỏi xem % đã dùng ở ⋯ của màn Trợ lý.
- **Báo cáo ngày 07:00** (job `AgentUsageDaily`): số liệu ngày trước (không dùng AI); câu bị từ chối vì quyền đánh dấu **Ngoài quyền** theo luật; các câu còn lại do model cơ bản phân loại **Nhạy cảm / Ngoài việc** – chỉ gửi nội dung câu hỏi đã che số điện thoại, CCCD, email, **không gửi tên người hỏi**. Chưa cấu hình model → báo cáo vẫn có số liệu + câu ngoài quyền, ghi "Chưa phân loại bằng máy". Người có quyền Báo cáo sử dụng trợ lý nhận 1 thông báo / ngày.

## 4e. Hỏi nhanh – không dùng AI, bản tin theo mẫu (AI-25, D-143)

Phần lớn câu hỏi hằng ngày (tồn kho, lô cận hạn, tiến độ bếp, ai chưa vào ca, cảnh báo, việc chờ duyệt…) **không cần AI**: máy chủ lấy số liệu theo mẫu, trả ngay (< 2 giây), **không tốn chi phí**.

| Bạn muốn | Làm thế nào | Dùng AI? |
|---|---|---|
| Xem nhanh một số liệu | Tab **Chat với agent** → bấm câu dưới khung chat (nhãn "Hỏi nhanh · không dùng AI"); hoặc thẻ agent ở **Tổng quan** › Hỏi nhanh | Không |
| Câu cần nhập (số lô, tên nguyên liệu, từ khóa) | Bấm câu → ô nhập nhỏ hiện ra → gõ → **Xem** | Không |
| Hiểu vì sao / nên làm gì | Dưới kết quả hỏi nhanh bấm **Phân tích thêm** → gửi số liệu vừa xem (đã lọc theo quyền) cho agent; câu trả lời gắn nhãn "Chat AI" | Có (tính chi phí) |
| Hỏi tự do | Gõ câu hỏi vào ô chat | Có |
| Xem trên điện thoại | Mở Trung tâm Agent / khung Trợ lý trên web bằng điện thoại → **Hỏi nhanh** (bot đã ngừng – D-208) | Không |

- **Câu bạn thấy = câu bạn có quyền xem màn tương ứng** (vd không có quyền Kho thì không thấy câu tồn kho). Kết quả đã che dữ liệu cá nhân như chat. Nút **Mở màn** chỉ hiện khi bạn có quyền mở màn đó.
- Kết quả hiện dạng thẻ / bảng / danh sách / biểu đồ; nhiều dòng thì ghi "Hiện n / tổng dòng" – bấm **Mở màn** để xem đủ.
- **Bản tin tự động theo mẫu** (gửi bằng thông báo đúng giờ, chạy câu nhanh **bằng quyền của chính người nhận**): Bản tin sáng Ban GĐ 07:00 · Báo cáo cuối ngày 17:00 · Bản tin kho 05:30 · Bản tin bếp đầu ca 05:45 · Nhắc chốt suất 19:00. Người nhận = người có quyền mục ẩn `ai-ban-tin-sang` / `ai-ban-tin-chieu` / `ai-ban-tin-kho` / `ai-ban-tin-bep` / `ai-ban-tin-kd` (Quản trị cấp ở màn Phân quyền – nằm dưới Trung tâm Agent; mặc định: Ban GĐ sáng + chiều, Nhân viên kho + Kế hoạch bản tin kho, Bếp bản tin bếp, Kinh doanh nhắc chốt suất). Khối không có số liệu bị ẩn hoặc ghi câu "tin tốt". Bản tin Ban GĐ còn lưu vào kho tri thức **10 Ban GĐ › Bản tin** (chỉ đọc). Bản tin vẫn gửi khi máy chủ Hermes tắt; tin rơi ngoài 07:00–21:00 chờ tới sáng (giờ yên lặng).
- **Cảnh báo theo mẫu:** mỗi 5 phút hệ thống rà cảnh báo đang mở (tồn dưới mức, lô cận hạn, nhiệt độ, phản ánh, ca thiếu người, khay…) và gửi **1 tin / cảnh báo / ngày** cho người có quyền **Thêm** ở màn của cảnh báo.
- **Tab Lịch chạy** có cột **Dùng AI**: "Không" = chạy ở máy chủ theo mẫu (0 token, ghi tên job chạy thay); "Có" = chỉ việc cần suy luận (rà ghi chú / SOP, tóm tắt tài liệu mới, tóm tắt đối chiếu tháng) chạy trên Hermes.
- **Tab Sử dụng & chi phí** có bảng **Theo nguồn**: Hỏi nhanh (0 đ) · Chat AI · Theo lịch, kèm **ước tiết kiệm** = số lượt hỏi nhanh × bình quân 1 lượt Chat AI của tháng.
- Cấu hình (IT): `Agent:BriefingAiComment` (thêm 2–3 dòng nhận xét AI cuối bản tin – mặc định tắt), `Agent:EventAiAnalysis` (nhận xét AI cho cảnh báo mức cao – mặc định tắt), `Agent:TemplateBriefings` (tắt = quay về bản tin bot cũ), `Agent:EventPumpMinutes` (5), `Messaging:WebUrl` (địa chỉ web cho nút 🌐 Mở trên web của bot). Câu hỏi nhanh viết ở `app-delicare-agents/<MÃ>/quick.yaml`, bản tin ở `app-delicare-agents/ban-tin.yaml` (cú pháp: `app-delicare-agents/QUICK_FORMAT.md`).

## 4f. Bot Trợ lý (AI-23, D-142) – đã ngừng

- **Bot Trợ lý Telegram đã ngừng từ 21/12/2026 (D-208).** Hỏi Trợ lý bằng **khung chat trên web** (nút robot – mục 2b) hoặc tab Chat với agent ở Trung tâm Agent; quyền "Dùng Trợ lý AI" giữ nguyên.
- Tab Bot Trợ lý trên Trung tâm Agent đã bỏ. **Nhật ký agent** vẫn lọc được theo **Kênh** (Web / Theo lịch; lượt qua bot trước 21/12/2026 giữ nhãn cũ để tra cứu).

## 4f. Máy dev: thử trợ lý bằng subscription (AI-SUB-2 – chỉ người phát triển)

- **Dùng khi:** thử / UAT trợ lý (lõi mới) trên máy dev của chính mình mà không dùng khóa API. Câu hỏi vẫn đi qua lõi trợ lý (quyền, số vòng, hạn mức như máy chủ) – chỉ khác chỗ gọi model. Server test / production **luôn** dùng khóa API (`Agent:ModelAccess = ApiKey` – mặc định).
- **Bật:** đăng nhập Claude Code bằng tài khoản subscription của mình → chạy `tools/agent-sdk-bridge/start-agent-local.ps1` (toolgateway + cầu nối) → thêm `"Agent": { "ChatBackend": "ToolGateway", "Assistant": { "Url": "http://localhost:5130" }, "ModelAccess": "Subscription" }` vào `appsettings.Development.local.json` → chạy lại API (`tools/uat/start-uat.ps1`). Chi tiết: `tools/agent-sdk-bridge/README.md`.
- **Nhận biết:** tab **Sử dụng & chi phí** › khung Ngân sách AI hiện dòng "Máy dev này gọi AI bằng subscription Claude của người dùng máy…"; lượt chat ghi **0 đ**, đếm riêng "qua subscription (máy dev, 0 đ)"; bảng Theo mô hình ghi `subscription:<mô hình>`.
- **Quyền giữ nguyên:** câu trả lời vẫn lọc theo quyền người hỏi (lõi trợ lý lọc công cụ theo quyền và kiểm lại mỗi lần gọi; cầu nối chỉ gọi model, không tự gọi công cụ); người chưa có quyền "Dùng Trợ lý AI" nhận "Tài khoản chưa được cấp quyền dùng Trợ lý – liên hệ quản trị" (không gọi mô hình).
- **Không áp dụng:** Zalo (CSKH luôn Hermes). Việc nền AI của Job đi qua cùng lõi nên cũng dùng subscription khi toolgateway bật chế độ này. Gói subscription chỉ để chính chủ tài khoản thử nghiệm trên máy mình – không dùng phục vụ người dùng khác.
- **Tắt:** bỏ dòng `"Agent"` (hoặc đặt `"ApiKey"`) rồi chạy lại API; `start-agent-local.ps1 -Stop`.

## 5. Đọc nhật ký agent

- Lọc theo agent, kết quả, công cụ, khoảng ngày → **Lọc**; **Xem thêm** để tải trang sau.
- **Bị từ chối**: sai / thiếu khóa, agent đang tắt, vượt giới hạn lời gọi / phút, người hỏi chưa liên kết hoặc không có quyền màn – cột Ghi chú nói lý do.
- **Lỗi**: lỗi khi chạy công cụ – báo IT kèm thời điểm.

## 6. An toàn

- Agent **không bao giờ tự ghi** nghiệp vụ: mọi lệnh ghi là đề xuất, chỉ có hiệu lực khi người có quyền xác nhận; `Agent:ReadOnly = true` chặn mọi đề xuất.
- **Lệnh về đúng phòng ban (FIX-E2E-1.5):** mục Phê duyệt › Lệnh của agent chỉ hiện lệnh mà bạn có quyền thao tác trên màn đích (vd. giữ lô → người duyệt được màn Lô nguyên liệu – QA; kế hoạch → Kế hoạch / COO). Lệnh quá hạn xác nhận (`Agent:ProposalTtlMinutes`) tự chuyển **Đã hủy** ngay khi mở hộp duyệt – agent đề xuất lại nếu còn cần.
- Agent **không bao giờ** đọc thư mục **BOD Bảo mật**; kết quả trả cho agent đã che số điện thoại, email, CCCD, số tài khoản.
- Nội dung khách viết (phản ánh…) là **dữ liệu** – agent không làm theo chỉ dẫn trong đó. Tệp Excel đính ở Trợ lý cũng vậy (AI-29): chỉ chủ tệp mở được, cột cá nhân bị che, tự xóa sau 7 ngày, trợ lý chỉ đọc.
- Tắt toàn bộ Trợ lý: IT đặt `Agent:Enabled = false` (hoặc tắt từng agent trên màn).

## 7. Lỗi thường gặp

| Hiện tượng | Nguyên nhân | Cách xử lý |
|---|---|---|
| Không thấy nút 🎤 | Trình duyệt không hỗ trợ nhận giọng nói (Firefox…) | Dùng Chrome / Edge / Safari, hoặc gõ chữ |
| "Chưa được dùng micro…" | Đã từ chối quyền micro / không có micro / mở bằng http | 🔒 cạnh địa chỉ trang → Micro → Cho phép; mở bằng https |
| "Mất kết nối dịch vụ nhận giọng nói" | Mạng chập chờn | Chữ đã nhận được giữ lại – bấm 🎤 nói tiếp hoặc gõ |
| Bật Đọc to mà không nghe | Máy tắt tiếng / chưa có giọng tiếng Việt (🔇) | Bật loa; cài giọng tiếng Việt |
| Không thấy nút 📎 đính tệp | Chưa có quyền Trợ lý phân tích tệp (mặc định CEO, COO) | Xin CEO cấp ở Phân quyền › Trợ lý phân tích tệp |
| "Tệp có macro / đặt mật khẩu / không phải Excel thật" | Tệp .xlsm, .xls cũ, đặt mật khẩu, đổi đuôi | Mở bằng Excel, bỏ mật khẩu, **Lưu thành .xlsx** rồi đính lại |
| "Không tìm thấy tệp" khi bấm 3 nút | Tệp đã quá 7 ngày (tự xóa) hoặc đã bỏ | Đính lại tệp |
| Đối soát: "Chưa ghép được khách nào…" | Tên khách trong tệp khác tên trên hệ thống | Bấm **Đúng, ghép** ở gợi ý, hoặc sửa tên / thêm mã khách trong tệp |
| "Cần quyền xem Đối soát suất ăn / Giá vốn" | Số hệ thống theo quyền của bạn | Kiểm lỗi trong tệp vẫn dùng được; xin quyền màn nguồn nếu cần so |
| Trợ lý không trả lời số liệu | "chưa được cấp quyền dùng Trợ lý" | Xin Quản trị cấp quyền "Dùng Trợ lý AI" |
| Agent nói "không có quyền xem màn …" | Bạn hoặc agent chưa được cấp màn đó | Xin quyền Xem màn tương ứng |
| Lịch chạy "chưa chạy" | Việc AI theo lịch: `Agent:Assistant:Url` trống / toolgateway dừng | IT đặt `Agent__Assistant__Url` cho job (Docker: `http://toolgateway:8080`) |
| Trợ lý báo "chưa bật trên máy chủ" | `Agent:ChatBackend = Off` hoặc thiếu `Agent:Assistant:Url` / khóa model ở toolgateway | IT kiểm `deploy/README.md` mục 13 – trong lúc chờ dùng **Hỏi nhanh** |
| Trợ lý báo "đang bận / không phản hồi" | toolgateway quá tải (`Agent:Assistant:MaxConcurrent`), dừng, hoặc quá `Agent:Assistant:TimeoutSeconds` | Thử lại sau ít phút; IT xem `docker compose logs toolgateway` |
| "Tài khoản chưa được cấp quyền dùng Trợ lý" | Chưa có quyền Xem mục Trợ lý | Xin Quản trị cấp ở Phân quyền › Trợ lý |
| Agent trả lời "Phiên chat trên web hết hạn" | Vé người hỏi quá 10 phút (câu trả lời dài, gọi nhiều công cụ) | Đóng ngăn chat, mở lại rồi hỏi lại |
| Không có tin cảnh báo chi phí | Chưa đặt `Agent:MonthlyBudget` | IT đặt ngân sách (tin gửi qua thông báo web – không cần liên kết bot) |
| Chat / bot Zalo báo "Đã dùng hết ngân sách AI tháng này – liên hệ quản trị" | Chi phí tháng đã chạm ngưỡng chặn (`Agent:BudgetHardStopPct`) | Dùng **Hỏi nhanh** (vẫn chạy); CEO / FIN-IT vào Sử dụng & chi phí › **Đổi ngân sách** nếu cần mở lại |
| Không thấy nút Đổi ngân sách | Thiếu quyền Sửa mục Sử dụng & chi phí (COO chỉ xem) | Xin CEO / FIN-IT đổi, hoặc Quản trị cấp quyền |
| Thêm mô hình mới nhưng giá "Chưa rõ" | Mô hình chưa có đơn giá trong `Agent:Pricing` | IT thêm `Agent:Pricing:<tên mô hình>` (InputPerMTok, OutputPerMTok – USD / 1 triệu token) |

## 8. Bot Zalo cho khách hàng (AI-19)

- **Kinh doanh cấp mã:** Khách 360 › Tổng quan › Người liên hệ → nút **Mã Zalo** (quyền Sửa Khách hàng) → gửi mã cho người liên hệ (email / điện thoại). Khách quan tâm Zalo OA DELI-CARE rồi nhắn mã vào OA (mã dùng 1 lần, hạn `Zalo:LinkCodeHours` = 72 giờ). Cấp mã mới khi khách đổi số Zalo – Zalo cũ tự bị thu hồi.
- **Khách dùng bot (gõ số):** 1 đơn 7 ngày · 2 thực đơn theo đơn · 3 <số đơn> xác nhận (3 <số đơn> TRUA=120 đổi số suất) · 4 <số suất> báo thiếu đơn hôm nay · 5 <nội dung> phản ánh. Bot **không nhận đổi món** (KD-1.2 – khách cần đổi món thì gọi KD; KD đổi trên trang chi tiết đơn). **Đổi / xác nhận số suất theo giờ (KD-1.1, KD-1.2):** đơn ngày ăn D – trước 20:00 ngày D-1 bot tạo đề xuất chờ KD duyệt (thẻ việc KD "duyệt trước 20:00 để không phải xin lãnh đạo duyệt"); từ 20:00 bot trả lời "Đã quá thời gian thay đổi – đơn ngày … giao theo số đã chốt", **không** tạo đề xuất, và tạo thẻ **Bot đã từ chối** cho KD phụ trách (KD gọi khách, cần thì gửi duyệt sửa sau chốt có lý do). Câu hỏi tự do → Trợ lý CSKH trả lời theo đơn của khách (khi máy chủ Hermes đã cấu hình).
- **Khách không tự ghi:** xác nhận / đổi số suất, thiếu suất, phản ánh vào **Phê duyệt › Lệnh của agent** (agent CSKH, hạn 12 giờ). Người xác nhận phải có quyền thao tác web tương ứng: đơn – Sửa Đơn hàng (KD); thiếu suất / phản ánh – Thêm Phản ánh (CSKH, điều phối điểm phát, QA). Xác nhận / từ chối → bot nhắn lại khách.
- Khách chỉ thấy dữ liệu **của chính mình** – số đơn của khách khác báo "không tìm thấy". Tài khoản khách (CUSTOMER) không đăng nhập web được.
- Bật kênh: IT cấu hình Zalo OA (app id, app secret, OA secret key, token làm mới lần đầu ở .env – `app-delicare-agents/README.md`), bật kênh ZALO_OA + bot ZALO_KH ở Tích hợp › Kênh, `ZALO_ENABLED=true` cho messaging.
