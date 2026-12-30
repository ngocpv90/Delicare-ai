# PORTAL-BV-1 – Bài viết trang khách: soạn tự do, đính kèm tệp, duyệt rồi mới đăng

Anh giao 2026-12-30. Một phiên Claude Code, tự chạy theo D-126, **trừ** các giới hạn ở mục 9. Trạng thái: `TODO`.

**Bản gốc:** nhánh `product` mới nhất. Nhánh mới `feat/PORTAL-BV-1`, worktree mới `D:\Duan\Delicare\wt-bv`.
**Không push, không gộp, không triển khai** khi anh chưa ra lệnh riêng. Được commit trên nhánh.
**Cơ sở dữ liệu:** 3 bảng mới ở mục 4. Lệnh giao việc của anh phải có câu duyệt 3 bảng này. Không có câu đó thì chỉ làm BV1-0, rồi dừng và hỏi.

**Mục tiêu:** nhân viên tự đăng mọi loại bài (công bố sản phẩm, an toàn thực phẩm, tin tức…) lên `delicare.vn` mà không cần sửa code. Bài đầu tiên là công bố màng cuộn PET/RCPP.

Tệp giao kèm nằm ở `D:\Duan\Tai lieu nghiep vu du an\Blog\ATTP\PORTAL-BV-1\`:

| Tệp | Chép vào repo |
|---|---|
| `PORTAL_BV_1.md` (tệp này) | `docs/claude/PORTAL_BV_1.md` |
| `mockup\` (mở `index.html`) | `docs/frontend-handoff/assets/bai-viet-trang-khach/` |

## 1. Phạm vi

| Làm | Giữ nguyên |
|---|---|
| Trang khách: danh sách bài, trang bài, trình xem tệp, liên kết vào mục này | Trang chủ, thực đơn, sản phẩm, giỏ hàng, tài khoản, chính sách |
| Quản trị: tab **Bài viết** trong "Nội dung trang khách" | 5 tab đang có và cách lưu của chúng |
| Một loại yêu cầu duyệt mới | Cơ chế duyệt chung, các loại duyệt khác |
| Mở lại riêng màn "Nội dung trang khách" | **Đơn khách lẻ, Sản phẩm bán lẻ vẫn ẩn.** Không đổi `BusinessRules:Retail:Enabled` |

## 2. Quyết định (chép vào DECISIONS.md)

Số đề nghị **D-234**. Kiểm mọi nhánh trước khi ghi; đã có người dùng thì lấy số kế tiếp và sửa mọi chỗ nhắc.

### D-234 – Bài viết trang khách: soạn tự do, đính kèm có quyền xem hoặc tải, một người duyệt (anh giao 2026-12-30)

Cột "Nguồn": **Anh** = anh đã nói rõ. **Đề xuất** = chat đề xuất, anh chưa phản đối; làm theo và ghi `PROPOSED – BA/PO CONFIRM`.

| # | Nội dung | Nguồn |
|---|---|---|
| (a) Bài viết | Một vùng soạn thảo tự do có định dạng, chèn ảnh. **Không** làm ô nhập riêng theo loại bài | Anh |
| (b) Tệp đính kèm | Số tệp tùy ý. Mỗi tệp có quyền riêng: **Chỉ cho xem** hoặc **Cho xem và tải về** | Anh |
| (c) Duyệt | **Trưởng phòng Kinh doanh hoặc COO**, chỉ cần một người. Duyệt xong mới lên trang khách | Anh |
| (d) Cập nhật | Nội dung sửa được về sau | Anh |
| (e) Tự duyệt | Người gửi không tự duyệt bài của mình, theo `ApprovalBlockSelfApproval` đang bật | Đề xuất |
| (f) Sửa bài đang hiện | Bản cũ vẫn hiện tới khi bản mới được duyệt | Đề xuất |
| (g) Chuyên mục | Tự thêm, đổi tên, ẩn. Tạo sẵn: Công bố sản phẩm, An toàn thực phẩm, Tin tức | Đề xuất |
| (h) Vị trí | Mục **Tin tức và công bố**, đường dẫn `/tin-tuc`, liên kết ở thanh trên cùng và chân trang cột "Về chúng tôi" | Đề xuất |
| (i) Tệp mới thêm | Mặc định **Chỉ cho xem** | Đề xuất |
| (k) Chữ mờ | Tệp chỉ xem có chữ mờ "DELICARE · CHỈ XEM" trên từng trang | Đề xuất |
| (l) Menu | "Nội dung trang khách" chuyển sang nhóm **Danh mục & tài liệu** (`#/group/12`) | Đề xuất |
| (m) Khi Bán lẻ tạm ngừng | Mục Tin tức và công bố **vẫn mở** | Đề xuất |

