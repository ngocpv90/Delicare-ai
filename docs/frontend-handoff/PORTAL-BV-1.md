# PORTAL-BV-1 – Bài viết trang khách (D-234)

Mockup: `assets/bai-viet-trang-khach/index.html`. Mã giao diện: `src/assets/delicare/js/modules/portal-article.js` (quản trị), `src/app/delicare/article-editor.ts` (trình soạn Tiptap), `src/app/portal/pages/article*.component.ts` (trang khách), `src/app/portal/article.css` (kiểu chữ bài viết, dùng chung mọi nơi).

## API quản trị – `api/PortalArticle/*`, quyền theo `sal-portal-article`

| Action | Cách gọi | Ghi chú |
|---|---|---|
| `GetAll` | GET `searchText, categoryId, status, page, pageSize` | `liveStatus` (PUBLISHED, HIDDEN) và `workStatus` (DRAFT, PENDING, RETURNED) |
| `GetDetail` | GET `id` | `current`, `live`, `listChange`, `stamp`, `canEdit`, `canDecide`, `canHide` |
| `Insert`, `Update` | POST, PUT `[FromForm]` | `FilesJson` = `[{ fileId, displayName, mode }]`; `Stamp` lệch → 409 |
| `Submit`, `Recall` | POST | |
| `SetHidden` | POST `Id, Hidden` | Quyền duyệt |
| `DeleteDraft` | DELETE `id` | Bài đã đăng: chỉ bỏ bản sửa |
| `GetFileInfo`, `GetFilePage`, `GetImage` | GET | Đọc kèm đăng nhập, dùng cho nháp |
| `GetCategories`, `SaveCategory` | GET, POST | Lưu cần cờ Xóa |

Tải tệp: `DocumentFile/Upload` (`Resource = PortalArticle`). Duyệt: `ApprovalRequest/Decide`, loại `PORTAL_ARTICLE`.

## API trang khách – `api/RetailPortal/*`, không đăng nhập, không phụ thuộc `Retail:Enabled`

| Action | Ghi chú |
|---|---|
| `GetArticles?category=&page=&pageSize=` | Chỉ chuyên mục có bài |
| `GetArticle?slug=` | Nháp, bài ẩn, không có → 404 |
| `ArticleImage?id=` | Ảnh thuộc bản đang hiện |
| `ArticleFilePage?id=&page=` | Ảnh một trang; tệp chỉ xem có chữ mờ |
| `ArticleFile?id=` | Tệp gốc; tệp chỉ xem → 403 |
