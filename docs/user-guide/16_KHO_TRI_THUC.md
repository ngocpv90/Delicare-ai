---
screens: [knowledge]
roles: []
updated: 2026-11-28
---
# 16 – Kho tri thức

Viết theo code AI-5 / AI-6 (D-133, 27/11/2026). Kho chứa **tri thức**: cách làm (SOP), quy định, hướng dẫn, bài học, quyết định, bản chụp báo cáo có ngày. **Số liệu hiện tại luôn xem trên màn nghiệp vụ** – ghi chú tự sinh chỉ là bản chụp lúc xuất. Kho là thư mục markdown chuẩn Obsidian trên máy chủ; web, agent (KNOW) và Obsidian dùng chung.

## 1. Bạn là ai

- **Mọi nhóm nội bộ**: xem **Tài liệu & Tri thức › Kho tri thức**, thư mục **80 Đào tạo** và **99 Mẫu**; **Hướng dẫn sử dụng** là màn riêng **Tài liệu & Tri thức › Hướng dẫn sử dụng** (không còn trong cây thư mục Kho – link cũ tự chuyển sang).
- Thư mục theo bộ phận (Xem): 20 Kinh doanh (KD, CSKH, Kế toán, Giao vận), 30 Thực đơn & Công thức (Kế hoạch, Mua hàng, Bếp, TP KD, QA), 40 Kho (Mua hàng, Kho, Kế hoạch, QA, Kế toán), 45 ATTP (QA, Bếp, Kho, Giao vận), 50 Sản xuất (Bếp, Kế hoạch, QA), 55 Giao vận (Giao vận, CSKH, TP KD, QA), 60 Kế toán, 70 Nhân sự, 95 / 96–98 (IT).
- **Chủ thư mục (Sửa – soạn ghi chú)**: 10 CEO / COO · 20 TP KD · 30, 50 Bếp · 40 Kho + TP Mua hàng · 45 QA · 55 Giao vận · 60 Kế toán · 70 Nhân sự · 80 COO · 95, 99 IT · BOD CEO.
- **Ban GĐ** (CEO, CEO-PMO, COO) xem mọi thư mục, kể cả **BOD Bảo mật**. Quản trị hệ thống **không** tự thấy BOD.

## 2. Màn hình

| Phần | Dùng để |
|---|---|
| Ô tìm (trái trên) | Tìm toàn văn, **gõ không dấu cũng được** ("thit heo" ra "thịt heo"); kết quả có đoạn trích, ngày hiệu lực, cờ "cần rà soát" |
| Cây thư mục (trái) | Bấm thư mục để mở danh sách ghi chú; số bên cạnh = số ghi chú bạn được xem |
| Ghi chú (phải) | Đường dẫn, tiêu đề, nhãn (loại, trạng thái, hiệu lực từ, hạn rà soát, độ mật, "Tự sinh – chỉ đọc"), nội dung, **Liên kết ngược**, nút **Lịch sử**; **Sửa** khi bạn là chủ thư mục |

Trong nội dung: `[[Tên ghi chú]]` bấm được để mở ghi chú đó; **mã chứng từ** (PO-…, LO-…, ME-…, PA-…) bấm được để mở màn chứng từ; ngưỡng viết dạng `{{BusinessRules:…}}` hiển thị bằng **giá trị cấu hình hiện tại** (SOP không bao giờ cũ so với cấu hình).

## 3. Soạn ghi chú (chủ thư mục)

1. Mở thư mục → **Ghi chú mới** (hoặc mở ghi chú → **Sửa**).
2. Giữ khối **frontmatter** đầu ghi chú (giữa hai dòng `---`) và điền đủ: `id`, `type` (sop / su-co / bai-hoc / bao-cao / quyet-dinh / ho-so / nhat-ky / huong-dan), `source: human`, `owner`, `status` (nháp / chờ duyệt / hiệu lực / lưu trữ), `valid_from`, `review_by`, `confidentiality` (công khai / nội bộ / hạn chế / BOD), `refs` (mã chứng từ / danh mục liên quan). Thiếu trường → không lưu được.
3. **Lưu**. Máy chủ từ chối nếu nội dung có **số điện thoại, CCCD, số tài khoản, mật khẩu**.
4. Hai người cùng sửa: người lưu sau nhận "Ghi chú đã được người khác sửa sau khi anh/chị mở" → tải lại, sửa tiếp trên bản mới (không ai mất công).
5. **SOP / quyết định**: lưu ở *nháp* hoặc *chờ duyệt*; có hiệu lực sau khi duyệt (mục Duyệt SOP – đợt 3, AI-12). Mỗi quy trình chỉ một SOP hiệu lực; bản cũ chuyển *lưu trữ*, không xóa.
6. Mỗi lần lưu có dòng **Lịch sử** (ai, lúc nào, mã băm cũ / mới).