## 3. Hiện trạng đã rà (kiểm lại ở BV1-0)

| Chỗ | Hiện trạng | Hệ quả |
|---|---|---|
| `PortalContentService`, `PortalContentRules` | Chữ thuần, khuôn cố định; `GetPublic` đọc mọi dòng | Không nhét bài viết vào `PortalContent` |
| `DocumentFileService.Upload` | Đã có: 20 MB, pdf / jpg / png / xlsx / docx, kiểm nội dung tệp, quyền theo chứng từ qua `CommonRegistry.FindAttachable` | **Dùng lại**, không viết đường tải tệp mới |
| `RetailPortal/ProductImage` | Mẫu trả ảnh công khai có kiểm bản ghi | Làm theo mẫu này |
| `IApprovalHandler` | Đã có cơ chế duyệt, chặn tự duyệt, từ chối kèm lý do | Thêm một handler, không viết luồng duyệt riêng |
| `Seeds.Ui6HiddenLinks` | Đang ẩn `#/group/02c`, `sal-retail-order`, `sal-retail-product`, `sal-portal-content` | Mục ẩn thì `PermissionService` **không cấp quyền** (403) |
| `portal-layout.component.ts` | Bán lẻ tạm ngừng thì thay **toàn bộ** trang | Phải chừa đường `/tin-tuc` (m) |
| `package.json` | Có `@ckeditor/ckeditor5-*`; màn quản trị viết bằng JS thuần ở `assets/delicare/js` | Xem BV1-4 |
| Thư viện máy chủ | Có `PdfPig`; chưa thấy thư viện vẽ trang PDF thành ảnh, chưa thấy bộ lọc HTML | Phải chọn thư viện, xem BV1-2, BV1-3 |

## 4. Dữ liệu: 3 bảng mới

Một migration, chạy lại được, không khóa ngoại vật lý, cú pháp SQL Server 2022, cột audit như `PortalContent`. Sinh Entity bằng CodeGen.

| Bảng | Cột chính |
|---|---|
| `PortalArticleCategory` | `Name`, `Slug`, `SortOrder`, `Status` |
| `PortalArticle` | `Slug` (không đổi sau lần đăng đầu), `PublishedVersionId`, `IsHidden` |
| `PortalArticleVersion` | `ArticleId`, `VersionNo`, `CategoryId`, `Title`, `Summary`, `BodyHtml`, `CoverFileId`, `PublishDate`, `FilesJson`, `Status`, `SubmittedAt/By`, `ApprovedAt/By`, `ReturnNote` |

- `FilesJson`: danh sách theo thứ tự `{ fileId, displayName, mode }`, `mode` = `VIEW` hoặc `DOWNLOAD`. Quyền gắn với **phiên bản**, đổi quyền cũng phải duyệt lại.
- Trạng thái phiên bản: `DRAFT` Nháp → `PENDING` Chờ duyệt → `PUBLISHED` Đang hiện, hoặc `RETURNED` Trả lại. Bản bị thay → `SUPERSEDED` Bản cũ.
- Mỗi bài có tối đa một bản đang làm (`DRAFT`, `PENDING` hoặc `RETURNED`).
- Cần thêm bảng hay cột khác thì ghi GAP PROPOSED, không tự thêm.

## 5. Việc cần làm

### BV1-0 Rà trước khi sửa
1. Đọc `CLAUDE.md`, `CHAT_CONTEXT.md` mục 2 và các file ở mục 3. Chỗ nào khác mô tả thì ghi vào `docs/claude/PORTAL_BV_1_DOI_CHIEU.md`.
2. Chụp màn "Nội dung trang khách" (bật tạm trên bản sao dữ liệu) và các trang khách, cỡ 1440 và 390.
3. Lập bảng phần tử của 8 màn mockup để đối chiếu ở mục 7.

### BV1-1 Quyền và menu
1. Bỏ **riêng** `#/sal-portal-content` khỏi `Ui6HiddenLinks`, chuyển sang `#/group/12`. Ba mục Bán lẻ còn lại giữ ẩn. Sinh lại seed, `CHECK_menu_permission` = 0.
2. Bài viết dùng **mã quyền riêng** `sal-portal-article`. Lý do: cấp quyền Sửa `sal-portal-content` cho nhân viên thì họ sửa được cả chính sách và thông tin công ty mà không qua duyệt.

| Vai | Bài viết | 5 tab cũ |
|---|---|---|
| NV Kinh doanh `SAL-SALES` | Xem, Thêm, Sửa, Gửi duyệt | Không thấy |
| Trưởng phòng Kinh doanh `SAL-HEAD` | Như trên, thêm Duyệt, Ẩn / Hiện, quản lý chuyên mục | Giữ quyền cũ |
| `COO` | Xem, Duyệt, Ẩn / Hiện | Giữ quyền cũ |
| `CEO` | Xem | Giữ quyền cũ |

3. Người chỉ có quyền Bài viết mở màn thì chỉ thấy tab Bài viết. Máy chủ chặn từng API theo đúng mã quyền, không chỉ ẩn nút.

### BV1-2 Máy chủ: bài viết và duyệt
1. API quản trị theo khung cũ `api/<Controller>/<Action>`, `Result<T>`: danh sách (tìm, lọc chuyên mục, trạng thái, phân trang), chi tiết, lưu nháp, gửi duyệt, rút lại, ẩn / hiện, xóa nháp chưa từng đăng, chuyên mục.
2. **Lọc HTML ở máy chủ mỗi lần lưu**, bằng thư viện có danh sách cho phép (đề nghị `HtmlSanitizer`, kiểm giấy phép trước). Không tự viết bằng biểu thức chính quy.

| Cho phép | Cấm |
|---|---|
| `p h2 h3 strong em u ul ol li blockquote a img table thead tbody tr th td br figure figcaption` | `script style iframe form object svg`, mọi thuộc tính `on*`, `style` |
| Căn lề bằng lớp có tên cố định (`al-left`, `al-center`, `al-right`) | `javascript:`, `data:` |
| `a`: `http`, `https`, `mailto`, `tel`; tự thêm `rel="noopener"` | `img` trỏ ra ngoài; chỉ nhận ảnh đã tải lên hệ thống |

3. Thêm `PortalArticleApprovalHandler`, một cấp, người duyệt là vai có quyền Duyệt. Kiểm **cả** `SAL-HEAD` và `COO` đều nhận yêu cầu, một người duyệt là xong, người kia thấy đã xử lý.
4. Duyệt, trong một giao dịch: bản mới `PUBLISHED`, bản cũ `SUPERSEDED`, cập nhật `PublishedVersionId`. Trả lại bắt buộc có lý do, báo cho người gửi.
5. `PENDING` thì khóa sửa; muốn sửa phải Rút lại. Hai người cùng sửa một nháp: người lưu sau nhận báo "Bài vừa được người khác sửa", không ghi đè.
6. `PublishDate` là ngày **hiển thị**. Duyệt xong là lên trang ngay, đợt này không hẹn giờ. Không cho chọn ngày tương lai quá 1 ngày.
7. Gửi duyệt phải có tiêu đề, chuyên mục, nội dung. Tóm tắt, ảnh đại diện, tệp không bắt buộc.

### BV1-3 Máy chủ: tệp và ảnh
1. Đăng ký bài viết vào `CommonRegistry` để dùng `DocumentFile/Upload`. Lưu ý: hàm này trả lại tệp cũ khi trùng nội dung, nên **không xóa tệp** khi gỡ khỏi một phiên bản mà phiên bản khác còn dùng.
2. API công khai chỉ trả dữ liệu của phiên bản **đang hiện** và bài không ẩn. Nháp, chờ duyệt, bản cũ, bài ẩn → 404, kể cả khi biết mã tệp.

| Quyền | Trang ảnh để xem | Tệp gốc |
|---|---|---|
| Cho xem và tải về | Có, không chữ mờ | Có |
| Chỉ cho xem | Có, **chữ mờ vẽ thẳng vào ảnh** | **403**, không trả đường dẫn hay tên tệp gốc trong API |

3. Tệp PDF: máy chủ chuyển từng trang thành ảnh. Chọn thư viện chạy được trong container Linux đang dùng, giấy phép cho dùng thương mại (đề nghị xét `PDFtoImage`). Ghi thư viện, giấy phép vào PROGRESS. Không dùng bản AGPL.
4. Ảnh jpg, png: xem trực tiếp; chỉ cho xem thì vẽ chữ mờ.
5. **Word, Excel:** đợt này chỉ nhận quyền "Cho xem và tải về", trang khách chỉ hiện nút Tải về. Chọn "Chỉ cho xem" thì báo: "Tệp Word, Excel chưa xem được trên trang. Hãy tải lên bản PDF." Không cài LibreOffice.
6. Tạo ảnh trang trước khi cho gửi duyệt, giữ trong bộ đệm nằm trong volume tài liệu. PDF hỏng hoặc có mật khẩu: báo rõ tên tệp, không cho gửi duyệt. Có giới hạn số trang bằng cấu hình, mặc định 50.
7. Trên màn soạn ghi một câu cạnh lựa chọn: "Chỉ cho xem không chặn được chụp màn hình."