## 4. Ghi chú tự sinh (chỉ đọc)

Máy tự xuất (job **Xuất kho tri thức** 23:30, **Bản tin sáng / Báo cáo cuối ngày vào kho** 07:00 / 17:00): bản tin (10), thực đơn tuần đã duyệt + định mức đã khóa (30), phản ánh đã xử lý (20), sự cố chất lượng NCC đã đóng (45). Không sửa được – muốn bổ sung thì viết ghi chú riêng và liên kết `[[…]]` tới ghi chú tự sinh. Chạy lại không tạo bản trùng.

## 5. Agent dùng kho thế nào

- Agent chỉ đọc thư mục trong phạm vi của nó (vd WH: 40, 45, 80) **và** bạn cũng phải được xem thư mục đó; **không bao giờ** đọc BOD.
- Agent chỉ ghi vào **96 Nhật ký / 97 Tương tác / 98 Công việc** theo mẫu cố định; không sửa tay được các thư mục này.
- Câu trả lời dùng kho luôn nêu **tiêu đề + ngày hiệu lực**; ghi chú quá hạn rà soát được gắn "cần rà soát".
- **Tệp Excel đính ở Trợ lý (AI-29, D-216) không vào kho tri thức:** lưu riêng theo người tải, chỉ người đó mở được, tự xóa sau 7 ngày. Muốn lưu lâu dài → tải lên **Kho tài liệu** như thường (phân quyền theo vùng, mục AI-22.1).

## 6. Lỗi thường gặp

| Thông báo | Cách xử lý |
|---|---|
| "Thiếu trường frontmatter: …" | Bổ sung trường còn thiếu trong khối `---` |
| "SOP / quyết định chỉ có hiệu lực sau khi duyệt" | Lưu trạng thái *nháp* / *chờ duyệt* |
| "Không lưu: Có số điện thoại …" | Bỏ dữ liệu cá nhân khỏi ghi chú |
| "Ghi chú tự sinh … chỉ đọc" | Viết ghi chú riêng, liên kết tới ghi chú tự sinh |
| Không thấy thư mục | Chưa được cấp mục quyền thư mục – xin chủ thư mục / IT |

## AI-12 – Soạn, duyệt SOP và việc agent theo dõi

- **Duyệt SOP:** SOP / hướng dẫn / quyết định soạn xong ở trạng thái **Nháp** → mở ghi chú → **Gửi duyệt** (ghi chú cho người duyệt). Ghi chú chuyển **Chờ duyệt**, không sửa được; yêu cầu vào **Phê duyệt › Duyệt SOP**. Người duyệt phải có quyền mục Duyệt SOP **và** quyền Sửa thư mục của ghi chú (vd Trưởng QA với 45 ATTP); người gửi không tự duyệt. Duyệt → **Hiệu lực** (hiệu lực từ hôm nay nếu ngày cũ hơn); từ chối → về **Nháp**.
- **Phiên bản mới:** ghi chú đang Hiệu lực có nút **Phiên bản mới** → tạo tệp "… (bản N)" cùng mã, trạng thái Nháp. Bản cũ vẫn dùng cho tới khi bản mới được duyệt, sau đó chuyển **Lưu trữ** (không xóa, xem lại được). Agent và tìm kiếm theo mã luôn lấy bản Hiệu lực.
- **Nhập Word:** trong thư mục có quyền Sửa → **Nhập Word** → chọn tệp .docx và loại → ghi chú Nháp (giữ tiêu đề, danh sách, bảng, chữ đậm). Tệp có số điện thoại / CCCD / số tài khoản bị chặn. PDF chưa nhập được (GAP-KB-PDF) – lưu tài liệu dạng Word rồi nhập.
- **Agent đề xuất sửa ghi chú:** agent không sửa thẳng thư mục nghiệp vụ; đề xuất (`propose_note_update`) vào Phê duyệt › Lệnh của agent, người có quyền Sửa thư mục xác nhận mới lưu (nguồn ghi là người duyệt). SOP sửa qua đề xuất vẫn phải Gửi duyệt mới có hiệu lực.
- **Điều hành › Trung tâm Agent › tab Giao việc** (AI-21; trước là Trợ lý AI › Việc agent theo dõi): việc agent ghi ở thư mục 98 (hạn, người phụ trách) – 4 chỉ số (đang mở, quá hạn, hạn hôm nay, agent đang theo dõi); **Xong**, **Giao lại** (người phụ trách mới), **Mở lại**; mỗi thao tác có lịch sử.
- **Bảo trì (thứ Hai 22:30):** nhắc chủ thư mục ghi chú quá hạn rà soát (1 tin / thư mục); nhật ký agent quá `Knowledge:LogRetentionDays` (90) ngày gộp thành "Tóm tắt yyyy-MM" của agent; bản tin ngày quá `Knowledge:BriefKeepMonths` (13) tháng chuyển sang "10 Ban GĐ/Lưu trữ bản tin".