### BV1-4 Màn quản trị
Theo mockup 5, 6, 7.
1. **Danh sách:** tab Bài viết, tìm, lọc, Viết bài mới, Quản lý chuyên mục, Ẩn / Hiện, Xem trang khách. Bài đang hiện mà có bản sửa thì hiện cả hai nhãn.
2. **Viết bài:** đoạn văn, tiêu đề lớn, tiêu đề nhỏ, trích dẫn, đậm, nghiêng, gạch chân, hai loại danh sách, căn trái / giữa / phải, liên kết, bảng (thêm, bớt hàng cột), ảnh, hoàn tác, làm lại.
3. Trình soạn thảo: ưu tiên CKEditor đã có trong `package.json`, nếu giấy phép cho dùng thương mại và nhúng được vào khung JS hiện tại. Không được thì nêu 3 cách, chọn một, ghi lý do. **Không dùng `document.execCommand`** như mockup. Không nạp thư viện từ CDN.
4. Dán từ Word: giữ tiêu đề, đậm, nghiêng, danh sách, bảng; bỏ phông, màu, cỡ chữ.
5. Tệp: thêm nhiều tệp một lần, đổi tên hiển thị, đổi thứ tự, xóa, chọn quyền. Có tiến độ tải lên và lỗi của từng tệp.
6. Lưu nháp tay và tự lưu khi ngừng gõ. Rời trang khi chưa lưu thì hỏi. Lưu lỗi không được mất nội dung đang gõ.
7. **Xem trước** dùng đúng kiểu hiển thị của trang khách, có cỡ điện thoại.
8. **Duyệt:** mở được từ Phê duyệt và từ danh sách bài. Người duyệt thấy đúng bài khách sẽ thấy, kèm quyền của từng tệp. Bài sửa lại thì nêu phần nào đổi: tiêu đề, nội dung, tệp, quyền tệp.

### BV1-5 Trang khách
Theo mockup 1, 2, 3, 4, 8.
1. `/tin-tuc`: danh sách mới nhất trước, lọc theo chuyên mục (chuyên mục trống thì không hiện), phân trang. `/tin-tuc/:slug`: trang bài.
2. Liên kết "Tin tức và công bố" ở thanh trên cùng, menu điện thoại, chân trang. Trang "Cam kết an toàn thực phẩm" có liên kết tới chuyên mục Công bố sản phẩm.
3. Vẫn mở khi Bán lẻ tạm ngừng; lúc đó trang "Tạm ngừng nhận đơn" có thêm liên kết tới mục này.
4. Hiển thị qua bộ lọc của Angular, **không** gọi `bypassSecurityTrustHtml`. Bảng rộng cuộn trong khung, ảnh không tràn, có chữ thay thế.
5. Trình xem tệp: chuyển trang, phóng to, thu nhỏ, bàn phím, dùng được trên điện thoại. Tệp cho tải có thêm nút Tải về.
6. Tiêu đề tab trình duyệt theo tên bài. Bài không có hoặc bị ẩn thì hiện trang "Không tìm thấy bài", có đường về danh sách.
7. API lỗi thì báo lỗi, **không** hiện bài mẫu.

### BV1-6 Bài đầu tiên
Nguồn ở `D:\Duan\Tai lieu nghiep vu du an\Blog\ATTP` (chỉ đọc):

| Tệp | Dùng làm | Quyền |
|---|---|---|
| `7. Bài đăng … - da sua.docx` | Nội dung bài, bỏ đoạn "(Đính kèm file PDF: …)" | |
| `4. Bản tự công bố sp.pdf` | "Bản tự công bố sản phẩm số 01/DELICARE/2026" | Cho xem và tải về |
| `Phieu thu nghiem Mang cuon PET.RCPP.pdf` | "Phiếu kết quả thử nghiệm", đủ 2 trang | Chỉ cho xem |
| `Nhãn phụ va hinh anh.pdf` | "Nhãn phụ và hình ảnh sản phẩm" | Cho xem và tải về |

1. Tạo **qua giao diện** trên bản sao dữ liệu dev, bằng vai NV Kinh doanh, rồi duyệt bằng COO. Đây là lần kiểm thật.
2. **Không** nhúng bài này vào seed hay migration, không đưa PDF vào git. Trên máy chủ thật, nhân viên tự tạo sau khi triển khai.
3. Viết HDSD ngắn có ảnh: viết bài, thêm tệp, chọn quyền, gửi duyệt, sửa bài đang hiện.
4. Ghi vào PROGRESS mục "Chờ anh": bản tự công bố đã ký ghi địa chỉ nhà sản xuất "South of Longdu Industrial Park", bài và nhãn phụ ghi "No. 68 Jiangiao Road". Việc này **không chặn** phần làm tính năng.

## 6. Trường hợp bắt buộc đúng

| # | Tình huống | Kết quả |
|---|---|---|
| 1 | NV Kinh doanh gửi, Trưởng phòng duyệt | Lên trang ngay; COO thấy đã xử lý |
| 2 | NV Kinh doanh gửi, COO duyệt | Lên trang ngay |
| 3 | Trưởng phòng tự viết, tự duyệt | Bị chặn ở máy chủ; COO duyệt được |
| 4 | Sửa bài đang hiện, chưa duyệt | Khách vẫn thấy bản cũ, cả nội dung lẫn tệp |
| 5 | Bản sửa bị trả lại | Bản cũ vẫn hiện, người soạn thấy lý do |
| 6 | Gọi thẳng API tải tệp "Chỉ cho xem" | 403 |
| 7 | Đổi tệp từ cho tải sang chỉ xem, đã duyệt | Đường dẫn tải cũ trả 403, không còn bộ đệm công khai |
| 8 | Gọi API công khai của nháp, bài ẩn, bản cũ | 404 |
| 9 | Dán `<script>`, `onerror`, `javascript:` vào nội dung, gọi thẳng API | Bị lọc trước khi lưu |
| 10 | NV Kinh doanh gọi API sửa chính sách | 403 |
| 11 | `Retail:Enabled = false` | `/tin-tuc` vẫn mở, đặt hàng vẫn bị chặn |
| 12 | Tệp trùng nội dung ở hai bài, gỡ khỏi một bài | Bài còn lại vẫn mở được tệp |
| 13 | Bài chỉ có chữ; bài có ảnh và bảng, không tệp; bài 10 tệp | Đều hiện đúng |

## 7. Cách kiểm

1. Bảng phần tử: phần tử · ảnh mockup · ảnh màn thật · Đạt / Không đạt. Tự mở từng ảnh. Cỡ 1440, 1366, 820, 390, 320.
2. Test tự động cho cả 13 trường hợp ở mục 6.
3. Làm thật qua giao diện bằng tài khoản `uat.*` đúng vai, không dùng admin.
4. Chuyển PDF thành ảnh phải chạy trong **container Linux**, không chỉ trên Windows. Kiểm chữ tiếng Việt có dấu.
5. Phần cũ không hỏng: 5 tab nội dung, trang chính sách, đặt hàng, tra cứu đơn, trang tạm ngừng.
6. Xanh trên cùng một commit: `dotnet test`, `ng build`, full-flow, `responsive-audit`, `net-audit`, cú pháp JS, SQL Server 2022. Chưa chạy được mục nào thì ghi "Chưa chạy".

## 8. Bàn giao

- Ảnh màn thật cạnh mockup: `D:\Duan\Delicare\PORTAL-BV-1-anh`.
- Cập nhật DECISIONS, ROADMAP, PROGRESS, CONFIG_KEYS, BUSINESS_RULES, BUSINESS_FLOW_MAP, MENU5_MATRIX, HDSD. Nhân tiện sửa BUSINESS_FLOW_MAP mục 8: trang khách lẻ đã bật lại từ 19/12 (RETAIL-ON-1), menu quản trị vẫn ẩn.
- Báo cáo cuối: từng mục BV1-0 → BV1-6 Đạt / Không đạt / Chưa chạy, commit, thư viện đã thêm, việc chờ anh. Còn mục chưa đạt thì ghi `PARTIAL`.

## 9. Giới hạn

- Mockup lệch bảng quyết định thì theo bảng. Không tự bỏ phần tử của mockup. Tên người, ngày và dòng "Ví dụ" trong mockup là minh họa.
- Phát sinh vấn đề: nêu 3 cách, chọn cách tốt nhất, ghi "Quyết định tự chọn".
- Không thao tác trên dữ liệu product, không xóa dữ liệu, không đọc hay ghi khóa, mật khẩu, `.env`. Không đụng worktree của phiên khác.
- **Không sửa** hai lỗi có sẵn dưới đây trong task này; chỉ ghi GAP để anh quyết:
  - Đơn khách lẻ đang nhận trên web nhưng màn xử lý bị ẩn nên chỉ admin thấy.
  - Đăng ký tài khoản khách lẻ không xác thực số điện thoại, mà "Đơn của tôi" lại liệt kê số đơn cũ cùng số điện thoại, nên có thể lộ địa chỉ.