## AI-17 – Tab "Tri thức" trên trang chi tiết

- Trang chi tiết **khách hàng, nhà cung cấp, món, lô nguyên liệu, mẻ nấu, chuyến giao** có tab **Tri thức**: liệt kê ghi chú trong kho có mã của bản ghi (số lô, số mẻ, số chuyến, mã món, mã khách / CIF, mã NCC).
- Nhãn **gắn mã** = mã nằm trong `refs` của ghi chú (xếp trước); **nhắc tới** = mã chỉ xuất hiện trong nội dung (kèm đoạn trích). Nhãn trạng thái (hiệu lực / nháp / lưu trữ) và **cần rà soát** như ở màn Kho tri thức.
- Chỉ hiện ghi chú bạn được xem (quyền thư mục); thư mục BOD chỉ người được cấp rõ. Bấm ghi chú → mở đúng ghi chú ở Kho tri thức.
- Muốn ghi chú hiện ở một hồ sơ: khi soạn, ghi mã vào `refs` (vd `refs: [LO-261128-NC00173-03, NCC-0012]`).

## AI-18 – Đọc kho tri thức bằng Obsidian trên máy cá nhân (tùy chọn)

- IT cài Node 18+ và chạy (thay tài khoản / mật khẩu của bạn – chỉ đặt ở biến môi trường, không ghi ra tệp):
  `DC_KB_URL=https://<máy chủ>/api DC_KB_USER=<tài khoản> DC_KB_PASS=<mật khẩu> node tools/kb-sync/kb-sync.mjs "D:\Obsidian\DELI-CARE"` (thêm `--dry` để xem trước). Mở thư mục đó bằng Obsidian (Open folder as vault). Chạy lại script khi cần cập nhật (hoặc đặt lịch Windows).
- Chỉ tải các thư mục **bạn được xem**; **BOD không bao giờ tải về máy**, kể cả Ban GĐ. Bị thu hồi quyền → lần đồng bộ sau xóa bản trên máy.
- **Một chiều** (mặc định, mọi thư mục): tệp trên máy chỉ đọc; sửa trên máy KHÔNG lên máy chủ – lần sau bản máy được chuyển vào `.delicare-conflict` và bản máy chủ ghi lại. Muốn sửa: sửa trên màn Kho tri thức.
- **Hai chiều** chỉ thư mục **80 Đào tạo**, khi IT bật `Knowledge:SyncTwoWayTraining` và bạn có quyền Sửa thư mục 80: sửa / thêm tệp .md trên máy được đẩy lên (vẫn kiểm số điện thoại / CCCD / số tài khoản, khóa băm, lịch sử). Máy chủ cũng đã đổi cùng tệp → không ghi đè, bản máy giữ ở `.delicare-conflict`.
- Mỗi lần đồng bộ ghi lịch sử (ai, bao nhiêu ghi chú, thư mục nào) – IT xem được.

## AI-22.1 – Kho tài liệu doanh nghiệp: phân quyền theo từng vùng (28/11/2026)

Kho lưu cả **tài liệu doanh nghiệp** (công văn, biên bản họp, hợp đồng, chứng từ gốc, hồ sơ nhân viên, hướng dẫn sử dụng) bên cạnh tri thức. **Mỗi vùng là một mục quyền riêng** (Quản trị › Nhóm quyền › Phân quyền, nhóm "Tri thức"); không được cấp → không thấy vùng, tìm không ra (kể cả tên tài liệu), mở đường dẫn trực tiếp báo "không có quyền".

| Vùng | Mặc định ai xem | Ai sửa / tải lên |
|---|---|---|
| 80 › Hướng dẫn sử dụng · 80 Đào tạo · 70 Nhân sự (nội quy) | **Mọi tài khoản nội bộ** | Máy tự nhập · TP Vận hành · TP Nhân sự |
| 05 Công văn đến / đi | Ban GĐ | Hành chính (CEO-PMO) |
| 15 Họp & giao ban | Ban GĐ, trưởng bộ phận | Người lập biên bản |
| 20 › Hợp đồng khách hàng | TP Kinh doanh, Ban GĐ, Kế toán | Kinh doanh |
| 40 › Hợp đồng nhà cung cấp | Mua hàng, Ban GĐ, Kế toán | Trưởng mua hàng |
| 60 › Chứng từ gốc | Kế toán, Ban GĐ | Kế toán |
| 70 › Hồ sơ cá nhân | **Chỉ Nhân sự + CEO** | Nhân sự |
| BOD Bảo mật | Người CEO cấp | CEO |

- **Vùng con có quyền riêng**: được xem "20 Kinh doanh & Hợp đồng" **không** có nghĩa xem được "20 › Hợp đồng khách hàng".
- **Quản trị IT (admin) không tự thấy** 70 › Hồ sơ cá nhân và BOD – phải được cấp đích danh.
- **Trợ lý** (AI-28, D-214 f): chỉ đọc vùng **người hỏi** được xem; **không đọc** Hồ sơ cá nhân và BOD kể cả khi người hỏi có quyền; việc agent tự chạy theo lịch không đọc hợp đồng / chứng từ / hồ sơ cá nhân / công văn / biên bản họp.
- **Obsidian máy cá nhân** không bao giờ tải về hợp đồng, chứng từ gốc, hồ sơ cá nhân, BOD.

## AI-22.2 – Tải tài liệu gốc lên kho, tải xuống, lưu trữ (28/11/2026)

- **Tải lên** (người có quyền Sửa vùng): mở vùng (vd **60 › Chứng từ gốc**) → **Tải tài liệu lên** → chọn tệp **PDF, Word (.docx), Excel (.xlsx), ảnh JPG / PNG ≤ 20 MB** → điền Loại, Số hiệu, Tên / trích yếu, Ngày văn bản, **Hạn lưu giữ**, Mã đối tượng (khách / NCC / nhân viên / chứng từ), Mô tả → **Tải lên**. Máy chủ tự đặt tên tệp; tên gốc chỉ để hiển thị.
- **Tải file gốc**: chỉ người có quyền **Xuất** của vùng (mặc định: người xem vùng tài liệu). Không có đường dẫn trực tiếp tới tệp.
- **Lưu trữ** (thay cho xóa – quyền **Xóa** của vùng): tài liệu không bị xóa, không còn trong kết quả tìm.
- **Nhật ký truy cập**: mỗi lần xem / tải tài liệu ở **hợp đồng, chứng từ gốc, hồ sơ cá nhân, BOD** được ghi lại (ai, lúc nào, xem hay tải); người có quyền Sửa vùng bấm **Nhật ký truy cập** để xem.
- **Hết hạn lưu giữ**: thứ Hai hằng tuần hệ thống nhắc chủ vùng danh sách tài liệu đã quá hạn lưu giữ – **không tự xóa**, chủ vùng quyết định chuyển Lưu trữ.

## AI-22.4 – Sổ công văn, biên bản họp, việc được giao (28/11/2026)

- **Sổ công văn** (vùng **05 Công văn**, Hành chính sửa – Ban GĐ xem): **Vào sổ công văn đến / đi** → chọn tệp, số / ký hiệu, ngày, nơi gửi (nhận), trích yếu; tùy chọn **người xử lý + hạn**. Hệ thống cấp **số vào sổ theo năm**: `VD-2026-0001` (đến), `VI-2026-0001` (đi). Sổ hiện cột Việc giao: Đang xử lý / Quá hạn / Xong.
- **Biên bản họp** (vùng **15 Họp & giao ban**): **Lập biên bản họp** → tên, ngày, chủ trì, thành phần, nội dung, kết luận, **việc giao** (việc, người, hạn). Số `BH-2026-001`; mỗi việc giao tự thành **việc theo dõi**.
- **Việc tôi được giao** (nút trên đầu màn Kho tri thức): danh sách việc từ công văn / biên bản họp giao cho anh/chị → bấm **Xong** (hoặc **Mở lại**); người giao thấy ngay trên sổ. 07:00 hằng ngày thông báo nhắc việc **đến hạn ngày mai** hoặc **quá hạn**.

## AI-22.5 – Tài liệu trên trang chi tiết + nhắc hợp đồng hết hạn (28/11/2026)

- Trang chi tiết **Khách hàng, Hợp đồng, Nhà cung cấp, Nhân viên** → tab **Tài liệu**: dưới phần tệp đính kèm có khối **Kho tài liệu** – hợp đồng / hồ sơ gốc trong kho gắn mã bản ghi. Chỉ hiện tài liệu anh/chị được xem (vd hồ sơ nhân viên chỉ Nhân sự thấy).
- **Tải lên kho** ngay tại trang (người có quyền Sửa vùng): khách hàng / hợp đồng → *20 › Hợp đồng khách hàng*, NCC → *40 › Hợp đồng NCC*, nhân viên → *70 › Hồ sơ cá nhân*. Nhập **Ngày hết hạn** để được nhắc.
- **Nhắc hết hạn hợp đồng** (06:30): còn **30, 7, 1 ngày** → thông báo nhắc người phụ trách – hợp đồng khách đang hiệu lực (theo ngày hết hiệu lực trong hệ thống), hợp đồng NCC / lao động (theo ngày hết hạn trên tài liệu). Cột **Hết hạn** tô đỏ khi còn ≤ 30 ngày.

## AI-22.6 / 22.7 – Tìm theo nội dung tài liệu, trợ lý AI đọc kho (28/11/2026)

- Khi tải lên, hệ thống **đọc chữ trong tệp** (PDF có chữ, Word, Excel) – ô tìm trong kho tìm được cả **nội dung** hợp đồng / công văn / biên bản họp, kết quả ghi **trang** chứa đoạn trích.
- **Bản scan / ảnh**: trợ lý KNOW đọc chữ một lần (trừ vùng **hồ sơ cá nhân / BOD** – không gửi AI; khi tải scan vào các vùng này **bắt buộc nhập tóm tắt**).
- KNOW tự ghi **tóm tắt** cho tài liệu mới (nhãn "tóm tắt do agent").
- Hỏi **Trợ lý** về nội dung văn bản: trả lời kèm **nguồn** (tên, số hiệu, ngày, trang); chỉ đọc được tài liệu **bạn** được xem (AI-28 – không còn chọn agent). Kế toán (ACC) chỉ đọc phiếu mô tả của chứng từ gốc. Số liệu hiện tại luôn lấy từ hệ thống, không từ tài liệu.

## Dùng màn Kho tài liệu & tri thức – `knowledge`

Tìm, đọc, tải lên tài liệu theo vùng được cấp quyền (AI-22, D-141).

1. **Tìm trong kho** – gõ từ khóa (gõ không dấu được) rồi Enter; kết quả chỉ gồm tài liệu anh/chị được xem, kể cả tên tài liệu. {target: kn-search}
2. **Chọn vùng** – bấm tên vùng ở cột trái (vd *60 › Chứng từ gốc*) để xem danh sách; vùng con như *20 › Hợp đồng khách hàng* có quyền riêng. {target: kn-tree}
3. **Tải tài liệu lên** – trong vùng có quyền Sửa: bấm **Tải tài liệu lên**, chọn tệp PDF / Word / Excel / ảnh ≤ 20 MB, điền phiếu mô tả. {target: kn-upload}
4. **Mở tài liệu** – xem phiếu mô tả và nội dung; **Tải file gốc** (quyền Xuất), **Lưu trữ** (quyền Xóa), **Nhật ký truy cập** (quyền Sửa).

> Số liệu hiện tại (tồn kho, đơn hàng, công nợ) luôn xem trên màn nghiệp vụ – kho chỉ giữ bản gốc và tri thức.

## Câu hỏi thường gặp

- **Không thấy vùng Hợp đồng / Chứng từ / Hồ sơ cá nhân?** – Đây là vùng hạn chế, chỉ nhóm được cấp mới thấy. Nhờ quản trị cấp quyền ở Quản trị › Nhóm quyền › Phân quyền, nhóm "Tri thức".
- **Bấm Tải file gốc báo cần quyền Xuất?** – Anh/chị được xem nhưng chưa được tải bản gốc của vùng này; nhờ quản trị cấp mức "Xem, in & xuất".
- **Xóa nhầm tài liệu?** – Kho không xóa: tài liệu chỉ chuyển Lưu trữ, tệp gốc còn nguyên. Mở tài liệu từ lịch sử hoặc nhờ chủ vùng khôi phục trạng thái.
- **Tải lên báo "Nội dung tệp không đúng định dạng"?** – Tệp bị đổi đuôi (vd ảnh đặt tên .pdf). Lưu lại đúng định dạng rồi tải lên.
- **Trợ lý có đọc được hồ sơ cá nhân không?** – Không (AI-28, D-214 f 5): Hồ sơ cá nhân và BOD trợ lý không đọc, kể cả khi người hỏi có quyền – xem trực tiếp trên màn Kho tài liệu.
