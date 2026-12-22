# DECISIONS – Quyết định đã chốt, câu hỏi chờ anh, GAP mới

## A. Đã chốt (PO đồng ý)
| Mã | Quyết định | Ngày |
|---|---|---|
| D-30 | **KHUNG CHUẨN = CODE CŨ.** Mọi API viết theo mẫu code cũ (`api/[controller]/<Action>`, Controller → Service → UnitOfWork / Dapper SP, `Result<T>` / `Results<T>`, `[FromForm]`, try/catch + Serilog; mẫu `WarehouseController` / `WarehouseService`). **Không sinh thêm API `/api/v1`.** Code cũ đã có người dùng, nhóm quyền, ma trận quyền, menu, đăng nhập → rà soát và bổ sung trên cái đã có. Nghiệp vụ đã làm theo v1 (T45B.1–.4) chuyển về khung cũ rồi đưa lớp v1 vào `_obsolete/` (T45R). Spec API chỉ còn là yêu cầu nghiệp vụ. **Thay thế một phần D-20** (spec không còn là chuẩn URL / định dạng) và **làm D-28 hết hiệu lực**. AutoMapper là một phần khung cũ → giữ (D-27 chỉ còn câu hỏi license / lỗ hổng). | 2026-11-15 (anh chốt) |
| D-31 | **Phân quyền, vai trò, người dùng giữ đúng cơ chế cũ:** `User` → `UserClaim` → `UserGroup` → `UserRole` × `ObjectMenu` (cờ Allow*), `IsAdmin` có mọi quyền; quản lý chỉ qua `User` / `UserGroup` / `UserRole` / `ObjectMenu` controller + service cũ; đăng nhập qua `LoginService`. Không bảng / cột / cấu hình quyền mới. Kiểm tra quyền phía server (PermissionFilter) giữ vì đọc đúng các bảng này. **Quyền duyệt** = mục ObjectMenu "Duyệt …" + UserRole (thay `Permissions:ApproverGroups` trong appsettings – PROPOSED, anh duyệt khi UAT-1). | 2026-11-15 (anh chốt) |
| D-32 | **Bộ sinh mã chuẩn = `tools/AppDelicare.CodeGen`** (sinh đúng mẫu code cũ, chạy dòng lệnh). Bộ T4 cũ chỉ tham khảo. Thư mục `ClinicManagement.Generator` đổi tên thành `AppDelicare.Generator` (T45R.6); anh chạy thử T4 trong Visual Studio trước khi merge. | 2026-11-15 (anh đồng ý) |
| D-34 | **Ưu tiên LÁT PILOT** (ROADMAP mục ★★): chạy thử sớm một luồng Đơn hàng → Giao, bản tối thiểu mỗi bước; giữ mọi kiểm soát ATTP. Để sau Pilot (`DEFERRED(PILOT)`): job tự động, KPI / dashboard, báo cáo NCR, checklist ATTP theo ca / 5S, hộp-khay / vệ sinh, nhân sự (chấm công, nghỉ, đổi ca), duyệt nhiều cấp / kiểm kê > 2%, công đoạn theo tổ, mẫu in khác, bot / gateway / Obsidian, production. **Làm trong Pilot:** D-29 băm mật khẩu (T48.0), T45R.6 đổi tên Generator. | 2026-11-16 (anh chốt) |
| D-35 | **Frontend cho màn hình Pilot làm ngay**, bắt đầu từ các màn hình đã có API (P0–P2), sau đó mỗi bước backend Pilot xong thì làm màn hình tương ứng. Theo **khung Angular cũ** trong `app-delicare-client` (CLAUDE.md 4.4). **Phạm vi chạy thử: 1–2 khách, 1 bếp, ca trưa.** Thay thế một phần D-20. Theo dõi tiến độ API trong `docs/reference/DELICARE_API_Catalog.xlsx` (cột J, L–N), Claude Code cập nhật sau mỗi task. | 2026-11-16 (anh chốt) |
| D-36 | **Giao diện frontend:** giữ khung code Angular cũ, thay giao diện theo mockup (màu `#91AF42` / `#F07825`, font Be Vietnam Pro, sidebar nhóm theo phân hệ, đầu trang chung, nhãn trạng thái, ngăn kéo chi tiết cho màn cần xem sâu). **Cỡ chữ giữ như bản cũ** (14px thường, 13px bảng, dòng ≥ 44px, nút ≥ 36px) để dùng được trên máy tính bảng. Không đưa phần chỉ-để-trình-diễn của mockup vào app. Chi tiết CLAUDE.md 4.4. | 2026-11-16 (anh chốt) |
| D-37 | **Tắt 26 mục menu của app cũ** (phòng khám) trên ObjectMenu: `IsActive = 0`, không xóa. Thực hiện ở T45R.8. | 2026-11-16 (anh chốt) |
| D-38 | **Tạo người dùng 1 bước, đúng 1 tài khoản**: màn `adm-user` có một form Hồ sơ + Tài khoản → `Person/Insert` (giữ cơ chế cũ Person tự sinh User), nhận thêm Tên đăng nhập + Nhóm quyền trong cùng transaction. `User/Insert` chỉ cho hồ sơ chưa có tài khoản (1 Person ↔ tối đa 1 User). Hồ sơ nhân viên (`Employee`) chỉ dùng để điền sẵn form; liên kết Employee ↔ User chưa có cột → GAP-ADM-03. | 2026-11-16 (anh giao em đề xuất) |
| D-39 | **Mật khẩu tạm**: reset và tạo tài khoản sinh mật khẩu tạm 12 ký tự ngẫu nhiên, trả **một lần** cho admin (`User/ResetPassword` → `Result<string>`), hạn 24 giờ, đánh dấu ngay trong chuỗi hash (`PBKDF2T$…`, không thêm cột); đăng nhập bằng mật khẩu tạm bắt buộc đổi mật khẩu trước khi dùng chức năng khác. Thực hiện GAP-ADM-02. | 2026-11-16 (anh giao em đề xuất) |
| D-40 | **Làm hết backend Pilot trước, frontend sau.** Tạm dừng FE-3 (commit phần đã có), làm tuần tự backend T45R.8 (phần backend) → T11 → T12 → T13 + T46B.1 → T16 → T14 → T15 → T17 → T19 → T50R1, kiểm bằng `.http`. Xong toàn bộ API Pilot mới làm tiếp FE (FE-3 còn lại → FE-P8). Bổ sung D-35 (thứ tự, không đổi phạm vi). | 2026-11-16 (anh chốt) |
| D-13 | Các entity không có bảng trong 124 bảng (Area, Region, Branch, Department, Leads, Opportunity, Products, AppConfig, Employees): **chuyển `_obsolete`**, không cần xét Angular (D-20). | 2026-11-14 |
| D-01 | Lược đồ chuẩn là **124 bảng `dbo`** trong `20261113_structure_db_appdelicare.sql`. Lược đồ 42 bảng `dm/vh/ht/bc` (F1) chỉ dùng làm nguồn đọc khi chuyển dữ liệu. | 2026-11-14 |
| D-02 | Đơn vị tính: dùng `UnitId` → `UnitMeasure`. | 2026-11-13 |
| D-03 | `ObjectMenu` = menu chức năng hệ thống (P0 – phân quyền). Vai trò = `UserGroup`. `OrganizationUnit` = chi nhánh / phòng ban. | 2026-11-13 |
| D-04 | Bỏ qua nghiệp vụ các bảng bệnh viện (Patient…) nhưng **không xóa** bảng. | 2026-11-13 |
| D-07 | Cặp cột trùng: dùng cột mới (DEPRECATED_COLUMNS.md). Mã đề xuất viết PascalCase, giữ nguyên chữ hoa/thường của nguồn. Pha P0–P8 theo mockup. | 2026-11-13 |
| D-08 | Danh mục trạng thái theo STATUS_CATALOG.md (đề xuất được duyệt; vẫn mang nhãn PROPOSED cho tới khi BA chốt). | 2026-11-13 |
| D-21 | **Điểm bán (bộ phận 1.5, bước 8) hiện là mô hình (a)**: điểm phát suất / căng tin tại khách hàng, phục vụ suất theo hợp đồng → dùng `CustomerDeliveryLocation`, POD, `OrderReconciliation` (suất thực tế), phản ánh. Không thêm bảng, làm trong R1. **Bán lẻ (b)** có thể mở sau → GAP-POS-01, R2. | 2026-11-14 (anh chốt) |
| D-22 | Ghi GAP, làm ở **Release 2**: bảo trì thiết bị (GAP-MNT-01), CRM / marketing – lead, cơ hội (GAP-CRM-01), sổ NCR/CAPA riêng (GAP-QA-01). R1 chỉ có báo cáo NCR tổng hợp từ bảng sẵn có. | 2026-11-14 (anh chốt) |
| D-23 | **Kế toán, công nợ, thanh toán, lương, BHXH đang theo dõi trên MISA** → không xây trong hệ thống. R1 không làm. R2 có thể làm xuất dữ liệu sang MISA (doanh thu theo hợp đồng / đơn, giá vốn NVL xuất kho, chấm công) – GAP-ACC-01. | 2026-11-14 (anh chốt) |
| D-24 | Xuất kho: **FEFO** cho nguyên liệu có hạn dùng, **FIFO** cho hàng không quản lý hạn – theo cột `InventoryPolicie.UseFefo` của từng nguyên liệu / kho. Mặc định FEFO. | 2026-11-14 (em đề xuất theo sơ đồ vận hành ghi FIFO) |
| D-25 | Cơ cấu tổ chức, nhóm quyền, ma trận quyền seed theo `docs/claude/ORG_STRUCTURE.md` (sơ đồ tổ chức thật). Ma trận quyền là PROPOSED, anh duyệt khi UAT-1. | 2026-11-15 |
| D-20 | (**Đã sửa bởi D-35**: thêm frontend màn hình Pilot) **Phạm vi hiện tại CHỈ BACKEND (.NET + SQL), đủ nghiệp vụ theo `DELICARE_API_Specification.md` – API viết theo khung code cũ (D-30).** Không đọc / rà soát / sửa / build `app-delicare-client/` (Angular chưa đủ màn hình như mockup). Không cần tương thích với Angular hiện tại. Xong backend anh sẽ giao làm frontend. | 2026-11-14 (anh chốt) |
| D-16 | **App Apps Script + Google Sheets là bản DEMO, chưa triển khai thực tế.** Không có dữ liệu hay người dùng thật. Release 1 (backend .NET, sau đó frontend) là hệ thống vận hành đầu tiên: không chạy song song, không đồng bộ, không cắt chuyển; dữ liệu danh mục thật nhập mới qua T49. Bản demo chỉ là tài liệu tham khảo nghiệp vụ. | 2026-11-14 (anh chốt) |
| D-17 | **Ưu tiên Release 1:** lõi .NET đủ API theo mockup / spec trước, rồi frontend; agent / gateway / Obsidian / chuyển dữ liệu toàn bộ để Release 2. | 2026-11-14 (anh chốt) |
| D-14 | **Đã rõ, không cần chạy script nâng cấp:** T00 kiểm tra (chỉ đọc) DB dev `AppDelicare` trên `(localdb)MSSQLLocalDB` có đủ **124 bảng `dbo`**; tên bảng, cột, kiểu, NULL khớp 100% DDL 20261113 (chỉ khác `sysname` ≡ `nvarchar(128)`). Thêm bảng hệ thống `sysdiagrams`. Không có FK vật lý. | 2026-11-14 (kết quả T00) |
| D-28 | ~~(T03) Lỗi của route `/api/v1` cũng trả **envelope** `{success:false, data:null, message, errors:[{code, field, message}], traceId}` kèm mã HTTP thật (không dùng ProblemDetails).~~ **Hết hiệu lực theo D-30** – lỗi trả theo kiểu cũ `Result<T>` (`ResponseCode`, `ResponseMessage`) / `BadRequest` / 500 `ConstantHelper.Message.InternalServer`. | 2026-11-14 → 2026-11-15 |
| D-09 | Kiến trúc 4 lớp: nâng cấp dần solution hiện có (không viết lại); sổ chỉ ghi thêm; hạn chót do job lõi chạy, agent chỉ thông báo / xin xác nhận; ToolGateway là service riêng, mỗi agent một tài khoản dịch vụ. | 2026-11-14 – **giả định đã đồng ý khi anh yêu cầu giao việc cho Claude Code; anh sửa tại đây nếu khác** |
| D-10 | Quy tắc nghiệp vụ theo bản demo Apps Script (BUSINESS_RULES.md) khi mâu thuẫn với mockup / BRD: nhiệt độ lõi 70°C, giao 60°C, ca TRUA / TOI / DEM_23H / SANG_6H, kết quả QC DAT / DAT_MOT_PHAN / KHONG_DAT, KPI 95 / 55 / 3%. | 2026-11-14 – giả định như D-09 |
| D-33 | **Frontend = giao diện mockup đã duyệt (`docs/mockup/`) chạy trong Angular**, không viết lại từng màn hình. Engine mockup chép sang `app-delicare-client/src/assets/delicare/`; `store.js` đọc / ghi API cũ cho mọi bảng có controller (`GetAllData`, `GetAll` phân trang cho nhật ký, `Insert` / `Update` / `Delete`; `UserRole` qua `GetMatrix` + `Update ListPermission`), bảng chưa có API đọc (`DocumentFile`, 2 bảng `_Legacy_`) giữ dữ liệu DEMO; màn hình GAP giữ HTML tĩnh. Nhãn góc trên cho biết nguồn dữ liệu (API / API + DEMO / DEMO / tĩnh). Hướng dẫn → có nút chuyển sang dữ liệu DEMO để trình diễn. Trang đăng nhập theo nhận diện mockup. Route `/#/quan-tri/<screen-id>`; `MainModule` cũ (W3CRM) không còn gắn route (code giữ nguyên). **Thay phần "chỉ backend" của D-20.** | 2026-11-16 (anh giao) |

### Anh chốt 2026-11-16 (T14.1 MRP + trả lời T45R.8)
Ghi ngắn, không lặp dòng GAP (dòng GAP-ADM-04 / 05 có thể nằm ở nhánh khác – khi gộp nhánh thì đánh dấu dòng đó theo các ý dưới).
1. **MRP – kế hoạch nháp `KH-` theo ngày** (không theo ca) → GAP-MRP-01 đã chốt.
2. **MRP – thực đơn nhiều lựa chọn:** chia đều suất cho các lựa chọn, rồi cộng dự phòng `BusinessRules:MrpOptionBufferPct` (mặc định 15%, cấu hình được, chỉ áp dụng khi ≥ 2 lựa chọn) → GAP-MRP-03 đã chốt. Dài hạn: suất theo từng lựa chọn (khách đặt trước / tỉ lệ 4 tuần) cần cột mới → GAP-MRP-07 (Release 2).
3. **MRP – hao hụt** giữ số lượng × (1 + hao hụt %) theo BUSINESS_RULES §3 (GAP-MRP-05).
4. **MRP – chỉ đơn Locked** được tính; đơn Confirmed chỉ cảnh báo (GAP-MRP-05).
5. **MRP – đề nghị mua đã Chờ duyệt / Duyệt / Lập PO:** tính lại vẫn chặn; thêm `POST MaterialRequirement/CalculateTopUp` lập đề nghị mua **bổ sung** Nháp `PH-` mới cho phần thiếu thêm, thừa chỉ cảnh báo (GAP-MRP-06, chi tiết GAP-MRP-08).
6. **T45R.8 – người dùng:** (a) GAP-ADM-05: không gửi `IsActive` khi thêm / sửa → mặc định **không hoạt động** như code cũ – đã chốt; (b) `ChangePassword` giữ hành vi cũ (đổi cho Id bất kỳ nếu đúng mật khẩu cũ) – đã chốt.
7. **T14.1 – 3 điểm PROPOSED đã chốt:** (a) món có trong **mọi** lựa chọn (cơm / canh chung) không cộng dự phòng, trần = số suất dòng đơn (GAP-MRP-03); (b) "đã đề nghị" của tính bổ sung **trừ phần đã nhận đạt** (phiếu nhập Đã ghi sổ), đề nghị Hủy / Từ chối không tính (GAP-MRP-08); (c) kế hoạch có đề nghị bổ sung còn hiệu lực → Calculate chặn (GAP-MRP-08). Cảnh báo "thừa" do làm tròn MOQ vẫn PROPOSED.

### Anh chốt 2026-11-16 (T15 mua hàng → T15.1)
1. **PO bắt buộc duyệt**, ngưỡng cấu hình được: `PurchaseOrderAutoApproveMaxAmount` (mặc định 0 = mọi PO phải duyệt) – GAP-PUR-03.
2. **PO ≥ 50 triệu do Giám đốc duyệt** (`BusinessRules:PurchaseOrderDirectorApprovalAmount` = 50 000 000, cấu hình được; so sánh **≥**): vẫn 1 cấp, nhưng quyền = mục menu **`#/wf-inbox?type=scm-po-director`** "Duyệt – Đơn mua hàng (Giám đốc)" (seed: chỉ nhóm CEO); dưới ngưỡng = `#/wf-inbox?type=scm-po` như T15. PO lớn không bao giờ tự duyệt – D-11, GAP-PUR-03.
3. **Nhận hàng được khi PO Đã duyệt** (chưa bấm "Đã gửi NCC"); PO bị từ chối về Nháp – GAP-PUR-02.
4. **Hàng không đạt không nhập kho**: lô KHONG_DAT tạm giữ (OnHold, không tồn) + sự cố NCC – GAP-PUR-08.
5. **Nhiệt độ nhận 3 vùng** (`BusinessRules:ReceivingTemp`, thay `ReceivingTempMaxC`): CHILLED ≤ 5 °C nhận / ≤ 8 °C nhận có điều kiện / > 8 °C loại; FROZEN ≤ −18 °C nhận / ≤ −15 °C có điều kiện (kèm xác nhận "không có dấu hiệu rã đông") / > −15 °C loại; DRY / AMBIENT không kiểm. Có điều kiện → bắt buộc lý do, lô "ưu tiên dùng trước" (GAP-PUR-10), sự cố NCC. Vùng loại → chỉ KHONG_DAT, có lý do cũng không nhận. Hàng mát / đông lạnh chưa đo nhiệt độ → không kết luận đạt được – GAP-PUR-08.
6. **Nhận vượt tối đa 10%** mỗi dòng PO, cấu hình `GoodsReceiptOverReceivePct` – GAP-PUR-04.
7. **VAT phương án A**: chỉ tính khi in Đơn đặt hàng / xem chi tiết PO theo `BusinessRules:PurchaseVat` (mặc định 8%, theo mã nhóm nguyên liệu), **không lưu DB**; cột VAT thật → GAP-PUR-09 (R2).

### Anh chốt 2026-11-16 (gộp nhánh, lưu mẫu trước khi giao)
| ID | Quyết định | Ngày |
|---|---|---|
| D-41 | **Gộp toàn bộ nhánh Pilot** vào `release/pilot` (task T-MERGE trong ROADMAP) ngay sau T19, trước T50R1; chỉ phiên `wt-T17` làm tiếp, `wt-T11` và `wt-T45R8` dừng; không push / không gộp `main` khi anh chưa duyệt. | 2026-11-16 (anh chốt) |
| D-42 | **Lưu mẫu thức ăn (SAMPLE_RETAINED) bắt buộc TRƯỚC KHI GIAO, không phải trước khi mẻ đạt QC.** Code: `BusinessRules:ProductionRequireSampleBeforeRelease` mặc định `false` (mẻ đạt QC khi chưa lưu mẫu chỉ **cảnh báo**); `ProductionBatch/RecordSampleRetained` ghi được cả khi mẻ Đã đóng gói; `DeliveryRoute/Dispatch` **chặn xuất chuyến** khi có mẻ (không bị loại) của ngày / ca phục vụ chuyến chưa lưu mẫu, thông báo liệt kê số `ME-…` (`BusinessRules:DeliveryRequireSampleRetained` = true). Thay phần "lưu mẫu trước khi đạt QC" của GAP-PRD-08. | 2026-11-16 (anh chốt) |

### Anh chốt 2026-11-16 (T17)
Trả lời 6 câu hỏi cuối T17 (PROGRESS T17) – code ở T17.1.
1. **Pilot chạy cả 4 ca / ngày** (`SANG_6H` / `TRUA` / `TOI` / `DEM_23H`). Kế hoạch MRP **vẫn 1 `KH-` / ngày** (GAP-MRP-01). `ProductionPlan/Release` **tách theo ca của đơn Đã chốt** (`OrderLine.ShiftId`): mỗi ca có nhu cầu → lệnh SX `PH-` theo món + mẻ `ME-yyMMdd-<mã ca>-NN` với **lịch ngược riêng** (giờ xuất bếp của ca = giờ giao sớm nhất của điểm giao thuộc ca − 60′, không có → `Shift.StartTime` − 60′). `ShiftId` trong yêu cầu = chỉ phát hành ca đó (các ca khác phát hành sau). `ProductionDefaultShiftCode` chỉ còn là ca cho dòng đơn chưa gán ca. Giao: kiểm mẻ theo ngày + ca của đơn trên chuyến (như T19) → GAP-PRD-01.
2. **Quy tắc lịch giữ như đã cài:** xuất bếp = giờ giao sớm nhất − 60′, chia suất / đóng gói 30′, các món nấu song song → GAP-PRD-07.
3. **Chia mẻ đều:** N = ⌈phần ÷ năng lực mẻ⌉, số phần các mẻ chênh nhau tối đa 1 (250 / 100 → 84, 83, 83) → GAP-PRD-07.
4. **Lưu mẫu trước khi giao** – đã cài (D-42); thêm: mẻ Đã đóng gói chưa lưu mẫu có `recordSampleRetained` trong `allowedActions`.
5. **Duyệt kế hoạch 1 cấp trực tiếp** (`ProductionPlan/Approve`, quyền Duyệt mục "Duyệt – Kế hoạch sản xuất", không qua ApprovalRequest) → GAP-PRD-06. **Phát hành chuyển đơn Đã chốt → Đang sản xuất; lệnh SX dùng mã `PH-`** – đã chốt.
6. Nhiệt độ lõi 70 °C giữ nguyên (GAP-PRD-05 vẫn như cũ).

PROPOSED (T17.1, chờ anh xác nhận): (a) số phần món theo ca = dòng kế hoạch (đã duyệt) chia theo tỉ lệ suất của món trong từng ca, tính như MRP (dòng đơn × thực đơn, chia đều lựa chọn + dự phòng 15%) trên đơn Đã chốt / Đang SX; món không có trong đơn (dòng thêm tay) → ca mặc định; (b) trạng thái: kế hoạch giữ **Đã duyệt** tới khi mọi ca có nhu cầu đã phát hành, rồi **Đã phát hành**; "ca đã phát hành" = có lệnh SX của kế hoạch gắn ca đó (không thêm cột); dòng kế hoạch Released khi mọi ca của món đã phát hành, gắn `ShiftId` chỉ khi món thuộc đúng 1 ca; (c) giờ xuất bếp nhập tay chỉ dùng khi phát hành 1 ca; (d) đơn có dòng ở ≥ 2 ca: điểm giao chỉ có 1 khung giờ → khung giờ đó không dùng cho ca nào (về giờ bắt đầu ca); (e) chuyến giao có đơn chưa gán ca → kiểm mẻ của ca mặc định; (f) mã ca có ký tự đặc biệt bị bỏ khi sinh mã mẻ (`SANG_6H` → `ME-yyMMdd-SANG6H-NN`, quy tắc T11).

### Anh chốt 2026-11-16 (đợt BE-2)
| ID | Quyết định | Ngày |
|---|---|---|
| D-43 | **Đợt BE-2: hoàn thiện toàn bộ API backend còn thiếu**, trừ tích hợp bot, dashboard / KPI, báo cáo (để sau). Thứ tự BE2.1 → BE2.9 trong ROADMAP. Claude Code chưa làm FE trong đợt này (D-40 kéo dài); bạn frontend làm song song theo `docs/frontend-handoff/`. Mục PROPOSED chưa chốt: làm theo phương án PROPOSED và ghi rõ. | 2026-11-16 (anh chốt) |
| D-44 | **Không chạy Pilot; hoàn thiện toàn bộ luồng nghiệp vụ R1** trước. Mọi mục DEFERRED(PILOT) chuyển thành TODO (đợt BE-2), bỏ giới hạn phạm vi chạy thử của D-35. Thứ tự: BE-2 → FE toàn bộ màn hình luồng (FE-ALL) → UAT toàn luồng → production. **Làm sau khi hoàn thiện luồng:** tích hợp bot, tích hợp Hermes + quản lý agent, dashboard / KPI, báo cáo. Thay thế D-34 (phần chạy thử) và một phần D-35. | 2026-11-16 (anh chốt) |
| D-45 | **Job tự động để sau** (sau khi hoàn thiện luồng, cùng nhóm bot / dashboard). BE-2 bỏ BE2.8; dùng nút bấm tay đã có và kiểm tra hạn tại lúc thao tác. D-05 (nơi lưu lịch job) chưa cần chốt. | 2026-11-16 (anh chốt) |
| D-46 | **Đề nghị mua duyệt 2 cấp** (GAP-PUR-06): `PurchaseRequest/Submit` → cấp 1 **Trưởng bộ phận Mua hàng (OPS-SCM)** → cấp 2 **Giám đốc vận hành (COO)** → Đã duyệt mới được `ConvertToPurchaseOrder`. Quyền duyệt theo D-31: 2 mục menu `#/wf-inbox?type=scm-pr-l1` / `scm-pr-l2` + UserRole (nhóm duyệt từng cấp là PROPOSED, anh sửa trên ma trận quyền). Từ chối ở cấp nào → về Nháp kèm lý do. Đề nghị do MRP tạo cũng phải duyệt. PO vẫn duyệt riêng như T15.1. | 2026-11-16 (anh chốt; người duyệt từng cấp PROPOSED) |
| D-47 | **Refresh token để sau** (sau khi hoàn thiện luồng). Giữ access token 120 phút, hết hạn đăng nhập lại. Phương án khi làm: GAP-AUTH-01 (không lưu DB). | 2026-11-16 (anh chốt) |
| D-48 | **Job tự động = project / container riêng `AppDelicare.Job`** (Worker Service .NET 8), dùng chung Services / Data / Model, chỉ hẹn giờ và gọi Service cũ; không chạy job trong WebApi; không Hangfire, không thêm bảng. Chi tiết ARCHITECTURE.md mục 1b. Làm sau khi hoàn thiện luồng (D-45). | 2026-11-16 (anh chốt) |
| D-49 | ⛔ **Thay bằng D-65 (2026-11-19): Claude Code làm toàn bộ FE.** ~~**Frontend do dev FE khác làm** và commit lên git; Claude Code **không tự làm FE** khi anh chưa yêu cầu (FE-ALL bỏ khỏi việc của Claude Code). Khi anh yêu cầu: kéo code về và **ghép luồng** (ROADMAP task GHEP-FE). Claude Code vẫn viết handoff `docs/frontend-handoff/` cho mỗi API mới. **Luật hỏi:** mọi việc cần anh xác nhận phải kèm phương án đề xuất tốt nhất + lý do + phương án khác (mẫu ở CLAUDE.md "Khi nào dừng để hỏi anh").~~ | 2026-11-16 (anh chốt) |

## B. Chờ anh chốt (Claude Code: task phụ thuộc thì để BLOCKED, làm task khác)
| Mã | Câu hỏi | Đề xuất của em | Ảnh hưởng |
|---|---|---|---|
| D-29 | ✅ **ĐÃ CHỐT 2026-11-16: làm ngay trong Pilot (T48.0)** – PBKDF2 + tự nâng hash MD5 cũ khi đăng nhập, theo cơ chế cũ, không đổi API / bảng. | (đã chốt) | T48.0 |
| D-26 | (T00) **Endpoint nguy hiểm `GET api/AuditChange/DeleteData`** (CODE_AUDIT A14): mọi user đăng nhập đều xóa vật lý được bản ghi đã xóa mềm ở mọi bảng, kể cả sổ append-only. SP `uspSystem_BackupDB` thực chất là RESTORE ghi đè DB (A16). | Gỡ endpoint (và `LocationTracking/DeleteData`) – không cần xét Angular (D-20). `uspSystem_BackupDB`: giữ file tham khảo, không chạy; xóa khỏi DB dev do anh quyết. | T05 |
| D-27 | (T04) **AutoMapper 13.0.1 có 3 lỗ hổng DoS mức cao.** Bản vá chỉ từ 15.1.4, mà từ v15 AutoMapper là **license thương mại**. | **Theo D-30 giữ AutoMapper (khung cũ).** Còn chốt: giữ 13.0.1 (chỉ map nội bộ, chấp nhận rủi ro DoS thấp vì input không đi thẳng vào map cấu hình) hay mua / đăng ký license để nâng 15.1.4+. | T05 |
| D-05 | ✅ **ĐÃ CHỐT 2026-11-16:** job tự động (khi làm, sau khi xong luồng – D-45) **chạy ngay trong backend** (hosted service, lịch đọc từ cấu hình `Jobs:<tên>:Cron`), **không thêm bảng / database**; lịch sử chạy ghi log (Serilog) + `AnalyticsRefreshLog` nếu phù hợp; chạy 1 instance, có khóa `sp_getapplock` chống chạy trùng. Không dùng Hangfire storage. | (đã chốt) | T23 |
| D-06 | Định danh khách Zalo: `UserExternalIdentity` cần `UserId`, mà khách không phải User. | Tạo User loại "khách" (không có quyền web) cho mỗi đầu mối khách; hoặc chấp nhận GAP-INT-01. | T41 |
| D-11 | ✅ **ĐÃ CHỐT 2026-11-16 (T15.1):** PO **≥ 50 triệu** (`BusinessRules:PurchaseOrderDirectorApprovalAmount`, cấu hình được) do **Giám đốc** duyệt – quyền mục `#/wf-inbox?type=scm-po-director` (seed nhóm CEO); dưới ngưỡng duyệt trên `#/wf-inbox?type=scm-po`. Vẫn 1 cấp (không cần duyệt TP rồi GĐ). | (đã chốt) | T15, T15.1 |
| D-12 | MRP có cộng tồn an toàn không? `InventoryPolicie` đã có `SafetyStock`, `ReorderPoint`, `MinStock`/`MinimumStock`. (câu hỏi còn mở trong tài liệu API) | Có: thiếu hụt = nhu cầu + SafetyStock − khả dụng. **T14 (2026-11-16) đã cài theo đề xuất**, bật / tắt bằng `BusinessRules:MrpIncludeSafetyStock` (mặc định `true`); SafetyStock = Σ `InventoryPolicie.SafetyStock` của các kho trong phạm vi tính, không có chính sách thì `Ingredient.SafetyStock`. | T14 |
| D-19 | Ánh xạ buổi ăn (SÁNG / TRƯA / TỐI / ĐÊM trong file menu thật) ↔ ca giao (SANG_6H / TRUA / TOI / DEM_23H của bản demo). Dùng bộ nào làm `Shift.Code`? | Dùng `SANG_6H`, `TRUA`, `TOI`, `DEM_23H` làm mã; tên hiển thị Sáng / Trưa / Tối / Đêm. | T21.1 |
| D-15 | Triển khai lên đâu: IIS trên Windows Server hay Docker (Linux)? Domain, máy chủ SQL production? ✅ **ĐÃ CHỐT 2026-11-17 → D-60: Linux + Docker** (test và production cùng Linux). Domain, máy SQL production: chưa có. | Không chặn task: T48.1 chuẩn bị cả IIS lẫn Docker ở mức tối thiểu, staging chạy trên máy anh. Chỉ T48.2 (production) cần chốt. | T48.2 |
| D-18 | Múi giờ lưu DB: DDL lẫn lộn `getdate()` / `sysdatetime()` (giờ máy chủ) và 17 cột `sysutcdatetime()` (UTC). | Lưu **giờ VN** cho mọi cột; app luôn tự gán thời gian, không dựa default; máy chủ đặt múi giờ VN. PROPOSED – anh xác nhận. | T02, T05 |
| D-50 | **BE2.1 – các quy tắc PROPOSED đã cài (mẫu hỏi D-49, chi tiết từng mục ở bảng ngay dưới).** Không mục nào chặn việc; em đã làm theo phương án "Đề xuất". | ✅ **Anh chốt 2026-11-17: đồng ý toàn bộ phương án Đề xuất** (anh trả lời "đồng ý"). | BE2.1 |
| D-51 | **BE2.2 – các quy tắc PROPOSED đã cài (mẫu hỏi D-49, chi tiết bảng D-51 ngay dưới).** Không mục nào chặn việc; em đã làm theo phương án "Đề xuất". | ✅ **Anh chốt 2026-11-17: đồng ý toàn bộ phương án Đề xuất** (anh trả lời "đồng ý"). | BE2.2 |
| D-52 | **BE2.3 – duyệt nhiều cấp: các quy tắc PROPOSED đã cài (mẫu hỏi D-49, bảng D-52 ngay dưới).** Không mục nào BLOCKED; em đã làm theo "Đề xuất". | ✅ **Anh chốt 2026-11-17: đồng ý toàn bộ phương án Đề xuất** (anh trả lời "đồng ý"). | BE2.3 |
| D-53 | **BE2.4 – kho & sản xuất mở rộng: các quy tắc PROPOSED đã cài (mẫu hỏi D-49, bảng D-53 ngay dưới).** Không mục nào BLOCKED; em đã làm theo "Đề xuất". | Anh chốt từng mục (a)–(h). | BE2.4 |
| D-54 | **BE2.5 – ATTP, vệ sinh, hộp / khay: các quy tắc PROPOSED đã cài (mẫu hỏi D-49, bảng D-54 ngay dưới).** Không mục nào BLOCKED; em đã làm theo "Đề xuất". | Anh chốt từng mục (a)–(h). | BE2.5 |

#### D-50 – BE2.1: câu hỏi kèm đề xuất (PROPOSED – BA/PO CONFIRM, đã cài theo "Đề xuất")
| # | Vấn đề | Đề xuất (em chọn) + lý do | Phương án khác |
|---|---|---|---|
| (a) | Spec 8.1 `plans/generate`: "mỗi ca một kế hoạch"; anh đã chốt (GAP-MRP-01 / PRD-01) **1 KH- / ngày**, tách ca khi phát hành. `ProductionPlan/Generate`. | **Giữ 1 KH- / ngày**: Generate sinh / làm lại kế hoạch Nháp của ngày từ đơn Đã xác nhận / Đã chốt, số phần theo ca ở dòng kế hoạch (`ShiftId` khi món thuộc 1 ca) + `listShift`; phát hành từng ca bằng Release như T17.1. Lý do: không phá MRP / Release đã chốt; FE vẫn xem được theo ca. Kế hoạch đã tính nhu cầu NL → Generate chặn (tính lại bằng Calculate). | (1) Mỗi ca 1 kế hoạch `KH-YYMMDD-<CA>`: đúng spec nhưng phải sửa MRP / Release / số KH- (đã chốt). (2) Generate tính cả đơn Nháp / Đã gửi: dự báo sớm hơn nhưng số dễ sai. |
| (b) | Spec 10.2: xuất phát chỉ từ trạng thái Loading sau bước xếp hàng; T19 cho xuất phát thẳng từ Kế hoạch. | **Bắt buộc xếp hàng** (`BusinessRules:DeliveryRequireLoading` = true): `DeliveryRoute/Load` ghi DeliveryLoading + DeliveryExecution LOADED, mọi đơn giao trên chuyến phải đã xếp mới xuất phát. Lý do: đúng BRD (READY → LOADED → DISPATCHED), có số suất thực xếp lên xe để đối chiếu. Ảnh hưởng: FE thêm nút "Xếp hàng"; `pilot-flow.http` / test đã thêm bước. | (1) false = như T19 (bỏ bước, ít thao tác cho bếp nhỏ). (2) Dispatch tự ghi xếp hàng đủ suất khi chưa xếp: nhanh nhưng mất ý nghĩa kiểm đếm. |
| (c) | `DeliveryOrder` không có cột số suất / dòng đơn giao (spec 10.2: "số suất lưu ở DeliveryStop.PlannedMealQty khi gán tuyến" – đơn giao chưa gán tuyến không có chỗ lưu). | **GAP-DLV-08**: tag `[SUAT:n]` ở đầu `DeliveryOrder.Note` (đã gán chuyến thì lấy `DeliveryStop.PlannedMealQty`, tag cập nhật song song); kiểm Σ suất đơn giao còn hiệu lực ≤ **tổng suất đơn** (dòng đơn chỉ kiểm từng dòng ≤ số suất dòng, không lưu tách theo dòng). Lý do: không thêm cột, đọc / ghi 1 chỗ (`DeliveryRules`). | (1) Thêm cột `DeliveryOrder.MealQuantity` (cần anh duyệt migration – sạch nhất). (2) Bảng dòng đơn giao (R2). |
| (d) | Lập chuyến "theo khu vực": `CustomerDeliveryLocation` / `Customer` không có cột khu vực (chỉ `Customer.AreaId` trỏ bảng Area đã bỏ – D-13). | **GAP-DLV-09**: khu vực = `Customer.AreaId` nếu có, không có → "Quận / Huyện / Thị xã" (rồi "TP.") tách từ địa chỉ điểm giao, không có → phần cuối địa chỉ. Khu lớn xếp trước, cả khu vào xe còn trống nhiều nhất chứa vừa; không vừa → chia theo điểm; không xe nào vừa → xe trống nhất + cảnh báo. Không tự tách đơn. | (1) Theo tọa độ `Latitude / Longitude` (gom cụm theo bán kính) – chính xác hơn nhưng cần nhập tọa độ đủ. (2) Thêm cột khu vực cho điểm giao (migration). |
| (e) | Lệnh đóng gói "sinh từ mẻ": mẻ không gắn đơn hàng (chỉ gắn lệnh SX → kế hoạch theo ngày); spec chỉ có lập tay. | **GAP-PCK-01**: `PackingOrder/GenerateFromBatch` chia số phần đạt còn lại của mẻ Đạt QC cho đơn **Đã chốt / Đang SX** của ngày + ca của lệnh SX, theo tỉ lệ suất món (như MRP), phần nguyên theo phần dư lớn nhất; 1 lệnh `PH-` / đơn. Mẻ chia hết + mọi lệnh Đã đóng gói → mẻ Đã đóng gói. `ProductionBatch/Pack` chặn khi còn lệnh chưa xong, vẫn dùng được cho mẻ chưa có lệnh (bếp nhỏ). Hỏng / loại khi đóng gói → `MealWasteRecord` `PACKING_DAMAGE`. | (1) Bắt buộc mọi mẻ đi qua lệnh đóng gói (bỏ Pack thẳng). (2) Chia theo thứ tự giờ giao (đơn giao sớm nhận trước) thay vì tỉ lệ. |
| (f) | STATUS_CATALOG `ApprovalRequest` không có trạng thái hủy (spec 11.5 có cancel). | **GAP-APR-01**: `Cancelled` cho yêu cầu + bước; ghi thêm `ApprovalDecision` `CANCEL` (sổ chỉ ghi thêm); bản ghi nghiệp vụ về Nháp qua `IApprovalHandler.CancelAsync` (mặc định = xử lý từ chối kèm "Người gửi hủy: …"). Chỉ người gửi / admin; xem chi tiết: người gửi / người có quyền Duyệt mục / Xem `wf-inbox` / admin. | (1) Không ghi ApprovalDecision khi hủy (chỉ đổi trạng thái): gọn nhưng mất dấu vết. (2) Cho người duyệt cũng hủy được. |
| (g) | Spec 7.1 create-purchase-request: số đề nghị = **ceil**(số mua × (1 + dự phòng)). | **GAP-MRP-09**: làm tròn **lên 4 số lẻ** (cùng cách MRP; 33,3333 × 1,05 → 35). `MaterialRequirement/CreatePurchaseRequest` cập nhật đề nghị Nháp của kế hoạch tại chỗ (dòng không chọn xóa mềm); đề nghị đã gửi duyệt → chặn. Calculate chạy lại sẽ tính lại đề nghị Nháp **không** kèm dự phòng (dự phòng thủ công phải chọn lại). | (1) Làm tròn lên số nguyên theo đơn vị mua (bao / thùng) – cần cột quy cách (GAP-MRP-04). (2) Lưu % dự phòng vào Note kế hoạch để Calculate giữ lại. |
| (h) | Truy xuất: mẻ đóng gói thẳng không có liên kết mẻ → đơn; phiếu xuất chỉ ghi số mẻ trong `Note` (GAP-PRD-04). Nhiệt độ tự do: loại đo / ngưỡng chưa có danh mục. | **GAP-TRC-01**: đơn / khách của mẻ không có lệnh đóng gói = suy ra theo ngày + ca + món, đánh dấu `inferred = true`. **GAP-QA-02**: loại đo `ReferenceLists:TemperatureMeasurementType` (STORAGE, HOT_HOLDING, BLAST_CHILL, PACKING_AREA, AMBIENT); ngưỡng = khu kho, `HOT_HOLDING` ≥ 60 °C; CORE / DELIVERY / RECEIVING chỉ qua nghiệp vụ; ngoài ngưỡng thiếu khắc phục → vẫn lưu + cảnh báo (spec 9.3). | (1) Bắt buộc lệnh đóng gói để truy xuất chính xác (xem (e)-1). (2) Ngoài ngưỡng bắt buộc khắc phục như nhiệt độ lõi / giao (chặt hơn spec). |


#### D-51 – BE2.2: câu hỏi kèm đề xuất (PROPOSED – BA/PO CONFIRM, đã cài theo "Đề xuất")
| # | Vấn đề | Đề xuất (em chọn) + lý do | Phương án khác |
|---|---|---|---|
| (a) | Số hợp đồng tự sinh (spec 6.1) – BUSINESS_RULES §11 chưa có mẫu cho hợp đồng. `Contract/Create`, `Contract/Insert`. | **GAP-CTR-01**: `HD-YYMMDD-NNN` (sp_getapplock như mã khác, ghi song song `ContractNumber` / `ContractNo`); client gửi số (số hợp đồng giấy) thì giữ, không trùng. Lý do: dễ nhận biết, không đụng dãy `PH-`. | (1) Dùng `PH-` như đơn hàng: ít mã hơn nhưng lẫn với phiếu. (2) Bắt buộc nhập tay số hợp đồng giấy: khớp chứng từ thật nhưng dễ trùng / thiếu. |
| (b) | CRUD cũ cho tạo hợp đồng `Status = Active` thẳng và sửa giá loại suất khi đang hiệu lực ("duyệt chui"). | `Contract/Insert` luôn Nháp, Update / Delete chỉ Nháp; `ContractMeal` chỉ Thêm / Sửa / Xóa khi hợp đồng Nháp; đổi giá hợp đồng đang hiệu lực → chính sách giá (`PricePolicy`) hoặc hợp đồng mới. Đã sửa `pilot-flow.http`, `be2.1-flow-gaps.http`, `PilotFlowSqlServerTests` thêm bước Submit + Approve. Ảnh hưởng FE: màn `crm-contract` thêm nút Gửi duyệt / Duyệt / Chấm dứt. | (1) Cho sửa loại suất khi Hiệu lực rồi bắt gửi duyệt lại (thêm trạng thái "Đang sửa"). (2) Giữ CRUD như cũ (không kiểm soát). |
| (c) | Ai duyệt hợp đồng (spec: "1 cấp Ban giám đốc"); BE2.3 làm nhiều cấp. | Engine 1 cấp T12, quyền mục `#/wf-inbox?type=crm-contract` (seed: CEO). Handler `ContractApprovalHandler` chỉ chạy ở bước cuối → BE2.3 đổi engine không phải sửa handler. Duyệt hợp đồng đã quá `effectiveTo` → chặn. | (1) 2 cấp (Trưởng KD → GĐ) ngay bây giờ: cần BE2.3 trước. |
| (d) | Chấm dứt hợp đồng (spec 6.1): ngày chấm dứt, quyền, đơn còn mở. | Chỉ Hiệu lực; `effectiveTo` mới trong [từ, đến cũ] (trống = hôm nay); chặn khi còn đơn Nháp … Đang SX có ngày ăn **sau** ngày chấm dứt; đơn tới hết ngày chấm dứt vẫn tạo được (Order chấp nhận hợp đồng `Terminated` còn hiệu lực). Quyền = Sửa trên `crm-contract`. | (1) Chấm dứt cần duyệt (qua engine). (2) Tự hủy các đơn sau ngày chấm dứt thay vì chặn. |
| (e) | Dự báo: spec "bản cũ → Superseded" ngay khi nhập; không có cột "bản hiện hành". | **GAP-FC-01**: nhập tạo bản Nháp `VersionNo` + 1; bản Nháp cũ → Bị thay thế ngay, bản **Đã công bố** cũ giữ tới khi bản mới được công bố (mẫu tạo đơn không mất gợi ý); "bản hiệu lực" = Đã công bố có `VersionNo` lớn nhất mỗi khóa. Ma trận ≤ 62 ngày, trả kèm `draftValues`. | (1) Thay thế ngay khi nhập như spec: đơn giản nhưng có khoảng trống không có dự báo. |
| (f) | Gợi ý số suất "dự báo chia theo điểm" (spec 6.6) khi dự báo chỉ có cấp khách. | Dự báo của điểm giao dùng trực tiếp; điểm chưa có dự báo riêng (cùng loại suất) nhận phần chia đều của dự báo cấp khách – phần nguyên, điểm đầu (theo mã) nhận phần dư; dòng có ca chỉ khớp ca đó. | (1) Chia theo tỉ lệ suất đặt 4 tuần gần nhất của từng điểm (chính xác hơn, cần lịch sử). |
| (g) | Lệch dự báo > 10% khi xác nhận (spec 6.6: "ghi vào audit, không chặn"). | `BusinessRules:ForecastVariancePctWarning` = 10; lệch tính trên các dòng có dự báo; cảnh báo trong message + `listWarning`, ghi Note đơn `[LECH_DU_BAO] …` (AuditChange tự ghi lần sửa). Không chặn. | (1) Gửi duyệt khi lệch > ngưỡng (như lệch suất 30%). (2) Chỉ trả cảnh báo, không ghi Note. |
| (h) | Đổi món (spec 6.4): `MenuChangeRequest` không có cột ghi chú / kết quả áp vào kế hoạch; spec nói "cập nhật ProductionPlanLine nếu kế hoạch Draft, đã Released thì cảnh báo bếp trưởng". | **GAP-MCR-01**: duyệt → kế hoạch **Nháp** của ngày: món cũ − số suất, món mới + số suất (cùng ca); kế hoạch đã Duyệt / Phát hành → không sửa, chi tiết yêu cầu báo `planNeedsManualAction` (không có kênh thông báo). Đổi món đã duyệt còn được **áp vào mọi lần tính lại** (Generate, MRP, chia mẻ đóng gói, truy xuất – `ProductionRules.ApplyMenuChanges`): lấy tối đa số suất món cũ trong đơn / ca của yêu cầu. Số `PH-`; xin khách chấp thuận (G1) làm ngoài hệ thống. Quyền duyệt mục `#/wf-inbox?type=menu-change-request` (seed CEO, COO). | (1) Chỉ sửa dòng kế hoạch (không áp khi tính lại) – đơn giản nhưng tính lại là mất. (2) Chặn đổi món khi kế hoạch đã duyệt. |
| (i) | Thêm / sửa đơn sau giờ chốt qua duyệt `ORDER_CHANGE_AFTER_CUTOFF` (BUSINESS_RULES §2) – trước đây chặn hẳn (GAP-ORD-02). | `Order/RequestChange` (JSON: số suất mới + dòng mới, lý do) cho đơn Nháp / Đã gửi / Đã xác nhận / Đã chốt, chỉ sau giờ chốt; `Order/Create` + `afterCutoffReason` = thêm đơn. Duyệt → ghi số, đơn → **Đã chốt** (vào MRP), Note `[SAU_GIO_CHOT]` + nhắc tính NL bổ sung; từ chối → không đổi (thêm đơn → Hủy). Hash coi Đã xác nhận ↔ Đã chốt cùng giai đoạn (nút chốt 20h không làm hỏng yêu cầu). Đơn Đang SX trở đi → không xin sửa (dùng đổi món / xử lý tay). Dùng chung mục duyệt `crm-order` (không thêm seed). | (1) Tách mục duyệt riêng `crm-order-cutoff` (cần seed mới). (2) Cho xin sửa cả đơn Đang SX (phải sửa lệnh SX / mẻ). |
| (j) | Đơn Nháp / Đã gửi lúc chốt (câu hỏi T13 số 3). | Xử lý bằng (i): `RequestChange` không đổi số = xin nhận đơn muộn, duyệt → Đã chốt. | (1) LockByMealDate tự hủy đơn chưa xác nhận. |

#### D-52 – BE2.3: câu hỏi kèm đề xuất (PROPOSED – BA/PO CONFIRM, đã cài theo "Đề xuất")
| # | Vấn đề | Đề xuất (em chọn) + lý do | Phương án khác |
|---|---|---|---|
| (a) | Nhóm duyệt từng cấp đề nghị mua (D-46 để PROPOSED). Seed `UserRole_seed.sql`. | Cấp 1 `scm-pr-l1` = nhóm **OPS-SCM**, cấp 2 `scm-pr-l2` = **COO** (đúng chữ D-46). OPS-SCM gồm cả nhân viên mua hàng → luật (d) chặn 1 người duyệt 2 cấp; anh thu hẹp cấp 1 bằng cách tạo nhóm "Trưởng mua hàng" trên ma trận quyền. Mục cũ `scm-pr` (CEO, COO) không còn dùng – anh tắt trên màn menu. | (1) Cấp 1 dùng lại mục `scm-pr` (không thêm mục): ít seed nhưng lệch tên D-46. (2) Seed thêm CEO ở cấp 2: CEO duyệt thay COO được. |
| (b) | Trạng thái yêu cầu khi đã qua cấp 1 (STATUS_CATALOG có `InProgress`). | `Pending` (chờ cấp 1) → **`InProgress`** (đã qua ≥ 1 cấp) → Approved / Rejected / Cancelled; mọi kiểm tra "đang chờ duyệt" của nghiệp vụ dùng `ApprovalRequestService.OpenStatuses`. Bước chưa tới lượt = `Waiting` chưa có `AssignedAt`; từ chối / hủy → các cấp sau `Skipped`. | (1) Giữ `Pending` tới cấp cuối: FE không đổi nhưng không phân biệt được "đang duyệt dở". |
| (c) | `ApprovalStep` không có cột mục quyền của cấp; ORG_STRUCTURE nói `ApproverRoleCode` = mã UserGroup, CLAUDE.md 4.3 nói chỉ dùng để thu hẹp. | **GAP-APR-02**: quy trình chốt lúc gửi lưu ở `ApprovalItem` (spec 2.3 bước 4: ItemType = BusinessType, ItemId = BusinessId, ActionCode `APPROVE`, `PayloadJson = {"steps":[…]}`, ItemStatus theo kết quả). `ApproverRoleCode` để trống. Yêu cầu tạo trước BE2.3 (không có dòng này) → mục của handler như T15.1. | (1) Ghi screen-id vào `ApproverRoleCode`: gọn nhưng trái nghĩa cột. (2) Tính lại từ cấu hình mỗi lần: đổi cấu hình giữa chừng làm sai cấp. |
| (d) | Một người duyệt nhiều cấp của cùng yêu cầu. | **Không cho** (`ApprovalRequireDistinctApprovers` = true): đã quyết định 1 cấp thì không thấy / không duyệt cấp khác; **admin được miễn** (admin có mọi quyền – D-31; `.http` chạy bằng admin). Người gửi vẫn được duyệt cấp 1 (như 1 cấp cũ). | (1) Cho phép (chỉ dựa ma trận quyền). (2) Chặn cả người gửi tự duyệt cấp 1. |
| (e) | Hạn duyệt / hết hạn khi không có job (D-45). | **GAP-APR-03**: mỗi cấp hạn `ApprovalStepDueHours` = 48 giờ (theo loại: `ApprovalStepDueHoursByType`) tính từ lúc giao (`ApprovalStep.DueAt`, `ApprovalRequest.DueAt` = hạn cấp đang chờ); quá hạn chỉ là **cờ** `isOverdue` (hộp duyệt, chi tiết), vẫn duyệt được, bước ghi `[QUÁ HẠN] …`. `ApprovalBlockOverdueDecision` = true → chặn (người gửi hủy rồi gửi lại). STATUS_CATALOG không có `Expired` → không đổi trạng thái. | (1) Chặn mặc định (chặt hơn, dễ kẹt chứng từ khi chưa có nhắc việc). (2) Không đặt hạn. |
| (f) | Số cấp từng nghiệp vụ (spec 2.3: PR 2 cấp, STOCK_COUNT 2 cấp "Quản lý kho → Kế toán", CONTRACT 1 cấp; mockup: "các nghiệp vụ khác 1 cấp"). Cấu hình `BusinessRules:ApprovalSteps` (GAP-F-08). | PURCHASE_REQUEST 2 cấp (D-46); **STOCK_COUNT 2 cấp** theo spec (`scm-stockcount` CEO/COO → `scm-stockcount-l2` mới, seed **FIN-ACC**); CONTRACT, STOCK_ADJUSTMENT, công thức, đơn… **1 cấp** (giữ hành vi cũ). Đổi số cấp chỉ cần cấu hình (test: hợp đồng 2 cấp `crm-contract-l1` → `crm-contract`). | (1) Hợp đồng 2 cấp Trưởng KD → GĐ ngay (D-51 c phương án 1; cần mục `crm-contract-l1` + seed SAL-SALES). (2) Kiểm kê 1 cấp (bỏ Kế toán – kế toán ở MISA, D-23). |
| (g) | PO nhiều cấp theo ngưỡng (ROADMAP) ↔ D-11 anh chốt "vẫn 1 cấp". | **Giữ D-11 mặc định** (`PurchaseOrderDirectorTwoLevel` = false: PO ≥ 50 triệu 1 cấp GĐ); bật true → PO ≥ ngưỡng 2 cấp `scm-po` → `scm-po-director`. Lý do: D-11 là quyết định đã chốt, ROADMAP chỉ là kế hoạch. | (1) Bật 2 cấp mặc định (cần anh đổi D-11). |
| (h) | Điều chỉnh tồn tay STOCK_ADJUSTMENT (spec 7.6: "ghi ADJUSTMENT sau khi phê duyệt") – không có bảng phiếu điều chỉnh (GAP-F-04). | **GAP-INV-12**: `Adjust` tạo yêu cầu (BusinessId = khóa nối mới, nội dung điều chỉnh lưu ở `PayloadJson.proposal` – CRUD không sửa được), duyệt 1 cấp `scm-adjustment` → bút toán `ManualAdjustment` với `ReferenceId` = khóa nối, số PH- lúc duyệt; giảm quá tồn chặn ngay khi gửi và kiểm lại khi duyệt. Mọi điều chỉnh đều phải duyệt (kể cả tồn đầu kỳ) – tắt bằng `StockAdjustmentRequireApproval` = false. | (1) Chỉ duyệt khi giá trị \|SL × đơn giá\| ≥ ngưỡng (cần thêm cấu hình ngưỡng). (2) Admin ghi thẳng không duyệt. |
| (i) | Kiểm kê: trạng thái sau khi duyệt, từ chối về đâu (spec 2.3: "ghi ApprovedBy, cho phép ghi sổ"; từ chối "Status = Draft"). | Cấp cuối duyệt → `ApprovedBy / ApprovedAt` = người duyệt, phiếu **giữ Chờ duyệt** ("Đã duyệt – chờ ghi sổ"), `Post` mới ghi sổ (người ghi sổ không ghi đè người duyệt); từ chối → **Đang kiểm** (giữ số đếm để sửa). Admin không còn ghi sổ thẳng phiếu > 2% (thay GAP-INV-06). Phiếu ≤ 2% `Submit` → 400 "không cần duyệt". | (1) Duyệt xong tự ghi sổ (bớt 1 bước, nhưng lỗi thiếu tồn lúc ghi làm hỏng cả lần duyệt). (2) Từ chối về Nháp (mất ý nghĩa "đang kiểm"). |
| (j) | Từ chối ở hệ nhiều cấp – ghi lý do vào bản ghi nghiệp vụ. | Handler nhận lý do dạng `[Cấp n/N] <lý do>` (chỉ khi > 1 cấp) → đề nghị mua về Nháp với Note "Từ chối: [Cấp 2/2] …". Hủy giữa chừng: người gửi / admin, ở bất kỳ cấp nào (mở rộng GAP-APR-01). | (1) Lý do trơn (không biết cấp nào từ chối). |

#### D-53 – BE2.4: câu hỏi kèm đề xuất (PROPOSED – BA/PO CONFIRM, đã cài theo "Đề xuất")
| # | Vấn đề | Đề xuất (em chọn) + lý do | Phương án khác |
|---|---|---|---|
| (a) | Giữ chỗ nguyên liệu (spec 8.1 bước 4, 7.7; Catalog 126): `MaterialReservation` không có cột kho / lô (GAP-INV-13); `InventoryBalance.ReservedQuantity` theo lô. | **GAP-INV-13**: giữ chỗ theo (lệnh SX, nguyên liệu, đơn vị tồn) lúc `ProductionPlan/Release` (`ProductionReserveOnRelease` = true); số giữ = min(cần, khả dụng tại ngày SX của mọi kho − giữ chỗ khác); thiếu vẫn phát hành + cảnh báo. `ReservedQuantity` của dòng tồn là số **suy ra**: tổng giữ chỗ còn hiệu lực phân bổ FEFO lên lô xuất được, tính lại sau mỗi bút toán của nguyên liệu (sổ cái) và mỗi lần giữ / xuất / giải phóng. Xuất cho chính lệnh dùng phần đã giữ; xuất tay / lệnh khác chỉ lấy phần chưa giữ. Xuất xong → `PartiallyIssued` / `Issued`; hủy / đóng lệnh → `Released`. Hủy phiếu xuất không giữ lại (giữ bổ sung bằng `ProductionOrder/Reserve`). Lý do: không thêm cột, số tồn khả dụng luôn khớp sổ cái, không trừ 2 lần trong MRP (MRP đã đọc AvailableQuantity). | (1) Ghi cố định số giữ vào lô lúc phát hành: biết lô nào giữ cho lệnh nào nhưng không có cột lưu, dễ lệch khi lô đổi. (2) Không giữ chỗ (như T17): đơn giản nhưng 2 lệnh dùng chung tồn. |
| (b) | Hàng sắp về cho MRP (spec 7.1 bước 5). | `MrpIncludeIncomingPurchaseOrders` = true: Σ dòng PO Đã duyệt / Đã gửi / Nhận một phần có `ExpectedDeliveryDate` ≤ ngày SX, trừ phần đã nhận đạt (phiếu nhập Đã ghi sổ); PO chưa có ngày giao → không tính + cảnh báo; tính bổ sung bỏ PO lập từ đề nghị của chính kế hoạch (đã tính trong "đã đề nghị", GAP-MRP-08). Mọi kho (PO không có kho). | (1) PO chưa có ngày giao cũng tính (lạc quan, dễ thiếu hàng). (2) Chỉ PO lập từ đề nghị của chính kế hoạch. |
| (c) | Hủy lệnh SX (spec 8.2 "chỉ Released (chưa xuất kho)"; STATUS_CATALOG mẻ không có Hủy). | `ProductionOrder/Cancel`: lệnh Phát hành, mọi mẻ Kế hoạch, không có phiếu xuất Đã xuất (hủy phiếu trước); lý do bắt buộc; phiếu Nháp → Hủy; mẻ → **`Cancelled`** (thêm giá trị trạng thái mẻ); giải phóng giữ chỗ. Ca của kế hoạch không còn lệnh → kế hoạch Đã phát hành về **Đã duyệt** để phát hành lại ca đó; đơn hàng Đang SX giữ nguyên. | (1) Cho hủy cả lệnh Đang SX (mẻ đã nấu → hao hụt): phức tạp, dễ mất truy xuất. (2) Không mở lại kế hoạch (phải lập kế hoạch mới – không làm được vì 1 KH- / ngày). |
| (d) | Xử lý lô hết hạn (spec 7.5 LotExpiryJob 00:15; D-45 không job). | `MaterialLot/ProcessExpired` (bấm tay, job sau này gọi lại): lô Khả dụng (hoặc đã Hết hạn còn tồn) hạn < hôm nay → **Hết hạn** + WASTE toàn bộ tồn (1 số PH- / lần, `ReferenceType = LotExpiry`, lý do "Hết hạn sử dụng dd/MM/yyyy"); lô **tạm giữ bỏ qua** (đang xử lý riêng); `Preview` chỉ liệt kê; lô sắp hết hạn ≤ `ExpiryWarningDays` / `ExpiringLotDays` → cảnh báo. Chặn xuất lô hết hạn vẫn như T16. | (1) Hủy cả lô tạm giữ. (2) Chỉ đổi trạng thái, không ghi WASTE (tồn sổ còn, phải kiểm kê). |
| (e) | Công đoạn theo tổ (T17; không có bảng công đoạn – GAP-PRD-09). | Danh mục công đoạn = checklist **`PRD_STAGE`** (seed `ProductionStage_seed.sql`: `SO_CHE` → `NAU` → `CHIA_SUAT`, sửa / thêm công đoạn trên màn checklist); sự kiện = `FoodSafetyChecklistResult` (STARTED / DONE, người bấm, giờ, trạm, `ActualValue` JSON {tổ, người làm}). Không nhảy công đoạn; bắt đầu Nấu = bắt đầu mẻ; Chia suất chỉ khi mẻ Đạt QC; mẻ đã ghi công đoạn thì Finish cần Nấu xong, Pack cần Chia suất xong (`ProductionRequireStages` = false: mẻ không ghi công đoạn chạy như T17). Tổ = `OrganizationUnit` loại TEAM (ORG_STRUCTURE), mặc định theo `ProductionStageTeams`; người làm = `Employee` (≤ 10). Cơm / Canh dùng công đoạn Nấu với tổ OPS-KIT-RICE. | (1) Bắt buộc công đoạn cho mọi mẻ ngay (`ProductionRequireStages` = true): chặt hơn, bếp phải bấm 6 lần / mẻ. (2) Thêm công đoạn `COM_CANH` riêng trong danh mục (chỉ cần thêm mục checklist, code đã hỗ trợ). |
| (f) | Giá thành thực tế (spec 8.5 – chưa có bảng lương, GAP-C-01). | `ActualCost` 1 dòng / mẻ: NVL = Σ dòng xuất Đã xuất × đơn giá lô (phiếu không gắn mẻ chia theo phần kế hoạch); nhân công = giờ công đoạn × số người × `ProductionLaborCostPerHour` (> 0), không thì phần nấu × `RecipeLaborCostPerServing`; chung = phần nấu × `RecipeOverheadCostPerServing`; khác = 0; **hao hụt = suất hao hụt × giá chuẩn / phần chỉ để phân tích, không cộng tổng** (NVL phần hỏng đã nằm trong NVL); giá / phần = tổng ÷ phần đạt. Tính lại được (cập nhật tại chỗ); `Close` tự tính. | (1) Theo đúng chữ spec: tổng = NVL + nhân công + chung + hao hụt (đếm 2 lần hao hụt). (2) NVL theo giá NCC hiện hành thay giá lô. |
| (g) | Giá vốn suất (spec 8.5 meal-costs; `MealCost.DishId` NOT NULL). | `MealCost/Calculate` cho đơn Đã giao / Đã đối soát: 1 dòng / (dòng đơn, món); suất nhận = đối soát → POD → suất đặt; giá / phần món = Σ giá thành thực tế lệnh SX của món / ca ÷ phần món của mọi đơn trong ngày / ca (phân bổ hết chi phí ngày theo tỉ lệ phần, spec); lệnh chưa tính giá → giá chuẩn + cảnh báo; `Revenue` = `LineAmount` dòng đơn chia cho món theo tỉ lệ giá vốn; `CostPerMeal` = giá vốn ÷ suất nhận. | (1) Doanh thu = đơn giá × suất nhận (thay LineAmount). (2) Phân bổ theo suất nhận thay vì phần đặt (đơn giao thiếu chịu ít chi phí hơn). |
| (h) | Chênh lệch tiêu hao (spec 7.9). | Sinh khi `Close`: theo nguyên liệu, đơn vị xuất kho; chuẩn = định lượng × **phần nấu được** (gồm phần bị loại) ÷ suất chuẩn × (1 + hao hụt %); thực tế = Σ phiếu xuất Đã xuất; giá trị = chênh × đơn giá bình quân đã xuất; cờ vượt `ConsumptionVariancePctWarning` = 5% (cảnh báo, không chặn đóng). | (1) Chuẩn theo phần đạt (bỏ phần loại). (2) Chặn đóng lệnh khi vượt ngưỡng (cần lý do / duyệt). |

#### D-54 – BE2.5: câu hỏi kèm đề xuất (PROPOSED – BA/PO CONFIRM, đã cài theo "Đề xuất")
| # | Vấn đề | Đề xuất (em chọn) + lý do | Phương án khác |
|---|---|---|---|
| (a) | Sổ bao bì OUT khi bàn giao (spec 10.3 pod "Ghi PackagingLedger OUT nếu đóng khay"): không có cột số khay / loại khay trên đơn giao, POD. | `DeliveryStop/Deliver` nhận thêm `PackagingQuantity?`, `PackagingType?`; trống → OUT = **suất khách nhận** × `PackagingUnitsPerMeal` (1), loại = `PackingResult.PackagingType` mới nhất của đơn, không có → `PackagingDefaultType` (KHAY); `0` = hộp dùng 1 lần (không ghi). Kèm phiếu `ContainerReturn` **Chờ thu hồi** (ExpectedQuantity = số OUT). `ReferenceNo` = số đơn giao. Lý do: không thêm cột; mặc định theo khay của bếp; suất bị từ chối thì khay về cùng xe. Tắt bằng `PackagingOutOnDelivery` = false. | (1) OUT theo suất **giao** (gồm suất từ chối). (2) Chỉ ghi khi người dùng nhập số khay (không mặc định). |
| (b) | Loại phát sinh sổ bao bì: BUSINESS_RULES §8 ghi OUT / RETURN / LOSS / DAMAGED, spec ghi OUT / IN / AVAILABLE. | **GAP-PKG-03**: `OUT` (giao khách), `IN` (khách trả – `ConditionCode` GOOD / DAMAGED thay cho loại DAMAGED riêng), `LOSS` (thất thoát tại khách), `AVAILABLE` (mẻ vệ sinh đạt, không gắn khách). Còn ở khách = OUT − IN − LOSS; tỷ lệ thất thoát = LOSS ÷ OUT trong kỳ. LOSS ghi tay có lý do (`PackagingLedger/Record`); **thiếu khi kiểm tra không tự thành LOSS** (khay còn tính ở khách, khách có thể trả chuyến sau). CRUD Insert sổ → 400. | (1) Thiếu khi kiểm tra tự ghi LOSS (tỷ lệ phản ánh ngay nhưng sai khi khách trả muộn). (2) Dùng tên RETURN thay IN. |
| (c) | Ghi kết quả checklist ATTP (spec 9.2 "Upsert theo (Checklist, Item, Date, Shift)"). | **Mỗi lần ghi = dòng mới** (FoodSafetyChecklistResult / CleaningChecklistResult), dòng mới nhất của tiêu chí là kết quả hiện tại; giờ ghi luôn sau dòng trước của tiêu chí (cột tới giây – GAP-QA-03). Lý do: báo cáo NCR (T18) cần cả lần KHÔNG ĐẠT + khắc phục. Tiêu chí bắt buộc phải có kết quả (ghi trước hoặc trong lần này); FAIL bắt buộc khắc phục; bộ PRD_STAGE / PRD_BATCH / VS-KHAY ghi qua thao tác riêng; CRUD kết quả → 400. Seed `QA_FG`, `PREP`, `PREP_AREA_CLEAN`, `BLAST_CHILL`, `KITCHEN_CLEAN` (hạn = giờ xuất bếp của ca + `ChecklistOffsetsMinutes`; quá hạn = cờ khi xem). | (1) Upsert đúng spec (gọn, mất lịch sử FAIL – chỉ còn ở AuditChange). (2) Cho ghi từng phần, chỉ báo thiếu (không chặn). |
| (d) | Lỗi trọng yếu (spec 9.2 "FAIL ở IsCritical kèm mẻ → mẻ về QCPending + Telegram"). | `FoodSafetyCriticalFailHoldsBatch` = true: mẻ Đạt → Chờ QC + HOLD; Kế hoạch / Đang nấu / Chờ QC → HOLD; Đã đóng gói giữ trạng thái. **Chặn đạt QC / đóng gói / lệnh đóng gói / xuất chuyến** tới khi tiêu chí đó được kiểm lại ĐẠT (kết quả mới nhất). Telegram → R2 (chỉ trả `listCriticalFailure` + cảnh báo). FAIL trọng yếu không gắn mẻ → chỉ cảnh báo. | (1) Chỉ đổi trạng thái, không chặn (QC tự nhớ). (2) Mẻ Đã đóng gói cũng về Chờ QC (phải mở lại lệnh đóng gói – phức tạp). |
| (e) | Sự cố NCC (spec 9.5): máy trạng thái; `OwnerId` chưa rõ Employee hay User. | Open → InProgress / Resolved; InProgress → Resolved (bắt buộc cách xử lý); Resolved → Closed (`ClosedAt`) hoặc mở lại InProgress (nối "Mở lại …" vào `Resolution`). `OwnerId` = **User.Id** (như `CustomerComplaint.AssignedTo`), trống khi nhận xử lý = người thao tác. CRUD Insert luôn Mới, hạn trống = +`SupplierIssueDueDays`; Update không đổi trạng thái, sự cố Đóng không sửa. Quá hạn = cờ `isOverdue` khi xem (không job, D-45). | (1) OwnerId = Employee (cần gắn user ↔ nhân viên). (2) Bắt buộc qua InProgress (không cho Open → Resolved). |
| (f) | Mẻ vệ sinh 6 bước (BUSINESS_RULES §8) – thứ tự, trạng thái mẻ (STATUS_CATALOG chưa có), hóa chất. | Checklist `VS-KHAY` 6 mục (seed); **đi lần lượt** (bước sau chỉ ghi khi bước bắt buộc trước đã ĐẠT); `KHU_KHUAN` ĐẠT bắt buộc hóa chất (`CleaningChemicalRequiredItems`); `InProgress` → `Completed`, `QcResult` PASS (đủ 6 bước ĐẠT → sổ AVAILABLE) / REJECT (lý do bắt buộc, ghi FAIL ở bước 6, khay chờ mẻ mới). Số `VS-YYMMDD-<CA>` (ca theo giờ hiện tại), lần sau `-2` (GAP-QA-04). | (1) Không bắt thứ tự (chỉ kiểm đủ 6 bước khi kết luận). (2) REJECT → trạng thái riêng `Rejected`. |
| (g) | Kiểm tra vật dụng thu hồi → mẻ vệ sinh (spec 10.4 "khay dùng được → tự tạo CleaningBatche"); `CleaningBatche.ReturnInspectionId` NOT NULL. | `ContainerReturn/Inspect` (phiếu Đã thu hồi) tự lập mẻ VS- cho **trả về − hỏng** (REJECTED = 0) khi `CleaningAutoCreateOnInspect` = true; hỏng / thiếu trống = theo phiếu thu hồi; khác OK bắt buộc ghi chú; "bẩn" ghi qua kết quả DIRTY (GAP-C-05). `CleaningBatch/Create` tay chỉ từ phiếu kiểm tra, số ≤ còn lại (trừ khay đã vào mẻ chưa bị loại). | (1) Không tự lập mẻ (QC lập tay). (2) Khay hỏng cũng vào mẻ (loại ở bước Phân loại). |
| (h) | Ngưỡng thất thoát theo khách (GAP-PKG-01) + loại bao bì của phiếu thu hồi (ContainerReturn không có cột loại). | Ngưỡng = `Customer.ExternalData` JSON `{"containerLossMaxPct": n}`, không có → `KpiContainerLossMaxPct` (3%); vượt → cờ `isOverThreshold` + cảnh báo "báo khách và chuyển kế toán" khi ghi LOSS (không job). **GAP-PKG-02**: loại bao bì lưu tag `[BAO_BI:<loại>]` đầu `ContainerReturn.Note`. Thu hồi không vượt số khay loại đó còn ở khách; nhiều hơn số phải thu của đơn giao (trả khay chuyến trước) → cảnh báo. | (1) Ngưỡng ở `Contract.Note`. (2) Loại bao bì lấy lại từ sổ OUT mỗi lần (sai khi đơn giao có nhiều loại). |

### KIT4-E08-1 – Định mức / suất bất thường (UAT-FULL-4, 18/12/2026) · PROPOSED – BA/PO CONFIRM (đã làm theo đề xuất)
- **Vấn đề:** công thức khóa định mức nhầm đơn vị (Bún tươi 28.000 kg / 100 suất → kế hoạch mua 152.600 kg) – luật cũ chỉ cảnh báo đơn vị đếm, kg / lít không bị xét (`RecipeService.Portion.cs`).
- **Đề xuất (em chọn, đã làm):** (1) ngưỡng / suất cho đơn vị đo lường `BusinessRules:RecipeMeasureUnitPerPortionMax` = kg 1,5 · g 1.500 · lít 1,5 · ml 1.500 (vượt → cảnh báo); (2) vượt ngưỡng × `RecipePortionBlockFactor` = 3 (kg > 4,5 / suất; đơn vị đếm / bao gói > 30 / suất) → **chặn** Gửi duyệt, Khóa / duyệt cấp cuối, Áp dụng ngay; kế hoạch mua / MRP hiện cảnh báo "định lượng bất thường" cho món dùng công thức đã khóa vượt mức chặn; (3) sửa dữ liệu 3 công thức REAL-1 qua luồng phiên bản V3 (uat.ops-kit-head lập, uat.coo duyệt, áp dụng 18/12): Bún tươi 28 kg / 100 suất (280 g / suất), Xôi 100 Suất / 100 suất (1 suất xôi / suất), Tỏi gà **(sơ chế)** 5 Gói / 100 suất (giả định 1 Gói = 1 kg, 44 g tinh / suất làm tròn lên số nguyên Gói) – **Bếp trưởng xác nhận số thật**.
- **Phương án khác:** chỉ cảnh báo, không chặn (dễ lọt lại như KIT3-E16-1); chặn theo khoảng giá vốn / suất (phụ thuộc giá NCC, món chưa có giá không xét được).

## C. GAP (thiếu chỗ chứa dữ liệu – KHÔNG tự thêm cột)
| Mã | Mô tả | Cách tạm | Trạng thái |
|---|---|---|---|
| GAP-CFG-01 | Không có bảng cấu hình chung (AppConfig không có trong 124 bảng) | `appsettings` → section `BusinessRules` | PROPOSED – BA/PO CONFIRM |
| GAP-PKG-01 | Ngưỡng thất thoát hộp riêng theo khách | Mặc định 3%; ngoại lệ theo khách đặt trong `Customer.ExternalData` (JSON `{"containerLossMaxPct": n}`) – **BE2.5 đã cài** (`PackagingLedger/GetBalance`, D-54 h) | PROPOSED |
| GAP-PRD-02 | `ProductionPlan` không có cột phiên bản | `Note` có `v=<n>` + `ApprovalRequest.PayloadJson` | PROPOSED |
| GAP-INT-01 | Liên kết khách Zalo ↔ CustomerContact | Xem D-06 | PROPOSED |
| GAP-SUP-01 | Điểm đánh giá NCC (giá / chất lượng / đúng hẹn) | Tính từ SupplierIssue / PO lịch sử, không lưu | PROPOSED |
| GAP-POS-01 | Bán lẻ tại điểm bán (thu tiền, POS, doanh số ca) | Chưa làm; cần bảng bán hàng do PO duyệt bổ sung lược đồ | R2 – D-21 |
| GAP-MNT-01 | Thiết bị, lịch bảo trì, sửa chữa, kế hoạch thiết bị | Chưa làm | R2 – D-22 |
| GAP-CRM-01 | Lead / cơ hội bán hàng / marketing (code cũ Leads, Opportunity không có bảng) | Chưa làm | R2 – D-22 |
| GAP-QA-01 | Sổ NCR / CAPA riêng (người chịu trách nhiệm, hạn đóng, hiệu lực) | R1: báo cáo tổng hợp từ SupplierIssue, CustomerComplaint, CorrectiveAction của checklist / nhiệt độ | R2 – D-22 |
| GAP-ACC-01 | Kết nối / xuất dữ liệu sang MISA | Đang làm – D-131 (ROADMAP ACC-1 … ACC-9), Excel + API AMIS | D-131 (trước: R2 – D-23) |
| GAP-INT-02 | Không có unique index cho `InboundMessage` / `OutboundMessage.IdempotencyKey` | Chống trùng trong code (`UPDLOCK, HOLDLOCK`); script đề xuất ở `DB/proposed/` (D-62 p1) | PROPOSED – BA/PO CONFIRM |
| GAP-INT-03 | `OutboundMessage` không có cột hẹn giờ gửi | `PayloadJson.notBefore` (D-62 p3) | PROPOSED – BA/PO CONFIRM |
| GAP-INT-04 | Không có chỗ lưu bền dòng thời gian sự việc liên phòng (không phải phản ánh khách) | `PayloadJson` tin gốc theo `CorrelationId`; Obsidian khi có T50 (D-62 p4) | PROPOSED – BA/PO CONFIRM |
| GAP-INT-05 | Phần còn thiếu của kênh Zalo khách / NCC **sau AI-19, UI-6.51**: tin chủ động ngoài khung 48 giờ (ZBS) + nhắc 19:00, nút bấm thay cú pháp số, gửi kèm file (danh sách suất, PO), nhóm Zalo cá nhân đang dùng, chống e ngại lừa đảo, Viber | Chưa làm – ghi chú ở mục **GAP-INT-05** cuối file | PROPOSED – CHỜ THẢO LUẬN (anh, 2026-11-28) |
| GAP-HR-06 | Không có chỗ lưu **số ngày phép được hưởng / phép năm còn lại** của nhân viên | Màn chi tiết nhân viên (D-68) hiện "đã nghỉ trong năm theo loại", không tính phép còn lại | PROPOSED – BA/PO CONFIRM (2026-11-19) |
| GAP-HR-07 | Không có chỗ lưu **giấy khám sức khỏe định kỳ** của nhân viên (bắt buộc người làm bếp – ATTP); `MedicalExamination` thuộc phần bệnh nhân cũ, không dùng cho nhân viên | Tải giấy khám lên tab Tài liệu của nhân viên (`DocumentFile`, loại "Giấy khám sức khỏe", ngày hết hạn ghi trong ghi chú); chưa tự cảnh báo hết hạn | PROPOSED – BA/PO CONFIRM (2026-11-19) |
| GAP-REF-01 | (UAT 2026-11-21) Cột mã danh mục tham chiếu (loại suất, loại kho, kiểu bảo quản, loại NCC, loại bao bì, loại nghỉ, kênh / phân loại phản ánh…) trước đây gõ chữ tự do – màn hình và máy chủ không kiểm | Một nguồn `ReferenceCatalogs` (Thực thể.Cột → danh mục `ReferenceLists`): máy chủ kiểm Insert / Update chung (`ReferenceListFilter`) + nghiệp vụ riêng (Contract/Create, PackingOrder/RecordResult, PackagingLedger/Record, ContainerReturn/Record, CustomerComplaint/Create · Update); nhận mã hoặc nhãn → lưu mã; giá trị cũ ngoài danh mục giữ được khi không đổi. Giao diện: `MetaData/GetReferenceLists` trả `listColumn` → ô chọn. Thêm giá trị = sửa `appsettings.json` | ✅ Anh chốt 2026-11-22 |
| GAP-REF-02 | Giá trị đang dùng nhưng chưa có trong danh mục: loại kho `KITCHEN` (66 kho DB dev, seed, luồng mẫu) | Thêm `KITCHEN – Kho bếp` vào `ReferenceLists:WarehouseType` | ✅ Anh chốt 2026-11-22 |
| GAP-REF-03 | Kênh tiếp nhận / phân loại phản ánh khách hàng chưa có danh mục | Thêm `ReferenceLists:ComplaintChannel` (PHONE, ZALO, EMAIL, DIRECT, TELEGRAM, POD) và `ComplaintCategory` (QUALITY, SHORTAGE, LATE, HYGIENE, PACKAGING, SERVICE, OTHER) | ✅ Anh chốt 2026-11-22 |
| GAP-REF-04 | D-54 b cho loại khay / hộp nhận chữ tự do; nay phải chọn trong `ReferenceLists:PackagingType` (KHAY, HOP_GIU_NHIET, THUNG_GIU_NHIET). Dữ liệu cũ "[DEMO] hộp giữ nhiệt" (132 dòng DB dev) vẫn thu hồi / ghi sổ được vì khách đã có loại đó trong sổ | Thay D-54 b; khi có loại khay mới → thêm vào danh mục | ✅ Anh chốt 2026-11-22 |
| GAP-REF-05 | **Phân khúc khách (`Customer.Segment`): anh bỏ khỏi hệ thống 2026-11-22 (REF-2)** – gỡ khỏi API (CustomerRequest / CustomerViewModel / `uspCustomer_GetAll`), form, danh sách, hồ sơ 360; cột DB + thuộc tính entity sinh tự động giữ nguyên (không đổi lược đồ, dữ liệu cũ còn, không đọc / ghi). Còn: chưa có danh mục Hình thức phục vụ (`ContractMeal.ServiceType`); Vùng / Khu vực khách (`Customer.RegionId / AreaId`) – bảng Region / Area chưa có trong DB (script `AppDelicare/Database/02_Area_Region.sql` của nhánh develop CHƯA chạy) | Giữ ô nhập chữ; chờ BA chốt danh sách giá trị / chạy script bảng | OPEN |
| GAP-REF-06 | `ReferenceLists:CustomerType` (HOSPITAL / SCHOOL…) lệch D-63 (CustomerType = BUSINESS / INDIVIDUAL; ngành nghề ở `CustomerCatalogs.Industry`); `AdjustmentReason`, `QcResult` trùng hằng số trong code (*Status.cs) | Đã bỏ khỏi appsettings (REF-1) | ✅ Anh chốt 2026-11-22 |
| (thêm mới ở dưới) | | | |

Ngoài ra còn GAP-F / C / Q / RD trong `docs/reference/GAP_REGISTER.md` (từ giai đoạn phân tích).

## E. Việc frontend – **Claude Code làm (D-65)**, theo thứ tự ROADMAP
<!-- Mẫu: | FE-NN | màn hình / file Angular | việc cần đổi | lý do (API mới / thay đổi) | -->
| FE-BOT-1 | Hồ sơ cá nhân · hồ sơ nhân viên | Nút "Liên kết Telegram" (mã + link `t.me`) · "Cấp mã liên kết" cho nhân viên | D-62 f, BOT-1.2 |
| FE-BOT-2 | `int-channel`, `int-bot`, `int-identity`, `int-outbound`, hộp thư hội thoại | Màn quản trị kênh / bot / định danh / tin gửi (thử lại) / timeline | D-62, BOT-1.1, Catalog 216–220 |
| FE-BOT-3 | Màn in phiếu · QR cổng | Vẽ ảnh QR từ link `start=…` do BE trả | D-62 p12, BOT-1.7 |
| FE-UI-1 | `core/ui.js` UI.kpi · `css/app.css` · `crm-customer` (danh sách + hồ sơ 360) | Thẻ chỉ số kiểu mới cho mọi màn; 4 thẻ danh sách khách hàng; 4 thẻ hồ sơ 360 | D-64, UI-1 – **anh giao Claude Code làm** |
| FE-UI-2 | `crm-customer-360` (màn mới, sales.js) · ngăn xem nhanh khách hàng | Màn chi tiết khách hàng 360 theo D-66 | D-66, UI-2 – Claude Code làm (D-65) |
| FE-UI-3 | `scm-supplier-360` (màn mới, scm.js) · hộp Tổng quan NCC | Màn chi tiết nhà cung cấp theo D-67 | D-67, UI-3 – Claude Code làm (D-65) |
| FE-UI-4 | `adm-employee-360` (màn mới) · danh sách nhân viên | Màn chi tiết nhân viên theo D-68 | D-68, UI-4 – Claude Code làm (D-65) |
| FE-UI-2R | Tab Tổng quan `crm-customer-360`, `scm-supplier-360`, `adm-employee-360` + thành phần chung khối thông tin | Bố cục 1/3 – 2/3 + khối thông tin rút gọn theo D-69 | D-69, UI-2R – Claude Code làm (D-65) |
| FE-ORD-OPT-1 | `crm-order-week` (màn mới, sales.js) · `crm-order` · `menu-menu` · `menu-assignment` | Đăng ký suất tuần theo lựa chọn, dòng đơn hiện lựa chọn + set món, cờ thực đơn chung | D-74, ORD-OPT-1 – Claude Code làm (D-65) |
| FE-MA-2 | Form chung (`core/ui.js` UI.form, `core/store.js`) · mọi màn danh mục / chứng từ | Ô Mã của bảng nhóm G1 chỉ đọc "(tự sinh khi lưu)" theo API quy tắc mã; G2 kiểm chữ hoa không dấu, khóa sửa khi đã dùng; báo thành công sau API + hiện mã | D-63 k–l, MA-1 – **anh giao Claude Code làm** |
| FE-MA-1 | `crm-customer` (sales.js) · ô Mã mọi màn danh mục / chứng từ | Form khách hàng theo loại (BUSINESS / INDIVIDUAL), ẩn CIF, ô Mã chỉ đọc "(tự sinh khi lưu)", báo thành công sau khi API xác nhận + hiện mã | D-63, MA-1 – **anh giao Claude Code làm (D-63 l)** |
<!-- Các dòng FE-01 … FE-04 dưới đây ghép từ nhánh develop (17/11) – cần rà lại, nhiều việc đã làm ở main. -->
| FE-01 | `src/assets/delicare/js/modules/*` | Thao tác nghiệp vụ (duyệt, chuyển trạng thái, ghi sổ kho…) hiện đi qua `Update` chung của bảng. Nối sang action nghiệp vụ đã có: `Recipe/Submit·Approve·Reject·Lock·CreateVersion`, `InventoryTransaction/Reverse`, `StandardCost/Recalculate`, `CoreDataMergeConflict/Resolve`, `UserRole/SaveAccessAll·CopyFromUserGroup`, `ObjectMenu/SaveIsActive·UpdateOrder`, `User/ResetPassword·SaveIsActive`. | Backend kiểm tra quy tắc ở action riêng; `Update` chung bỏ qua cột NotInRequest (ApprovedAt, LockedAt…). |
| FE-02 | dữ liệu `ObjectMenu` | Tài khoản không phải admin chỉ thấy màn hình có `ObjectMenu.MetaLink = '#/<screen-id>'` được cấp quyền. Seed menu cũ đang là link Angular cũ (`dm-cong-ty`…) → cần seed lại theo screen-id của `catalog.js`. | Không seed thì nhóm thường chỉ thấy Dashboard. |
| FE-03 | `store.js` | Bảng lớn (đơn, dòng đơn, giao dịch kho) đang tải toàn bộ qua `GetAllData`. Khi dữ liệu thật lớn → chuyển sang `GetAll` phân trang / lọc theo ngày. | Hiệu năng. |
| FE-04 | `DocumentFile` | Chưa có API đọc danh sách (chỉ `Delete`) → màn hình tài liệu đang dùng DEMO. | Thiếu `GetAll` / `GetAllData`. |

## D. GAP mới phát sinh khi code (Claude Code ghi tiếp vào đây)

**GAP-FUEL-01 (DRV-KM-1, 22/12/2026) – `PROPOSED – BA/PO CONFIRM`:** báo cáo quãng đường & nhiên liệu cần (a) định mức lít / 100 km theo từng xe – bảng `Vehicle` chưa có cột; (b) giá nhiên liệu theo thời điểm; (c) chỗ lưu hóa đơn / phiếu đổ xăng (ngày, xe, lít, tiền, ảnh) để đối chiếu với km – chưa có bảng. **Cách tạm:** định mức + giá ở cấu hình `BusinessRules:Delivery` (`FuelLitersPer100Km`, `FuelLitersPer100KmByType` theo `Vehicle.VehicleType`, `FuelPricePerLiter`); chưa nhập hóa đơn xăng trong hệ thống (kế toán đối chiếu bằng tệp Excel xuất ra). **Đề xuất:** thêm cột `Vehicle.FuelLitersPer100Km` + bảng phiếu nhiên liệu khi anh duyệt. Chờ anh chốt cách thanh toán xăng (khoán theo km hay theo hóa đơn thực tế).
<!-- Mẫu: | GAP-XXX-NN | mô tả | cách tạm | PROPOSED – BA/PO CONFIRM | task |  -->
| Mã | Mô tả | Cách tạm | Trạng thái | Task |
|---|---|---|---|---|
| GAP-AUD-01 | `AuditChange` không có cột loại người thao tác (USER / SYSTEM / AGENT), mã agent, CorrelationId. | Ghi ở dòng đầu cột `Changes`: `- Actor: USER:<id> | CorrelationId: <id>`. | PROPOSED – BA/PO CONFIRM | T02 |
| GAP-AUD-02 | Job hệ thống cần một User dịch vụ để điền CreatedBy (cột `uniqueidentifier`). | Cấu hình `SystemUsers:JobUserId` (trống = job không được ghi). Tạo 1 bản ghi `User` dịch vụ khi làm T23. | PROPOSED – BA/PO CONFIRM | T02, T23 |
| GAP-IDEM-01 | `IntegrationLog` không có cột lưu body response → gửi lại cùng `Idempotency-Key` chỉ trả lại mã HTTP + `Idempotency-Replayed: true` + `originalTraceId`, không trả lại `data` (vd. Id vừa tạo). | Client tra lại bằng GET danh sách / mã. | PROPOSED – BA/PO CONFIRM | T03 |
| GAP-IDEM-02 | Hai request cùng key chạy song song: IntegrationLog là sổ chỉ ghi thêm (không có trạng thái "đang chạy"), không có UNIQUE trên key. | Khóa trong tiến trình (đủ cho 1 instance). Chạy nhiều instance: dùng `sp_getapplock` (T48). | PROPOSED | T03, T48 |
| GAP-API-01 | `If-Match` có bắt buộc cho PUT / DELETE không? | Hiện **không bắt buộc**: có gửi mà lệch → 409; không gửi → cho qua. | PROPOSED – BA/PO CONFIRM | T03 |
| GAP-HR-01 | `Shift.Status` chưa có danh mục; `Shift` có giờ bắt đầu = giờ kết thúc. | Status: `Active` / `Inactive` (mặc định Active); bắt đầu = kết thúc → 422 BUSINESS_RULE. | PROPOSED – BA/PO CONFIRM | T03, T21.1 |
| GAP-PERM-01 | `UserRole` không có cột quyền **duyệt** (cột "A" của ma trận ORG_STRUCTURE). | `[Permission(screen, Approve)]` kiểm tra nhóm của user ∈ `appsettings Permissions:ApproverGroups` theo cột ma trận (CodeGen in ra danh sách từ ORG_STRUCTURE). | PROPOSED – BA/PO CONFIRM | T07 |
| GAP-PERM-02 | Ma trận quyền chỉ có V / E / A / X. | Quy đổi: V → AllowAccess; **E → Add + Edit + Delete + Import**; X → Print + Export. Ghi chú trong ô (vd. "V (đề nghị xuất)") áp cho cả nhóm màn hình – tinh chỉnh từng màn khi UAT-1. | PROPOSED – BA/PO CONFIRM | T07 |
| GAP-PERM-03 | `UserGroup` không có cột Code. | `UserGroup.Name` = mã vai trò (CEO, OPS-SCM…, ORG_STRUCTURE mục 2). 20 nhóm cũ trong DB dev ("1"…"17", "123", "Administrator") **không xóa** – anh dọn khi UAT. → **APPROVED 2026-11-24 (D-124, UI-6.43):** thêm `UserGroup.Code` / `Description` / `GroupBlock`; mã chuyển sang Code, Name thành tên tiếng Việt. | APPROVED | T07, UI-6.43 |
| GAP-PERM-04 | Bảng không có màn hình riêng trong mockup (Patient, Person, DocumentFile, bảng hệ thống…). | Quyền theo màn `dbx-explorer` (Database Explorer). | PROPOSED – BA/PO CONFIRM | T07 |
| GAP-INV-01 | Bút toán đảo: loại giao dịch và số chứng từ. | `TransactionType = ADJUSTMENT`, `ReferenceType = REVERSAL`, `ReferenceId` = dòng gốc, `Reason` bắt buộc; số = số gốc + "-R" (mã chuẩn ở T11). Không đảo 2 lần, không đảo bút toán đảo; đảo phiếu nhập đã xuất bớt → 422 INSUFFICIENT_STOCK. Quyền: `Edit` trên `#/scm-inv-txn`. | PROPOSED – BA/PO CONFIRM | T08 |
| GAP-DEP-01 | DB staging mới cần schema + tài khoản admin ban đầu. | `Deploy-Database.ps1 -CreateSchemaIfEmpty` chạy **DDL chuẩn của PO** chỉ khi DB **rỗng** (không bao giờ sửa bảng có sẵn); admin tạo bằng `DB/seed/00_Admin_seed.sql`, mật khẩu truyền lúc chạy. Trên máy anh đã tạo `AppDelicare_Staging` (LocalDB) theo cách này. | PROPOSED – anh xác nhận cách dựng DB staging / UAT | T48.1 |
| GAP-API-02 | Quyền của API dropdown `/api/v1/meta/lookups/{table}`. | Chỉ cần đăng nhập (dropdown dùng chung nhiều màn; chỉ trả id / nhãn / mã / trạng thái). **Chặn** các bảng: User, UserClaim, UserRole, UserExternalIdentity, Person, AuditChange, IntegrationLog, LocationTracking, Inbound / OutboundMessage, BotConfiguration, CoreDataMergeConflict, Patient*, MedicalExamination, MedicineWarehouse, bảng _Legacy. Status NULL coi như Active. | PROPOSED – BA/PO CONFIRM | T10 |
| GAP-AUTH-01 | Refresh token (spec 3.1) không có bảng lưu. | **PROPOSED (2026-11-16, theo hướng anh: không thêm bảng):** refresh token **không lưu DB** – JWT ký riêng, hạn 7 ngày, chứa `sid` = dấu vân tay của `User.PassWord` + `IsActive`; `POST api/Authentication/Refresh` kiểm user còn hoạt động và dấu vân tay khớp → cấp access token mới. Đổi / reset mật khẩu hoặc khóa user ⇒ mọi refresh token cũ mất hiệu lực. Hạn chế: không thu hồi từng phiên riêng lẻ. | PROPOSED – anh xác nhận | BE2.7 |
| GAP-ADM-01 | Lý do khóa / mở tài khoản không có cột lưu. | Ghi log ứng dụng (Serilog, kèm người thao tác + CorrelationId); AuditChange ghi IsActive đổi. | PROPOSED | T45B.2 |
| GAP-ADM-02 | Chính sách mật khẩu. | Tối thiểu 8 ký tự; băm PBKDF2 (T48.0, D-29). **Đã làm ở T45R.8 (D-39):** mật khẩu tạm 12 ký tự (RNG mật mã, không 0 O 1 l I, có hoa / thường / số), hạn 24 giờ, lưu `PBKDF2T$<hết hạn unix>$100000$<salt>$<hash>`, trả **một lần** (Person/Insert, User/Insert, User/ResetPassword – chỉ admin); đăng nhập bằng mật khẩu tạm chỉ gọi được `User/ChangePassword`, `User/GetCurrent`, `Authentication/*`. | PROPOSED – BA/PO CONFIRM (chính sách độ dài / hạn) | T45B.2, T45R.8 |
| GAP-ADM-04 | Quy tắc tên đăng nhập (T45R.8, D-38). | Chữ thường không dấu, số, `. _ -`, 2–50 ký tự, không khoảng trắng; không trùng (không phân biệt hoa thường, bỏ qua tài khoản đã xóa mềm). Trống → tự sinh như cũ ("Phạm Văn Ngọc" → `ngocpv`, trùng → `ngocpv1`, `ngocpv2`…). Tên cũ trong DB không bị kiểm lại. | PROPOSED – BA/PO CONFIRM | T45R.8 |
| GAP-ADM-05 | `Person/Insert` không gửi `IsActive` (T45R.8). | Giữ hành vi cũ: tài khoản tạo kèm hồ sơ **chưa kích hoạt** (`IsActive = false`); form mới gửi rõ `IsActive`. Spec Catalog dòng 35 ghi `IsActive = 1` – anh chốt mặc định nào. `User/Insert` cũng dùng mật khẩu tạm (trước đây mật khẩu = tên đăng nhập) và trả `data` = tài khoản vừa tạo thay cho `true`. | PROPOSED – BA/PO CONFIRM | T45R.8 |
| GAP-ADM-03 | Không có cột liên kết `Employee` ↔ `Person` / `User`. **PROPOSED – BA/PO CONFIRM.** Pilot: chỉ điền sẵn form từ Employee, không lưu liên kết. R2: cân nhắc dùng `UserExternalIdentity` (có UserId + EmployeeId) hoặc thêm cột khi anh duyệt migration. | R2 |
| GAP-P1-01 | Công thức KPI NCC và khách. | onTimeRate = % phiếu nhập 90 ngày có ReceiptDate ≤ ExpectedDeliveryDate (thiếu thì ExpectedDate) của PO; rejectRate = Σ Rejected ÷ Σ Received 90 ngày; avgMealsPerDay7d = Σ Order.TotalQuantity (Delivered / Reconciled, MealDate 7 ngày) ÷ 7. Trạng thái đơn giao "đã kết thúc" (cho chặn ngừng điểm giao): DELIVERED / FAILED / Cancelled / Completed. | PROPOSED – BA/PO CONFIRM | T45B.3 |
| GAP-P2-01 | Duyệt công thức khi chưa có ApprovalService chung. | `submit` tạo ApprovalRequest (RECIPE_VERSION, Pending, số tạm RV-yyMMdd-HHmmssfff); `approve` / `reject` trên công thức – quyền Approve màn `#/menu-recipe` (nhóm duyệt thực đơn: CEO, COO). Chưa ghi ApprovalDecision / ApprovalStep. Thay bằng ApprovalService khi làm luồng duyệt chung. | PROPOSED – BA/PO CONFIRM | T45B.4 |
| GAP-P2-02 | Giá thành chuẩn khi khóa công thức. | MaterialCost = chi phí NVL / suất (Σ Quantity × giá NCC ưu tiên đang hiệu lực, quy đổi đơn vị) ÷ StandardOutputQty (mặc định 100); Labor / Overhead / suất = `BusinessRules:RecipeLaborCostPerServing` / `RecipeOverheadCostPerServing` (mặc định 0); TotalCost = CostPerServing = tổng. Chưa tính hao hụt hai tầng (BUSINESS_RULES mục 0). | PROPOSED – BA/PO CONFIRM | T45B.4 |
| GAP-P2-03 | Thứ tự tra đơn giá và "chồng hiệu lực". | Hợp đồng → khách (không gắn hợp đồng) → ContractMeal.UnitPrice; cùng nhóm ưu tiên dòng có MealType rồi EffectiveFrom mới nhất. Chồng hiệu lực xét giữa các chính sách Active cùng (CustomerId, ContractId, MealType) → 422. | PROPOSED | T45B.4 |
| GAP-MENU-01 | `MenuLine` không có cột "Lựa chọn" (Lựa chọn 1 / 2 / 3 của file menu thật). | Dùng `MenuLine.SequenceNo` = số lựa chọn (1–9, trống = 1); `SortOrder` = thứ tự món trong lựa chọn. Số suất dự kiến / thực tế theo lựa chọn chưa có chỗ lưu (đơn ghi theo loại suất). | ✅ Anh chốt 2026-11-22 (D-74 a: lựa chọn = set món, `SequenceNo` giữ nguyên) | T13 |
| GAP-ORD-01 | `OrderLine` không có cột điểm giao (spec 6.6 cho `deliveryLocationId` theo dòng). | **1 đơn = 1 điểm giao** (`Order.DeliveryLocationId`); mẫu tạo đơn trả từng điểm giao, frontend tạo 1 đơn / điểm. Chặn trùng đơn chưa hủy cùng (khách, điểm giao, ngày ăn). | PROPOSED – BA/PO CONFIRM | T13 |
| GAP-ORD-02 | Giờ chốt đơn và việc bị chặn sau giờ chốt (spec GAP-F-07: chưa có cột giờ chốt). | Giờ chốt ngày ăn D = 20:00 ngày D-1 (`BusinessRules:OrderCutoffHourPreviousDay`, giờ VN). Từ giờ chốt (≥): chặn tạo đơn, sửa số suất, gửi, xác nhận, hủy đơn Đã xác nhận; vẫn cho chốt (Lock), hủy đơn Nháp / Đã gửi. Nút `LockByMealDate` chỉ chạy khi đã tới giờ chốt, chỉ khóa đơn Đã xác nhận. **BE2.2:** sửa / thêm đơn sau giờ chốt qua duyệt `ORDER_CHANGE_AFTER_CUTOFF` (`Order/RequestChange`, `Order/Create` + `afterCutoffReason`) – D-51 (i), (j). | PROPOSED – BA/PO CONFIRM | T13, BE2.2 |
| GAP-ORD-03 | Cách tính "lệch suất > 30%". BUSINESS_RULES §2 nói so với trung bình 4 tuần cùng thứ của điểm giao; Pilot (ROADMAP P2) chỉ cần duyệt "đơn sửa lệch > 30%". | Pilot: chỉ xét khi sửa số suất đơn **Đã xác nhận**: lệch dòng = \|mới − cũ\| / cũ × 100; dòng bất kỳ > `PortionDeviationPctNeedApproval` (30, đúng 30% vẫn ghi ngay) → yêu cầu duyệt ORDER_DEVIATION kèm đề xuất, duyệt mới ghi. Nháp / Đã gửi sửa tự do. So với lịch sử 4 tuần → sau Pilot. | PROPOSED – BA/PO CONFIRM | T13 |
| GAP-MENU-02 | FC% (food cost) trên lịch tuần. | FC% = giá vốn NVL / suất ÷ giá bán / suất (chưa VAT) × 100, theo (loại suất, lựa chọn, thứ). Giá vốn món = công thức đang khóa (`Recipe.IsActive` + Locked), giá NCC ưu tiên tại ngày xem (`RecipeService.CalculateCostAsync`); món không có công thức tính 0 và đánh dấu chưa đủ. `MenuLine.PortionQty` chưa nhân vào giá vốn. Giá bán: nhập tay hoặc tra `PricePolicy/Resolve` theo khách. Cảnh báo khi > `KpiIngredientToRevenueMaxPct` (55). | PROPOSED – BA/PO CONFIRM | T13 |
| GAP-INV-02 | `MaterialIssue.ProductionOrderId` NOT NULL, nhưng Pilot P4 chưa có lệnh sản xuất (T17). | Phiếu xuất không gắn lệnh SX ghi `ProductionOrderId = 00000000-0000-0000-0000-000000000000`; có gửi Id thì phải tồn tại trong `ProductionOrder`. T17 sẽ luôn gắn lệnh / mẻ. **T17 (2026-11-16):** phiếu xuất cho mẻ (`ProductionBatch/CreateMaterialIssue`) luôn ghi `ProductionOrderId` thật + số mẻ trong `Note` (GAP-PRD-04); phiếu xuất tay ngoài sản xuất vẫn được dùng Guid rỗng. | PROPOSED – BA/PO CONFIRM | T16, T17 |
| GAP-INV-03 | `StockCountLine` không có cột "đã đếm" (phân biệt chưa đếm với đếm ra 0) và không có cột vị trí. | Khi tạo phiếu: mỗi (nguyên liệu, lô) đang có tồn = 1 dòng, `PhysicalQuantity` mặc định = `SystemQuantity` (chưa đếm coi như khớp); số đếm ghi qua `RecordCounts`. Điều chỉnh khi ghi sổ = chênh lệch đã ghi (tồn lúc tạo phiếu): thừa → vị trí đang giữ nhiều nhất của lô, thiếu → trừ lần lượt các vị trí. | PROPOSED – BA/PO CONFIRM | T16 |
| GAP-INV-04 | Kết quả QC nào chặn xuất; lô chưa có kết quả QC. | Chặn: `KHONG_DAT`, `REJECT`, `HOLD` (không phân biệt hoa thường) + lô `Status = OnHold / Expired` + `ExpiryDate < hôm nay` (giờ VN). `DAT`, `DAT_MOT_PHAN`, `PASS`, **trống** → xuất được (lô nhập tay / tồn đầu kỳ chưa qua QC). Lô QC `KHONG_DAT` / `REJECT` không sửa được thành đạt qua `MaterialLot/Update`. | PROPOSED – BA/PO CONFIRM | T16 |
| GAP-INV-05 | DDL đặt mặc định `InventoryPolicie.UseFefo = 0` (FIFO), D-24 nói mặc định FEFO. | Không có chính sách cho (kho, nguyên liệu) → **FEFO**; có chính sách → theo cột `UseFefo`. FEFO: hạn dùng tăng dần, rồi ngày nhận; FIFO: ngày nhận (`ReceivedDate`, trống = ngày tạo lô) tăng dần, rồi hạn dùng. Tồn không gắn lô xếp cuối. Cảnh báo khi chọn lô trong khi còn lô xuất được có hạn (FEFO) / ngày nhận (FIFO) sớm hơn theo ngày. Khi tạo chính sách tồn cho nguyên liệu có hạn dùng nên bật UseFefo. | PROPOSED – BA/PO CONFIRM | T16 |
| GAP-INV-06 | Duyệt kiểm kê lệch > 2% (BUSINESS_RULES §5) – Pilot hoãn. | Lệch dòng = \|thực tế − hệ thống\| / hệ thống × 100 (hệ thống 0 mà có lệch = 100%), tính khi trả về (GAP-C-06). Dòng bất kỳ > `StockCountVariancePctNeedApproval` (2) → chỉ **admin** (`User.IsAdmin`) ghi sổ được; ≤ 2% → người có quyền Sửa `scm-stockcount`. Dòng lệch phải có lý do. `ApprovedBy` / `ApprovedAt` = người ghi sổ. Trạng thái `PendingApproval` + duyệt STOCK_COUNT → sau Pilot. | **BE2.3 thay:** STOCK_COUNT qua engine 2 cấp, admin không ghi sổ thẳng (D-52 i) – PROPOSED | T16, BE2.3 |
| GAP-INV-07 | Điều chỉnh / chuyển kho tay không có bảng phiếu (spec GAP-F-03 / F-04) và chưa duyệt STOCK_ADJUSTMENT. | `InventoryTransaction/Adjust`: ADJUSTMENT, `ReferenceType = ManualAdjustment`, lý do bắt buộc, quyền Sửa `scm-inv-txn`, không duyệt (Pilot). `Transfer`: cặp TRANSFER_OUT / TRANSFER_IN, `ReferenceType = Transfer`, `ReferenceId` = GUID mới chung. Số chứng từ `PH-` (T11: thêm `InventoryTransaction.TransactionNumber / TransactionNo` vào nguồn MAX của loại Voucher). | **BE2.3:** Adjust qua duyệt STOCK_ADJUSTMENT (GAP-INV-12, D-52 h) – PROPOSED | T16, BE2.3 |
| GAP-INV-08 | Tạm giữ lô (spec 7.5: "khi giữ, AvailableQuantity của lô về 0"). | Không sửa `InventoryBalance` (chỉ tính từ sổ). `MaterialLot.Status` Available ⇄ OnHold (lý do nối vào `Note`); lô OnHold bị chặn xuất và tính vào "tồn bị chặn" (`GetSummary.blockedQuantity`), không vào `usableQuantity`. | PROPOSED – BA/PO CONFIRM | T16 |
| GAP-INV-09 | Đơn vị tính khi ghi sổ (InventoryBalance chỉ có 1 `UnitId`). | 1 dòng tồn = 1 đơn vị; sổ cái từ chối bút toán khác đơn vị dòng tồn (`UNIT_MISMATCH`). Đơn vị mặc định = đơn vị dòng tồn, chưa có thì `Ingredient.BaseUnitId` (cột cũ `BaseUomId`). Quy đổi qua `UomConversion` khi xuất → sau Pilot. | PROPOSED – BA/PO CONFIRM | T16 |
| GAP-INV-10 | Hủy phiếu xuất đã ghi sổ (STATUS_CATALOG: Draft → Issued → Cancelled). | `MaterialIssue/Cancel` (lý do bắt buộc): Nháp → Hủy; Đã xuất → ghi bút toán đảo (REVERSAL) cho mọi bút toán ISSUE của phiếu rồi Hủy. Dùng khi NL chưa dùng (bếp trả lại nguyên lô). | PROPOSED – BA/PO CONFIRM | T16 |
| GAP-INV-11 | Mức tồn trong `GetSummary` (spec 7.6 `level: critical / reorder / ok`). | Tính trên tồn **xuất được** (trừ lô bị chặn): critical = ≤ `CriticalLevel` hoặc < `MinimumStock` (cột cũ `MinStock`); reorder = ≤ `ReorderPoint` hoặc ≤ `SafetyStock`; còn lại ok. Lô sắp hết hạn = còn ≤ `ExpiryWarningDays` của chính sách (mặc định `BusinessRules:ExpiringLotDays` = 7) ngày. | PROPOSED – BA/PO CONFIRM | T16 |
| GAP-MRP-01 | `MaterialRequirement.ProductionPlanId` NOT NULL và bảng không có cột ngày; Pilot chưa có lập kế hoạch sản xuất (T17). | `MaterialRequirement/Calculate` tự tạo (nếu chưa có) **1 `ProductionPlan` Draft cho (ngày sản xuất, chi nhánh `OrganizationUnitId`), `ShiftId` trống**, số `KH-YYMMDD` (T11; chi nhánh thứ 2 cùng ngày → `KH-YYMMDD-2`), cùng `ProductionPlanLine` mỗi món (`PlannedQuantity` = số suất, `OrderLineId` = dòng đơn đầu tiên, Status Draft). Kế hoạch đã Approved trở đi → không tính lại. T17 lập kế hoạch theo ca dựa trên kế hoạch này. **Anh chốt 2026-11-16: kế hoạch nháp `KH-` theo NGÀY (không theo ca) – giữ như trên.** | ✅ Anh chốt 2026-11-16 | T14, T14.1 |
| GAP-MRP-02 | Không có cột lưu: tồn an toàn đã dùng, tồn bị chặn, số thiếu trước làm tròn, NCC gợi ý / giá / MOQ, liên kết dòng nhu cầu ↔ đề nghị mua, tóm tắt lần tính (người / giờ / kho / cảnh báo). `PurchaseRequestLine` không có cột NCC / đơn giá. | JSON trong `MaterialRequirement.Note` (từng nguyên liệu) và `ProductionPlan.Note` (tóm tắt lần tính, danh sách món + công thức, cảnh báo, Id đề nghị mua). Dòng đề nghị mua: NCC gợi ý ghi dạng chữ trong `PurchaseRequestLine.Note`; T15 (PR → PO) tra lại NCC ưu tiên. `RequirementNo` = số kế hoạch. | PROPOSED – BA/PO CONFIRM | T14 |
| GAP-MRP-03 | Số suất theo **lựa chọn** (Lựa chọn 1 / 2 / 3) không có chỗ lưu (GAP-MENU-01); đơn chỉ có số suất theo loại suất. | Số suất của dòng đơn **chia đều** cho các lựa chọn của thực đơn (MenuLine cùng `MealType`, `DayOfWeek` của ngày SX, nhóm theo `SequenceNo`); món có trong nhiều lựa chọn được cộng dồn. `MenuLine.PortionQty` chưa nhân vào (như GAP-MENU-02). Dòng đơn không gắn thực đơn / thực đơn không có món cho thứ đó → cảnh báo, bỏ qua. **Anh chốt 2026-11-16 (T14.1):** chia đều rồi cộng dự phòng **`BusinessRules:MrpOptionBufferPct` (mặc định 15%, 0 = tắt) cho mỗi lựa chọn**, chỉ khi thực đơn có ≥ 2 lựa chọn cho loại suất đó (100 suất, 2 lựa chọn → mỗi lựa chọn 50 × 1,15 = 57,5). Kết quả trả `listDish[].bufferPortions`. **Anh chốt 2026-11-16 (bổ sung):** món nằm trong nhiều lựa chọn (vd. cơm chung) không vượt quá số suất của dòng đơn → món có trong mọi lựa chọn không cộng dự phòng. Dài hạn (suất theo lựa chọn) → GAP-MRP-07. | ✅ Anh chốt 2026-11-16 (cả mức trần món chung) | T14, T14.1 |
| GAP-MRP-04 | `SupplierMaterial` không có cột quy cách đóng gói (bội số mua). | Số mua = max(số thiếu, MOQ `MinimumOrderQuantity` (cột cũ `MinimumOrderQty`) quy đổi từ đơn vị mua `PurchaseUomId` về đơn vị cơ sở), làm tròn lên 4 chữ số; không làm tròn theo bao / thùng. | PROPOSED – BA/PO CONFIRM | T14 |
| GAP-MRP-05 | Quy tắc tính nhu cầu (spec 7.1 dùng `Ingredient.YieldPercent`; BUSINESS_RULES §3 dùng (1 + hao hụt %); §0 nói hao hụt 2 tầng). | Pilot theo BUSINESS_RULES §3: nhu cầu = Σ định lượng × suất ÷ suất chuẩn (`Recipe.StandardOutputQty`, trống = `BusinessRules:RecipeStandardServings` 100) × (1 + hao hụt % / 100); hao hụt = `RecipeLine.WastePercent`, trống thì `Ingredient.StandardWastePercent`, trống = 0; quy đổi về `Ingredient.BaseUnitId` (cột cũ `BaseUomId`) qua UomConversion (thiếu quy đổi → cảnh báo, phần đó không tính, dòng `incomplete`). Chỉ đơn **Locked** của ngày (đơn Draft / Submitted / Confirmed → cảnh báo). Công thức: bản Locked / Obsolete có hiệu lực tại ngày SX (dùng `SnapshotJson`, thiếu thì dòng hiện tại) → bản Locked + IsActive → bản Approved mới nhất (cảnh báo) → không có (cảnh báo, bỏ món). Khả dụng = Σ `AvailableQuantity` (đã trừ giữ chỗ) của lô **không bị chặn tại ngày SX** (InventoryLotRules: hết hạn trước ngày SX, QC KHONG_DAT / REJECT / HOLD, tạm giữ), theo kho chọn / các kho của chi nhánh / mọi kho. `MaterialReservation` không đọc riêng (chưa nghiệp vụ nào ghi; tránh trừ 2 lần). Hàng sắp về (`ExpectedIncomingQuantity`) = 0 tới T15. NCC gợi ý: `SupplierMaterial` hiệu lực tại ngày SX, NCC / dòng không `Inactive`; ưu tiên `IsPreferred` → giá thấp → lead time ngắn; NCC cần nhiều ngày hơn số ngày còn lại → cảnh báo. **Anh chốt 2026-11-16:** (1) hao hụt giữ công thức số lượng × (1 + hao hụt %) theo BUSINESS_RULES §3; (2) chỉ đơn **Locked** được tính, đơn Confirmed (và Draft / Submitted) chỉ cảnh báo. Phần còn lại (chọn công thức, tồn khả dụng, NCC gợi ý) vẫn PROPOSED. | ✅ Anh chốt 2026-11-16 (hao hụt + chỉ đơn Locked); phần còn lại PROPOSED – BA/PO CONFIRM | T14 |
| GAP-MRP-06 | Tính lại cùng ngày và vòng đời đề nghị mua sinh tự động; người đề nghị. | Tính lại = cập nhật tại chỗ (không DELETE): dòng nhu cầu / dòng kế hoạch / dòng đề nghị mua theo nguyên liệu / món, dòng không còn → xóa mềm. Đề nghị mua của lần trước: **Draft** → cập nhật (giữ số PH-), hết thiếu → xóa mềm; **PendingApproval / Approved / Converted** → chặn tính lại; **Rejected / Cancelled** → lập đề nghị mới. `RequestedByEmployeeId` để trống (Employee không có cột liên kết User) – người lập = `CreatedBy`. Đơn hàng không có cột chi nhánh → `OrganizationUnitId` chỉ lọc kho và kế hoạch, đơn lấy toàn bộ (Pilot 1 bếp). Quyền `Calculate` = Sửa trên `scm-requirement` (theo `PermissionConvention`). **Anh chốt 2026-11-16 (T14.1):** đề nghị đã PendingApproval / Approved / Converted → Calculate **vẫn chặn**; thêm `POST MaterialRequirement/CalculateTopUp` lập đề nghị mua **bổ sung** Nháp `PH-` mới cho phần thiếu thêm (chi tiết GAP-MRP-08). | ✅ Anh chốt 2026-11-16 (chặn tính lại + tính bổ sung); phần còn lại PROPOSED – BA/PO CONFIRM | T14, T14.1 |
| GAP-MRP-07 | Số suất **theo từng lựa chọn** (khách đặt trước theo lựa chọn, hoặc tỉ lệ chọn lịch sử 4 tuần) không có cột lưu (`OrderLine` chỉ có số suất theo loại suất; GAP-MENU-01). | Tạm: chia đều + dự phòng `MrpOptionBufferPct` (GAP-MRP-03). **Release 2:** cần cột / bảng số suất theo lựa chọn (vd. trên dòng đơn) hoặc thống kê suất thực tế theo lựa chọn để lấy tỉ lệ 4 tuần – anh duyệt thiết kế DB trước. | ✅ Anh chốt 2026-11-22 – **làm ngay (D-74)**: cột `OrderLine.MenuOptionNo` – ROADMAP ORD-OPT-1 · **DONE 2026-11-22** (dòng theo lựa chọn tính đúng số; dòng cũ NULL vẫn GAP-MRP-03) | T14.1 |
| GAP-MRP-08 | Tính bổ sung (`CalculateTopUp`): đề nghị mua không có cột liên kết kế hoạch / cờ "bổ sung"; "đã đề nghị" tính thế nào khi hàng đã về. | Liên kết: `ProductionPlan.Note` JSON `TopUpPurchaseRequestIds`; Note đề nghị bổ sung bắt đầu **"BỔ SUNG – …"** + số đề nghị đã so. Dòng nhu cầu: `PurchaseQuantity` = Σ đã đề nghị + bổ sung; Note JSON thêm `requestedQuantity`, `topUpPurchaseRequestId / LineId`, `topUpSupplier`. **Anh chốt 2026-11-16: ý (1) và (3) dưới đây** (test `MrpTests.CalculateTopUp_subtracts_received_qc_passed_quantity_from_already_requested`); ý (2), (4), (5) và cảnh báo "thừa" do làm tròn MOQ vẫn *PROPOSED – BA/PO CONFIRM*: (1) "đã đề nghị" = Σ dòng các đề nghị **chưa Hủy / Từ chối** của kế hoạch (đề nghị chính + bổ sung trước, kể cả bổ sung còn Nháp) **trừ phần đã nhận đạt** (phiếu nhập Đã ghi sổ của PO lập từ các đề nghị đó – phần này đã nằm trong tồn xuất được, không trừ 2 lần); PO bị hủy không tự trừ (lập bổ sung tay nếu cần). (2) Chỉ cho tính bổ sung khi có ít nhất 1 đề nghị đã Chờ duyệt / Duyệt / Lập PO; đề nghị chính còn Nháp → dùng Calculate. (3) Kế hoạch đã có đề nghị bổ sung còn hiệu lực → Calculate chặn (tránh lập trùng). (4) Kế hoạch phải còn Nháp. (5) Nguyên liệu không còn nhu cầu giữ dòng với nhu cầu 0 (không xóa) + cảnh báo thừa. | ✅ Anh chốt 2026-11-16 (ý 1, 3); còn lại PROPOSED – BA/PO CONFIRM | T14.1, T15.1 |
| GAP-FORM-01 | Form (`[FromForm]`) đọc số / ngày theo văn hóa máy chủ: máy chủ vi-VN hiểu "12.5" thành 125. | Bọc `FormValueProviderFactory` / `JQueryFormValueProviderFactory` để luôn đọc form theo **InvariantCulture** (`WebApi/Infrastructure/InvariantFormValueProviders.cs`); dữ liệu ra (JSON, Excel) không đổi. Frontend gửi số dạng `12.5`, ngày `yyyy-MM-dd`. | Đã sửa (FE-2 follow-up) | T14 |
| GAP-PUR-01 | `PurchaseOrderLine` không có cột "đã nhận"; `GoodsReceiptLine` không có cột dòng PO. | Phiếu nhập khớp dòng PO **theo nguyên liệu** (mỗi nguyên liệu chỉ 1 dòng trên PO – ConvertToPurchaseOrder gộp, UpdateLines chặn trùng). Đã nhận = Σ `AcceptedQuantity` của phiếu **đã ghi sổ**; đang chờ = Σ `ReceivedQuantity` của phiếu chưa ghi sổ (không tính phiếu hủy); còn lại = đặt − đã nhận − đang chờ. Trạng thái PO sau ghi sổ: mọi dòng đã nhận ≥ đặt → Received; có dòng > 0 → PartiallyReceived. Hàng không đạt phải giao bù trên cùng PO. | PROPOSED – BA/PO CONFIRM | T15 |
| GAP-PUR-02 | STATUS_CATALOG PurchaseOrder không có trạng thái chờ duyệt; spec 7.3 chỉ cho nhận hàng khi Sent / PartiallyReceived. | Thêm `PendingApproval` (như PurchaseRequest); duyệt → Approved; **từ chối → về Draft** (lý do ghi Note) để sửa và gửi lại. PO Chờ duyệt không hủy được (người duyệt từ chối trước). Nhận hàng được khi **Approved / Sent / PartiallyReceived** (Pilot có thể không bấm "Đã gửi NCC"). Cancel: Draft / Approved / Sent chưa có phiếu nhập (trừ phiếu hủy); Close: PartiallyReceived / Received, không còn phiếu chưa ghi sổ. **Anh chốt 2026-11-16:** nhận hàng được khi PO Đã duyệt (chưa gửi NCC); từ chối → về Nháp. | ✅ Anh chốt 2026-11-16 (nhận khi Đã duyệt, từ chối → Nháp); phần còn lại PROPOSED – BA/PO CONFIRM | T15 |
| GAP-PUR-03 | Ngưỡng duyệt PO (D-11) và duyệt nhiều cấp. | Pilot: mọi PO 1 cấp qua engine T12 (`PURCHASE_ORDER`, màn `scm-po`); `BusinessRules:PurchaseOrderAutoApproveMaxAmount` (mặc định 0 = tắt) – tổng ≤ ngưỡng thì tự duyệt khi gửi; `PurchaseOrderDirectorApprovalAmount` (50 000 000) chỉ cảnh báo. Nội dung được duyệt (hash) = trạng thái + NCC + tổng tiền + dòng (nguyên liệu, số lượng, đơn vị, đơn giá). **Anh chốt 2026-11-16 (T15.1):** PO bắt buộc duyệt, ngưỡng cấu hình được; PO **≥** `PurchaseOrderDirectorApprovalAmount` (50 000 000) chỉ người có quyền mục `#/wf-inbox?type=scm-po-director` "Duyệt – Đơn mua hàng (Giám đốc)" duyệt được (seed CEO; admin luôn được); dưới ngưỡng = `#/wf-inbox?type=scm-po`. Vẫn 1 cấp. Engine: `IApprovalHandler` thêm `ApprovalScreenIds` + `RequiredScreenIdAsync(businessId)` (mặc định = `ScreenId`, handler cũ không đổi); `GetMyPending` / `Decide` kiểm theo mục của từng yêu cầu; `GetMyPending?type=scm-po` chỉ trả PO dưới ngưỡng, `type=scm-po-director` chỉ trả PO lớn. `PurchaseOrder/Approve` / `Reject` bỏ kiểm quyền cứng `scm-po` ở filter (engine kiểm) → người không có quyền nhận 400 "không có quyền duyệt" thay vì 403. PO lớn không bao giờ tự duyệt. | ✅ Anh chốt 2026-11-16 | T15, T15.1 |
| GAP-PUR-04 | Dung sai nhận vượt số đặt. | Mỗi dòng: nhận ≤ đặt × (1 + `BusinessRules:GoodsReceiptOverReceivePct` = 10%) − đã nhận − đang chờ. | ✅ Anh chốt 2026-11-16 (10%, cấu hình được) | T15 |
| GAP-PUR-05 | Phiếu nhập: STATUS_CATALOG không có trạng thái hủy; bảng không có cột số lô NCC riêng, cột nhiệt độ, cột thiết bị đo. | Thêm `Cancelled` (hủy phiếu chưa ghi sổ, lý do bắt buộc; không xóa phiếu). `GoodsReceiptLine.Quantity` = `ReceivedQuantity` (số theo chứng từ = số nhận); `GoodsReceiptLine.LotNumber` = **số lô của NCC**, lô nội bộ `NL-YYMMDD-<mã NCC>-NN` sinh lúc ghi sổ (`MaterialLot.LotNumber`, số lô NCC ghi vào `MaterialLot.Note`; NCC chưa có mã → hậu tố `NCC`); `LotId` = lô nội bộ. Nhiệt độ nhận lưu ở `QCInspectionLine.Temperature`, ghi `TemperatureLog` RECEIVING lúc ghi sổ (gắn `MaterialLotId`, `MeasuredAt` = ngày giờ nhận, `SourceChannel` MANUAL, chưa có mã thiết bị). `QCInspection.InspectionNumber` = số phiếu nhập. | PROPOSED – BA/PO CONFIRM | T15 |
| GAP-PUR-06 | ✅ **ĐÃ CHỐT 2026-11-16 (D-46): có duyệt đề nghị mua 2 cấp.** (Nội dung cũ:) Duyệt đề nghị mua (spec 7.2: 2 cấp) và cách lập PO từ đề nghị. | Pilot **không bắt buộc duyệt đề nghị mua**: `ConvertToPurchaseOrder` từ Nháp / Đã duyệt (kiểm soát ở bước duyệt PO). NCC mỗi nguyên liệu = bảng giá đang hiệu lực tại ngày cần hàng (ưu tiên → giá → lead time, như MRP); thiếu NCC → lỗi kèm tên. Số lượng quy đổi sang đơn vị mua của bảng giá (thiếu quy đổi → giữ đơn vị đề nghị + cảnh báo); dưới MOQ / chưa có giá → cảnh báo, không chặn. `ExpectedDeliveryDate` = ngày cần của đề nghị (spec ghi "RequiredDate − LeadTimeDays" – hiểu là hạn đặt, không lưu). Đề nghị tay: số `PH-`, dòng sửa được khi Nháp. | ✅ D-46 – **đã làm ở BE2.3** (Submit → scm-pr-l1 → scm-pr-l2; Convert chỉ Đã duyệt) | T15, BE2.3 |
| GAP-PUR-07 | Mẫu in Đơn đặt hàng: chưa có cột VAT (SupplierMaterial / PurchaseOrderLine), PO không có cột công ty / kho giao. | In giá **chưa VAT** (như cột của mẫu thật); pháp nhân = công ty đầu tiên trong bảng `Company`; nơi giao = "Tại kho &lt;tên công ty&gt;"; SĐT nhận hàng = SĐT công ty. VAT theo NCC (mẫu thật có "% VAT") → cần cột / bảng mới nếu muốn in. **T15.1 (anh chốt phương án A 2026-11-16):** in thêm cột % VAT + tiền VAT mỗi dòng và chân bảng tổng chưa VAT / VAT / gồm VAT, % lấy từ cấu hình `BusinessRules:PurchaseVat` (không lưu DB) – xem GAP-PUR-09. | VAT: ✅ phương án A (2026-11-16); công ty / kho giao: PROPOSED – BA/PO CONFIRM | T15, T15.1 |
| GAP-PUR-08 | Quy tắc QC đầu vào (BUSINESS_RULES §4, spec 9.1) chưa chốt chi tiết. | Kết quả lưu mã **DAT / DAT_MOT_PHAN / KHONG_DAT** (D-10) ở `QCInspectionLine.Result`, `GoodsReceiptLine.QualityStatus`, `QCInspection.Result` (tất cả DAT → DAT, tất cả KHONG_DAT → KHONG_DAT, còn lại DAT_MOT_PHAN), `MaterialLot.QcStatus`; API nhận cả PASS / HOLD / REJECT và quy đổi. DAT_MOT_PHAN: 0 &lt; số đạt &lt; số nhận + nhận xét bắt buộc; KHONG_DAT: nhận xét bắt buộc. HSD trước ngày nhận → chỉ KHONG_DAT. ~~Ngưỡng `ReceivingTempMaxC`~~ → **T15.1 (anh chốt 2026-11-16) nhiệt độ nhận 3 vùng `BusinessRules:ReceivingTemp`**: CHILLED ≤ 5 °C nhận / 5 < t ≤ 8 có điều kiện / > 8 loại; FROZEN ≤ −18 nhận / −18 < t ≤ −15 có điều kiện + bắt buộc `noThawConfirmed` ("không có dấu hiệu rã đông") / > −15 loại; DRY / AMBIENT (kiểu không có trong cấu hình) không kiểm. Kết luận DAT / DAT_MOT_PHAN: hàng mát / đông lạnh **chưa có nhiệt độ → lỗi** (KHONG_DAT vẫn được); vùng loại → lỗi (chỉ KHONG_DAT, có lý do cũng không nhận → không tồn, lô OnHold, sự cố NCC); vùng có điều kiện → bắt buộc lý do (ghi `TemperatureLog.CorrectiveAction`), dòng QC + lô đánh dấu "ưu tiên dùng trước" (GAP-PUR-10) và **luôn tạo sự cố NCC TEMPERATURE** (kể cả dòng DAT). Nguyên liệu `QcRequired = false` chỉ tự DAT khi nhiệt độ vùng nhận / không kiểm. `TemperatureLog.MaxAllowedC` = AcceptMax, `IsWithinRange` = t ≤ AcceptMax. Ghi sổ: **chỉ nhập phần đạt**; dòng KHONG_DAT vẫn tạo lô (truy xuất / trả NCC) với `Status = OnHold`, QC KHONG_DAT, không có tồn → xuất kho bị chặn (InventoryLotRules). Phần không đạt không ghi sổ (trả NCC ngay khi nhận – chưa có chứng từ trả hàng). 1 `SupplierIssue` / phiếu khi có dòng DAT_MOT_PHAN / KHONG_DAT: `IssueType` TEMPERATURE (có dòng vượt nhiệt độ) hoặc QUALITY, `Severity` High nếu có KHONG_DAT (còn lại Medium), `DueAt` = ghi sổ + `SupplierIssueDueDays` (2), mô tả liệt kê lô (bảng không có cột lô). Nguyên liệu `QcRequired = false` → dòng tự DAT. Danh mục `ReferenceLists:QcResult` đổi sang DAT / DAT_MOT_PHAN / KHONG_DAT. | ✅ Anh chốt 2026-11-16 (nhiệt độ 3 vùng; hàng không đạt không nhập kho); phần còn lại PROPOSED – BA/PO CONFIRM | T15, T15.1 |
| GAP-PUR-09 | VAT mua hàng không có cột: `SupplierMaterial.VatRate`, `PurchaseOrderLine.VatRate` / `VatAmount`, `PurchaseOrder.VatAmount` / `TotalAmountInclVat`. | **Phương án A (anh chốt 2026-11-16):** không lưu; tính khi đọc / in theo `BusinessRules:PurchaseVat` (`DefaultPct` 8; `ByIngredientCategoryCode` mã `IngredientCategorie.Code` → %, không khớp thì xét nhóm cha tới 5 cấp, rồi mặc định). Tiền VAT dòng = thành tiền × % / 100 làm tròn đồng (0,5 lên). `PurchaseOrder/GetDetail` trả `listLine[].vatPct / vatAmount / amountInclVat`, `subtotalAmount / vatAmount / totalAmountInclVat`; `ExportOrder` in cột % VAT, Tiền VAT + 3 dòng tổng. `PurchaseOrder.TotalAmount` vẫn = tổng chưa VAT. *PROPOSED – BA/PO CONFIRM:* bảng % theo nhóm (vd. rau củ tươi `RAU` 5%) – để trống trong appsettings tới khi anh cho mã nhóm thật. Dài hạn (VAT theo NCC / hóa đơn, lưu trên PO) → **R2, cần anh duyệt migration thêm cột**. | Phương án A ✅; cột DB → R2 (chờ anh duyệt migration) | T15.1 |
| GAP-PUR-10 | Lô nhận có điều kiện nhiệt độ cần cờ "ưu tiên dùng trước"; `MaterialLot` / `QCInspectionLine` không có cột ưu tiên / xác nhận rã đông. | Ghi chuỗi `[UU_TIEN_DUNG_TRUOC] Nhận có điều kiện: nhiệt độ … – ưu tiên dùng trước[; đã xác nhận không có dấu hiệu rã đông]` vào `QCInspectionLine.Note` (lúc kết luận) và nối vào `MaterialLot.Note` (lúc ghi sổ); `GoodsReceipt/GetDetail` trả `useFirst`. Xuất kho FEFO **chưa** tự ưu tiên lô này (MaterialIssue thuộc T17 – để sau; kho nhìn Note / cờ `useFirst`). | PROPOSED – BA/PO CONFIRM | T15.1 |
| GAP-PRD-01 | Kế hoạch MRP (T14) theo **ngày**, không theo ca (`ProductionPlan.ShiftId` trống – MRP tìm kế hoạch neo theo `ShiftId IS NULL`); spec 8.1 muốn mỗi ca 1 kế hoạch. | ~~Pilot 1 ca~~ → **T17.1 (anh chốt 2026-11-16): Pilot 4 ca / ngày, kế hoạch MRP vẫn 1 `KH-` / ngày** (không ghi `ShiftId` lên kế hoạch). `ProductionPlan/Release` chia số phần từng dòng món theo ca (tỉ lệ suất của món trong ca, tính như MRP trên đơn Đã chốt / Đang SX; `OrderLine.ShiftId`, chưa gán ca → `ProductionDefaultShiftCode`; món không có trong đơn → ca mặc định) → mỗi ca: lệnh SX `PH-` theo món (`ShiftId` = ca) + mẻ `ME-yyMMdd-<ca>-NN`, lịch ngược riêng. `ShiftId` gửi lên = chỉ phát hành ca đó. Ca đã phát hành = có lệnh SX của kế hoạch gắn ca (không cột trạng thái theo ca); kế hoạch giữ Đã duyệt tới khi mọi ca có nhu cầu đã phát hành; dòng kế hoạch Released khi mọi ca của món đã phát hành (`ShiftId` chỉ khi món thuộc 1 ca). Đơn Đã chốt có dòng thuộc ca vừa phát hành (dòng chưa gán ca = ca mặc định) → `InProduction`. `GetDetail.listShift` / `listLine[].listShift`. | ✅ Anh chốt 2026-11-16 (4 ca, KH- theo ngày, tách theo ca khi phát hành); cách chia số phần + trạng thái từng ca: PROPOSED – BA/PO CONFIRM | T17, T17.1 |
| GAP-PRD-03 | `ProductionBatche` không có cặp cột giờ kế hoạch / giờ thực tế riêng và không có cột ghi chú. | `StartDate` (NOT NULL) / `EndDate` = **giờ kế hoạch** (lịch ngược); `StartTime` / `EndTime` = **giờ thực tế** (Start / Finish). Lệnh SX: `PlannedStartDate` + `StartTime` / `EndTime` = kế hoạch, `ActualStartDate` / `ActualEndDate` = thực tế; giờ xuất bếp + nguồn ghi trong `ProductionOrder.Note`. Lý do QC lưu ở `ProductionOutput.Remark` / `MealWasteRecord.Reason`. | PROPOSED – BA/PO CONFIRM | T17 |
| GAP-PRD-04 | `MaterialIssue` chỉ có `ProductionOrderId`, không có cột mẻ. | Phiếu xuất cho mẻ gắn lệnh SX thật + `Note` bắt đầu "Mẻ ME-…"; nhận diện phiếu của mẻ = cùng lệnh + `Note` chứa số mẻ. Mỗi mẻ 1 phiếu tự động (Nháp / Đã xuất); xuất thêm qua `MaterialIssue/Create`. Giữ chỗ `MaterialReservation` lúc phát hành (spec 8.1 bước 4) → sau Pilot. | PROPOSED – BA/PO CONFIRM | T17 |
| GAP-PRD-05 | Mã đo và ngưỡng nhiệt độ lõi: BUSINESS_RULES §6 = `CORE`, ≥ 70 °C; spec 8.3 / 9.3 = `CORE_TEMP`, 75 °C. | Theo BUSINESS_RULES (D-10): `MeasurementType = CORE`, ngưỡng `BusinessRules:CoreTempMinC` = 70 °C, `IsWithinRange` tính ở server, dưới ngưỡng **bắt buộc** `CorrectiveAction`. **Lần đo gần nhất** của mẻ quyết định: < 70 °C hoặc chưa đo → chặn đạt QC (`Release`) và **chặn đóng gói** (`Pack` kiểm lại). Ghi được ở Đang nấu / Chờ QC / Đạt (đo lại trước khi đóng gói). | PROPOSED – BA/PO CONFIRM | T17 |
| GAP-PRD-06 | `ProductionPlan` không có cột người / giờ duyệt. | `ProductionPlan/Approve` (1 cấp, quyền Duyệt mục "Duyệt – Kế hoạch sản xuất" `#/wf-inbox?type=prod-plan`, không qua ApprovalRequest) – người / giờ duyệt = `ModifiedBy` / `ModifiedDate` + AuditChange. `Note` của kế hoạch là JSON kết quả MRP – không ghi đè. Phát hành chuyển đơn Đã chốt → Đang sản xuất; lệnh SX mã `PH-`. | ✅ Anh chốt 2026-11-16 (duyệt 1 cấp trực tiếp; Released → đơn InProduction; lệnh SX `PH-`) | T17, T17.1 |
| GAP-PRD-07 | Quy tắc lịch ngược (BUSINESS_RULES §6: "giờ xuất bếp = giờ chốt giao của điểm giao − 60′"; số mẻ theo năng lực dây chuyền). Không có cột giờ chốt giao riêng, không có thời gian chia suất / đóng gói, không có phân công món → dây chuyền (spec GAP-C-04). | Giờ chốt giao = `CustomerDeliveryLocation.DeliveryWindowFrom` sớm nhất của đơn Đã chốt trong ngày **thuộc ca** (T17.1: tính riêng từng ca; dòng chưa gán ca = ca mặc định; đơn có dòng ở ≥ 2 ca không dùng khung giờ – PROPOSED), không có → `Shift.StartTime`; xuất bếp = giờ đó − `TransportMinutesBeforeCutoff` (60′), hoặc nhập tay `DispatchTime` (chỉ khi phát hành 1 ca). Mẻ cuối mỗi món xong lúc xuất bếp − `ProductionPackingMinutes` (30′). Số mẻ N = ⌈phần ÷ `CapacityMealPerBatch`⌉ của **1 dây chuyền chọn khi phát hành** (không chọn → 1 mẻ / món), **chia đều** (T17.1: phần nguyên chia đều, các mẻ đầu nhận phần dư, phần lẻ thập phân vào mẻ cuối – 250 / 100 → 84, 83, 83); mỗi mẻ `MinutesPerBatch` (trống → `ProductionDefaultMinutesPerBatch` 60′); mẻ của 1 món nối tiếp, các món **song song**. Mã mẻ theo ca, theo giờ bắt đầu rồi tên món. | ✅ Anh chốt 2026-11-16 (xuất bếp = giờ giao sớm nhất − 60′, đóng gói 30′, món song song, chia mẻ đều) | T17, T17.1 |
| GAP-PRD-08 | Điều kiện ATTP để mẻ đạt / đóng gói; lưu mẫu; công đoạn theo tổ. | Đạt QC cần: nhiệt độ lõi gần nhất ≥ 70 °C + **đã lưu mẫu** (`BusinessRules:ProductionRequireSampleBeforeRelease` = true; `FoodSafetyChecklistResult` mục `SAMPLE_RETAINED` của bộ `PRD_BATCH` – seed `DB/seed/FoodSafetyChecklist_seed.sql`) + đã ghi sản lượng. Loại mẻ → toàn bộ số nấu thành hao hụt `QC_REJECT`. Lệnh SX hoàn thành khi mọi mẻ Đã đóng gói / Không đạt; kế hoạch hoàn thành khi mọi lệnh hoàn thành. Công đoạn theo tổ (Sơ chế → Nấu → Chia suất, `KitchenWorkstationId`) → `DEFERRED(PILOT)`; Pilot chỉ ghi trạm bếp của mẻ. Đóng gói chưa sinh `PackingOrder` (T19 / T47B.2). **Lưu mẫu: thay bằng D-42** (bắt buộc trước khi giao, không phải trước khi đạt QC); T17.1: mẻ Đã đóng gói chưa lưu mẫu có `recordSampleRetained` trong `allowedActions`. | Lưu mẫu ✅ anh chốt 2026-11-16 (D-42); phần còn lại PROPOSED – BA/PO CONFIRM | T17, T17.1 |
| GAP-DLV-01 | `TemperatureLog` không có cột chuyến / điểm dừng / đơn giao (chỉ kho, lô, mẻ). | Nhiệt độ giao ghi **2 nơi** (BUSINESS_RULES §7): `TemperatureLog` `MeasurementType = DELIVERY` (MinAllowedC = `DeliveryTempMinC` 60 °C, `IsWithinRange` tính ở server, `CorrectiveAction` bắt buộc khi dưới ngưỡng, `RecordedBy`) + `DeliveryEvent` `EventType = TEMP_CHECK` (chuyến / điểm / đơn giao, `TemperatureC`); liên kết bằng `DeliveryEvent.ExternalEventId = "TemperatureLog:<Id>"`. `DeliveryStopId` trống = nhiệt độ **xuất phát**, có = nhiệt độ **bàn giao**. Chặn theo **lần đo gần nhất** (cùng giây – cột datetime2(0) – lấy lần thấp nhất). CRUD `DeliveryEvent/Insert` bị chặn để không ghi giả nhiệt độ đạt. | PROPOSED – BA/PO CONFIRM | T19 |
| GAP-DLV-02 | `DeliveryOrder.Status` không có trong STATUS_CATALOG; DeliveryExecution / DeliveryLoading (bước xếp hàng, spec 10.2 load) trùng vai trò với điểm dừng. | Đơn giao: `Planned → InTransit → Delivered / Failed` (đi cùng điểm dừng; Failed = hết hiệu lực, đơn hàng được xếp chuyến lại). Pilot **không dùng** DeliveryExecution / DeliveryLoading và trạng thái chuyến `Loading` (Dispatch nhận cả Planned / Loading) – sau Pilot. 1 đơn hàng = 1 đơn giao = 1 điểm dừng (GAP-ORD-01); tách đơn giao / chuyển chuyến tay → sau Pilot. **BE2.1 (2026-11-17):** đã dùng DeliveryLoading + DeliveryExecution + trạng thái chuyến Loading (xếp hàng bắt buộc trước khi xuất phát – D-50 (b)); đơn giao thêm `Cancelled`; 1 đơn hàng nhiều đơn giao (lập tay / tách / gán – chuyển chuyến / hủy – D-50 (c), GAP-DLV-08). | PROPOSED – BA/PO CONFIRM | T19, BE2.1 |
| GAP-DLV-03 | Điều kiện sản xuất trước khi xuất chuyến: mẻ không gắn đơn hàng (chỉ gắn lệnh SX → kế hoạch theo ngày), chưa có `PackingOrder`. | Mẻ "phục vụ chuyến" = mẻ của lệnh SX thuộc kế hoạch có `ProductionDate` = ngày giao, lệnh SX cùng ca với dòng đơn trên chuyến (lệnh / dòng không có ca → lấy hết). Chặn xuất phát khi: chưa có mẻ, còn mẻ chưa Đã đóng gói / Không đạt (`BusinessRules:DeliveryRequirePackedBatches` = true), mẻ (không bị loại) chưa lưu mẫu (D-42), nhiệt độ xuất phát gần nhất < 60 °C / chưa đo. Lập chuyến chỉ **cảnh báo**. | PROPOSED – BA/PO CONFIRM | T19 |
| GAP-DLV-04 | `DeliveryRoute` không có cột ca (`ShiftId`) và cột điểm đầu / cuối. | Ca của chuyến suy ra từ `OrderLine.ShiftId` của các đơn trên chuyến; tên chuyến mặc định "Chuyến <CA> dd/MM – xe <mã>". Giờ xuất phát kế hoạch = giờ giao sớm nhất (`DeliveryWindowFrom`) − `TransportMinutesBeforeCutoff` (60′). Xe `Status` = Maintenance / Inactive → không xếp chuyến (PROPOSED). Tài xế = `Employee` (LOGICAL_RELATIONS). | PROPOSED – BA/PO CONFIRM | T19 |
| GAP-DLV-05 | Đối soát: không có cột suất trả về / hủy / nhận khi bàn giao / cơ sở tính tiền; mẻ không gắn đơn nên không tính được `ProducedQty` / `PackedQty`. | `AcceptedQuantity` = **suất thực tế phục vụ** (khách xác nhận, ≤ Σ suất nhận trên POD); `DeliveredQuantity` = Σ POD giao; `VarianceQty` = phục vụ − đặt, `VariancePercent` = ÷ đặt × 100 (2 số lẻ); Khớp khi chênh 0. `FinalAmount` = giá trị đơn × số suất tính tiền ÷ suất đặt (làm tròn đồng); số suất tính tiền theo `BusinessRules:ReconciliationBillingBasis` (mặc định `SERVED` theo spec 6.7; ORDERED / DELIVERED / ACCEPTED chọn được). Trả về / hủy / suất nhận POD / cơ sở tính tiền lưu JSON trong `OrderReconciliation.Note`. **`ProducedQty` / `PackedQty` (UAT 2026-11-22):** tính từ liên kết có sẵn (`ProductionPlanLine.OrderLineId`, `PackingOrder.OrderId`) – `ReconciliationChain`: mẻ nấu chung nhiều đơn chia theo tỷ lệ suất kế hoạch; đóng gói = lệnh đóng gói gắn đơn + mẻ đóng gói thẳng chia tỷ lệ; 1 suất = đủ món của loại suất (lấy món ít nhất); lưu khi Ghi suất / Chốt, bản cũ tính khi xem (✅ anh chốt 2026-11-22). Đóng đối soát có \|chênh lệch\| > `ReconciliationVarianceRemarkPct` (1%) phải ghi chú. | PROPOSED – BA/PO CONFIRM | T19 |
| GAP-DLV-06 | `CustomerComplaint` không có cột mẻ nấu / điểm dừng; `Severity` mặc định SQL `Medium` khác BUSINESS_RULES (HIGH / MEDIUM / LOW). | Điểm dừng → suy ra đơn giao + chuyến + đơn hàng; mẻ ghi vào mô tả "[Mẻ ME-…]". Mức độ lưu `High / Medium / Low` (khớp mặc định SQL), tra `ComplaintSlaHours` không phân biệt hoa / thường; `SlaDueAt` = lúc nhận + 4 / 24 / 72 giờ; `AssignedTo` = `User.Id`. Bàn giao có suất bị từ chối → tự tạo phản ánh `POD / SHORTAGE / Medium` (`BusinessRules:DeliveryAutoComplaintOnRejected`). Cảnh báo / leo thang quá hạn tự động → sau Pilot (T23). | PROPOSED – BA/PO CONFIRM | T19 |
| GAP-DLV-07 | Chưa có mẫu thật "Biên bản giao hàng / phiếu chuyến". | `DeliveryRoute/ExportDeliveryNote` (.xlsx) bố cục đề xuất: pháp nhân, số chuyến, ngày, xe, tài xế, nhiệt độ xuất phát; bảng điểm dừng (khách, điểm giao, địa chỉ, đơn, suất kế hoạch, giờ dự kiến, nhiệt độ bàn giao, suất giao / nhận, người nhận, ký nhận); chữ ký Điều phối / Tài xế / Khách. Anh gửi mẫu thật thì sửa theo. | PROPOSED – BA/PO CONFIRM | T19 |
| GAP-DOC-01 | (T50R1) Số đơn giao `PH-` sinh theo **ngày giao** (`PH-261126-0001`), các chứng từ `PH-` khác theo **ngày lập** – hai cách dùng chung dãy PH- theo ngày. Hai lần đo nhiệt độ trong cùng 1 giây: lấy lần **thấp nhất** (an toàn). | Giữ như T19 / T11 đã cài (không đổi code). | PROPOSED – BA/PO CONFIRM | T19, T50R1 |
| GAP-DLV-08 | (BE2.1) `DeliveryOrder` không có cột số suất / dòng đơn giao (đơn giao lập tay / tách chưa gán chuyến không có chỗ lưu số suất). | Tag `[SUAT:n]` ở đầu `DeliveryOrder.Note` (`DeliveryRules.TaggedMeals / WithMeals / NoteText`); đã gán chuyến → `DeliveryStop.PlannedMealQty` (tag cập nhật song song). Σ suất đơn giao còn hiệu lực (Kế hoạch / Đang giao / Đã giao) ≤ tổng suất đơn hàng; dòng đơn chỉ kiểm từng dòng. Đơn hàng → Đã giao khi không còn suất chưa lập đơn giao và mọi đơn giao còn hiệu lực đã giao. Xem D-50 (c). | PROPOSED – BA/PO CONFIRM (cột thật cần anh duyệt migration) | BE2.1 |
| GAP-DLV-09 | (BE2.1) Không có cột khu vực cho điểm giao (lập chuyến "byArea"). | `Customer.AreaId` → quận / huyện / thị xã / TP. trong địa chỉ điểm giao → phần cuối địa chỉ (`DeliveryRules.AreaOf`). Xem D-50 (d). | PROPOSED – BA/PO CONFIRM | BE2.1 |
| GAP-DLV-10 | (BE2.1) DDL có `UQ_DeliveryStop_Route_Sequence` UNIQUE (DeliveryRouteId, SequenceNo) **tính cả dòng đã xóa mềm**. | Đổi thứ tự / gỡ điểm dừng: lưu 2 bước qua số âm tạm; điểm bị gỡ (xóa mềm) giữ số âm để giải phóng số (`DeliveryRules.ResequenceAsync`). Đã kiểm trên SQL Server (`FlowGapSqlServerTests`). Không đổi DDL. | Đã cài (không cần anh) | BE2.1 |
| GAP-PCK-01 | (BE2.1) Mẻ không gắn đơn hàng – lệnh đóng gói "sinh từ mẻ" phải tự chia số phần cho đơn. | Chia theo tỉ lệ suất món của đơn Đã chốt / Đang SX cùng ngày + ca (`ProductionRules.DishDemandsAsync`, phần dư lớn nhất); mẻ chia hết + mọi lệnh xong → mẻ Đã đóng gói; Pack thẳng chặn khi còn lệnh chưa xong. Xem D-50 (e). | PROPOSED – BA/PO CONFIRM | BE2.1 |
| GAP-APR-01 | (BE2.1) STATUS_CATALOG `ApprovalRequest` / `ApprovalStep` không có trạng thái hủy. | `Cancelled` + `ApprovalDecision` `CANCEL`; bản ghi nghiệp vụ về Nháp qua handler. Xem D-50 (f). | PROPOSED – BA/PO CONFIRM | BE2.1 |
| GAP-MRP-09 | (BE2.1) Làm tròn số đề nghị mua có dự phòng (spec: ceil). | Làm tròn lên 4 số lẻ; dự phòng không lưu (Calculate chạy lại bỏ dự phòng). Xem D-50 (g). | PROPOSED – BA/PO CONFIRM | BE2.1 |
| GAP-TRC-01 | (BE2.1) Truy xuất mẻ → đơn khi mẻ đóng gói thẳng (không lệnh đóng gói); mẻ ↔ phiếu xuất chỉ qua số mẻ trong `MaterialIssue.Note`. | Suy ra theo ngày + ca + món, `inferred = true`; số mẻ không có trong Note → mọi mẻ của lệnh SX (suy luận). Xem D-50 (h). | PROPOSED – BA/PO CONFIRM | BE2.1 |
| GAP-QA-02 | (BE2.1) Nhật ký nhiệt độ tự do: chưa có danh mục loại đo, ngưỡng ngoài khu kho. | `ReferenceLists:TemperatureMeasurementType`; ngưỡng = `StorageZone.TemperatureMin / Max` (vị trí → khu), `HOT_HOLDING` ≥ `DeliveryTempMinC`; CORE / DELIVERY / RECEIVING chỉ qua nghiệp vụ; ngoài ngưỡng thiếu khắc phục → lưu + cảnh báo. Xem D-50 (h). | PROPOSED – BA/PO CONFIRM | BE2.1 |
| GAP-CTR-01 | (BE2.2) Không có mẫu số hợp đồng (BUSINESS_RULES §11). | `HD-YYMMDD-NNN` khi trống, giữ số client gửi (không trùng). Xem D-51 (a). | PROPOSED – BA/PO CONFIRM | BE2.2 |
| GAP-FC-01 | (BE2.2) `Forecast` không có cột "bản hiện hành" / mức chia theo điểm. | Bản hiệu lực = Đã công bố có `VersionNo` lớn nhất mỗi khóa (khách, điểm, ngày, ca, loại suất); dự báo cấp khách chia đều cho điểm chưa có dự báo riêng. Xem D-51 (e), (f). | PROPOSED – BA/PO CONFIRM | BE2.2 |
| GAP-APR-02 | (BE2.3) `ApprovalStep` không có cột mục quyền của cấp; không có bảng mẫu quy trình (GAP-F-08). | Quy trình lấy từ `BusinessRules:ApprovalSteps` / handler lúc gửi, lưu vào `ApprovalItem` (ActionCode `APPROVE`, `PayloadJson = {"steps":[…]}`). Xem D-52 (c), (f). | PROPOSED – BA/PO CONFIRM | BE2.3 |
| GAP-APR-03 | (BE2.3) Hết hạn duyệt không có trạng thái `Expired`, không có job (D-45). | `ApprovalStep.DueAt` (48 giờ / cấp), cờ `isOverdue` lúc đọc / thao tác; chặn tùy chọn. Xem D-52 (e). | PROPOSED – BA/PO CONFIRM | BE2.3 |
| GAP-INV-12 | (BE2.3) Không có bảng phiếu điều chỉnh tồn (GAP-F-04) để duyệt STOCK_ADJUSTMENT. | Nội dung điều chỉnh ở `ApprovalRequest.PayloadJson` (proposal), khóa nối `BusinessId` = `InventoryTransaction.ReferenceId`. Xem D-52 (h). | PROPOSED – BA/PO CONFIRM | BE2.3 |
| GAP-INV-13 | (BE2.4) `MaterialReservation` không có cột kho / lô; giữ chỗ cần phân bổ lên `InventoryBalance.ReservedQuantity` theo lô. | Giữ chỗ theo (lệnh, nguyên liệu, đơn vị tồn); `ReservedQuantity` dòng tồn = suy ra (phân bổ FEFO tổng giữ chỗ còn hiệu lực, mọi kho). Xem D-53 (a). | PROPOSED – BA/PO CONFIRM | BE2.4 |
| GAP-PRD-09 | (BE2.4) Không có bảng công đoạn / tổ của mẻ (T17 công đoạn theo tổ); `FoodSafetyChecklistResult` không có cột tổ / người làm. | Công đoạn = mục checklist `PRD_STAGE`; sự kiện STARTED / DONE ở `FoodSafetyChecklistResult`; tổ + người làm JSON trong `ActualValue`; trạm = `WorkstationId`. Xem D-53 (e). | PROPOSED – BA/PO CONFIRM | BE2.4 |
| GAP-CST-01 | (BE2.4) Giá thành thực tế: không có bảng giờ công / lương, chi phí bao bì / vận chuyển / điện nước (spec GAP-C-01); `ActualCost` 1 dòng / mẻ (ProductionBatchId NOT NULL). | Nhân công / chung theo cấu hình; khác = 0; ActualCost theo mẻ, lệnh = cộng mẻ. Xem D-53 (f). | PROPOSED – BA/PO CONFIRM | BE2.4 |
| GAP-CST-02 | (BE2.4) `MealCost` theo (đơn, món) – không có cột ca / nguồn giá; doanh thu theo món không có nguồn. | 1 dòng / (dòng đơn, món); doanh thu dòng đơn chia theo tỉ lệ giá vốn món; nguồn giá chỉ trả lúc tính. Xem D-53 (g). | PROPOSED – BA/PO CONFIRM | BE2.4 |
| GAP-INV-14 | (BE2.4) `MaterialConsumptionVariance` không có cột đơn vị. | Đơn vị = đơn vị xuất kho, ghi trong `Reason` ("… đơn vị kg; …"), trả `unitName` khi đọc. Xem D-53 (h). | PROPOSED – BA/PO CONFIRM | BE2.4 |
| GAP-MCR-01 | (BE2.2) `MenuChangeRequest` không có cột ghi chú / kết quả áp vào kế hoạch; không có kênh báo bếp trưởng. | Kế hoạch Nháp sửa ngay khi duyệt; đổi món đã duyệt áp vào mọi lần tính lại; kế hoạch đã duyệt → `planNeedsManualAction` ở chi tiết. Lý do duyệt / từ chối nằm ở `ApprovalDecision.Comment`. Xem D-51 (h). | PROPOSED – BA/PO CONFIRM | BE2.2 |
| GAP-PKG-02 | (BE2.5) `ContainerReturn` không có cột loại bao bì; `PackagingLedger` không có cột đơn giao / phiếu thu hồi. | Loại bao bì: tag `[BAO_BI:<loại>]` đầu `ContainerReturn.Note` (dấu "]" trong loại ghi "⟧"); dòng sổ gắn đơn giao qua `ReferenceNo` = số đơn giao (mẻ vệ sinh: số VS-). Xem D-54 (h). | PROPOSED – BA/PO CONFIRM | BE2.5 |
| GAP-PKG-03 | (BE2.5) Danh mục loại phát sinh sổ bao bì mâu thuẫn (BUSINESS_RULES OUT / RETURN / LOSS / DAMAGED – spec OUT / IN / AVAILABLE); không có kho khay sạch. | OUT / IN (ConditionCode GOOD / DAMAGED) / LOSS / AVAILABLE (`ReferenceLists:PackagingTransactionType`); còn ở khách = OUT − IN − LOSS; khay sạch Σ AVAILABLE chỉ tham khảo (không trừ khi giao lại). Xem D-54 (b). | PROPOSED – BA/PO CONFIRM | BE2.5 |
| GAP-QA-03 | (BE2.5) Checklist: spec "upsert" nhưng NCR cần lịch sử; `CheckedAt` / `CreatedDate` chỉ tới giây (2 lần ghi cùng giây không phân biệt thứ tự). | Mỗi lần ghi 1 dòng mới, dòng mới nhất = kết quả hiện tại; giờ ghi = max(bây giờ, lần trước + 1 giây) (`FoodSafetyRules.NextCheckedAt`). Không có cột trạng thái lần chạy → "đủ / quá hạn" tính khi xem. Xem D-54 (c). | PROPOSED – BA/PO CONFIRM | BE2.5 |
| GAP-QA-04 | (BE2.5) `CleaningBatche.Status` không có trong STATUS_CATALOG; không có cột ghi chú / lý do không đạt. | `InProgress` → `Completed` + `QcResult` PASS / REJECT (`QualityStatus` cùng mã); lý do REJECT ghi ở dòng KHÔNG ĐẠT của bước 6 (`CorrectiveAction`). Xem D-54 (f). | PROPOSED – BA/PO CONFIRM | BE2.5 |

## BE2.6 – Nhân sự (T21): câu hỏi kèm đề xuất + GAP (khối riêng để tránh xung đột khi gộp với BE2.5)
| Mã | Câu hỏi | Đề xuất của em | Ảnh hưởng |
|---|---|---|---|
| D-55 | **BE2.6 – nhân sự: các quy tắc PROPOSED đã cài (mẫu hỏi D-49, bảng D-55 ngay dưới).** Không mục nào BLOCKED; em đã làm theo "Đề xuất". | Anh chốt từng mục (a)–(k). | BE2.6 |

#### D-55 – BE2.6: câu hỏi kèm đề xuất (PROPOSED – BA/PO CONFIRM, đã cài theo "Đề xuất")
| # | Vấn đề | Đề xuất (em chọn) + lý do | Phương án khác |
|---|---|---|---|
| (a) | `Employee.Status` chưa có danh mục (STATUS_CATALOG không có). | `Inactive` / `Resigned` = đã nghỉ việc (không phân ca / chấm công / lập đơn, vẫn hiện ở bảng công quá khứ); giá trị khác (kể cả trống) = đang làm. Lý do: không chặn dữ liệu cũ chưa nhập trạng thái. | (1) Chỉ `Active` mới được phân ca: chặt hơn, dữ liệu nhập Excel thiếu trạng thái sẽ bị chặn. (2) Thêm danh mục vào STATUS_CATALOG khi anh chốt bộ mã. |
| (b) | Nhân viên tự chấm công / lập đơn: không có cột nối User ↔ Employee (GAP-ADM-03 → **GAP-HR-02**). | Nhân viên của tài khoản = (1) `UserExternalIdentity` Active có UserId + EmployeeId → (2) `Employee.Code` (hoặc `EmployeeCode`) = tên đăng nhập → (3) SĐT hồ sơ Person = SĐT nhân viên, chỉ khi khớp đúng 1. Không tìm được → 400 "Tài khoản chưa gắn với nhân viên". Lý do: không thêm cột, quy ước "mã nhân viên = tên đăng nhập" dễ làm khi tạo user (D-38). | (1) Chỉ dùng `UserExternalIdentity` (cần kênh `IntegrationChannelId` NOT NULL – phải tạo kênh "INTERNAL"). (2) Thêm cột `Employee.UserId` qua migration anh duyệt. |
| (c) | Hình thức chấm công: spec 11.2 `MOBILE / ZALO / KIOSK`, BUSINESS_RULES §10 `GPS / QR / MACHINE / PROXY`; T21 AC "chấm hộ phải ghi rõ SourceChannel". | Lưu theo BUSINESS_RULES: `GPS` / `QR` / `MACHINE` / `PROXY` (nhận `MOBILE`, `ZALO` → GPS, `KIOSK` → MACHINE). Tự chấm chỉ GPS / QR. Chấm cho người khác (máy chấm công, chấm hộ, bot sau này) cần quyền **Thêm** `#/hr-attendance` + **bắt buộc ghi rõ hình thức**; PROXY bắt buộc lý do; Note tự ghi "Ghi bởi <tài khoản> (<hình thức>)". `AttendanceEvent/CheckIn` / `CheckOut` mở cho mọi tài khoản đã đăng nhập (`[SkipPermission]`, service kiểm). | (1) Lưu nguyên mã spec (MOBILE / ZALO / KIOSK): mất phân biệt chấm hộ. (2) Bắt nhân viên có quyền Thêm `#/hr-attendance` mới tự chấm được: phải cấp quyền cho mọi nhân viên bếp. |
| (d) | Lưới ca: spec "upsert theo (EmployeeId, WorkDate)" nhưng UNIQUE là (EmployeeId, ShiftId, WorkDate) và **tính cả dòng đã xóa mềm** (**GAP-HR-03**). | **1 nhân viên 1 ca / ngày** trên lưới (`Assign` thay ca cũ bằng ca mới, ca cũ xóa mềm); phân lại đúng (nhân viên, ca, ngày) đã từng xóa → **dùng lại dòng đó** (bỏ xóa mềm) thay vì thêm (tránh vi phạm UNIQUE – đã kiểm trên SQL Server). Không phân ca cho ngày đã qua. Giờ kế hoạch theo giờ ca (ca qua đêm kết thúc hôm sau) hoặc giờ gửi lên (tăng ca). Đổi giờ ca đã Xác nhận → về Kế hoạch. CRUD Insert / Update / Delete của `ShiftAssignment` → 400. | (1) Cho nhiều ca / ngày (ca gãy): lưới phải hiện nhiều mã / ô; `Assign` cần thêm "thêm ca" / "bỏ ca X". (2) Xóa vật lý dòng bỏ ca: trái luật không DELETE. |
| (e) | Chấm công GPS (spec 11.2): ngoài bán kính xử lý thế nào; ca nào; đi muộn / về sớm; dữ liệu vị trí. | Khoảng cách tới trạm bếp Hoạt động có tọa độ gần nhất (haversine); `IsValid` = ≤ `RadiusMeters` (trống → `Hr:DefaultRadiusMeters` 150 m). **Ngoài bán kính vẫn ghi** với `IsValid = false` + cảnh báo, bảng công đếm `invalidEvents` để HR xem lại (`Hr:RejectOutsideRadius` = true → chặn). Vào ca được từ 120′ trước giờ ca tới hết ca (ca hôm nay / ca đêm hôm qua); ra ca = ca Đã vào ca. Đi muộn / về sớm > 5′ ghi Note. Trạm + muộn / sớm ghi ở `Note` (không có cột – **GAP-HR-04**). Tọa độ chỉ lưu ở `AttendanceEvent`: AuditChange che giá trị, không trả lại trong kết quả, không ghi log. Chống trùng theo `ExternalEventId`. | (1) Ngoài bán kính → chặn luôn: nhân viên GPS lệch không chấm được, phải chấm hộ. (2) Không giới hạn giờ vào ca: dễ chấm nhầm ca. |
| (f) | Đơn nghỉ: loại nghỉ chưa có danh mục; giới hạn ngày. | `ReferenceLists:LeaveType`: ANNUAL Phép năm / SICK Ốm / PERSONAL Việc riêng (có lương) / UNPAID Không lương / MATERNITY Thai sản / OTHER Khác. Lý do bắt buộc; ≤ 30 ngày / đơn; lập lùi ≤ 7 ngày (ốm đột xuất); không chồng đơn Chờ duyệt / Đã duyệt; không xin nghỉ ngày đã chấm công. Số `DN-YYMMDD-NNNN` (BUSINESS_RULES §11). Không tính quỹ phép (lương / phép theo MISA – D-23). | (1) Không cho lập lùi. (2) Tính số ngày phép còn lại: cần bảng quỹ phép (không có – để MISA). |
| (g) | Duyệt đơn nghỉ (spec "xóa mềm các ShiftAssignment Planned trong khoảng nghỉ, cảnh báo ca thiếu người"). | Engine BE2.3, mặc định **1 cấp** mục `#/wf-inbox?type=hr-leave` (seed: CEO / COO / FIN-HR); nhiều cấp bằng `ApprovalSteps:LEAVE_REQUEST`. Duyệt → xóa mềm ca **Kế hoạch và Xác nhận** chưa chấm công trong khoảng (Note "Nghỉ theo đơn DN-…"); "ca thiếu người" = `listWarning` ở chi tiết đơn (không gửi thông báo – bot để sau). Hủy (209) chỉ đơn Chờ duyệt, người tạo, hủy luôn ApprovalRequest. Lưới ca: `onLeave` = đơn Đã duyệt, `leavePending` = Chờ duyệt. | (1) Chỉ bỏ ca Planned như chữ spec (ca Đã xác nhận vẫn giữ → nhân viên nghỉ mà vẫn có ca). (2) 2 cấp: Tổ trưởng → Nhân sự (cần mục duyệt mới + seed). |
| (h) | Mã chứng từ: BUSINESS_RULES §11 không có mẫu cho đơn đổi ca; `CC-YYMMDD-NNNN` (chấm công) không có cột để lưu (**GAP-HR-05**). | Đơn đổi ca dùng `PH-YYMMDD-NNNN` (như đơn đổi món BE2.2). Chấm công không sinh số CC- (định danh = Id + `ExternalEventId`). | (1) Mẫu riêng `DC-YYMMDD-NNNN` (như mockup) – cần anh chốt thêm vào §11. (2) Ghi số CC- vào `ExternalEventId`: lẫn với mã thiết bị / bot. |
| (i) | Đổi ca (spec 11.3): người nhận có cần đồng ý trong hệ thống không; nhường ca (không có ca đề xuất). | Người nhận đồng ý **ngoài hệ thống**, người duyệt (mục `#/wf-inbox?type=hr-swap`, 1 cấp, seed CEO / COO / FIN-HR) xác nhận. Hỗ trợ 2 kiểu: **hoán đổi** 2 ca (`ProposedShiftAssignmentId`) và **nhường ca** (chỉ `TargetEmployeeId`). Kiểm lúc lập và lại lúc duyệt: 2 ca Kế hoạch / Xác nhận chưa chấm công, không trong đơn khác chờ duyệt, sau đổi mỗi người không có 2 ca / ngày, không trùng ngày nghỉ phép. Duyệt → hoán đổi EmployeeId trong transaction (người nhận đã có dòng xóa mềm cùng ca / ngày → dùng lại dòng – GAP-HR-03). Người xin = nhân viên của ca hiện tại (hoặc người có quyền Thêm `#/hr-swap`). | (1) Thêm bước "người nhận chấp nhận" làm cấp duyệt 1: engine duyệt theo mục quyền, chưa giao theo 1 người cụ thể (`ApprovalStep.ApproverUserId` có nhưng chưa dùng để giao) – cần mở rộng engine. (2) Không cho nhường ca. |
| (j) | Spec "Job cuối ngày đánh Absent" – D-45 không job. | Bảng công **tự tính vắng** (ca Kế hoạch / Xác nhận đã hết giờ mà chưa vào ca); nút `ShiftAssignment/MarkAbsent` (ngày + đơn vị) chốt trạng thái Vắng – job sau này gọi lại. Bảng công = danh sách (Catalog 206, không làm báo cáo): 1 dòng / nhân viên (ca được phân, có mặt, muộn, về sớm, vắng, thiếu ra ca, ngoài bán kính, ngày nghỉ, giờ công = lần ra cuối − lần vào đầu) + chi tiết 1 dòng / ca. | (1) Chỉ tính vắng khi đã bấm MarkAbsent. (2) Làm job ngay (trái D-45). |
| (k) | Spec 11.1 confirm "gửi Telegram cho nhân viên". | Không gửi (D-44 / BE2.6: tích hợp bot để sau); `notificationSent = false`. Khi làm tích hợp: gửi cho nhân viên có `UserExternalIdentity` sau `Confirm`. | (1) Ghi `OutboundMessage` Queued ngay để bot gửi sau: cần kênh + mẫu tin – để T41. |

| Mã | Mô tả | Cách tạm | Trạng thái | Task |
|---|---|---|---|---|
| GAP-HR-02 | (BE2.6) Không có cột nối User ↔ Employee (GAP-ADM-03) – cần cho tự chấm công / tự lập đơn. | Tra theo `UserExternalIdentity` → mã nhân viên = tên đăng nhập → SĐT hồ sơ. Xem D-55 (b). | PROPOSED – BA/PO CONFIRM | BE2.6 |
| GAP-HR-03 | (BE2.6) `UQ_ShiftAssignment_Employee_Shift_Date` tính cả dòng đã xóa mềm → bỏ ca rồi phân lại / nhường ca cho người từng có dòng đó sẽ vi phạm UNIQUE nếu thêm mới. | Dùng lại dòng đã xóa mềm (bỏ cờ IsDeleted, ghi lại giờ / trạng thái / người phân). Xem D-55 (d), (i). | PROPOSED – BA/PO CONFIRM | BE2.6 |
| GAP-HR-04 | (BE2.6) `AttendanceEvent` không có cột trạm bếp, phút đi muộn / về sớm. | Trạm + muộn / sớm + người ghi hộ ghi ở `Note`; bảng công tính lại muộn / sớm từ giờ kế hoạch của ca. Xem D-55 (e). | PROPOSED – BA/PO CONFIRM | BE2.6 |
| GAP-HR-05 | (BE2.6) Mã `CC-YYMMDD-NNNN` (BUSINESS_RULES §11) không có cột trong `AttendanceEvent`; đơn đổi ca chưa có mẫu số; `LeaveRequest` / `ShiftSwapRequest` không có cột người duyệt / lúc duyệt. | Không sinh số CC-; đơn đổi ca `PH-`; người duyệt / lúc duyệt / lý do ở `ApprovalDecision` (qua `ApprovalRequestId`). Xem D-55 (h). | PROPOSED – BA/PO CONFIRM | BE2.6 |

## BE2.7 – API dùng chung + mẫu in: câu hỏi kèm đề xuất + GAP (khối riêng để dễ gộp)
| Mã | Câu hỏi | Đề xuất của em | Ảnh hưởng |
|---|---|---|---|
| D-56 | **BE2.7 – API dùng chung + mẫu in: các quy tắc PROPOSED đã cài (mẫu hỏi D-49, bảng D-56 ngay dưới).** Không mục nào BLOCKED; em đã làm theo "Đề xuất". **(b) ĐÃ CHỐT** – anh chốt 2026-11-17: PDFsharp-MigraDoc MIT + font OFL (BE2.7.1). **(k) mới (BE2.7.1): PDF làm định dạng mặc định.** | Anh chốt các mục còn lại (a), (c)–(k). | BE2.7, BE2.7.1 |
| D-57 | ✅ **Anh chốt 2026-11-17 ("đồng ý theo đề xuất"): đồng ý toàn bộ đề xuất BE-3 (j)–(ai)** – kể cả GAP-KPI-01 (mục tiêu KPI trong FormulaDescription), 11 công thức KPI + mục tiêu tạm, cảnh báo QC = phiếu chờ QC + lô đang giữ, dữ liệu chưa gắn chi nhánh tính cho mọi chi nhánh, hành trình đơn tạm theo quyền dash-exec / crm-order; giữ `MetaData/GetStatuses` khóa dạng `Order.Status` (khóa tra nhãn, không phải tra cứu cấu trúc – xem (aj)). **Đợt BE-3 (anh chốt 2026-11-17):** đưa KPI 221–225, dashboard + E2E 231–232, biểu đồ 100 / 157 / 163, tìm kiếm / Liên quan / chuông 16–18, vị trí xe 193, IoT 166 (+ làm nốt 192) vào làm ngay, chỉ backend, không bảng / cột mới, không job (làm action bấm tay – D-45, D-48), không gửi bot. Đề xuất chi tiết từng mục: mục "BE-3 – đề xuất" cuối file. | 2026-11-17 (anh chốt) |
| D-58 | **Không cho phép tra cứu cấu trúc database** (anh chốt 2026-11-17): bỏ DB Explorer + GAP (Catalog 226–230, 233, 234 = Không làm, bỏ task BE3.6). Không API nào trả tên bảng / cột / quan hệ / dữ liệu mẫu / nội dung Gap Register; tìm kiếm toàn cục không trả loại "bảng"; tab Liên quan trả tên màn hình + chứng từ, không trả tên bảng / cột. | 2026-11-17 (anh chốt) |

#### D-56 – BE2.7: câu hỏi kèm đề xuất (PROPOSED – BA/PO CONFIRM, đã cài theo "Đề xuất")
| # | Vấn đề | Đề xuất (em chọn) + lý do | Phương án khác |
|---|---|---|---|
| (a) | Tệp đính kèm gắn chứng từ: `DocumentFile` chỉ có `TestDemoId` (GAP-F-09 → **GAP-DOC-01**), không có cột loại tài liệu / SHA-256. | `FileNameHas` (cột cũ = tên tệp đã băm trên đĩa) giữ **khóa lưu trữ do máy chủ sinh**: `<Resource>/<RecordId:N>/<category>/<sha256>.<ext>` (tài liệu chung `_chung/<category>/<sha256>.<ext>`); `FileName` = tên gốc không đuôi, `FileType` = đuôi (như code cũ). Lọc theo chứng từ = `FileNameHas LIKE 'Resource/Id/%'` (tham số hóa). Resource chỉ trong danh sách trắng, category trong cấu hình → không có chữ của người dùng trong đường dẫn. Lý do: không thêm cột, vẫn đủ liên kết + phát hiện trùng + tên sinh. | (1) Anh bổ sung cột `OwnerTable`, `OwnerId`, `Category`, `Sha256` vào DocumentFile (sạch nhất, cần đổi lược đồ). (2) Chỉ lưu đường dẫn vào cột `…Url` của chứng từ (POD SignatureUrl…): nhiều chứng từ không có cột Url. |
| (b) | **ĐÃ CHỐT – anh chốt 2026-11-17 ("đồng ý"): PDFsharp-MigraDoc 6.2.4 (MIT, bản Core đa nền tảng) + font Noto Sans (SIL OFL 1.1) – đã làm ở BE2.7.1** (`PrintPdfRenderer` + `PdfFontResolver`, font nhúng trong DLL, không cần font hệ điều hành / gói apt). Lưu ý: **không nâng PDFsharp-MigraDoc lên 6.5+** (bản 6.5.0 đổi license sang AGPL-3.0). Câu hỏi gốc: Spec 2.5 yêu cầu **PDF**; `Library/GemBox.Document.dll` là bản .NET Framework – lưu PDF lỗi trên .NET 8 (`System.Windows.Rect` / WPF), Syncfusion / EvoPdf có trong csproj nhưng chưa dùng, cần license (bản dùng thử in watermark). Luật: không thêm NuGet. | Mẫu in trả **Excel (.xlsx, ClosedXML – mặc định, như ExportOrder / ExportDeliveryNote cũ)** hoặc **Word (.docx, GemBox – như code cũ TestDemo)**; `format=pdf` → 400 có hướng dẫn. Nội dung phiếu dựng 1 lần (`PrintDocumentModel`) nên thêm PDF sau chỉ là 1 hàm vẽ. | (1) Anh duyệt NuGet **GemBox.Document** bản .NET (đã có license `Licenses:GemBox`) → `Save(PdfDefault)` dùng lại code Word (em đề xuất – ít việc nhất). (2) **QuestPDF** (miễn phí dưới ngưỡng doanh thu, MIT-like) – vẽ lại phần PDF. (3) Mua license Syncfusion DocIO → Word → PDF. Docker cần thêm font tiếng Việt (vd. `fonts-dejavu-core`) khi có PDF. |
| (c) | `BUSINESS_DOCS.md` **không có file mẫu thật** cho phiếu nhập / xuất / kiểm kê / giao / POD / đối soát. | Bố cục theo mẫu chứng từ kho phổ biến (01-VT, 02-VT, 05-VT – TT 200/2014/TT-BTC, ghi "tham khảo") + đúng trường spec 2.5; đầu trang = bảng `Company` (công ty đầu tiên chưa xóa); ô ký theo vai trò thật (lập phiếu, giao hàng, QC, thủ kho, kế toán / bếp / tài xế / khách). | Anh gửi mẫu Excel thật của từng phiếu → em chỉnh bố cục (chỉ sửa `PrintService` / `PrintRenderer`). |
| (d) | POD in "ảnh chữ ký (SignatureUrl)". | In **tham chiếu** chữ ký điện tử / ảnh giao hàng (đường dẫn trong hệ thống), chưa nhúng ảnh; ô ký tay vẫn có. | Nhúng ảnh khi `SignatureUrl` trỏ `DocumentFile/Download?id=` (đọc tệp → chèn ảnh vào Word / Excel) – làm cùng (b). |
| (e) | Điều kiện in (spec 2.5). | Phiếu nhập: phải có kết luận QC (QcInspection.Result) và không còn Chờ QC; phiếu xuất: chỉ **Đã xuất**; kiểm kê: mọi trạng thái, chưa **Đã ghi sổ** in "BẢN NHÁP – CHƯA CÓ GIÁ TRỊ PHÁP LÝ"; đối soát: khác **Mở**; phiếu giao: không điều kiện; POD: đã có POD. | Cho in nháp mọi phiếu (có chữ BẢN NHÁP) – linh hoạt hơn nhưng dễ in nhầm chứng từ chưa chốt. |
| (f) | Quyền API dùng chung (màn phụ thuộc tham số). | Theo màn của danh sách / chứng từ (ScreenMap): thống kê / lịch sử = **Xem**, xuất = **Xuất**, tải lên tệp = **Sửa** màn chứng từ (tài liệu chung: **Thêm** `#/adm-document`), danh sách / tải tệp = **Xem** (mọi tệp: Xem `#/adm-document`), in = **In**, in hàng loạt = In trên **từng loại** phiếu. Thiếu quyền → HTTP 403 kèm Result (nêu quyền + màn). | Tải lên chỉ cần **Thêm** màn chứng từ: người chỉ được tạo phiếu cũng đính kèm được. |
| (g) | Xuất danh sách: bảng / cột nào, bao nhiêu dòng. | **Danh sách trắng 35 danh sách** (`CommonRegistry`, khớp ScreenMap – test kiểm), cột cố định có tiêu đề tiếng Việt, trạng thái → nhãn, khóa ngoại → tên / số; không xuất cột bí mật / JSON nội bộ / tọa độ / cột deprecated; tối đa `BusinessRules:Common:ExportMaxRows` = 10 000 dòng (cắt + ghi chú); CSV UTF-8 BOM, chống chèn công thức. | Xuất theo SP `usp<Entity>_GetAll` từng màn (cột như lưới) – phải viết hàm xuất cho từng màn. |
| (h) | Lịch sử bản ghi: gộp gì, che gì. | AuditChange của bản ghi **+ dòng con** (dòng đơn / phiếu / công thức…), yêu cầu duyệt (BusinessId) + ApprovalDecision từng cấp, ComplaintHistory (phản ánh), tệp đính kèm; mới nhất trước, tối đa 500 (`HistoryMaxItems`); che giá trị cột mật khẩu / token / secret / key / license / chuỗi kết nối / Latitude / Longitude / ConfigJson **khi đọc** (kể cả dòng cũ trước khi DbContext che); bỏ cột hệ thống. | Chỉ AuditChange của bản ghi chính (đơn giản, thiếu thay đổi dòng). |
| (i) | Tệp trùng; lưu ở đâu; xóa. | Cùng nội dung + cùng chứng từ + cùng loại → trả tệp đã có (`isDuplicate`). Lưu `DocumentStorage:RootPath` (mặc định `App_Data/DocumentFiles` cạnh app, **ngoài wwwroot**, Docker volume `delicare-docs`); ≤ 20 MB; pdf / jpg / png / xlsx / docx, kiểm chữ ký đầu tệp, chặn Office có macro, luôn chặn .exe / .js / .html / .svg…. Xóa (`DocumentFile/Delete` cũ) = xóa mềm, **giữ tệp trên đĩa** (lịch sử / khôi phục). Tải xuống ghi AuditChange `Action = Download`. | Xóa tệp vật lý khi xóa mềm (tiết kiệm đĩa, mất bằng chứng). |
| (j) | Spec 2.4 "url là đường dẫn nội bộ có ký". | `url` = `api/DocumentFile/Download?id=` – cần token + quyền mỗi lần tải (không link ký thời hạn: không có chỗ lưu khóa / hạn). | Link ký HMAC có hạn (dùng khóa JWT) để nhúng `<img>` – làm khi FE cần. |
| (k) | (BE2.7.1) Định dạng mặc định của mẫu in khi FE không gửi `format`. Spec 2.5: "trả `application/pdf`". | **PDF mặc định** cho `<Controller>/Print` và `Common/PrintBatch`, cấu hình `BusinessRules:Common:PrintDefaultFormat` (`pdf`; cấu hình sai → pdf). Lý do: đúng spec, in được ngay trên trình duyệt không cần Excel / Word, chữ tiếng Việt đúng trên mọi máy (font nhúng). Ảnh hưởng FE: gọi in không kèm `format` nay nhận PDF thay vì Excel – FE chưa gọi API in (đã kiểm `app-delicare-client`), handoff BE2.7 đã ghi; muốn Excel gửi `format=xlsx`. | (1) Giữ Excel mặc định (`PrintDefaultFormat=xlsx`, không đổi code): hợp người quen sửa trên Excel nhưng lệch spec. (2) Bỏ mặc định, bắt buộc gửi `format`: rõ ràng nhưng thêm 400 cho lỗi quên tham số. |

| Mã | Mô tả | Cách tạm | Trạng thái | Task |
|---|---|---|---|---|
| GAP-DOC-01 | (BE2.7, = GAP-F-09) `DocumentFile` không có cột liên kết chứng từ / loại tài liệu / SHA-256. | Khóa lưu trữ trong `FileNameHas` = `<Resource>/<RecordId:N>/<category>/<sha256>.<ext>`. Xem D-56 (a). | PROPOSED – BA/PO CONFIRM | BE2.7 |
| GAP-PRINT-01 | (BE2.7) Không có thư viện xuất PDF chạy được trên .NET 8 trong solution (GemBox.Document bản .NET Framework; Syncfusion / EvoPdf chưa có license). | **Đã xử lý (BE2.7.1)**: PDFsharp-MigraDoc 6.2.4 (MIT) + Noto Sans (OFL) nhúng; `format=pdf` in được 6 phiếu + in hàng loạt, PDF mặc định (D-56 k). | **ĐÃ CHỐT – anh chốt 2026-11-17: PDFsharp-MigraDoc MIT + font OFL** | BE2.7, BE2.7.1 |

## BE2.9 – Gộp, kiểm tra, deploy (2026-11-17)
Không có quy tắc PROPOSED mới. Tổng hợp mục còn mở + đề xuất: PROGRESS mục BE2.9 (D-53 … D-56, GAP-PRINT-01, GAP-DLV-08, GAP-HR-02, GAP-DOC-01).
| Mã | Mô tả | Cách tạm | Trạng thái | Task |
|---|---|---|---|---|
| GAP-DOC-01 (trùng mã) | Mã GAP-DOC-01 đang dùng cho 2 việc: (1) T50R1 – số đơn giao PH- theo ngày giao / nhiệt độ cùng giây lấy thấp nhất; (2) BE2.7 – DocumentFile thiếu cột liên kết chứng từ. | Giữ nguyên cả 2 (handoff đang tham chiếu); đề xuất đổi mục (1) thành **GAP-DOC-00** khi anh chốt. | PROPOSED – BA/PO CONFIRM | BE2.9 |
| (sửa lỗi, không phải GAP) | 6 bảng điều hành theo ngày (DeliveryExecution / DeliveryRoute GetBoard, GetReadyOrders, ProductionBatch GetBoard / GetStageBoard, Forecast GetMatrix) thiếu ngày → HTTP 500. | Nay 400 + thông báo (như MaterialRequirement/GetByDate). | Đã sửa | BE2.9 |

## BE-3 – đề xuất (D-57, mẫu D-49 – Claude Code làm theo "Đề xuất" khi anh chưa trả lời)
| # | Vấn đề | Đề xuất (em chọn) + lý do | Phương án khác |
|---|---|---|---|
| (a) | KPI: spec là job 17:00 / 23:30, nhưng job để sau (D-45). | **Nút `KpiSnapshot/Refresh` bấm tay** + Service dùng lại được cho `AppDelicare.Job`; chạy lại không nhân đôi. Lý do: có số KPI ngay, không đợi job. | Đợi làm job rồi mới có KPI (chậm). |
| (b) | Công thức + mục tiêu KPI chưa được BA / PO xác nhận. | Dùng công thức spec 11.7, mục tiêu tạm trong seed, gắn `PROPOSED – BA/PO CONFIRM`; đổi bằng phiên bản mới, không sửa số cũ. | Để trống mục tiêu (dashboard không có "đạt / không đạt"). |
| (c) | ~~(DB Explorer / GAP)~~ | **Bỏ – D-58** (anh không cho phép tra cứu cấu trúc database). | – |
| (d) | ~~(DB Explorer / GAP)~~ | **Bỏ – D-58** (anh không cho phép tra cứu cấu trúc database). | – |
| (e) | ~~(DB Explorer / GAP)~~ | **Bỏ – D-58** (anh không cho phép tra cứu cấu trúc database). | – |
| (f) | IoT: xác thực thiết bị + ánh xạ khu vực. | API key trong header (biến môi trường, không commit), ánh xạ `Iot:Devices` trong cấu hình, chống trùng (DeviceCode, MeasuredAt), ghi bằng tài khoản `system`. | Bảng thiết bị riêng (cần tạo bảng – không được). |
| (g) | Vị trí xe: không có GPS liên tục (GAP-F-05). | Vị trí = điểm theo sự kiện trong `DeliveryEvent` + action tài xế ghi vị trí (`POSITION`). | Tích hợp GPS hộp đen (R2, cần nhà cung cấp). |
| (h) | Chuông cảnh báo: đẩy hay hỏi định kỳ. | **FE hỏi định kỳ** (vd. 60 giây), server cache 60 giây; chỉ cảnh báo thuộc màn có quyền. | SignalR đẩy realtime (thêm thư viện, khác khung cũ). |
| (i) | Tìm kiếm toàn cục / tab Liên quan: phạm vi. | Danh sách trắng (8 loại bản ghi của spec; quan hệ viết cứng trong code), lọc theo quyền Xem, chống SQL injection; **không trả tên bảng / cột** (D-58). | Tìm mọi bảng (chậm, lộ dữ liệu ngoài quyền). |
| (j) | (BE3.1) Biểu đồ đối soát / hao hụt / nhiệt độ: khoảng thời gian mặc định và giới hạn. | Đối soát + hao hụt: trống from / to = **30 ngày gần nhất**, tối đa **366 ngày**; nhiệt độ: trống = **48 giờ** (spec), tối đa **31 ngày**, quá **2 000** lần đo thì gộp theo phút (trung bình + min / max, nhóm có 1 lần vượt ngưỡng vẫn đánh dấu vượt). Cấu hình `BusinessRules:Charts`. Lý do: đủ cho màn hình, không tải quá nặng. | Không giới hạn (truy vấn lớn); gộp theo giờ cố định. |
| (k) | (BE3.1) Hao hụt có "cost?" nhưng `MealWasteRecord` không có cột giá. | Giá trị = suất × `StandardCost.CostPerServing` của món (bản Active hiệu lực tại ngày hao hụt, không có thì bản mới nhất); không gắn món / chưa có giá → `null` + đếm `recordsWithoutCost`. Đối soát: `chart` theo **ngày ăn** của đơn, đủ mọi ngày (0 khi trống), theo đúng bộ lọc; `statusCounts` tính trước lọc trạng thái. | Giá theo giá vốn thực tế (ActualCost – chỉ có sau đóng lệnh SX); bỏ trống giá. |
| (l) | (BE3.1) Timeline sự kiện của 1 đơn giao gồm gì. | Sự kiện gắn đơn + sự kiện tại điểm dừng của đơn + sự kiện **cấp chuyến** (xếp hàng, xuất phát, nhiệt độ xuất phát, vị trí xe); không lấy sự kiện của đơn giao khác cùng chuyến. | Chỉ sự kiện gắn đơn (thiếu mốc xuất phát). |
| (m) | (BE3.1, D-57 g) Ai ghi vị trí xe, khi nào. | `DeliveryEvent/RecordPosition` – quyền **Sửa** màn `#/log-event` (cấp cho nhóm tài xế), chỉ khi chuyến **Đang xếp / Đang giao**, giờ = giờ máy chủ, EventType `POSITION`. Vị trí đọc = mọi sự kiện có tọa độ (đến điểm, giao không thành công, POSITION) – không dùng `LocationTracking`. | Cho ghi cả khi chuyến Kế hoạch / Hoàn thành; nhận giờ từ điện thoại (dễ sai giờ). |
| (n) | (BE3.1) Chuỗi nhiệt độ lấy lần đo nào. | Chỉ lần đo gắn **khu vực kho** (`TemperatureLog.StorageZoneId`); ngưỡng vẽ = `StorageZone.TemperatureMin / Max`. Nhiệt độ mẻ nấu / giao không có khu vực → không vào chuỗi. | Gộp cả vị trí kho (StorageLocation → khu vực). |
| (o) | (BE3.2, chi tiết D-57 f) IoT: giới hạn, giờ đo, lỗi từng dòng. | Khóa `X-Api-Key` (băm SHA-256, so thời gian hằng; `Iot:ApiKeys` chỉ ở biến môi trường – trống = tắt API, 401); **60 request / phút / khóa** (429); ≤ **500** lần đo / lần; giờ đo không múi giờ = giờ VN, có múi giờ → đổi về VN, bỏ lẻ giây; nhận trong **7 ngày**, tương lai ≤ **5 phút**; nhiệt độ -60…150 °C (ngoài = lỗi cảm biến); dòng lỗi → `rejected` (index + lý do), dòng tốt vẫn ghi; trùng (DeviceCode, MeasuredAt) trong DB hoặc trong lô → `duplicate`; thiết bị theo `StorageZoneId` hoặc `StorageZoneCode` (mã trùng nhiều kho → từ chối), `Enabled = false` để tạm ngưng; MeasurementType mặc định `STORAGE`. | Từ chối cả lô khi có 1 dòng lỗi (mất dữ liệu tốt); bảng thiết bị riêng (cần tạo bảng – không được). |
| (p) | (BE3.3, spec 12.1) Chuông: "nguyên liệu dưới tồn tối thiểu" tính thế nào khi có cả `InventoryPolicie` và `Ingredient.MinimumStock`. | **Đếm nguyên liệu**: có chính sách tồn (bản mới nhất mỗi kho × NL; `MinimumStock`, trống thì `MinStock` cũ) → Σ `InventoryBalance.AvailableQuantity` của kho đó < mức; NL **không có chính sách ở kho nào** nhưng có `Ingredient.MinimumStock` → Σ khả dụng mọi kho (thuộc chi nhánh) < mức. NL đã xóa / Inactive không tính. Lý do: đúng spec 12.1 + không bỏ sót NL chỉ khai mức ở danh mục (như `Ingredient/GetStock`). | Chỉ chính sách tồn (bỏ sót NL chưa khai chính sách); dùng mức "critical / reorder" của `InventoryBalance/GetSummary` (nhiều cảnh báo hơn, lệch spec). |
| (q) | (BE3.3) Chuông lọc theo chi nhánh: dữ liệu nào lọc được. | `branchId` = đơn vị bất kỳ, lọc gồm **đơn vị con** (ParentId). Kho: `Warehouse.OrganizationUnitId` (tồn, lô, phiếu nhập, nhiệt độ qua khu vực / vị trí kho); phản ánh: `Customer.BranchId`. **Không lọc**: duyệt (hộp duyệt của chính người dùng), tin nhắn lỗi (không gắn chi nhánh). Dữ liệu **không xác định được** đơn vị (kho chưa gắn đơn vị, khách chưa gắn chi nhánh, nhiệt độ mẻ nấu / xe giao) **vẫn tính** ở mọi chi nhánh – thà báo thừa còn hơn ẩn cảnh báo ATTP. Id đơn vị không có → 400. | Bỏ dữ liệu không xác định (có thể ẩn cảnh báo thật); không lọc chi nhánh (chuông không theo ô chọn chi nhánh). |
| (r) | (BE3.3) "Dòng QC đầu vào HOLD": codebase quy HOLD về DAT_MOT_PHAN khi kết luận (T15) nên không còn dòng HOLD. | 2 cảnh báo: `QC_INCOMING_PENDING` = phiếu nhập **Chờ QC** (chưa kết luận, kèm số dòng) → `#/qc-inspection`; `LOT_ON_HOLD` = lô **còn tồn** có `QcStatus = HOLD` hoặc `Status = OnHold` → `#/scm-lot`. Lô KHONG_DAT không có tồn nên không hiện. | Chỉ đếm `QCInspectionLine.Result = HOLD` (luôn 0 với luồng hiện tại). |
| (s) | (BE3.3) Phản ánh "đang mở" và "quá hạn" có tách không; lô sắp hết hạn tính lô nào. | Phản ánh Mới / Đang xử lý tách 2 mã **không trùng nhau**: `COMPLAINT_OVERDUE` (SlaDueAt < bây giờ – như `isOverdue` của CustomerComplaint/GetList, HIGH) và `COMPLAINT_OPEN` (còn hạn / không có hạn, LOW) → badge = tổng count. Lô: `Status = Available`, HSD từ hôm nay tới hết ngày (hôm nay + 2), **còn tồn > 0** (lô đã hết hàng không báo); lô đã quá hạn không thuộc cảnh báo này. Nhiệt độ: `IsWithinRange = 0` trong 48 giờ, mọi nguồn (tay, IoT, mẻ nấu, xe giao). Duyệt: dùng lại `ApprovalRequest/GetMyPending` (HIGH khi có yêu cầu quá hạn). | 1 mã phản ánh đếm cả 2 (khó biết mức gấp); lô theo trạng thái không xét tồn. |
| (t) | (BE3.3, D-57 i) Tìm kiếm toàn cục: trả gì, tìm cột nào. | `q` 2…100 ký tự (sai → 400). Màn hình: mục `ObjectMenu` đang hoạt động, MetaLink `#/…`, người dùng có AllowAccess (admin hết), tên khớp **không dấu / không hoa thường**, ≤ 10. Bản ghi: 8 loại cố định – mã / tên (Customer: mã, tên, tên hiển thị; Order: số đơn; Ingredient / Dish: mã, tên; Supplier: mã, tên, MST; MaterialLot: số lô; Employee: mã, họ tên; PurchaseOrder: số PO), ≤ 5 / loại, chỉ loại có quyền Xem. `type` = **tên danh sách của API dùng chung** (như `Common/GetResources`, dùng tiếp cho GetRelated / GetHistory), không phải tên bảng (vd. `Dish` chứ không `Dishe`); không trả cột. | Tìm toàn văn mọi bảng (chậm, lộ dữ liệu ngoài quyền – D-58). |
| (u) | (BE3.3, D-57 i) Tab Liên quan: nhóm nào, sắp xếp, nhóm rỗng. | 9 nguồn, quan hệ viết cứng trong `CommonRelations` (Customer → Hợp đồng / Đơn / Đơn giao / Phản ánh; Contract → Đơn; Order → Đơn giao / Đối soát / Phản ánh / Đổi món; Supplier → PO / Phiếu nhập / NL NCC / Lô / Sự cố; Ingredient → Lô / NL NCC / Công thức có dòng NL; PurchaseOrder → Phiếu nhập / Đề nghị mua / Sự cố; MaterialLot → Phiếu nhập / Phiếu xuất / Mẻ của lệnh có phiếu xuất lấy lô; Dish → Công thức / Giá thành chuẩn; Employee → Phân ca / Đơn nghỉ). Mỗi nhóm: tên màn + route + tổng + ≤ 8 dòng **mới nhất** theo ngày chứng từ; nhóm count 0 vẫn trả; bỏ nhóm không có quyền Xem; không Xem màn nguồn → 403. | Tự duyệt LOGICAL_RELATIONS lúc chạy (lộ cấu trúc DB – D-58); bỏ nhóm rỗng (FE không hiện được "0"). |
| (w) | (BE3.4, D-57 b) **GAP-KPI-01:** `KpiMetricDefinition` không có cột mục tiêu / chiều mục tiêu, nhưng spec cần `latest.target`, `met` và "đổi mục tiêu → phiên bản mới". | Ghi mục tiêu thành **thẻ máy đọc ở cuối `FormulaDescription`**: `[TARGET >= 95]` / `[TARGET <= 55]` (đơn vị như giá trị: % = 0–100). API nhận / trả `targetValue`, `targetDirection` (HIGHER / LOWER), `formula` (chữ không có thẻ). Chiều mặc định theo mã: WASTE, REJECT, EXPIRY, COST, **LOSS** → càng thấp càng tốt. Snapshot lưu `TargetValue` tại lúc tính (đổi mục tiêu không làm sai số cũ). Lý do: không thêm cột, mục tiêu đi cùng phiên bản. | (1) Anh thêm cột `TargetValue`, `TargetDirection` vào `KpiMetricDefinition` (sạch nhất). (2) Mục tiêu trong `BusinessRules:Kpi` (không theo phiên bản – đổi mục tiêu không tạo phiên bản). |
| (x) | (BE3.4) Phiên bản chỉ tiêu: khi nào tạo, hiệu lực từ ngày nào, xóa thế nào. | Đổi **công thức / mục tiêu / chiều / đơn vị / cách tổng hợp** → phiên bản mới (VersionNo = lớn nhất + 1, **tính cả bản đã xóa mềm** vì UNIQUE gồm cả dòng xóa mềm); hiệu lực từ `EffectiveFrom` gửi lên nếu sau bản đang dùng, không thì **từ hôm nay**; bản cũ chỉ bị đóng `EffectiveTo` = ngày trước đó. Đổi tên / nhóm / đang dùng / ngày hết hiệu lực → sửa tại chỗ bản mới nhất. Chỉ sửa / xóa **bản mới nhất**; xóa chỉ khi chưa có số KPI (đã có → tắt `IsActive`), xóa bản mới nhất thì bản trước mở lại. Không đổi mã. | Cho sửa tại chỗ mọi trường khi chưa có số liệu (linh hoạt, dễ nhầm). |
| (y) | (BE3.4, spec 11.7 "các chỉ tiêu còn lại chờ BA") Công thức + nguồn dữ liệu 11 chỉ tiêu (seed `KpiMetricDefinition_seed.sql`). | **PROD_ACHIEVEMENT** Σ ProductionOutput.AcceptedQuantity ÷ Σ PlannedQuantity mẻ (StartDate, trừ Hủy) ≥ 98; **WASTE_RATE** Σ MealWasteRecord.QuantityMeals ÷ Σ ProducedQuantity ≤ 2; **QC_REJECT_RATE** mẻ QC REJECT ÷ mẻ PASS + REJECT ≤ 1; **QC_CORE_TEMP_PASS** mẻ nấu xong có nhiệt độ lõi gần nhất ≥ `CoreTempMinC` ≥ 100; **QC_SAMPLE_RETAINED** mẻ Đạt / Đã đóng gói có SAMPLE_RETAINED = PASS ≥ 100; **DEL_ONTIME** đơn giao Đã giao trước giờ dự kiến + `BusinessRules:Kpi:OnTimeToleranceMinutes` (**15′**; giờ dự kiến 00:00 = trong ngày) ÷ Đã giao + Thất bại ≥ 95; **INV_ACCURACY** 1 − Σ\|chênh lệch\| ÷ Σ giá trị tồn (× đơn giá lô) của phiếu kiểm kê Đã ghi sổ ≥ 98; **FIN_COST_MEAL** Σ MealCost.TotalActualCost ÷ Σ suất nhận (1 lần / dòng đơn), chưa có mục tiêu; **FIN_FOOD_COST** Σ TotalActualCost ÷ Σ Revenue ≤ 55 (BUSINESS_RULES dòng 32: giá vốn suất / giá bán); **PKG_LOSS_RATE** Σ LOSS ÷ Σ OUT ≤ 3; **CS_COMPLAINT_SLA** phản ánh xong trước hạn ÷ (xong + quá hạn chưa xong), trừ Từ chối ≥ 95. Mã BUSINESS_RULES §12 ánh xạ sang mã spec (ghi trong seed). | Dùng mã BUSINESS_RULES §12 (`ON_TIME_DELIVERY_PCT`…); FIN_FOOD_COST = chỉ nguyên liệu (ActualCost.MaterialCost) ÷ doanh thu đơn – lệch nguồn giữa lệnh SX và đơn. |
| (z) | (BE3.4) Ai được làm mới KPI; INVENTORY_BALANCE; kỳ tính. | `KpiSnapshot/Refresh` **chỉ admin** (không có cột quyền "Làm mới"; xem = quyền Xem `#/kpi-daily`, `#/kpi-monthly`, nhật ký = Xem `#/kpi-refresh`). `INVENTORY_BALANCE` → 400 (R1 tồn tính trực tiếp từ sổ kho). Không làm mới ngày / tháng tương lai; tháng đang chạy tính **tới hôm nay**, số tháng tính thẳng trên cả tháng (không lấy trung bình số ngày). Lỗi khi tính → trả thông báo chung, chi tiết lỗi ghi `AnalyticsRefreshLog.ErrorMessage` + Serilog. Xem mặc định: ngày 30 ngày (tối đa 366), tháng 12 tháng (tối đa 36) – `BusinessRules:Kpi`. | Cho người có quyền Sửa `#/kpi-refresh` bấm làm mới (cần gán quyền trên ma trận cũ). |
| (aa) | (BE3.4, D-45 / D-48) Job KPI tự động. | Đã có code job **KPI_DAILY 23:30** (hôm nay) và **KPI_MONTHLY 23:45** (tháng này) trong `AppDelicare.Services/Jobs/KpiJobs.cs`, gọi cùng `KpiCalculationService.Calculate`; mã job = `AnalyticsRefreshLog.JobCode` = khóa `sp_getapplock` của nút bấm tay → không chạy trùng. Cấu hình `Jobs:KPI_DAILY / KPI_MONTHLY` **Enabled = false** – bật khi anh duyệt. Spec có mốc 17:00 + 23:30: khung job 1 mốc / job → 23:30 (17:00 bấm tay). | Bật ngay (D-45 nói chưa làm job tự động); thêm job thứ hai 17:00. |
| (ab) | (BE3.4, spec "BranchId → OrganizationUnit (PO xác nhận)") Chi nhánh + chất lượng dữ liệu. | `branchId` trống = **toàn công ty** (`BranchId` NULL – R1 1 bếp); có `branchId` → chỉ dữ liệu của chi nhánh: khách `Customer.BranchId` (giao, giá vốn suất, hộp, phản ánh), kế hoạch SX `ProductionPlan.OrganizationUnitId` (mẻ, hao hụt, QC), kho `Warehouse.OrganizationUnitId` (kiểm kê); dòng snapshot riêng. `DataQualityStatus`: **OK** / **INCOMPLETE** – INCOMPLETE khi mẫu số 0, mã chưa có công thức, hoặc **thiếu một phần dữ liệu** (mẻ chưa ghi sản lượng, đơn chưa tính giá vốn suất, dòng kiểm kê không có đơn giá, đơn giao thiếu giờ giao) – vẫn có giá trị từ phần đủ; lý do trả trong `note` của Refresh (bảng không có cột ghi chú). | Chỉ INCOMPLETE khi mẫu số 0 (người xem không biết số đang thiếu). |
| (ac) | (BE3.4) CRUD cũ `KpiDailySnapshot` / `KpiMonthlySnapshot` (Insert / Update / Delete) cho phép sửa tay số KPI. | **Giữ nguyên** (không gỡ API cũ); handoff ghi FE **không dùng** các action ghi đó – số chỉ do `KpiSnapshot/Refresh` ghi. Đề xuất anh duyệt: không cấp quyền Thêm / Sửa / Xóa `#/kpi-daily`, `#/kpi-monthly` cho nhóm nào. | Chặn ghi bằng `[AdminOnly]` trên các action cũ (đổi controller sinh mã). |
| (ad) | (BE3.5, spec 12.1) Tên trạng thái của spec khác code. | Ánh xạ: mẻ "Passed / Packed" = `ProductionBatchStatus.Passed / Packed` (số đạt = `AcceptedQty`, không có thì `ActualQuantity` – như `ProductionBatch/GetBoard`); "HOLD / REJECT" = `ProductionBatche.QcStatus` HOLD / REJECT; "QCInspectionLine.Result = HOLD chưa xử lý" (không còn – T15 quy HOLD về DAT_MOT_PHAN) = **lô còn tồn đang tạm giữ** (chuông `LOT_ON_HOLD`, D-57 r); `DeliveryExecution.Status = DELIVERED` = trạng thái thực hiện giao (dòng thực hiện mới nhất, chưa có thì suy theo đơn giao / điểm dừng – `DeliveryRules.ExecutionStatus`, dùng chung với `DeliveryExecution/GetBoard`); "CheckedIn / Completed" = `ShiftAssignmentStatus`; "Open / InProgress" = `ComplaintStatus`; "tồn dưới mức" = quy tắc chuông `STOCK_BELOW_MIN` (D-57 p). | Đếm đúng chữ spec (QCInspectionLine HOLD luôn 0; DELIVERED chỉ khi có dòng DeliveryExecution – đơn giao T19 không có dòng sẽ không được tính). |
| (ae) | (BE3.5) Lọc ca / chi nhánh và phạm vi từng khối dashboard. | Chi nhánh **gồm đơn vị con** (như chuông). Đơn / suất / biểu đồ / giao: theo `Customer.BranchId` của khách (khách chưa gắn chi nhánh **không** tính khi lọc – như `Order/GetBoard`); kế hoạch SX: `ProductionPlan.OrganizationUnitId` thuộc chi nhánh **hoặc trống** (R1 1 bếp, KH- không gắn đơn vị); nhân sự: đơn vị của nhân viên; tồn / lô / phản ánh: như chuông (D-57 q). Ca: suất = dòng đơn của ca; đơn = đơn có dòng thuộc ca; mẻ = ca của lệnh SX; ca làm = ca được phân; **giao / POD không lọc ca** (đơn giao không có ca). Mẻ **Hủy không tính** (bảng mẻ `ProductionBatch/GetBoard` vẫn cộng mẻ Hủy vào số kế hoạch – dashboard bỏ để % đúng). `date` trống = hôm nay; `percent` = null khi không có mẻ. 6 đơn đầu theo số đơn (như Order/GetBoard), đơn giao Hủy không hiện. | Lọc chi nhánh đúng 1 đơn vị (không đơn vị con); tính cả mẻ Hủy cho khớp tuyệt đối bảng mẻ. |
| (af) | (BE3.5, spec 12.1 cache 60 giây) Cache dashboard khi cảnh báo phụ thuộc người dùng. | Cache **phần chung** (mọi khối trừ `alerts`) 60 giây theo (ngày, ca, chi nhánh) – `BusinessRules:Dashboard:CacheSeconds`; `alerts` = `Common/GetAlerts` của người đang đăng nhập (cache riêng theo người – BE3.3) → không lộ cảnh báo giữa người dùng. Thẻ KPI tồn / lô / phản ánh dùng `CommonService.GetSharedCounts` (cùng quy tắc chuông, không lọc quyền). | Cache theo (người, ngày, ca, chi nhánh) – tốn bộ nhớ, ít trúng cache. |
| (ag) | (BE3.5) KPI snapshot trên dashboard. | Đọc `KpiDailySnapshot` của ngày: không chọn chi nhánh → dòng **toàn công ty** (`BranchId` trống); chọn → đúng chi nhánh đó (không cộng đơn vị con); mỗi chỉ tiêu lấy `MetricVersion` cao nhất; `value` / `target` = `MetricValue` / `TargetValue`; chưa có → null. Tên / đơn vị từ `KpiMetricDefinition` (bản hiệu lực tại ngày). Chiều: thẻ `[TARGET <= x]` trong `FormulaDescription` = càng thấp càng tốt, `[TARGET >= x]` = càng cao; không có thẻ → mã chứa COST / WASTE / REJECT / EXPIRY / LOSS là càng thấp càng tốt. Không phụ thuộc code BE3.4. | Trung bình các chi nhánh khi không chọn (như mockup). |
| (ah) | (BE3.5, spec 12.2) Hành trình đơn: liên kết chặng + trạng thái chặng. | 8 chặng cố định ORDER → PRODUCTION_PLAN → PRODUCTION → PACKING → DELIVERY → POD → RECONCILIATION → COMPLAINT (thêm phản ánh; không thêm dự báo / hợp đồng – chỉ số hợp đồng ở đầu). Liên kết viết cứng: kế hoạch = KH- có ngày SX = ngày ăn (đơn vị trống / thuộc chi nhánh của khách) – **gộp theo ngày, dùng chung mọi đơn** (GAP-MRP-01: `ProductionPlanLine.OrderLineId` chỉ là dòng đơn đầu tiên nên không dùng để lọc); lệnh SX = lệnh của KH đó thuộc ca của dòng đơn (dòng không có ca → mọi lệnh); mẻ theo lệnh; đóng gói / đơn giao / đối soát qua `OrderId`; chuyến qua điểm dừng / `DeliveryRouteId`; POD theo đơn giao (số = số đơn giao); đối soát số = số đơn; phản ánh gắn đơn hoặc đơn giao của đơn. Trạng thái chung: NotStarted / InProgress / Done / Issue (mẻ toàn hỏng, chỉ còn đơn giao thất bại, phản ánh còn mở) / Cancelled (đơn hủy) / None (không có phản ánh = xong). Đơn: Nháp / Đã gửi = đang làm. KH: xong khi Đã phát hành / Hoàn thành. ≤ 20 chứng từ / chặng (`documentCount` = tổng). | Tính sản xuất theo món của đơn (thực đơn → món → lệnh SX) – chính xác hơn nhưng phức tạp, chậm. |
| (ai) | (BE3.5) Quyền hành trình đơn; mục menu `#/flow-e2e` chưa có trong ObjectMenu. | **Không seed menu mới**: `Dashboard/GetOrderJourney` cho người Xem 1 trong `#/flow-e2e`, `#/dash-exec`, `#/crm-order` (không có → 403); chứng từ mỗi chặng chỉ trả khi được Xem màn của chứng từ (`canView`, `documentCount`). `Dashboard/GetExecutive` = Xem `#/dash-exec` (ControllerScreens sẵn có). Khi anh muốn màn `#/flow-e2e` riêng: thêm dòng ObjectMenu add-only + UserRole (không cần sửa code). | Seed ngay `#/flow-e2e` vào ObjectMenu_seed + UserRole_seed (phải chạy script trên DB dev / staging). |
| (aj) | (BE3.7, D-58) `MetaData/GetStatuses` (T45B.5) trả khóa bộ trạng thái dạng `Order.Status` (tên thực thể.cột) cho FE lấy nhãn. | ✅ **Anh chốt 2026-11-17: giữ nguyên** – chỉ là khóa tra nhãn trạng thái, không trả cấu trúc bảng / cột / quan hệ / dữ liệu mẫu; test `NoDatabaseStructureApiTests` chặn API tra cứu cấu trúc. | Đổi sang mã trung tính (FE phải sửa). |

## T23 – Job tự động (AppDelicare.Job, D-48): câu hỏi kèm đề xuất (khối riêng để dễ gộp)
| Mã | Câu hỏi | Đề xuất của em | Ảnh hưởng |
|---|---|---|---|
| D-59 | ✅ **Anh chốt 2026-11-17: đồng ý đề xuất (a)–(f), (h); (g) đã bỏ theo D-60.** **T23 – job tự động: các quy tắc PROPOSED đã cài (mẫu hỏi D-49, bảng D-59 ngay dưới).** Không mục nào BLOCKED; em đã làm theo "Đề xuất". Ghi chú: **D-05** ("job chạy ngay trong backend, hosted service") đã được **D-48** (anh chốt sau, cùng ngày) thay – job chạy ở tiến trình riêng `AppDelicare.Job`, các ý còn lại của D-05 giữ nguyên (không bảng mới, lịch trong cấu hình, Serilog + `AnalyticsRefreshLog`, `sp_getapplock`). | Anh trả lời "đồng ý D-59" hoặc sửa từng mục | Job, deploy |
| D-60 | **Triển khai trên Linux + Docker cho cả test và production** (anh chốt 2026-11-17). Thành phần: container `api`, container `job` (đúng 1 bản, `restart: unless-stopped`), Nginx (phục vụ Angular build + HTTPS + chuyển tiếp `/api` vào `api`), SQL Server riêng (server / container có ổ dữ liệu + backup). Bỏ IIS / Windows Service / Task Scheduler cho production (`deploy/iis/` chỉ còn để chạy thử trên máy dev Windows). Bắt buộc: (1) SQL Server `TZ=Asia/Ho_Chi_Minh` (cột mặc định `sysdatetime()` phải cùng giờ VN với IClock); (2) ứng dụng KHÔNG dùng `sa` – tài khoản SQL riêng quyền đọc / ghi / chạy SP, không DDL; (3) health check cho `job` (file nhịp); (4) log ra console, Docker giữ + xoay vòng; (5) `docker-compose.production.yml` (không kèm SQL), bí mật qua `.env` trên server, không commit. Task **T48.4**. Thay thế phương án systemd (không chọn: cài .NET trực tiếp, lệch cách deploy với test). | 2026-11-17 (anh chốt) |
| D-61 | **SQL Server: chuẩn = 2022 (mức tương thích 160)** (anh chốt 2026-11-17). Máy anh **giữ SQL Server 2025** cho DB dev nhưng **hạ mức tương thích DB xuống 160**; máy dev FE, server test, production dùng 2022. Chỉ dùng cú pháp có trong 2022 (danh sách cấm ở CLAUDE.md mục DB, quy tắc 0). Không chuyển dữ liệu bằng `.bak` giữa 2025 → 2022 (không khôi phục ngược được) – chỉ bằng script. Mức 160 không chặn hết hàm mới (Microsoft: chỉ `REGEXP_LIKE` / `REGEXP_MATCHES` / `REGEXP_SPLIT_TO_TABLE` bị chặn, các hàm regex scalar khác chạy ở mọi mức) → bổ sung test quét mã + kiểm tra trên SQL Server 2022 (Docker) trước mỗi lần gộp `main`. Task **T48.5**. Phương án không chọn: chạy DB dev trên SQL 2022 Docker (đồng nhất hơn nhưng anh muốn giữ DB dev hiện tại). | 2026-11-17 (anh chốt) |

#### D-59 – T23: câu hỏi kèm đề xuất (PROPOSED – BA/PO CONFIRM, đã cài theo "Đề xuất")
| # | Vấn đề | Đề xuất (em chọn) + lý do | Phương án khác |
|---|---|---|---|
| (a) | Job nào trong R1 (AGENTS.md §2 có 7 job + 2 job đợt bot). | **5 job:** `LockOrders` 20:00 (khóa đơn D+1), `Mrp` 20:30 (MRP D+1 **+ đề nghị mua** – gộp PurchaseProposal 21:00 vì `MaterialRequirement/Calculate` đã tạo đề nghị mua Nháp), `LotExpiry` 00:15, `ContractExpiry` 00:30, `MarkAbsent` 08:00. **Không làm** ApprovalExpiry / ComplaintSlaWatch: quá hạn đã là cờ `isOverdue` tính lúc đọc (D-52 e, BE2.1), chưa có kênh thông báo (bot để sau) → job chỉ đếm, không có giá trị. RemindUnconfirmedOrders 19:00 / KpiDailySnapshot 22:00 → đợt bot / KPI. | Thêm job "nhắc" ghi danh sách vào log mỗi giờ (không ai đọc khi chưa có bot). |
| (b) | `ContractExpiry`: hợp đồng nào chuyển Hết hạn. | Chỉ hợp đồng **Hiệu lực** có `EffectiveTo` **< hôm nay** (ngày cuối vẫn còn hiệu lực), ghi chú "Hết hạn ngày dd/MM/yyyy"; không đụng đơn (đơn sau ngày hết hiệu lực đã bị chặn khi tạo). Nút tay `Contract/ExpireOverdue` (preview), quyền **Sửa** `crm-contract`. | Hết hạn ngay trong ngày cuối; tự hủy đơn còn mở sau ngày hết hạn. |
| (c) | `MarkAbsent` chạy lúc nào (spec "job cuối ngày"). | **08:00 sáng hôm sau, cho ngày hôm qua** – để ca đêm `DEM_23H` (kết thúc sáng nay) cũng đã hết giờ. Bảng công vẫn tự tính vắng trước đó (D-55 j). | 23:30 cùng ngày (ca đêm bị sót, phải bấm tay). |
| (d) | Đa chi nhánh: MRP / chốt vắng theo đơn vị nào. | **Toàn công ty** (`OrganizationUnitId` trống) – R1 1 bếp trung tâm. Khi có nhiều bếp: thêm cấu hình `Jobs:Mrp:OrganizationUnitIds`. | Chạy riêng từng chi nhánh ngay từ bây giờ. |
| (e) | Tài khoản ghi của job. | User dịch vụ **`system`**, Id cố định `061877ad-396c-4386-8868-25d4940bf467` (seed `DB/seed/SystemUser_seed.sql`, **không đăng nhập được**, không nhóm quyền) = `SystemUsers:JobUserId`. Chạy tay `api/Job/Run` ghi dưới **admin bấm**. Lưu ý: admin đừng "đặt lại mật khẩu" cho user này. | Dùng user admin cho job (lẫn thao tác người / máy trong lịch sử). |
| (f) | Lỡ giờ (máy / container tắt) và lỗi. | **Chạy bù trong ngày** khi bật lại (mốc hôm nay đã qua mà chưa có lần chạy nào); **không thử lại tự động** khi Failed (xem `api/Job/GetAll`, bấm `Job/Run`). Nghiệp vụ từ chối (Result 400, vd. chưa có đơn đã khóa) = **Skipped**, không phải lỗi. | Thử lại mỗi 15′ khi Failed; chạy bù cả ngày hôm trước. |
| (g) | ~~Chạy trên Windows / IIS.~~ **BỎ – D-60 (2026-11-17): server Linux + Docker, KHÔNG dùng Windows Service / Task Scheduler, KHÔNG thêm gói `WindowsServices`.** (Ghi chú cũ:) | **Task Scheduler** ("At startup", restart on failure) chạy `dotnet AppDelicare.Job.dll` – không cần gói mới. Chạy dạng **Windows Service** cần gói `Microsoft.Extensions.Hosting.WindowsServices` 8.x (Microsoft, MIT) → **chờ anh duyệt** gói mới (CLAUDE.md). Docker: service `job` 1 bản. | Duyệt gói WindowsServices ngay (em thêm `UseWindowsService()` – 1 dòng). |
| (h) | Cấu hình nghiệp vụ của Job. | Job đọc **chính `appsettings*.json` của WebApi** (link → `appsettings.shared*.json`) rồi `appsettings.json` riêng (log, `JobHost:PollSeconds`) → BusinessRules / lịch `Jobs` chỉ có 1 nguồn; `api/Job/GetAll` và Job thấy cùng lịch. | Chép cấu hình sang Job (dễ lệch). |

## T48.4 – Production Linux + Docker (D-60): đề xuất đã cài (mẫu D-49 – làm theo "Đề xuất" khi anh chưa trả lời)

> ✅ **Anh chốt 2026-11-17 ("đồng ý và tiếp tục"): đồng ý toàn bộ (a)–(e).** Cùng lúc anh đồng ý đề xuất T48.5: hạ `AppDelicare_Staging` về mức 160 (đã làm 2026-11-17) và push các commit T48.5.
| # | Vấn đề | Đề xuất (em chọn) + lý do | Phương án khác |
|---|---|---|---|
| (a) | Angular build ở đâu cho nginx. | **Dockerfile nginx 2 giai đoạn** (node 20 build `app-delicare-client` → nginx 1.27 alpine) – server chỉ cần `git pull` + `up --build`; không sửa code FE (D-49). | Dev FE build sẵn rồi chép `dist` lên server. |
| (b) | Giờ SQL Server lệch giờ VN. | `/health` mục `dbclock` = **Degraded** (HTTP vẫn 200) + Job cảnh báo khi khởi động – không chặn chạy (giám sát thấy ngay). Máy dev hiện lệch −900 phút (LocalDB theo giờ máy). | Unhealthy (Docker coi container hỏng, dễ khởi động lại liên tục). |
| (c) | Staging / server dev FE chưa có tài khoản SQL ứng dụng. | Compose staging **giữ sa khi chưa đặt** `APP_DB_USER` / `APP_DB_PASSWORD` (không làm gãy lệnh cập nhật tự động của dev FE sau git pull); production **bắt buộc** tài khoản ứng dụng. | Bắt buộc ngay cả staging (server dev FE phải sửa staging.env trước khi pull). |
| (d) | Mật khẩu tài khoản ứng dụng. | ASCII in được, ≥ 12 ký tự, `CHECK_POLICY = ON`; truyền dạng hex trong file tạm (không lên dòng lệnh / log). | Cho phép Unicode (phức tạp khi truyền qua sqlcmd). |
| (e) | Job khỏe / không khỏe. | File nhịp ghi mỗi vòng quét (30 giây) và sau mỗi job; HEALTHCHECK `--healthcheck` (không dựng host) – quá 2 phút không ghi = unhealthy. Job chạy rất lâu (> 2 phút) có thể bị báo unhealthy tạm thời. | Endpoint HTTP trong Job (thêm web server cho worker). |

## Rà soát BE (2026-11-17) – đề xuất còn lại (mẫu D-49, chưa làm – chờ anh chọn)
| # | Vấn đề | Đề xuất (em chọn) + lý do | Phương án khác |
|---|---|---|---|
| (a) | 117 API `<Entity>/GetAllData` (sinh mã cũ) trả **cả bảng**, đồng bộ, có tracking – gồm bảng tăng nhanh (InventoryTransaction, TemperatureLog, OrderLine, DeliveryEvent, AttendanceEvent…) → 1 lần gọi có thể làm api hết bộ nhớ. | **Giới hạn chung**: `AsNoTracking().Take(GetAllDataMaxRows)` (cấu hình, mặc định 5.000) + `ToListAsync` cho mọi GetAllData; **chặn hẳn** (404) GetAllData của bảng giao dịch / log (danh sách cố định). FE dùng `GetAll` có phân trang. | Chỉ chặn bảng giao dịch (ít đụng FE nhưng bảng danh mục lớn vẫn rủi ro) / giữ nguyên |
| (b) | Truy vấn lặp: quy đổi ĐVT đọc lại cả bảng mỗi lần (giá vốn món / lịch thực đơn ~700 truy vấn), hộp duyệt + chuông cảnh báo gọi mô tả từng yêu cầu, mẫu đơn / tạo đơn từng ô điểm × suất, đối soát từng đơn, MRP từng PO. | Làm 1 đợt **"gom truy vấn"**: nạp 1 lần / request (bộ nhớ đệm quy đổi như MRP đã có), đếm-only cho chuông cảnh báo; kết quả API giữ nguyên, đo trước / sau bằng `.http`. | Để sau go-live, chỉ sửa khi đo thấy chậm |
| (c) | 3 màn danh sách (`ContainerReturn`, `CustomerComplaint`, `SupplierIssue`) tải hết rồi phân trang trong C#. | Đếm trạng thái + `Skip/Take` trên SQL (cùng kết quả). | Giữ nguyên tới khi dữ liệu lớn |
| (d) | Nhập Excel danh mục không giới hạn kích thước / số dòng, 1 transaction dài. | Giới hạn 10 MB + 5.000 dòng (cấu hình), báo lỗi rõ. | Commit theo lô 500 dòng (phức tạp hơn, mất "tất cả hoặc không") |
| (e) | Job lỗi (Failed) coi như đã chạy → mất MRP / khóa đơn tới hôm sau; máy tắt qua 0 giờ → mất lượt hôm trước. | Job **Failed được chạy lại** tối đa 3 lần (cách 10 phút); job theo ngày (LockOrders, MarkAbsent) **chạy bù** lượt hôm qua nếu chưa Succeeded; job tôn trọng `CancellationToken`. | Chỉ cảnh báo (người chạy tay `Job/Run`) |
| (f) | `InventoryBalance/RebuildBalances` nạp toàn bộ sổ cái vào bộ nhớ. | `GroupBy + Sum` trên SQL. | Giữ (chỉ admin bấm tay, ít dùng) |
| (g) | Code mẫu template `Patient*` / `MedicalExamination` / `MedicineWarehouse` / `TestDemo` còn API (có `.GetAwaiter().GetResult()`, PageSize 1e9). | **Ẩn khỏi route** (AdminOnly + đánh dấu cũ), chưa xóa file. | Xóa hẳn controller / service mẫu |
| (h) | Token cũ còn dùng được (tới 120 phút) sau khi khóa tài khoản / reset mật khẩu với API SkipPermission. | Kiểm `IsActive` + "mật khẩu đổi sau thời điểm phát token" trong PermissionFilter cho cả API tự phục vụ (dùng cache quyền sẵn có). | Rút thời hạn token còn 30 phút + refresh token (D-47) |

## BOT – Bot Telegram nội bộ và kênh tin nhắn (D-62, anh chốt 2026-11-18)

> Chi tiết: `docs/claude/BOT_SOURCE_ARCHITECTURE.md` (kiến trúc ứng dụng + source), `docs/claude/BOT_TELEGRAM.md` (tính năng, trải nghiệm, thông báo). Task: ROADMAP mục "ĐỢT BOT". Thay T40; **D-06 / GAP-INT-01 (khách Zalo) vẫn mở** – chốt khi làm Zalo.

| Mã | Quyết định | Ngày |
|---|---|---|
| D-62 | ✅ **Anh chốt 2026-11-18 – kiến trúc và trải nghiệm bot.** (a) **Container `messaging` / project `AppDelicare.Messaging` chứa TẤT CẢ bot** (Telegram Vận hành, Điều hành; sau này Zalo OA, Facebook), **không ProjectReference nào**, **không chuỗi kết nối DB**, gọi `api` qua HTTP; bỏ project `AppDelicare.Integration` (kênh → Messaging; Obsidian exporter → Services + Job khi làm T50); Tool Gateway giữ T30. (b) Bot gọi API nghiệp vụ bằng **JWT của chính user** (token exchange `BotChannel/IssueUserToken`, hạn 10′, khóa client `MESSAGING`); API nội bộ `api/BotChannel/*` chặn từ ngoài ở nginx. (c) **Outbox:** Service ghi `OutboundMessage` = mã mẫu tin + dữ liệu trong cùng transaction; câu chữ chỉ ở `Messaging/Presentation`; `IntegrationLog` chỉ `api` ghi. (d) **3 bot:** `VH` Vận hành (mọi nhân viên), `DH` Điều hành (quản lý), `TRO_LY` Trợ lý (Hermes – chạy riêng); mỗi bot 1 `IntegrationChannel` + 1 `BotConfiguration`; 3 bộ bot DEV / TEST / PROD. Quyền vào bot = ObjectMenu `#/bot-van-hanh`, `#/bot-dieu-hanh`; chức năng = quyền ObjectMenu của màn tương ứng. (e) **Trải nghiệm = 4 thứ:** Thẻ ca (ghim, cập nhật trong ca), Thẻ việc (mọi thông báo có nút; 3 mức 🔴 / 🟡 im lặng / ⚪ gom; sửa đồng loạt; nhận xử lý; leo thang), QR "quét để làm", Menu dự phòng (3 nút cố định, ≤ 6 chức năng thì phẳng, phân hệ → chức năng, bàn phím theo việc, gõ mã, lệnh "/" theo chat). Duyệt theo mức rủi ro (thấp: 1 chạm + hoàn tác 10″; cao và mọi từ chối: 2 bước). Nhập liệu điền sẵn / nút chọn. Giờ yên lặng theo ca. (f) **Đăng ký:** QR cổng → chia sẻ số điện thoại (Telegram xác thực) → khớp duy nhất `Employee.Phone` / `Person.PhoneNumber`; người có quyền duyệt / quản trị thêm mã web; HR cấp mã khi không khớp. (g) **Hermes chạy riêng:** cấu hình ở `agents/hermes/` cùng repo; dev chạy trên máy anh; server test / production = container `hermes`. Vault Obsidian = volume trên server. (h) Chuẩn bị Zalo: `Channels/` + `Audiences/`, mọi API / outbox dùng `channelCode`; phía khách dùng API riêng lọc theo khách (làm khi mở Zalo). (i) Phân pha: R1 cốt lõi BOT-1.1–1.7, R1 hoàn thiện BOT-2.1–2.4 + 2.9, sau go-live BOT-3.x. | 2026-11-18 (anh chốt) |

#### D-62 – Giá trị PROPOSED để Claude Code làm theo (mẫu D-49 – BA/PO chỉnh khi UAT)
| # | Vấn đề | Đề xuất (em chọn) + lý do | Phương án khác |
|---|---|---|---|
| (p1) | Chống trùng update khi chưa có unique index. | `INSERT … WHERE NOT EXISTS` với `UPDLOCK, HOLDLOCK` theo `IdempotencyKey` trong 1 transaction; **GAP-INT-02** đề xuất DBA thêm unique index có lọc (script `DB/proposed/`, không tự chạy). | Tạo index ngay (cần anh duyệt DDL). |
| (p2) | Trạng thái mới. | Inbound: `Processing`, `Ignored`; Outbound: `Sending`, `Blocked` (người dùng chặn bot), `Cancelled` (hoàn tác / hết hạn); Identity: `Blocked`. Ghi PROPOSED vào STATUS_CATALOG khi BA rà (không sửa `docs/reference`). | Chỉ dùng giá trị có sẵn (không phân biệt đang xử lý / bị chặn). |
| (p3) | Gửi chậm (giờ yên lặng) khi `OutboundMessage` không có cột hẹn giờ. | `PayloadJson.notBefore`; `ClaimOutbound` lọc `JSON_VALUE(PayloadJson,'$.notBefore')` (SQL 2022 có); **GAP-INT-03** đề xuất cột `ScheduledAt`. | Job tự giữ tin trong bộ nhớ (mất khi khởi động lại). |
| (p4) | Dòng thời gian của sự việc liên phòng không phải phản ánh. | Lưu trong `PayloadJson` tin gốc (theo `CorrelationId`); khi có T50 thì ghi Obsidian `20_Su_co` lúc đóng; **GAP-INT-04** (chỗ lưu bền để tra cứu). Phản ánh khách → `ComplaintHistory`. | Tạo phản ánh nội bộ cho mọi sự việc (sai nghĩa bảng). |
| (p5) | Mức rủi ro duyệt. | Theo BOT_TELEGRAM §4, cấu hình `Messaging:ApprovalRisk`; loại chưa liệt kê = Cao. | Mọi duyệt 2 bước (chậm, quản lý bỏ bot). |
| (p6) | Leo thang 🔴. | Theo BOT_TELEGRAM §5.2 (VD ATTP 10′ → 20′), cấu hình `Messaging:Escalation`. | Không leo thang (cảnh báo có thể "chết" trong chat). |
| (p7) | Giờ yên lặng. | Theo phân ca (trong ca hoặc ≤ 60′ trước ca); người không có phân ca: 07:00–21:00. 🔴 gửi ngay cho người đang trực. | Giờ cố định 22:00–06:00 (sai với ca đêm). |
| (p8) | Người chỉ có `EmployeeId` (không tài khoản web). | Không cấp JWT; dùng `BotChannel/Employee*` (chỉ dữ liệu / đơn của chính mình), ghi dưới `system` + ghi chú nguồn "Telegram – <tên>". | Bắt buộc mọi nhân viên có tài khoản web (tốn công tạo vài trăm tài khoản). |
| (p9) | Khớp số điện thoại. | Chuẩn hóa VN (`+84` / `84` / `0`), so `Employee.Phone` và `Person.PhoneNumber`; khớp **đúng 1** hồ sơ mới liên kết; người có quyền duyệt / IsAdmin thêm mã web. | Khớp theo số cuối / cho chọn hồ sơ (dễ nhầm người). |
| (p10) | Hạn mã liên kết. | Mã user tự tạo: 15′; mã HR cấp cho nhân viên: 72 giờ; dùng 1 lần (ghi vào `IntegrationLog` LINK để chặn dùng lại). | Không hạn. |
| (p11) | Vị trí trực tiếp tài xế. | Chỉ báo `api` khi vào / ra bán kính 150 m; không lưu từng điểm; nút tay luôn còn. | Lưu mọi điểm vị trí (phình `InboundMessage`). |
| (p12) | Ảnh QR. | BE chỉ sinh **link** `t.me/<bot>?start=…`; ảnh QR do FE sinh ở màn in hoặc in sẵn – **không thêm thư viện vẽ QR** ở BE. | Thêm gói QR cho BE (cần anh duyệt gói mới). |
| (p13) | Thẻ ca cập nhật bao lâu một lần. | Khi có sự kiện, tối đa 1 lần / 5′ / người (giới hạn tốc độ Telegram). | Cập nhật theo lịch cố định 15′. |
| (p14) | BOT-1.1: `IntegrationChannel.EnvironmentCode` khi seed (seed không biết đang chạy môi trường nào). | Seed ghi `Development`; staging / production sửa trên màn `#/int-channel` (cột chỉ để hiển thị – token lấy theo env của container). | Thêm biến sqlcmd `EnvironmentCode` cho Deploy-Database / db-init |
| (p15) | BOT-1.1: ai có bot Điều hành (`#/bot-dieu-hanh`) – trưởng phòng dùng chung nhóm quyền với nhân viên. | Seed cấp DH cho CEO, CEO-PMO, COO, FIN-ACC; trưởng phòng do admin cấp thêm trên ma trận quyền. | Tạo nhóm quyền "Trưởng phòng" riêng (thêm dữ liệu UserGroup) |
| (p16) | BOT-1.1: giờ thử lại tin gửi lỗi (không có cột hẹn giờ). | `QueuedAt` = giờ được phép gửi lần kế (giờ tạo gốc = `CreatedDate`); hết 5 lượt → giữ Failed, gửi lại bằng nút Retry. | Tính từ `ModifiedDate` (audit ghi giờ máy, không theo IClock) |
| (p17) | BOT-1.2: người có quyền duyệt / admin chỉ khớp số điện thoại – "chưa được dùng chức năng duyệt" lưu ở đâu (không cột mới). | Trạng thái định danh mới `PendingCode`; token bot của họ có claim `bot_limited` → PermissionService bỏ quyền admin + mọi mục duyệt (403) cho tới khi nhập mã web. Đã nhập mã = có log LINK_CODE / LINK_ADMIN. | Không cấp token cho tới khi nhập mã (người duyệt không dùng được bot chút nào) |
| (p18) | BOT-1.2: 1 người liên kết tài khoản Telegram thứ 2 trên cùng bot (đổi điện thoại / tài khoản). | Định danh cũ của người đó trên bot đó → `Revoked` (mỗi người 1 Telegram / bot – tránh tin gửi 2 nơi). | Cho nhiều tài khoản Telegram / người |
| (p19) | BOT-1.2: nhân viên và tài khoản web không có cột nối (Employee không có UserId / PersonId). | Cùng số điện thoại (Employee.Phone = Person.PhoneNumber của User) = cùng người → định danh ghi cả UserId + EmployeeId; khớp > 1 nhân viên hoặc > 1 tài khoản → từ chối, HR cấp mã. | GAP: thêm cột Employee.UserId (cần anh duyệt DDL) |
| (p20) | BOT-1.3: logging của messaging. | Console sẵn có của .NET (1 dòng / sự kiện) – không thêm gói (Serilog) vào project không ProjectReference; Docker giữ log (json-file xoay vòng). | Thêm Serilog.AspNetCore (gói đã dùng ở api) |
| (p21) | BOT-1.3: chế độ bot ở server test / dev (compose staging + gốc) khi chưa có domain HTTPS. | Mặc định **Polling** (`MESSAGING_MODE`), production **Webhook**. nginx production `/tg/` dùng resolver Docker để messaging tắt không làm sập nginx. | Webhook ở mọi môi trường (cần domain + chứng chỉ cho server test) |
| (p22) | BOT-1.4: "Chờ tôi duyệt" trên bot với admin (admin có mọi quyền → thấy mọi yêu cầu). | `GetMyPending?explicitOnly=true`: chỉ bước có quyền Duyệt được cấp rõ qua nhóm (BOT_TELEGRAM §3.3 "admin không bị ngập"); web giữ như cũ. Admin cần duyệt trên bot → cấp mục "Duyệt – …" cho nhóm của admin. | Admin thấy hết như web |
| (p23) | BOT-1.4: ngữ cảnh ForceReply (lý do từ chối) cho tin trả lời trực tiếp (không qua outbox). | Giữ trong bộ nhớ messaging 30′; messaging khởi động lại giữa chừng → người dùng bấm Từ chối lại (chưa ghi gì). Tin outbox (BOT-1.7) giữ trong PayloadJson.replyContext. | Lưu ngữ cảnh vào InboundMessage / OutboundMessage (phải ghi thêm 1 tin outbox cho mỗi câu hỏi) |
| (p24) | BOT-1.5: 🔁 Đổi ca trên bot cần chọn ca của đồng nghiệp nhưng nhân viên không có quyền xem lưới phân ca (`ShiftAssignment/GetGrid` cần quyền màn phân ca). | Thêm action tự phục vụ `ShiftAssignment/GetSwapCandidates` (ca Kế hoạch của nhân viên đang làm cùng đơn vị, ± 7 ngày, chỉ tên + ca – không lộ dữ liệu khác) – làm ở BOT-1.5c. | Chỉ cho "nhường ca" cho người do quản lý chọn trên web |
| (p25) | BOT-1.5a: ✅ Xong mẻ – số suất điền sẵn. | Nút 1 chạm = số kế hoạch, kèm −2% / −5% và gõ số (BOT_TELEGRAM "điền sẵn số đã biết"); api kiểm hợp lệ. | Luôn bắt gõ số (chậm, dễ sai) |
| (p26) | BOT-1.5b: 🚚 Chuyến của tôi – tài xế nào? | API tự phục vụ `DeliveryRoute/GetMine` (chỉ cần đăng nhập): chuyến có `DriverId` = nhân viên của tài khoản (`HrRules.ResolveEmployeeAsync`, như `ShiftAssignment/GetMine`); thao tác ghi (Xuất phát / Đến / Giao / Không giao được) vẫn cần quyền màn chuyến / điểm dừng. | Bot lọc `GetBoard` theo tên tài xế (cần quyền xem mọi chuyến, lộ chuyến người khác) |
| (p27) | BOT-1.5b: nhiệt độ dưới ngưỡng (< 60 °C) và ảnh ký nhận trên bot. | Nút nhiệt độ chỉ từ ngưỡng trở lên; gõ số thấp hơn → api báo cần hành động khắc phục → ghi trên web. Ảnh ký nhận để BOT-1.5c (cần tải ảnh lên `DocumentStorage`). Người nhận gõ tên (bắt buộc như web). | Hỏi hành động khắc phục ngay trên bot (thêm 1 bước gõ – để 1.5c nếu anh cần) |
| (p28) | BOT-1.5b: phân hệ 🍱 Điểm phát hiện theo quyền `#/crm-reconciliation`. | Giữ – seed hiện cho OPS-LOG quyền **xem** màn đối soát nên tài xế cũng thấy 2 nút Điểm phát; bấm 🧮 đối soát không có quyền ghi → api từ chối có lời báo. Muốn gọn: bỏ quyền xem `#/crm-reconciliation` của OPS-LOG trên ma trận quyền. | Gắn Điểm phát với mục menu riêng (cần thêm ObjectMenu – dữ liệu cấu hình) |
| (p29) | BOT-1.5c: chỗ thiếu API cho chức năng chỉ xem. | Dùng API có sẵn, không thêm API: 📦 Đơn ngày mai / ⏰ Khách chưa chốt hiện **mọi khách** (chưa có lọc "khách tôi phụ trách" – `Customer.UserAssignId` chưa dùng ở đâu); 🧾 PO sắp về / 🚛 Hàng về lọc trong bot từ `GetAll` (SP so ngày bằng `=`, tối đa 100 dòng mỗi trạng thái); 🌡 nhiệt độ chỉ có số đếm từ chuông cảnh báo. | Thêm `Order/GetBoard?mine=true`, `PurchaseOrder/GetList?expectedFrom&to`, `TemperatureLog/GetOutOfRange` (làm khi anh cần – nhỏ, không bảng mới) |
| (p30) | BOT-1.5c: 🔁 Đổi ca cho người chỉ có EmployeeId (công nhân không có tài khoản web). | Chưa làm – đổi ca qua bot cần tài khoản web (JWT của chính mình); công nhân nhờ tổ trưởng / làm trên web. | Thêm `BotChannel/EmployeeGetSwapCandidates` + `EmployeeCreateSwap` như xin nghỉ (BOT-1.5a) |
| (p31) | BOT-1.6: nội dung bot Điều hành. | Chỉ xem, dùng API có sẵn: 📊 tổng quan (Dashboard/GetExecutive), 🚨 việc đang mở (chuông cảnh báo – chỉ màn được xem), 🎯 KPI 7 ngày / 📅 tháng, 📈 tiến độ bếp, 🗺 giao vận, 📦 tồn + thiếu hụt (dùng lại chức năng VH), 🔍 truy xuất (gõ mã). Duyệt = ⏳ Chờ tôi duyệt (chỉ bước được cấp rõ – admin không thấy, BOT-1.4). Phân hệ Bếp / ATTP / Giao vận… chỉ ở bot VH. Báo cáo theo vai (bản tin 7h, 17h) để BOT-2.3. | Đưa toàn bộ phân hệ VH sang DH (menu dài, lẫn việc tác nghiệp) |
| (p32) | BOT-1.7: ai nhận tin vận hành theo phòng / liên phòng. | Theo quyền menu qua nhóm quyền, **không kèm admin**; tin cho người "làm việc đó" (điểm phát khi xe xuất phát, CSKH khi có phản ánh, kế hoạch / điều phối khi khóa đơn, mua hàng khi MRP thiếu) lấy người có **quyền Thêm** trên mục (người chỉ xem không nhận); người vừa thao tác không tự nhận tin của mình; người duyệt = nhóm có quyền Duyệt cấp rõ trên `#/wf-inbox?type=<màn>`; job lỗi → admin. | Theo UserGroup cố định (OPS-POS, SAL-CS…) – cứng, đổi tên nhóm là hỏng |
| (p33) | BOT-1.7: lỗi khi xếp tin thông báo. | Không làm hỏng nghiệp vụ: lỗi khi tìm người nhận / xếp tin chỉ ghi log cảnh báo, nghiệp vụ vẫn commit (tin là phụ). Chống trùng `IdempotencyKey` = mã mẫu + mã sự việc (+ người nhận); IoT 1 tin / khu / giờ; chạy lại job không gửi lại. | Lỗi tin → rollback nghiệp vụ (mất thao tác vì lỗi phụ) |
| (p34) | BOT-2.1: chạy Thẻ ca 15′ trước ca (job hằng ngày không chạy theo phút – D-48 / D-59). | Container messaging gọi `BotChannel/SyncShiftCards` mỗi 60 giây (`Messaging:ShiftCard:IntervalSeconds`): api xếp thẻ tới hạn vào outbox (chống trùng theo ca, dưới tài khoản hệ thống), trả thẻ đã gửi kèm nội dung mới → messaging sửa tin khi đổi, tối đa 1 lần / 5′ (`MinEditMinutes`), ghim sau khi gửi. `LeadMinutes` = 15 (api). Thẻ ngày = job `DayCard` 07:00. Không bảng / cột (thẻ đã gửi = OutboundMessage theo CorrelationId `SHIFTCARD:<ca>`). Nội dung thẻ: ca, chấm công, chuyến (tài xế), nút theo giai đoạn ∩ quyền; mẻ của ca chưa đưa vào (mẻ không gắn ca trực tiếp). | Thêm lịch chạy theo phút cho AppDelicare.Job (đổi khung job) |
| (p35) | BOT-2.2: lưu trạng thái sự việc (ai nhận, ghi chú, đã xử lý) khi chưa có bảng (GAP-INT-04). | Trong `OutboundMessage.PayloadJson.incident` của mọi tin cùng CorrelationId (khóa `sp_getapplock` theo sự việc – người bấm trước được ghi); bot sửa tin ở mọi người. Phản ánh khách vẫn ghi `ComplaintHistory` qua thẻ phản ánh (BOT-1.5c). | Thêm bảng Incident / IncidentNote (GAP-INT-04 – cần anh duyệt) |
| (p37) | BOT-2.3: giờ yên lặng theo ca (BOT_TELEGRAM §5.3) – chi tiết chưa có trong spec. | PROPOSED, `Messaging:QuietHours`: cửa sổ gửi = [bắt đầu ca − 60′, hết ca]; ngoài ca hẹn tới 60′ trước ca kế tiếp (không phải đúng giờ vào ca – cho khớp cửa sổ); người không có phân ca 07:00–21:00; 🔴 tới người không có phân ca luôn gửi; nếu bỏ người ngoài ca mà không còn ai nhận → gửi tất cả (leo thang BOT-2.2 cần tin gốc); leo thang bỏ qua giờ yên lặng. | Hoãn cả 🔴 tới đầu ca (mất tin khẩn); dùng cột ScheduledAt (thay đổi DB – GAP-INT-03) |
| (p38) | BOT-2.3: tin theo phút (mẻ trễ, xe chưa rời, điểm trễ, chưa vào ca, SLA phản ánh, PO trễ, duyệt quá hạn) khi AppDelicare.Job chỉ chạy hằng ngày. | messaging gọi `BotChannel/RunWatch` mỗi 300 giây (như leo thang BOT-2.2); ngưỡng PROPOSED `Messaging:Watch` (mẻ 15′, xe 10′, điểm 15′, chưa vào ca 10′, SLA 60′ trước hạn, duyệt quá hạn +24 giờ → nhóm COO); chống trùng bằng IdempotencyKey; người nhận theo quyền Thêm của màn (mẻ #/prod-batch, chuyến #/log-route, chấm công #/hr-attendance, phản ánh #/log-complaint, PO #/scm-po + #/scm-gr). Bản tin 7h / 17h = người có #/dash-exec ở bot DH; khác Thẻ ngày (việc của riêng người đó). | Thêm lịch theo phút cho AppDelicare.Job (đổi khung T23) |
| (p40) | BOT-1.7d: nhóm chat (BOT_TELEGRAM §5.1 "Nhóm chat") – cấu hình và cách gửi. | PROPOSED: `IntegrationChannel.ConfigJson.groups` = [{ code, chatId, templates[], mode }] (không thêm bảng); mẫu có trong templates → 1 tin vào nhóm; mode `replace` (mặc định, theo spec "chưa cấu hình nhóm → gửi riêng") – người trên CÙNG bot không nhận tin riêng; `copy` – gửi cả hai. Chặn cứng: tin cá nhân / duyệt, thẻ ghim, tin gửi tay. Nhóm không xét giờ yên lặng. Nút trong nhóm: sự việc ghi ngay, nút khác mở trong chat riêng. | Mặc định copy (người trong nhóm nhận 2 lần) |
| (p39) | BOT-2.4: vị trí trực tiếp xử lý ở đâu (ROADMAP ghi `BotChannel/ReportLocation`). | messaging tự so khoảng cách (dữ liệu chuyến + tọa độ điểm giao + bếp lấy từ `DeliveryRoute/GetMine` bằng JWT tài xế, làm mới 2′ / khi trạng thái đổi), chỉ gọi api khi rời bếp / vào bán kính → `DeliveryRoute/Dispatch` / `DeliveryStop/Arrive` có sẵn (cùng quyền, cùng nghiệp vụ như bấm nút, kèm tọa độ). Không thêm endpoint khóa client, không lưu từng điểm vị trí. Rời bếp mà chưa đo nhiệt độ → hỏi nhiệt độ (Dispatch bắt buộc nhiệt độ – D-55). Bán kính PROPOSED 150 m (`Messaging:LiveLocation:RadiusMeters`). | Endpoint `BotChannel/ReportLocation` ghi dưới tài khoản hệ thống (mất kiểm quyền theo người) |
| (p36) | BOT-2.2: bậc leo thang (BOT_TELEGRAM §5.2) khi chưa có nhóm "bếp trưởng / trưởng QA / trưởng điều phối" riêng. | Mặc định (PROPOSED, đổi được bằng `Messaging:Escalation:<mã mẫu>` = [{ AfterMinutes, Groups }]): ATTP / lõi thấp / QC đầu vào / nhiệt độ giao 10′ → COO, 30′ → CEO-PMO; IoT 30′ → COO; thiếu suất 15′ → COO, 45′ → CEO. Tin leo thang = INCIDENT_UNCLAIMED ở bot DH, cùng sự việc (nhận / ghi chú đồng bộ); đã có người nhận → dừng. Duyệt quá hạn / phản ánh quá SLA: BOT-2.3 (theo lịch). | Thêm nhóm quyền "trưởng bộ phận" (dữ liệu cấu hình – anh duyệt) |

**GAP mới (khối C):** GAP-INT-02 unique index có lọc `InboundMessage.IdempotencyKey` / `OutboundMessage.IdempotencyKey` · GAP-INT-03 cột `OutboundMessage.ScheduledAt` · GAP-INT-04 chỗ lưu bền dòng thời gian sự việc liên phòng – cả ba `PROPOSED – BA/PO CONFIRM`, R1 dùng cách tạm ở bảng trên.

**Việc cho frontend (khối E, ghi lại – làm khi anh giao):** nút "Liên kết Telegram" (hồ sơ cá nhân) + "Cấp mã liên kết" (hồ sơ nhân viên); màn `int-channel` / `int-bot` / `int-identity` / `int-outbound` (thử lại) / hộp thư hội thoại; ảnh QR trên phiếu in và QR cổng.

## DB-MIGRATIONS – Cấu trúc bảng bằng migration (anh yêu cầu 2026-11-18)

| # | Điểm | Đã làm (đề xuất) | Phương án khác |
|---|---|---|---|
| (m1) | Nguồn cấu trúc bảng cho mọi môi trường | `DB/migrations/*.sql` duy nhất, thứ tự tên file `YYYYMMDD_NN_<tên>.sql`, mỗi file 1 lần; baseline = nguyên văn DDL chuẩn 124 bảng của PO (test giữ khớp `docs/reference`). | Giữ tạo bảng từ `docs/reference` + so lệch (cũ – không có lịch sử, không biết máy nào đã chạy gì) |
| (m2) | Ghi nhận migration đã chạy ở đâu | Extended property cấp database `DelicareMigration:<file>` (RUN / ADOPT, giờ UTC, sha256) – **không thêm bảng**, đúng luật "chỉ 124 bảng". | Bảng `__MigrationHistory` (rõ hơn nhưng là bảng thứ 125 – cần anh duyệt); EF Core Migrations (mâu thuẫn D-30 khung cũ + DDL của PO) |
| (m3) | DB đã có sẵn bảng (dev, staging, server test) | baseline / legacy-upgrade → **ADOPT** (ghi nhận, không chạy) khi DB đã đủ 124 bảng – không đụng bảng có sẵn. legacy-upgrade chỉ chạy khi còn thiếu bảng (DB cũ 91 bảng). | Bắt buộc dựng lại DB từ đầu (mất dữ liệu test) |
| (m4) | Migration mới trên DB đã có bảng ở compose gốc (dev FE) | Giữ chốt cũ: cần `DB_AUTO_MIGRATE=1` (backup trước), không thì dừng + in danh sách. `db-init` / `Deploy-Database.ps1` chạy luôn (người chạy là người phụ trách DB). | Tự chạy mọi nơi (nhanh nhưng đổi cấu trúc server test không ai biết) |
| (m5) | File đã chạy bị sửa | Cảnh báo, không chạy lại; thay đổi = file mới. Migration `normal` phải chạy lại được, không DROP / TRUNCATE / DELETE (test chặn). | Chạy lại khi mã băm đổi (nguy hiểm với script ALTER) |

## D-63 – Quy tắc mã toàn hệ thống + loại khách hàng (anh chốt 2026-11-19)

✅ **Anh chốt 2026-11-19** (chat tài liệu, rà soát màn `crm-customer`): đồng ý toàn bộ đề xuất, gồm 3 điểm (1) đổi tiền tố chứng từ đang chạy – chỉ cho chứng từ mới; (2) đánh lại mã khách hàng / NCC đã có một lần; (3) áp dụng `NV-NNNNN` cho nhân viên tạo mới. Việc làm: ROADMAP **MA-1**. Chi tiết quy tắc: BUSINESS_RULES §11.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Hai dạng mã | **A – Danh mục** `TIỀNTỐ-NNNNN` (5 chữ số, tăng liên tục toàn hệ thống, không quay về 1; quá 99.999 tự sang 6 chữ số). **B – Chứng từ** `TIỀNTỐ-YYMMDD-NNNN` (YYMMDD = ngày lập, số quay về 1 mỗi ngày; số chữ số giữ như hiện tại từng loại); biến thể có hậu tố `TIỀNTỐ-YYMMDD-<HẬU TỐ>-NN` (lô / mẻ / chuyến). |
| (b) | Tiền tố | 2 chữ = đối tượng, chữ thứ 3 (tùy chọn) = phân loại. Duy nhất, đăng ký một chỗ (`DocumentNumberService.Specs` + BUSINESS_RULES §11); không tiền tố nào là phần đầu của tiền tố khác – họ `KH*` dành cho khách hàng (kế hoạch SX đổi `KH` → `KS`). |
| (c) | Ai sinh mã | Máy chủ, khi lưu lần đầu, trong transaction (`sp_getapplock` + MAX như hiện tại). Người dùng không nhập / không sửa; giá trị mã gửi lên bị bỏ qua. Mã không đổi sau khi cấp, không cấp lại số đã dùng (kể cả bản ghi đã xóa). **Không bảng đếm, không SEQUENCE, không thêm cột.** |
| (d) | Bảng tiền tố | Danh mục: `KHB` KH doanh nghiệp · `KHC` KH cá nhân · `NC` NCC · `NL` nguyên liệu · `MA` món ăn · `KO` kho · `XE` phương tiện · `NV` nhân viên (chỉ nhân viên mới). Chứng từ: `DH` đơn hàng · `HD` hợp đồng · `NU` thực đơn (ngày = ngày bắt đầu áp dụng) · `DM` đề xuất đổi món · `MH` đề nghị mua · `PO` đơn mua · `PN` phiếu nhập · `PX` phiếu xuất · `KK` kiểm kê · `GD` giao dịch kho tay · `LO` lô NL (+NCC) · `KS` kế hoạch SX · `LS` lệnh SX · `ME` mẻ (+ca) · `DG` lệnh đóng gói · `GH` đơn giao · `CX` chuyến (+xe) · `VS` vệ sinh · `PA` phản ánh · `XN` yêu cầu duyệt · `DN` đơn nghỉ · `DC` đơn đổi ca · `CC` chấm công (AttendanceEvent chưa có cột số – giữ như trước, chưa sinh). |
| (e) | Dữ liệu cũ | Chứng từ đã phát sinh **giữ số cũ** (`PH-…`, `KH-…`, `NL-…`); tìm kiếm / bot / in nhận cả mẫu cũ lẫn mới. **Khách hàng và NCC đã có: đánh lại mã một lần** theo (a) (script chỉ cập nhật dữ liệu, chạy sau backup, có bản đối chiếu mã cũ → mới xuất ra file; thay đổi vào lịch sử AuditChange). Nguyên liệu, món, kho, xe đã có **giữ mã cũ** (mã kho / xe đang in trên QR `LOC_` / `VEH_`), chỉ bản ghi mới theo quy tắc. Nhân viên cũ giữ mã (đang là tên đăng nhập); nhân viên mới `NV-NNNNN` và tên đăng nhập = mã. |
| (f) | Loại khách hàng | Chỉ chọn trong danh mục, lưu ở cột có sẵn `Customer.CustomerType`: `BUSINESS` (Doanh nghiệp → `KHB`), `INDIVIDUAL` (Cá nhân → `KHC`). Giá trị cũ (HOSPITAL, …) chuyển sang `Industry`, loại = `BUSINESS`. |
| (g) | Trường theo loại | **Doanh nghiệp** bắt buộc: Tên doanh nghiệp (`LegalName`), Tên giao dịch (`DisplayName`), MST (`TaxCode`, 10 số hoặc 10-3 số, không trùng trong KHB), Người đại diện PL, Người liên hệ + SĐT liên hệ, Địa chỉ, Điện thoại, Chi nhánh phục vụ (`BranchId`); tùy chọn: số ĐKKD (trống = MST) / ngày / nơi cấp, Email, Email liên hệ, Ngành (danh mục), Quy mô (danh mục), Phân khúc, Nguồn, NV phụ trách, Ghi chú. **Cá nhân** bắt buộc: Họ (`LastName`), Tên (`FirstName`), Địa chỉ, Điện thoại, Chi nhánh phục vụ; tùy chọn: Giới tính, Ngày sinh (≤ hôm nay), CCCD (12 số, không trùng trong KHC) / ngày cấp (ngày sinh ≤ … ≤ hôm nay) / nơi cấp, Nghề nghiệp, Email, MST cá nhân (10 số), Nguồn, NV phụ trách, Ghi chú. Trường không thuộc loại → máy chủ xóa trống khi lưu. |
| (h) | Máy chủ tự gán | `Code` theo loại; **`CIF = Code`** (cột NOT NULL, **không hiển thị ở giao diện** – chỉ dùng cho môi trường ngân hàng); `Name` = `LegalName` (DN) / "Họ Tên" (CN); `DisplayName` (CN) = "Họ Tên"; `CompanyId` = công ty của người tạo. Điện thoại: `0` + 9 số hoặc `+84` + 9 số; email đúng định dạng. Kiểm hết ở máy chủ (không dựa vào giao diện). |
| (i) | Đổi loại | Khóa sau khi lưu. Khách **chưa có hợp đồng / đơn hàng**: người có quyền Sửa đổi được → cấp mã mới theo loại mới, mã cũ ghi lịch sử. Đã có hợp đồng / đơn: không đổi – ngừng hoạt động và tạo khách mới. |
| (j) | Giao diện | Form riêng `crm-customer`: chọn loại trước, hiện ô theo loại, ô Mã chỉ đọc "(tự sinh khi lưu)", ẩn CIF ở form / danh sách / hồ sơ; báo thành công **sau** khi máy chủ xác nhận, kèm mã mới. |
| (k) | Phủ toàn hệ thống (anh đồng ý 2026-11-19) | Mọi cột mã định danh của mọi bảng thuộc **đúng 1 trong 3 nhóm** (BUSINESS_RULES §11.3): **G1 – tự sinh** (dạng A / B), **G2 – mã nghiệp vụ người đặt** (nhập tay, chữ hoa không dấu A–Z 0–9 `-` `_`, không trùng, không sửa sau khi đã dùng), **G3 – không phải mã định danh** (mã loại / tham chiếu / thứ tự / bảng cũ). Danh sách nhóm nằm trong code (một chỗ, cạnh `DocumentNumberService.Specs`) và có API trả cho giao diện. **Test chặn:** bảng / cột mã mới chưa xếp nhóm → test đỏ. Luật ghi vào `CLAUDE.md` §3.3 để mọi tính năng thêm sau tự tuân theo. |
| (l) | Ai làm | **Anh giao Claude Code làm cả backend và frontend cho MA-1** (ngoại lệ D-49 cho việc này): form chung tự khóa ô Mã của bảng G1 theo API, form khách hàng theo loại, ẩn CIF, hiện mã sau khi lưu. |
| (m) | Chi nhánh phục vụ | ✅ Anh đồng ý 2026-11-19 (đề xuất khi làm MA-1): bắt buộc **chỉ khi** hệ thống đã có `OrganizationUnit` loại `BRANCH`; chưa có chi nhánh nào (1 pháp nhân, 1 bếp – như DB dev) → không bắt buộc. |
| (n) | Lô không có NCC | ✅ Anh đồng ý 2026-11-19: lô nhập tay không có NCC (tồn đầu kỳ) lấy hậu tố `TDK` – `LO-YYMMDD-TDK-NN`. |
| (o) | Số hợp đồng giấy | ✅ Anh đồng ý 2026-11-19: `ContractNumber` luôn là `HD-YYMMDD-NNN` do máy chủ sinh; số hợp đồng giấy của khách ghi ở Ghi chú / Tên hợp đồng. |
| (p) | Lọc lô theo kết quả QC | ✅ Anh đồng ý 2026-11-19: `uspMaterialLot_GetAll` lọc `QualityStatus` đang dùng LIKE (`DAT` khớp cả `KHONG_DAT`) – sửa thành so khớp đúng (MA-1). |
| (q) | Import danh mục | MA-1.3: ô mã của danh mục G1 trong file import không bắt buộc – trống → máy chủ sinh mã, có mã → khớp theo mã như cũ. |
| (r) | Danh mục trường khách hàng + hoàn thiện form (anh chốt 2026-11-22) | Chọn từ danh mục, lưu ở cột có sẵn (giá trị lưu = mã, hiển thị tiếng Việt): **Ngành** (`Industry`): `HOSPITAL` Bệnh viện · `FACTORY` Nhà máy · `CONSTRUCTION` Công trường · `SCHOOL` Trường học · `OFFICE` Văn phòng · `OTHER` Khác. **Quy mô** (`CompanySize`, suất/ngày): `LT200` < 200 · `200_500` 200–500 · `500_1000` 500–1000 · `GT1000` > 1000. **Giới tính** (`Gender`): `MALE` Nam · `FEMALE` Nữ · `OTHER` Khác. **Nguồn** (`Source`): `REFERRAL` Giới thiệu · `TENDER` Đấu thầu · `SELF` Tự tìm · `OTHER` Khác. Máy chủ chỉ nhận đúng mã trong danh mục (giá trị cũ ngoài danh mục: giữ khi không sửa trường đó; script MA-1.4 đã chuyển loại cũ sang `Industry` → chuẩn hóa về mã gần nhất, không khớp → `OTHER` + giữ chữ cũ trong Ghi chú). **Trạng thái** hiển thị *Đang hoạt động / Ngừng hoạt động*, mặc định Đang hoạt động. Khách doanh nghiệp: khi tạo mới, máy chủ **tự tạo người liên hệ chính** (`CustomerContact`, IsPrimary) từ Người liên hệ + SĐT + email. Form có khối tùy chọn **Điểm giao đầu tiên** (tên, địa chỉ, khung giờ nhận từ – đến) → tạo `CustomerDeliveryLocation` cùng transaction. Việc làm: ROADMAP **UI-5**. |

## D-64 – Claude Code làm frontend khi anh giao + chuẩn thẻ chỉ số (anh chốt 2026-11-19)

✅ **Anh chốt 2026-11-19** (chat tài liệu): "đồng ý và giao thành task để Claude Code làm luôn cả FE".

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Phạm vi sửa FE | **Ngoại lệ D-49 / luật "chỉ backend" (ROADMAP – luật chung):** Claude Code **được sửa `app-delicare-client/`** (engine `src/assets/delicare/js/**`, `src/assets/delicare/css/app.css`, `src/app/delicare/**`) cho các task anh giao FE: **MA-1.8** (gỡ chặn – D-63 l), **UI-1**, và các mục giao diện của **UG-1**. Ngoài các task này vẫn giữ D-49. Mỗi task FE: `npm run build` xanh, không nâng phiên bản Angular / thư viện, không sửa màn ngoài phạm vi task. Claude Code được cập nhật `docs/user-guide/*` cho đúng thay đổi của task. |
| (b) | Tên gọi | Khối số liệu đầu trang = **dải thẻ chỉ số** (`.kpis`), mỗi ô = **thẻ chỉ số** (`UI.kpi`). |
| (c) | Chuẩn thẻ chỉ số (mẫu `docs/frontend-handoff/assets/kpi-card-standard.png`) | Nền trắng, viền 1px xám nhạt, bo ~16px, không bóng, đệm ~24px, căn giữa dọc. **Ô biểu tượng bên trái** 56×56, bo ~14px, nền pastel + biểu tượng nét ~28px cùng tông đậm (xanh lá / xanh lá nhạt / xanh dương / cam / đỏ / tím – dùng biến màu có sẵn). **Bên phải:** nhãn ~15px đậm vừa màu xám xanh; **số chính** ~32–36px rất đậm gần đen; **số phụ** (tùy chọn) cùng dòng sau số chính, ~15px xám (vd "/ 2 · 100%"). **Không còn dòng chú thích chân thẻ.** Dải: 4 cột ≥ 1200px, 2 cột 768–1199px, 1 cột < 768px, khoảng cách ~24px. Hỗ trợ giao diện tối (theme.service) qua biến CSS. Thẻ có liên kết: rê chuột viền đậm, bấm mở màn đích. Đang tải: hiện "–". |
| (d) | Áp dụng | **Toàn bộ** màn dùng `UI.kpi` (một chỗ sửa – mọi màn đổi theo). Riêng trang danh sách khách hàng và hồ sơ khách hàng 360 có bộ thẻ riêng (ROADMAP UI-1). |

## D-65 – Claude Code làm toàn bộ frontend (anh chốt 2026-11-19)

✅ **Anh chốt 2026-11-19** (chat tài liệu): "yêu cầu Claude Code thực hiện hết cả task của FE". **Thay D-49** (FE do dev khác làm) và mở rộng D-64 a.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Ai làm FE | **Claude Code làm mọi việc frontend**: các mục ở **mục E** (FE-BOT-1, FE-BOT-2, FE-BOT-3, FE-MA-1, FE-MA-2, FE-UI-1), phần giao diện của **UG-1** (`docs/user-guide/90_CHENH_LECH.md`), và mọi việc FE phát sinh từ task backend sau này (API mới / đổi → sửa luôn giao diện trong cùng task, không còn ghi "chờ anh giao"). Mục E từ nay là **danh sách việc FE của Claude Code**, không phải việc chờ. |
| (b) | Làm ở đâu | Giao diện thật hiện tại = **engine** `app-delicare-client/src/assets/delicare/js/**` (+ `css/app.css`, `src/app/delicare/**`): mỗi `APP.register('<screen-id>')` là một màn. **Không** viết lại màn trong khung Angular cũ `src/app/main/*` (giữ nguyên, không xóa); CLAUDE.md §4.4 (khung Angular cũ) chỉ áp cho phần còn dùng Angular (đăng nhập, shell). |
| (c) | Kiểm tra mỗi task FE | `npm run build` xanh; không nâng phiên bản Angular / thư viện; không đưa phần trình diễn mockup (DEMO, tên cột DB, GAP…) vào chế độ dữ liệu thật; chữ hiển thị tiếng Việt; mở thử màn đã sửa (cỡ màn hình lớn / nhỏ); quyền theo `Store.perm` + máy chủ; cập nhật `docs/user-guide/*` đúng phần đã đổi. Task chạm cả BE + FE: build BE, test BE, `full-flow.http` vẫn xanh. |
| (d) | Thứ tự | Theo ROADMAP: việc đang DOING trước (MA-1 còn lại) → UI-1 → **FE-E** (FE-BOT-1 → FE-BOT-3 → FE-BOT-2) → giao diện UG-1. BOT-2.9 / Docker không đổi chỗ. |

## D-66 – Màn chi tiết khách hàng 360 (anh chốt 2026-11-19)

✅ **Anh chốt 2026-11-19** (chat tài liệu): đồng ý thiết kế màn chi tiết khách hàng 360 theo bố cục trang `account-overview` của template, và để phần lãi gộp theo khách sang giai đoạn sau. Việc làm: ROADMAP **UI-2** (Claude Code làm cả BE + FE – D-65). Mô phỏng: `docs/frontend-handoff/assets/customer-360-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Dạng màn | **Màn riêng cả trang** `crm-customer-360` (`#/quan-tri/crm-customer-360?id=…`), mở khi bấm dòng ở danh sách khách hàng; đầu trang có ← về danh sách. Mở khách từ màn khác (liên kết, tìm kiếm) vẫn là **ngăn xem nhanh** hiện tại + nút **Mở hồ sơ đầy đủ**. Màn ẩn khỏi menu, quyền = quyền xem `crm-customer`. |
| (b) | Phần đầu | Ô chữ viết tắt (màu theo loại), tên, mã KHB/KHC, nhãn loại + trạng thái, ngành, chi nhánh phục vụ, NV phụ trách, địa chỉ, điện thoại, MST (DN) / CCCD (CN); nút **Sửa**, **Tạo đơn**, **Ghi phản ánh**, ⋯ (**Tạo hợp đồng**, **In hồ sơ**, **Ngừng hoạt động**) – hiện theo quyền; dải **4 thẻ chỉ số** của UI-1.3; hàng tab. |
| (c) | Tab | **Tổng quan** · Hợp đồng và giá · Đơn hàng · Giao nhận · Đối soát · Khay hộp · Phản ánh · Dự báo và thực đơn · Tài liệu · Lịch sử (+ Liên quan). Tab chỉ hiện khi có quyền xem màn tương ứng; tải dữ liệu khi mở tab lần đầu. |
| (d) | Tab Tổng quan | Khối **Cần chú ý** (hợp đồng còn ≤ 30 ngày, phản ánh quá hạn SLA, khay thất thoát > ngưỡng, chưa chốt đơn ngày mai sau 19:00, thiếu điểm giao / liên hệ chính) · **Thông tin khách hàng** (ô theo loại – D-63 g) · **Điểm giao và liên hệ** (khung giờ nhận, suất TB / điểm, thêm nhanh) · **Hợp đồng hiện hành** (số, thời hạn, đơn giá theo loại suất, Xem / Gia hạn) · biểu đồ **Suất đặt – giao – nhận 30 ngày** · **Đơn hàng gần đây** (lọc trạng thái, Xem tất cả). |
| (e) | API dùng lại | `Customer/GetOverview`, `Contract/GetDetail`, `PricePolicy/Resolve`, `Order/GetAll`, `DeliveryOrder/GetList`, `OrderReconciliation/GetList`, `PackagingLedger/GetBalance`, `ContainerReturn/GetList`, `CustomerComplaint/GetList`, `Forecast/GetMatrix`, `MenuAssignment/Resolve`, `DocumentFile/GetList` + `Upload`, `Common/GetHistory`, `Common/GetRelated` (đều đã có lọc theo khách). |
| (f) | API bổ sung | (1) `Customer/GetOverview` thêm trường (không đổi trường cũ): tên chi nhánh, tên NV phụ trách, số hợp đồng hiệu lực + ngày hết hạn gần nhất, phản ánh đang mở / quá hạn / % đúng hạn, số đơn đã đối soát, khay đang ở khách + tỷ lệ thất thoát, danh sách cảnh báo; (2) **mới** `Customer/GetTrend(id, from, to)` – chuỗi theo ngày suất đặt / giao / nhận / phục vụ + cơ cấu theo loại suất; (3) `Order/GetAll` thêm lọc **từ ngày – đến ngày** (theo ngày ăn). Khung cũ, `Result<T>`, quyền xem `crm-customer`; không thêm bảng / cột. |
| (g) | Để sau | Doanh thu – giá vốn – lãi gộp theo khách (`MealCost/GetList` thêm `CustomerId` hoặc `Customer/GetProfit`) – chờ giá thành thực tế được tính đều. |

## D-67 – Màn chi tiết nhà cung cấp (anh chốt 2026-11-19)

✅ **Anh chốt 2026-11-19** (chat tài liệu): đồng ý thiết kế màn chi tiết nhà cung cấp cùng khung với khách hàng 360 (D-66). Việc làm: ROADMAP **UI-3** (Claude Code làm cả BE + FE – D-65). Mô phỏng: `docs/frontend-handoff/assets/supplier-360-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Dạng màn | **Màn riêng cả trang** `scm-supplier-360` (`#/quan-tri/scm-supplier-360?id=…`), mở khi bấm dòng ở danh sách NCC; ← về danh sách. Mở NCC từ màn khác vẫn là hộp **Tổng quan** hiện tại + nút **Mở hồ sơ đầy đủ**. Ẩn khỏi menu, quyền = quyền xem `scm-supplier`. |
| (b) | Phần đầu | Ô chữ viết tắt, tên, mã `NC-…`, loại NCC, trạng thái, MST, người liên hệ + SĐT, địa chỉ, email; nút **Sửa**, **Thêm giá NL**, **Ghi sự cố**, ⋯ (**In hồ sơ**, **Ngừng giao dịch**) theo quyền. **Không** có "Tạo PO" (PO chỉ lập từ đề nghị mua). 4 thẻ chỉ số (D-64 c): **PO đang mở** (số phụ: tổng giá trị) · **Giao đúng hạn 90 ngày** (số phụ: số lần nhận) · **Hàng bị loại 90 ngày** · **Sự cố đang mở** (số phụ: "/ tổng · N quá hạn"). |
| (c) | Tab | **Tổng quan** · Bảng giá nguyên liệu · Đơn mua · Nhận hàng và QC · Lô nguyên liệu · Sự cố · Tài liệu · Lịch sử (+ Liên quan). Tab hiện theo quyền xem màn tương ứng; tải khi mở lần đầu. |
| (d) | Tab Tổng quan | **Cần chú ý** (PO trễ hạn giao, sự cố quá hạn, giá NL hết hiệu lực ≤ 15 ngày, lô của NCC đang tạm giữ / cận date) · **Thông tin NCC** · **Nguyên liệu cung cấp** (giá hiện hành, hạn hiệu lực, nhãn Ưu tiên) · **Đánh giá NCC** (3 thanh: giao đúng hạn, đạt QC, sự cố xử lý đúng hạn) · biểu đồ **Giá trị mua 6 tháng** (theo phiếu nhập đã ghi sổ) · **Đơn mua đang mở** (hẹn giao, giá trị, trạng thái / trễ N ngày). |
| (e) | API dùng lại | `Supplier/GetOverview`, `SupplierMaterial/GetAll` (lọc NCC / nguyên liệu / hiệu lực – kể cả so giá NCC khác cùng NL), `PurchaseOrder/GetAll` + `GetDetail`, `GoodsReceipt/GetAll` + `QcInspection/GetDetail`, `MaterialLot/GetAll` + `Trace`, `SupplierIssue/GetAll` + `Transition`, `DocumentFile`, `Common/GetHistory`, `Common/GetRelated`. |
| (f) | API bổ sung | (1) `Supplier/GetOverview` thêm trường (không đổi trường cũ): số PO đang mở + tổng giá trị + số PO trễ hạn, sự cố đang mở / quá hạn / % đúng hạn, số lô tạm giữ / cận date, ngày nhận gần nhất, giá hết hiệu lực trong 15 ngày, danh sách cảnh báo; (2) **mới** `Supplier/GetTrend(id, from, to)` – theo tháng: giá trị PO, giá trị đã nhận, % đúng hạn, % hàng bị loại; (3) lọc **từ ngày – đến ngày** cho `PurchaseOrder/GetAll` (ngày đặt) và `GoodsReceipt/GetAll` (ngày nhận). Khung cũ, `Result<T>`, quyền xem `scm-supplier`; không thêm bảng / cột. |
| (g) | Ngoài phạm vi | Công nợ / thanh toán NCC (hệ thống chưa có phân hệ). |

## D-68 – Màn chi tiết nhân viên (anh chốt 2026-11-19)

✅ **Anh chốt 2026-11-19** (chat tài liệu): đồng ý thiết kế màn chi tiết nhân viên cùng khung với D-66 / D-67, và ghi 2 khoảng trống dữ liệu thành GAP-HR-06 (phép năm còn lại), GAP-HR-07 (giấy khám sức khỏe). Việc làm: ROADMAP **UI-4** (Claude Code làm cả BE + FE – D-65). Mô phỏng: `docs/frontend-handoff/assets/employee-360-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Dạng màn | **Màn riêng cả trang** `adm-employee-360` (`#/quan-tri/adm-employee-360?id=…`), mở khi bấm dòng ở danh sách nhân viên; ← về danh sách; ẩn menu; quyền = quyền xem `adm-employee`. |
| (b) | Phần đầu | Ô chữ viết tắt, họ tên, mã `NV-…`, chức danh, đơn vị, ngày vào làm + thâm niên, trạng thái, nhãn **Đã / Chưa liên kết bot**, SĐT, email; nút **Sửa**, **Phân ca**, **Chấm công hộ**, ⋯ (**Tạo mã liên kết bot**, **Tạo đơn nghỉ thay**, **In hồ sơ**, **Cho nghỉ việc**) theo quyền. 4 thẻ chỉ số (D-64 c): **Ca tháng này** (số phụ: giờ công) · **Đúng giờ (tháng)** · **Ngày nghỉ năm nay** (số phụ: đơn chờ) · **Vắng / muộn (tháng)**. |
| (c) | Tab | **Tổng quan** · Lịch ca · Chấm công · Nghỉ phép · Đổi ca · **Công việc** (theo vai trò – chuyến xe, mẻ… qua `Common/GetRelated`) · Tài khoản và bot · Tài liệu · Lịch sử. Tab hiện theo quyền xem màn tương ứng (`hr-*`, `wf-inbox`…); tải khi mở lần đầu. |
| (d) | Tab Tổng quan | **Cần chú ý** (chưa liên kết bot, đơn chờ duyệt, có ca hôm nay chưa vào ca, chấm công ngoài bán kính ≥ 2 lần / 7 ngày, thiếu SĐT) · **Thông tin nhân viên** · **Ca 7 ngày tới** (ngày nghỉ phép tô màu) + ca hôm nay · **Tài khoản và bot** (tài khoản web, nhóm quyền, Telegram, nút tạo mã) · biểu đồ **Giờ công 30 ngày** · **Chấm công gần đây** (giờ vào / ra, hình thức, hợp lệ / muộn / ngoài bán kính). |
| (e) | Thông tin cá nhân | Ngày sinh, địa chỉ, giới tính **chỉ trả về / hiện** với người có quyền **Sửa** `adm-employee` (NS, quản trị); người khác chỉ thấy thông tin công việc. Máy chủ lọc, không chỉ ẩn ở giao diện. |
| (f) | API dùng lại | `Employee/GetById`, `ShiftAssignment/GetAll`, `AttendanceEvent/GetTimesheet` + `GetTimesheetDetail` (nhân viên + khoảng ngày), `LeaveRequest/GetAll` / `ShiftSwapRequest/GetAll` + Duyệt / Từ chối, `TelegramLink/CreateCodeForEmployee`, `Common/GetRelated`, `DocumentFile`, `Common/GetHistory`. |
| (g) | API bổ sung | (1) **mới** `Employee/GetOverview(id)`: hồ sơ + tên đơn vị / chức danh + thâm niên; tài khoản web (theo quy tắc mã NV = tên đăng nhập) + nhóm quyền; trạng thái liên kết Telegram; chỉ số tháng (số ca, giờ công, % đúng giờ, vắng, muộn); ngày nghỉ trong năm theo loại + số đơn chờ; ca 7 ngày tới + ca hôm nay; danh sách cảnh báo; áp (e); (2) `ShiftAssignment/GetAll` thêm lọc **từ ngày – đến ngày**. Khung cũ, `Result<T>`, quyền xem `adm-employee`; không thêm bảng / cột. |
| (h) | GAP | GAP-HR-06 phép năm còn lại, GAP-HR-07 giấy khám sức khỏe (mục C) – chờ anh duyệt riêng. |

## D-70 – Vẽ mã QR ở máy chủ (anh chọn 2026-11-19; trước ghi nhầm số D-67, đánh lại 2026-11-19)

✅ **Anh chọn 2026-11-19** (hỏi theo D-65 b – engine chưa có bộ vẽ QR): **backend vẽ QR bằng NuGet QRCoder 1.6.0** (MIT, thuần .NET, chạy Docker Linux). Phương án khác đã nêu: tự viết bộ vẽ QR trong engine; thêm thư viện JS qrcode-generator.

| # | Điểm | Cách làm |
|---|---|---|
| (a) | API | `POST api/Common/GetQrBatch` { listText } → SVG từng mục (≤ 200 mục, ≤ 512 ký tự); `GET api/Common/GetFieldQrList?group=&withSvg=` → QR hiện trường CHAMCONG / LINE_ / VEH_ / LOC_ / CLEAN mở bot Vận hành, lọc theo quyền Xem màn của từng nhóm. Chỉ cần đăng nhập. |
| (b) | Phiếu in PDF | Ảnh QR của link `DOC_…` (BOT-1.7d) in cuối phiếu, 2,4 cm. PDFsharp 6 bản Core không đọc PNG / nguồn base64 → ghi BMP tạm rồi xóa sau khi dựng PDF. |
| (c) | Giao diện | `UI.qrSlot` / `UI.fillQr` (gom 1 lần gọi), `UI.printFieldQr` (cửa sổ in A4); hộp mã liên kết Telegram có ảnh QR. |

## D-71 – Quyền các màn tích hợp bot chỉ cho nhóm quản trị (PROPOSED, đã làm theo đề xuất 2026-11-19; trước ghi nhầm số D-68)

**Vấn đề:** FE-E.3 yêu cầu `int-channel`, `int-bot`, `int-identity`, `int-inbound`, `int-outbound`, `int-log` chỉ nhóm quản trị (FIN-IT) dùng; nhưng `DB/seed/UserRole_seed.sql` (sinh từ ORG_STRUCTURE.md) đang cấp **Xem** cho hầu hết nhóm (CEO, COO, OPS-*, SAL-*…), seed không ghi đè quyền đã có, và giao diện không được gán quyền theo tên nhóm (CLAUDE §4.3).

**Đề xuất (em chọn):** (1) sửa ma trận nguồn (ORG_STRUCTURE.md) + sinh lại seed: 6 màn trên chỉ FIN-IT (Xem + Sửa), CEO / COO chỉ Xem `int-outbound` (để thấy cảnh báo tin lỗi); (2) script dữ liệu một lần `DB/scripts/D68_revoke_int_screens.sql` (chạy thử / chạy thật, sau backup) đặt AllowAccess = 0 cho các nhóm còn lại trên DB đã có; admin vẫn chỉnh lại được trên màn ma trận quyền.
**Phương án khác:** chỉ để admin tự bỏ quyền trên màn ma trận (không cần script, nhưng dễ sót); giữ nguyên quyền Xem cho mọi nhóm (đơn giản, nhưng lộ cấu hình kênh / nhật ký cho nhiều người).
**Hiện tại:** 3 màn kênh / bot / nhật ký đã hiện lại; ai thấy là theo ma trận đang có.
**2026-11-19 – đã làm theo đề xuất (quy tắc ROADMAP: mục PROPOSED chưa chốt thì làm theo đề xuất; anh vẫn đổi được):** `tools/AppDelicare.CodeGen` `Seeds.RestrictedScreens` (màn giới hạn – nhóm không liệt kê = 0) → sinh lại `UserRole_seed.sql` (FIN-IT Xem + Thêm + Sửa + In + Xuất 6 màn; CEO / COO chỉ Xem `int-outbound`); script DB đang chạy `DB/scripts/D71_revoke_int_screens.sql` (-v DryRun=1 / 0, 16 nhóm chuẩn) – chạy thử trên DB dev: 82 ô thu hồi + 8 ô đặt lại; **chạy thật chờ anh backup**. Không đổi ORG_STRUCTURE §2 (ma trận theo nhóm màn, không ghi được ngoại lệ từng màn).

## D-69 – Quyền theo từng màn sau rà soát HDSD (UG-1 C-17, C-18, C-19, C-23 – anh chốt 2026-11-19)

| # | Nội dung | Cách làm |
|---|---|---|
| (a) | C-17: OPS-KIT (tổ Chia suất / Đóng gói) **Truy cập + Thêm + Sửa** `log-packing-order`, `log-packing-result` | `tools/AppDelicare.CodeGen` `Seeds.RightOverrides` (quyền theo từng màn, chỉ nâng) → sinh lại `DB/seed/UserRole_seed.sql`; DB đang chạy: `DB/scripts/UG1_D69_permissions.sql` (-v DryRun=1 / 0, chỉ nâng cờ, 16 nhóm chuẩn) |
| (b) | C-23: FIN-HR **Truy cập + Thêm + Sửa** `adm-employee` (không cấp `adm-user`, `adm-permission`) | Như (a) |
| (c) | C-19: giữ quyền duyệt theo seed (CEO / COO / FIN-HR / QA…); sửa BOT_TELEGRAM §3.3: bỏ "duyệt lịch xe", giữ / thả lô là thao tác QA trực tiếp, bếp trưởng / TP KD / trưởng điều phối chưa có mục duyệt | Chỉ tài liệu |
| (d) | C-18: anh chọn "cấp quyền cho mọi nhóm tự chấm công / lập đơn". Khi làm, em phát hiện: quyền **Thêm** `hr-leave` / `hr-swap` = lập đơn **hộ người khác**, quyền **Truy cập** `hr-attendance` / `hr-leave` = xem bảng công / đơn của **mọi người** → cấp rộng là lộ dữ liệu. Tự phục vụ vốn không cần quyền màn (API `CheckIn` / `CheckOut` / `LeaveRequest/Create` / `ShiftSwapRequest/Create` / `GetMine` đều SkipPermission, máy chủ lấy nhân viên của tài khoản) | **Không cấp quyền `hr-*`**; màn **Việc của tôi** (`hr-my`, mở cho mọi người) thêm **Chấm công hôm nay** (Vào / Ra ca) và **Tạo đơn nghỉ**; đổi ca đã có trên từng ca. Anh muốn cấp quyền màn như phương án gốc thì báo em |

**Ghi chú đánh số (anh chốt 2026-11-19):** 2 mục em ghi trùng số với mục của anh đã đánh lại – QR **D-70** (trước D-67), quyền màn tích hợp **D-71** (trước D-68). Commit cũ vẫn ghi số cũ.

## D-72 – Chức năng bot còn thiếu: làm cả 4 nhóm (UG-1 C-22 – anh chọn 2026-11-19)

| # | Nội dung |
|---|---|
| (a) | Anh chọn làm tiếp **cả 4 nhóm**: Bếp (tổ trưởng) · Giao vận + Điểm phát · Kho + QA truy xuất · Kinh doanh + Nhân sự + Kế toán. Việc làm: ROADMAP **ĐỢT BOT-3** (3.1 xem nhanh → 3.2 thao tác ghi → 3.3 cần API mới). |
| (b) | Cách làm: mỗi chức năng gọi API web có sẵn bằng JWT của chính người dùng (quyền như web, nút ẩn khi không có mục menu); chỉ thêm BE khi thiếu (vd. `CustomerComplaint/GetList?mine=true`). |
| (c) | Lệnh gõ (`/…`) duy nhất toàn bot: chức năng giống nhau ở nhiều phân hệ chỉ 1 chức năng giữ lệnh, còn lại là nút (`/truyxuatlo`, `/congthang`). |
| (d) | `/chatid` trong nhóm: chỉ tài khoản quản trị được trả lời (người khác gõ → bot im lặng, không lộ mã nhóm). |
| (e) | Anh cũng chốt: siết thông tin cá nhân ở `Employee/GetAll` / `GetAllData` / `GetById` (như D-68 e); đánh lại số mục DECISIONS của Claude: QR D-70, quyền tích hợp D-71. |

## D-69 – Bố cục chuẩn màn chi tiết: 1/3 – 2/3 + khối thông tin rút gọn (anh chốt 2026-11-22)

✅ **Anh chốt 2026-11-22** (chat tài liệu): đồng ý 3 mẫu demo – sửa **tab Tổng quan** của màn khách hàng 360 (D-66), nhà cung cấp (D-67), nhân viên (D-68). Phần đầu hồ sơ, 4 thẻ chỉ số, hàng tab, các tab khác **giữ nguyên**. Việc làm: ROADMAP **UI-2R** (Claude Code làm FE; BE không đổi). Mô phỏng (đã thay bản cũ): `docs/frontend-handoff/assets/customer-360-mockup.html`, `supplier-360-mockup.html`, `employee-360-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Bố cục tab Tổng quan | Hai cột: **trái 1/3** = khối thông tin (đối tượng), **phải 2/3** = các khối nghiệp vụ. Màn < 1200px: xếp dọc (thông tin ở trên). Khoảng cách 24px, thẻ bo 16px như D-64 c. |
| (b) | Khối thông tin rút gọn (thành phần dùng chung) | **6 dòng cốt lõi luôn hiện** (biểu tượng + nội dung; điện thoại `tel:`, email `mailto:`) + **các nhóm gập** (accordion): tiêu đề nhóm kèm **dòng tóm tắt**; bấm để mở / gập; **nhớ nhóm đang mở theo từng loại màn** (localStorage, bọc try/catch); **ẩn ô trống**, nhóm trống hiện "Chưa có thông tin · Bổ sung" (theo quyền sửa); nút **Sửa** ở góc khối; nút sao chép cho MST / mã; **cột trái đứng yên khi cuộn** (sticky, tắt khi xếp dọc). Không lặp mã / loại / trạng thái đã có ở phần đầu. Khối này là **một thành phần chung** (vd `UI.infoPanel(cfg)`) để mọi màn chi tiết sau dùng lại. |
| (c) | Khách hàng – cột trái | Cốt lõi: người liên hệ chính (+ chức vụ) · điện thoại liên hệ + tổng đài · email · địa chỉ · NV phụ trách · chi nhánh phục vụ. Nhóm: **Pháp lý** (DN: tên DN, tên giao dịch, MST, số / ngày / nơi cấp ĐKKD, người đại diện; CN: họ tên, giới tính, ngày sinh, CCCD + ngày / nơi cấp, nghề nghiệp, MST cá nhân – ngày sinh / CCCD chỉ người có quyền Sửa hồ sơ khách thấy) · **Phân loại** (ngành, quy mô, phân khúc, nguồn) · **Ghi chú** · **Hệ thống** (tạo / cập nhật lúc, bởi). Mặc định mở nhóm Pháp lý. |
| (d) | Khách hàng – cột phải | Cần chú ý → **Điểm giao và liên hệ** (địa chỉ, khung giờ nhận, người nhận, suất/ngày; liên hệ có chức vụ, nhãn Chính; nút + Điểm giao, + Liên hệ) cạnh **Hợp đồng hiện hành** (thời hạn, còn N ngày, điều khoản thanh toán, đơn giá theo loại suất, Xem / Gia hạn) → **Suất đặt – giao – nhận 30 ngày** (3 đường + dòng chênh trung bình) → **Đơn hàng gần đây** dạng bảng (số đơn, ngày ăn, suất, thành tiền, trạng thái; lọc trạng thái, Xem tất cả). |
| (e) | Nhà cung cấp – cột trái | Cốt lõi: người liên hệ · điện thoại liên hệ + công ty · email · địa chỉ · loại NCC + số NL / số NL ưu tiên · lần nhận hàng gần nhất (số phiếu). Nhóm: **Pháp lý** (tên đầy đủ, MST + sao chép, địa chỉ đăng ký) · **Phân loại** (loại NCC, trạng thái, bắt đầu giao dịch) · **Ghi chú** · **Hệ thống**. |
| (f) | Nhà cung cấp – cột phải | Cần chú ý → **Nguyên liệu cung cấp** (giá, hạn hiệu lực – tô cam khi ≤ 15 ngày, "thấp nhất trong N NCC", nhãn Ưu tiên; + Thêm giá) cạnh **Đánh giá NCC** 90 ngày (3 thanh: giao đúng hạn, đạt QC, sự cố đúng hạn + số lần nhận / sự cố) → **Giá trị mua 6 tháng** (cột, tháng hiện tại đậm) → **Đơn mua đang mở** dạng bảng (số PO, hẹn giao, giá trị, trạng thái / trễ N ngày). |
| (g) | Nhân viên – cột trái | Cốt lõi: chức danh + đơn vị · điện thoại · email · ngày vào làm + thâm niên · ca thường làm · liên kết bot + tài khoản web. Nhóm: **Cá nhân** (ngày sinh, giới tính, địa chỉ – biểu tượng khóa; **máy chủ chỉ trả cho người có quyền Sửa `adm-employee`**, D-68 e) · **Công việc** (chức danh, đơn vị, nhóm quyền, ngày vào làm) · **Giấy tờ** (giấy khám sức khỏe, hợp đồng lao động – file ở tab Tài liệu, GAP-HR-07) · **Hệ thống**. Khối "Tài khoản và bot" cũ bên phải bỏ (đã thành dòng cốt lõi; chi tiết ở tab). |
| (h) | Nhân viên – cột phải | Cần chú ý → **Ca 7 ngày tới** (ngày nghỉ tô cam, ca hôm nay + giờ vào; nút Phân ca) cạnh **Nghỉ phép và đơn từ** (đơn chờ duyệt, đơn gần đây, ngày đã nghỉ trong năm theo loại) → **Giờ công 30 ngày** → **Chấm công gần đây** dạng bảng (ngày, ca, vào – ra, hình thức, kết quả hợp lệ / muộn / ngoài bán kính; Xem bảng công). |
| (i) | Không làm | Nhóm "Tài khoản ngân hàng" (chưa có chỗ lưu – khi cần ghi GAP riêng). |

## D-73 – Nhóm món / nhóm nguyên liệu: giữ tính năng, mã máy chủ tự sinh (anh chốt 2026-11-22)

- **Bối cảnh (UAT):** màn Nhóm món ăn không có dữ liệu, ô Mã cho gõ chữ; anh hỏi có cần tính năng không.
- **Chốt:** giữ – thực đơn tuần (`Menu/GetCalendar`) chia dòng theo nhóm món, nhập Excel `Rule Menu.xlsx` tạo nhóm + gán món, phân món → dây chuyền theo nhóm (GAP-PRD-02) cần nhóm.
- **Mã:** chuyển từ G2 (người đặt) sang **G1 máy chủ tự sinh** – `DocumentKind.DishCategory` `NM-NNNNN`, `DocumentKind.IngredientCategory` `NN-NNNNN`. Insert bỏ qua mã gửi lên; Update giữ nguyên mã đang có (nhóm cũ mã người đặt giữ mã cũ). Nhập Excel tạo nhóm mới cũng dùng mã tự sinh (trước: mã = tên bỏ dấu). Không đổi lược đồ.
- **Dữ liệu dev:** đã nạp sheet Ngân hàng món (`RuleMenu_DishBank`) qua chức năng nhập Excel → 8 nhóm `NM-00001…08`, 562 món mới có nhóm; 111 món `[DEMO]` chưa có nhóm (thực đơn demo vẫn hiện dòng "Khác").

## D-74 – Khách đăng ký số suất theo từng lựa chọn + thực đơn chung (anh chốt 2026-11-22)

✅ **Anh chốt 2026-11-22** (chat tài liệu, đối chiếu file thật `New_Menu_Delicare_202611_W3.xlsx`): vận hành thật là bếp gửi thực đơn tuần, **khách đăng ký số suất cho từng lựa chọn** rồi gửi lại. Hệ thống hiện chỉ lưu suất theo loại suất → MRP chia đều + 15 % (GAP-MRP-03) → nấu sai số. Quyết định đưa **GAP-MRP-07 lên làm ngay** (không chờ R2). Việc làm: ROADMAP **ORD-OPT-1** (Claude Code làm BE + FE, D-65). Mô phỏng: `docs/frontend-handoff/assets/order-by-option-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Lựa chọn là gì | **Lựa chọn = một set món** (vd Sáng LC1 = Bánh mì Hữu Nghị + Trứng luộc + Sữa Fami). Buổi có 1 lựa chọn (Trưa / Tối hiện nay: Món chính 1 + 2 + phụ + rau + canh + cơm + tráng miệng) = 1 set. Lưu như hiện tại: `MenuLine.SequenceNo` = số lựa chọn (GAP-MENU-01). Sau này trưa / tối thêm lựa chọn chỉ cần thêm dòng thực đơn. |
| (b) | Giá | **Mọi lựa chọn trong cùng buổi cùng một giá** = đơn giá loại suất trong hợp đồng / chính sách giá (như hiện tại). **Không** có giá theo món / theo lựa chọn. |
| (c) | Đơn hàng | Dòng đơn lưu **số suất theo lựa chọn**: mỗi dòng = (loại suất, ca, **lựa chọn**). Tổng suất buổi = Σ các lựa chọn. Mọi số trên dòng (đặt, giao, nhận, đối soát) vì vậy theo lựa chọn. Lựa chọn phải có trong thực đơn áp dụng của ngày ăn. |
| (d) | Thay đổi cấu trúc DB (**anh duyệt**) | **Thêm đúng 1 cột** `OrderLine.MenuOptionNo` (`int NULL`, 1–9; NULL = dòng cũ không theo lựa chọn) qua migration `DB/migrations/YYYYMMDD_NN_orderline_menu_option.sql` (DB-MIGRATIONS m1–m5). Không thêm bảng / FK khác. Dòng cũ giữ NULL. |
| (e) | Tính nguyên liệu / kế hoạch SX / đóng gói | Dòng có `MenuOptionNo` → số phần món = **số suất của lựa chọn đó × món trong set** (không chia đều). Dự phòng: `BusinessRules:MrpOptionQtyBufferPct` mặc định **0** (cấu hình được). Dòng cũ NULL giữ cách cũ (chia đều + `MrpOptionBufferPct`). Món có trong nhiều lựa chọn (sữa, cơm) cộng dồn. |
| (f) | Thực đơn chung | Mỗi tuần **một thực đơn chung**; khách **không có phân công riêng** tự dùng thực đơn chung đã công bố, hiệu lực tại ngày ăn. Thứ tự tra: phân công theo điểm giao → theo khách → **thực đơn chung**. Màn Phân công thực đơn chỉ còn cho khách ngoại lệ (trường học, bệnh viện…). Đánh dấu "chung" bằng cột loại thực đơn có sẵn – Claude Code kiểm; nếu không có cột phù hợp thì ghi GAP, **không** thêm cột. Không cho 2 thực đơn chung Đã công bố chồng hiệu lực. |
| (g) | Màn Đăng ký suất tuần (mới) | Chọn khách, điểm giao, tuần → bảng **(buổi × lựa chọn) × T2…CN**, mỗi ô hiện món trong set + ô số suất; tự cộng tổng buổi, tổng suất, thành tiền; ngày đã chốt khóa ô. Nút: **Chép số tuần trước**, **Tải phiếu đăng ký lên**, **Lưu nháp**, **Xác nhận cả tuần** (tạo / cập nhật mỗi ngày 1 đơn cho điểm giao, trạng thái Đã xác nhận). Ngày đã chốt: không sửa ở đây – dùng yêu cầu thay đổi sau giờ chốt (D-51). Lệch dự báo > 10 % chỉ cảnh báo. |
| (h) | Phiếu gửi khách | Mẫu in "Thực đơn gửi khách" thêm bản **Phiếu đăng ký** theo khách + điểm giao + tuần, có ô **Số suất** dưới mỗi lựa chọn; bản Excel mang mã ẩn để **tải lên đọc lại** đúng ô. |
| (i) | Đối soát | Suất thực tế / tính tiền theo từng lựa chọn (theo dòng đơn); tiền = Σ suất tính tiền × giá buổi. |
| (j) | Bot Zalo khách (sau này – T41, còn chờ D-06) | Dùng **cùng API** đăng ký tuần: bot gửi thực đơn tuần → khách nhập số suất từng lựa chọn → tóm tắt → Xác nhận → đơn vào hệ thống; nhắc 19:00 khách chưa đăng ký. Không làm trong ORD-OPT-1. |
| (k) | Không làm | Giá theo món / lựa chọn; khách tự chọn món lẻ ngoài set; bot Zalo. |

**Đã làm 2026-11-22 (ORD-OPT-1 DONE – PROGRESS).** Điểm Claude Code tự quyết (PROPOSED – anh xem lại):
- (e) số phần món / suất của dòng theo lựa chọn = `MenuLine.PortionQty` (cột "Số phần" có sẵn, trống = 1) – để "2.000 suất LC1 → 4.000 bánh mì" đúng sheet Plan_Order khi bếp ghi bánh mì 2 cái / suất. Dòng cũ NULL không đổi.
- (f) "Thực đơn chung" = `Menu.MenuType = COMMON` (cột có sẵn, danh mục `ReferenceLists:MenuType`); thực đơn chung chỉ dùng khi **Đã công bố** (phân công riêng vẫn nhận Đã duyệt / Đã công bố như cũ).
- (g) Lưu tuần: ngày đã có đơn Đã xác nhận mà sửa lệch > 30% → gửi duyệt `ORDER_DEVIATION` như sửa đơn (không chặn cả tuần); thêm lựa chọn mới vào đơn có sẵn được ghi ngay (trước giờ chốt).
- (i) Suất phục vụ theo lựa chọn lưu trong JSON `OrderReconciliation.Note` (không thêm cột); POD / đơn giao vẫn theo tổng.
- Ràng buộc `OrderLine`: chỉ có PK – không vướng; test `SchemaMappingTests` nay cộng cột từ migration `normal` (docs/reference giữ nguyên).

## D-75 – Đổi tên toàn bộ menu cho ngắn, dễ hiểu (anh chốt 2026-11-22)

✅ **Anh chốt 2026-11-22** (chat tài liệu): đổi tên 110 mục menu theo bảng ở ROADMAP **MENU-2**; ẩn nhóm "Database Architecture" (D-58). **Chỉ đổi tên** – không đổi MetaLink, thứ tự, nhóm cha, quyền; không sắp xếp lại nhóm.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Quy tắc đặt tên (áp cho mọi màn mới) | Ngắn, từ nghiệp vụ quen thuộc; không tiếng Anh / thuật ngữ kỹ thuật (ledger, bin, MOQ, NCR, POD, KPI, ObjectMenu, 360°…); màn bảng con = "Chi tiết …"; mục Phê duyệt = tên màn gốc; "Khiếu nại" → "Phản ánh" (khớp hướng dẫn sử dụng). |
| (b) | Tên nhóm | Điều hành · Kinh doanh · Thực đơn & Món ăn · Mua hàng & Kho · Sản xuất & Giá thành · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự · Tích hợp & Chỉ số · Quản trị hệ thống · Phê duyệt. |
| (c) | Phạm vi đổi | Tên menu + tiêu đề màn hình + tài liệu cùng lúc; yêu cầu duyệt mới mang tên mới, yêu cầu cũ giữ tên cũ. Script không ghi đè tên admin đã tự sửa. |
| (d) | Bỏ mục "Loại suất & đơn giá" (`#/crm-contract-meal`) – anh chốt 2026-11-23 | Ẩn khỏi menu (`IsActive = 0`, không xóa). Loại suất & đơn giá chỉ nhập trong form hợp đồng và xem ở tab chi tiết hợp đồng; quyền API loại suất theo quyền màn Hợp đồng. ROADMAP **MENU-3** → gộp vào **MENU-4**. |
| (e) | Dọn menu (anh chốt 2026-11-23) | Ẩn 17 bảng con (nhập / xem ở màn cha), 3 màn chưa làm (Phiếu chuyển kho, Phiếu điều chỉnh tồn, Danh mục dùng chung), mục trùng "Hộp phê duyệt" ở nhóm Nhân sự, "Thông tin cá nhân"; 4 màn sinh từ nghiệp vụ chuyển chỉ xem (Sản lượng, Xếp hàng lên xe, Xác nhận đã giao, Liên kết tài khoản chat); màn kỹ thuật chỉ nhóm Quản trị. **Giữ** nghiệp vụ điều chỉnh tồn: kiểm kê thực tế so với hệ thống (lệch > 2 % duyệt 2 cấp, ghi sổ = bút toán điều chỉnh) + nút Điều chỉnh tồn tay (duyệt 1 cấp) – anh xác nhận cần. Quy tắc cho màn mới: bảng con không lên menu; màn chưa có API không lên menu. ROADMAP **MENU-4**. |
| (f) | Bổ sung trước khi ẩn (anh chốt 2026-11-23) | (1) Tiêu chí kiểm tra ATTP: thêm / sửa / xếp thứ tự trong màn Bộ kiểm tra ATTP rồi mới ẩn mục riêng. (2) Danh mục dùng chung: **không ẩn**, làm màn **chỉ xem** giá trị thật từ máy chủ; thêm giá trị vẫn qua quản trị hệ thống (người dùng tự sửa = GAP-CFG-01, chờ duyệt). (3) Lọc theo nguyên liệu ở danh sách Đề nghị mua, Đơn mua, Phiếu nhập, Phiếu xuất thay cho tra cứu chéo ở bảng con. ROADMAP MENU-4.5 → 4.7. |

**Đã làm 2026-11-22 (MENU-2 DONE – PROGRESS).** Ghi chú: bảng đổi tên nằm trong bộ sinh seed (`Seeds.MenuRenames`), catalog mockup giữ tên cũ; tên bước duyệt không lưu trong yêu cầu duyệt mà đọc theo tên menu hiện tại – dữ liệu yêu cầu cũ không bị sửa, nhưng màn xem hiện tên mới. Quyền UserRole trước / sau trên DB dev khớp 100% (2.418 dòng).

## D-76 – Dự báo suất ăn: hệ thống tự gợi ý, Kinh doanh sửa rồi công bố (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu, chọn phương án b): bỏ nhập tay từ đầu; hệ thống tính dự báo từ dữ liệu thực tế, người sửa chỗ cần rồi công bố. Việc làm: ROADMAP **FC-1**. Không thêm bảng / cột.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Cách tính | Trung bình **suất thực nhận cùng thứ của 4 tuần gần nhất** (`BusinessRules:ForecastLookbackWeeks` = 4), làm tròn lên; nguồn: đối soát → POD → đơn đã chốt; bỏ tuần không có đơn; < 2 tuần dữ liệu → không gợi ý. Theo khách / điểm giao / ngày / ca / loại suất (buổi), không theo lựa chọn. |
| (b) | Quy trình | Bấm **Tạo dự báo gợi ý** (1–2 tuần tới) → bản **Nháp** → Kinh doanh sửa (nghỉ lễ, tăng ca, khách mới nhập tay) → **Công bố**. Không ghi đè Nháp người đã sửa nếu không xác nhận; không đụng bản đã công bố. |
| (c) | Dùng vào đâu | Như cũ: số gợi ý khi tạo đơn + cảnh báo lệch > 10 %. **Thêm:** "Nhu cầu nguyên liệu dự kiến N ngày tới" (N = `ShortageForecastDays` = 3) – ngày có đăng ký / đơn xác nhận dùng số đó, chưa có thì dùng dự báo đã công bố → thấy thiếu sớm, tạo đề nghị mua nháp khi bấm. Kế hoạch SX / MRP chính thức vẫn chỉ theo đơn Đã chốt. |
| (d) | Theo dõi | Chỉ số **sai số dự báo %** (dự báo đã công bố so suất thực nhận) theo khách / tuần. |
| (e) | Không làm | Mô hình thống kê phức tạp (mùa vụ, hồi quy); job tự chạy (D-45 – bấm tay, Job gọi lại sau); dự báo theo lựa chọn. |

## D-77 – Sửa logic nghiệp vụ toàn hệ thống: 3 đợt BIZ-1 / BIZ-2 / BIZ-3 (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu): duyệt toàn bộ báo cáo `docs/claude/REVIEW_BUSINESS_LOGIC_2026-11-23.md` và 5 câu hỏi theo đề xuất. Việc làm: ROADMAP **BIZ-1** (sửa sai – trước khi chạy thật), **BIZ-2** (bớt bước + tự động), **BIZ-3** (hoàn thiện luồng). Không thêm bảng / cột; cần thêm → GAP chờ duyệt.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Hao hụt | Lượng mua = định lượng tinh ÷ (1 − % chế biến) ÷ (1 − % sơ chế) như file thật (thay chốt T14.1 "× (1 + %)"). |
| (b) | Dự phòng | Chỉ giữ tồn an toàn theo nguyên liệu; dự phòng đề nghị mua mặc định 0; 15 % lựa chọn chỉ cho dòng đơn cũ. |
| (c) | Mua hàng | Tính nhu cầu **nhiều ngày** (mặc định 7), nguồn: đơn chốt → đăng ký / đơn xác nhận → dự báo đã công bố; trừ tồn lũy kế; đặt trước theo lead time NCC (**thường 2–3 ngày**); 20:00 chỉ tính bổ sung. Kế hoạch / nhu cầu chính thức chỉ lấy đơn Đã chốt. |
| (d) | Tính tiền | Mặc định theo **số khách ký nhận (POD) − suất trả lại do lỗi Delicare**; số suất ăn thực tế chỉ để dự báo. Hợp đồng chọn được kiểu khác (nhận / thực tế / số chốt) – lưu ở dữ liệu mở rộng sẵn có của hợp đồng. |
| (e) | Giá đơn | Cố định đơn giá trên dòng đơn lúc chốt. |
| (f) | Duyệt quá hạn | Vẫn duyệt được, gắn Quá hạn + leo thang (COO, rồi CEO). |
| (g) | Đơn hàng | Nhân viên nhập: Nháp → Đã xác nhận → Đã chốt (20:00 tự động); "Đã gửi" chỉ cho khách tự đăng ký. Trước giờ chốt không duyệt lệch (chỉ cảnh báo so TB 4 tuần); sau giờ chốt duyệt bởi Trưởng KD / COO. Ẩn ô Ca. Ngày ăn mặc định = ngày mai. |
| (h) | PO | Lập từ đề nghị đã duyệt, đúng NCC / giá / số lượng, < 50 triệu → tự duyệt. |
| (i) | Công thức | Một lần duyệt = khóa & áp dụng từ ngày đã chọn khi gửi. |
| (j) | Sản xuất | Sau chốt 20:00 tự lập + tự phát hành kế hoạch; COO chỉ duyệt khi sửa tay / thiếu nguyên liệu / vượt năng lực / thiếu công thức. Tự tạo phiếu xuất nháp theo ca. Mẻ đủ điều kiện (lõi ≥ 70 °C, sản lượng, lưu mẫu, không lỗi trọng yếu) **tự Đạt**, QA xử lý ngoại lệ. Mẻ Đạt tự sinh lệnh đóng gói. |
| (k) | Kho, đối soát | QC kết luận → tự ghi sổ phần đạt. Giao xong → tự tạo đối soát; khớp → tự chốt sau 24 giờ; chốt → tự tính giá vốn. |
| (l) | Hoàn thiện | Đơn bù từ phản ánh (giá 0 khi lỗi Delicare, ưu tiên nấu / giao); **Bảng kê thanh toán tháng** (chỉ xem + Excel, VAT bán 8 %, phí thất thoát khay cấu hình); giá thành tự tính lại khi giá NCC đổi + cảnh báo FC; thực đơn tự hết hiệu lực, nhắc thứ Tư công bố thực đơn, nhắc thứ Sáu khách chưa đăng ký; bật tự tính KPI; cấu hình khách / hợp đồng lên form. |
| (m) | Thứ tự | MENU-4 → **BIZ-1** → FC-1 → BIZ-2 → BIZ-3. FC-1.4 gộp vào BIZ-1.3. |

## D-78 – Các đề xuất sau BIZ-1 → BIZ-3 (anh chốt 2026-11-23: "đồng ý" theo lựa chọn của Claude Code)

| # | Việc | Chốt |
|---|---|---|
| 1 | Đơn chốt sau khi kế hoạch đã phát hành (duyệt sau giờ chốt, đơn bù) | Giữ 1 KH / ngày; hệ thống tự sinh **lệnh SX + mẻ bổ sung** gắn kế hoạch đã phát hành, nhãn 🔴 Bổ sung / Đơn bù, ưu tiên trên bảng điều độ, giữ chỗ + phiếu xuất Nháp như phát hành thường. |
| 2 | GAP-BIZ-01 – cách tính tiền theo hợp đồng | Thêm cột **`Contract.ConfigJson`** (NVARCHAR(MAX) NULL) – migration anh chạy sau backup; form hợp đồng có "Cách tính tiền" (trống = cấu hình chung). |
| 3 | Giá vốn đơn bù | Tính như thường, gắn nhãn **Chi phí lỗi**; báo cáo giá vốn tách dòng "Chi phí do lỗi Delicare" (không thêm cột). |
| 4 | Người duyệt sửa đơn sau giờ chốt | SAL-CON (Trưởng KD) + COO, **bỏ CEO** – DB thật chạy `BIZ2_order_approvers.sql` với `RemoveCeo=1`. |
| 5 | Phí thất thoát khay | Chưa thu (0 đ), bảng kê hiện số khay vượt ngưỡng; anh cho mức phí / khay thì điền `ContainerLossFee`. |
| 6 | MENU-4 nhóm E – màn kỹ thuật | Chỉ admin / FIN-IT; script DryRun in danh sách nhóm mất quyền trước khi chạy thật. |
| 7 | Giá bán tính FC thực đơn chung | Giữ đơn giá suất thấp nhất của hợp đồng hiệu lực. |
| 8 | Nút đóng gói nhanh khi đã có lệnh đóng gói tự sinh | Giữ chặn – đóng gói qua lệnh. |
| 9 | Thẻ trong ghi chú (GAP-FC-01, GAP-BIZ-02, [DON_BU:]) | Giữ cho Release 1. |
| 10 | Mặc định BIZ-2 / BIZ-3 | Giữ nguyên. |

Thứ tự làm: 1 → 3 → 6 → 2.

## D-79 – Phân quyền theo từng màn + sắp lại menu theo vai trò (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu, "đồng ý và giao task cho Claude Code"): đồng ý toàn bộ đề xuất rà menu & phân quyền, gồm cả 3 điểm có phương án khác (thêm 3 nhóm quyền mới; CEO bỏ duyệt việc thường ngày; tách menu Mua hàng / Kho / Giá thành). Việc làm: ROADMAP **MENU-5** (Claude Code làm BE + FE – D-65). Không thêm bảng / cột; nhóm quyền, mục menu, quyền là **dữ liệu**.

**Lý do (rà seed 2026-11-23):** `UserRole_seed.sql` cấp quyền **theo cả nhóm màn** (ORG_STRUCTURE §2, GAP-PERM-02: E = Thêm + Sửa + Xóa + Nhập) → ghi chú như "E (đối soát suất)" áp cho cả nhóm. Hậu quả: OPS-POS Thêm / Sửa / Xóa toàn bộ Kinh doanh + Giao hàng; SAL-CS toàn quyền Giao hàng; QA toàn quyền Mua hàng & Kho; OPS-KIT toàn quyền Sản xuất & Giá thành + QC. Thao tác kiểm soát theo quy ước = **Sửa** màn: `ProductionBatch/Release|Hold|Reject` (Sửa Mẻ nấu → bếp tự cho mẻ Đạt), `MaterialLot/Hold|Release` (kho tự thả lô QA giữ), `QcInspection/Conclude`; `CustomerComplaint/CreateCompensationOrder` = Thêm Phản ánh (CSKH tạo đơn giá 0). Engine cho người gửi tự duyệt cấp 1 (D-52 d) + nhóm vừa lập vừa duyệt (OPS-SCM ĐN mua cấp 1, SAL-CON sửa đơn sau chốt, FIN-HR đơn nghỉ). QA thiếu quyền Giữ / Loại mẻ và xử lý phản ánh; FIN-HR thiếu Chức vụ. Giá bán / hợp đồng / giá vốn lộ cho bếp, kho, giao vận, QA, bảo trì. Quyền Xem `#/wf-inbox` (KIT, ACC, PMO, HR) xem được chi tiết mọi yêu cầu duyệt.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Nguyên tắc | (1) Cấp quyền **theo từng màn** (bỏ cấp theo nhóm màn, thay GAP-PERM-02). (2) **Xóa** chỉ nhóm chủ dữ liệu. (3) Thao tác kiểm soát = quyền **Duyệt** (mục Phê duyệt). (4) Giá bán, hợp đồng, giá vốn chỉ KD, KT, Kế hoạch, ban điều hành. (5) **Người gửi không duyệt bất kỳ cấp nào** của yêu cầu mình (admin miễn) – thay D-52 (d) "người gửi vẫn được duyệt cấp 1". (6) CEO chỉ duyệt việc lớn; việc vận hành COO; quá hạn vẫn leo thang lên CEO (BIZ-1.6). |
| (b) | Nhóm quyền mới (dữ liệu `UserGroup`, Name = mã) | **SAL-HEAD** (Trưởng KD – thay SAL-CON làm người duyệt sửa đơn sau chốt, D-78 (4) giữ COO) · **OPS-SCM-HEAD** (Trưởng mua hàng & kho) · **OPS-WH** (thủ kho – tách khỏi OPS-SCM: người mua không ghi sổ nhập). Admin chuyển người sang nhóm mới trên màn Tài khoản; nhóm cũ giữ nguyên. |
| (c) | Ma trận sau khi sửa | Bảng "Quyền sau khi sửa" ở ROADMAP MENU-5.1 (Q = Thêm / Sửa / Xóa / Nhập; S = Thêm / Sửa; X = Xem; In / Xuất theo ghi chú). Là nguồn mới thay ORG_STRUCTURE §2. |
| (d) | Người duyệt | Hợp đồng · Chính sách giá · Đơn mua ≥ 50 tr: **CEO**. Sửa đơn sau chốt: **SAL-HEAD, COO**. Công thức · Thực đơn · Đổi món · Kế hoạch SX · Điều chỉnh tồn · Đơn mua < 50 tr: **COO**. ĐN mua cấp 1 / 2: **OPS-SCM-HEAD / COO**. Kiểm kê cấp 1 / 2: **OPS-SCM-HEAD, COO / FIN-ACC**. Đơn nghỉ · Đổi ca: **FIN-HR, COO**. Kết luận kiểm tra hàng nhập (mở lại mục `#/wf-inbox?type=qc-inspection`) · Đạt / Tạm giữ / Loại mẻ làm tay (mục mới `#/wf-inbox?type=prod-batch`) · Giữ / thả lô (mục mới `#/wf-inbox?type=scm-lot`): **QA**. Tất cả yêu cầu duyệt: CEO, CEO-PMO, COO **chỉ Xem**. Mục cũ "Đề nghị mua hàng" (`scm-pr`, không loại duyệt nào dùng – D-52 a): **ẩn**. Mẻ hệ thống tự Đạt (BIZ-2.7) không đổi. |
| (e) | Menu | 14 nhóm theo thứ tự: Việc của tôi (mục đầu) · Phê duyệt · Điều hành (+ Chỉ số ngày / tháng) · Kinh doanh (+ Phản ánh khách hàng; ẩn Người liên hệ) · Thực đơn & Món ăn · **Mua hàng** · **Kho** · Sản xuất · **Giá thành** · Chất lượng & ATTP · Đóng gói & Giao hàng · Nhân sự (+ Nhân viên, Chức vụ) · Quản trị hệ thống · **Nhật ký & Tích hợp** (chỉ Quản trị). Trong nhóm: việc hằng ngày trước, danh mục sau. Chi tiết ROADMAP MENU-5.4. Bổ sung D-75 (b) (tên nhóm) và thay "không sắp xếp lại nhóm" của D-75. |
| (f) | Không làm | Thêm bảng / cột; xóa nhóm quyền cũ; đổi quyền đã chỉnh tay của admin ngoài danh sách trong script (script in rõ trước / sau). |

## D-80 – Trang chi tiết toàn màn thay ngăn trượt + phần đầu gọn (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu): ngăn trượt chi tiết khó nhìn khi thông tin nhiều → hồ sơ / chứng từ chính mở **trang chi tiết toàn màn** theo cách 3 màn 360; làm **một đợt**. Việc làm: ROADMAP **UI-6**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Phạm vi | 14 trang: Đơn đặt suất, Hợp đồng, Món ăn, Nguyên liệu, Mẻ nấu (+ lệnh SX), Đơn mua hàng, Chuyến giao hàng, Phản ánh, Lô nguyên liệu, Kế hoạch SX ngày, Phiếu nhập kho, Đề nghị mua, Phiếu kiểm kê, Điểm giao hàng. Danh mục nhỏ giữ ngăn trượt. |
| (b) | Hai khuôn | Hồ sơ (như 360: phần đầu, chỉ số, tab, Tổng quan 1/3 – 2/3) và Chứng từ (số, trạng thái, **thanh tiến trình trạng thái**, nút theo trạng thái + quyền; tab Tổng quan · Chi tiết dòng · Chứng từ liên quan · Duyệt · Tài liệu · Lịch sử). |
| (c) | Điều hướng | Đường dẫn riêng `#/<screen>-detail?id=`; quay lại giữ bộ lọc; Ctrl + bấm mở tab mới; mọi link tới loại này đều mở trang. |
| (d) | Phần đầu gọn | Một khung bọc tên + chỉ số (sửa lỗi chỉ số nằm ngoài); thông tin phụ 1 dòng; thẻ chỉ số biến thể `.kpis.compact` (biểu tượng 44px, số 26px) – **ngoại lệ của D-64 chỉ cho phần đầu trang chi tiết**, bảng điều hành giữ chuẩn D-64. Mô phỏng `docs/frontend-handoff/assets/detail-head-compact-mockup.html`. |
| (e) | Dữ liệu | Mỗi trang 1 API `GetOverview` từ dữ liệu có sẵn, quyền theo màn gốc (D-79); không thêm bảng / cột. |

## D-81 – Phê duyệt: một màn tổng thay 20 mục menu + khuôn tóm tắt chung (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu, sau khi xem mockup): nhóm Phê duyệt có quá nhiều mục con (mỗi mục chỉ là bộ lọc `?type=` của cùng màn `wf-inbox`), không có màn nhìn bao quát; các màn duyệt giống nhau chỉ khác loại dữ liệu. Việc làm: ROADMAP **APR-UI-1** (Claude Code làm BE + FE – D-65). Mockup: canvas https://claude.ai/artifact/Xm5iKMTRTnwAb5zWwY9Xkt (bản nguồn trong repo: `docs/frontend-handoff/assets/apr-ui-1/`). Không thêm bảng / cột.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Menu | Sidebar chỉ còn **1 mục "Phê duyệt"** (dưới "Việc của tôi") có số "chờ tôi duyệt". Các dòng `#/wf-inbox?type=…` **giữ nguyên trong DB, IsActive = 1** (là quyền duyệt – D-31, quyền chỉ tính trên mục đang bật) – FE không đưa lên sidebar / tìm kiếm. Màn Phân quyền gom chúng vào khối **"Quyền duyệt"** (mỗi loại 1 ô tick Truy cập + Sửa). Thay dòng nhóm "Phê duyệt" của D-79 (e). |
| (b) | Màn tổng | 4 thẻ: Chờ tôi duyệt · Quá hạn · Hết hạn trong 8 giờ · Tôi gửi đang chờ. Tab: Chờ tôi duyệt · Tôi đã gửi · Tôi đã duyệt · Tất cả (chỉ người có Xem `#/wf-inbox` – CEO / CEO-PMO / COO / FIN-IT). Lọc nhanh theo phân hệ có số, lọc tại chỗ. Sắp mặc định: quá hạn → sắp hết hạn → cũ nhất. Mỗi dòng: loại, số chứng từ, tóm tắt, **"Vì sao cần duyệt"**, nhãn **cảnh báo** hoặc **Bình thường**, người gửi + cấp, hạn. |
| (c) | Xem nhanh | Bấm dòng → ngăn bên phải (điện thoại: trang toàn màn, nút cố định cuối): lý do, cảnh báo, thông tin chính, dòng chứng từ (ô bất thường tô màu), trước → sau, tiến trình cấp, ý kiến (bắt buộc khi từ chối), **Duyệt & sang việc tiếp**, ‹ Trước / Tiếp theo ›, link chứng từ gốc. |
| (d) | Duyệt nhiều | Chỉ dòng **Bình thường** thuộc loại rủi ro thấp (đơn nghỉ, đổi ca, đơn mua < ngưỡng tự duyệt khi có) – cấu hình `BusinessRules:ApprovalBulkTypes`. Hợp đồng, chính sách giá, PO ≥ 50 tr, kiểm kê, sửa đơn sau chốt: luôn mở từng yêu cầu. |
| (e) | Khuôn tóm tắt chung (BE) | `IApprovalHandler.GetSummaryAsync(businessId)` → `{ title, typeName, moduleName, counterparty, mainValue, reason, flags[≤3] {text, severity}, info[] {label, value}, lineHeaders[], lines[] {cells[], highlight}, changes[] {label, before, after}, openLink }`. `GetMyPending` / `GetDetail` trả kèm khuôn này; FE **một bộ vẽ** cho mọi loại; bot dùng cùng khuôn. Loại mới chỉ cần viết `GetSummaryAsync`. Handler chưa viết → khuôn mặc định (tiêu đề + số chứng từ), không lỗi. |
| (f) | Cảnh báo ban đầu (máy chủ tính, chỉ đọc dữ liệu có sẵn) | PO: giá dòng > lần mua trước cùng NCC ≥ `ApprovalFlagPricePct` (10 %); NCC không phải ưu tiên; lập tay không từ đề nghị mua. ĐN mua: vượt định mức tồn tối đa. Sửa đơn sau chốt: kế hoạch đã phát hành (sẽ sinh mẻ bổ sung); lệch > 30 %. Kiểm kê: dòng lệch > 5 %. Đơn nghỉ: ca chưa có người thay; vượt số ngày phép năm (khi có – GAP-HR-06). Hợp đồng / chính sách giá: giá suất thấp hơn giá vốn chuẩn. Người gửi bị từ chối loại này ≥ 2 lần / 30 ngày. Không có cảnh báo → **Bình thường**. |
| (g) | Gom việc duyệt ngoài engine | `GetMyPending` gộp **kế hoạch SX giữ Nháp chờ COO** (BIZ-2.4 HELD, duyệt trực tiếp GAP-PRD-06) và thực đơn tuần nếu đang duyệt trực tiếp (Claude Code kiểm); Duyệt gọi đúng action gốc. 3 quyền Duyệt của QA (mẻ, lô, kết luận QC – D-79) là thao tác trên màn QC, **không** vào hộp này (QA thấy qua chuông). |
| (h) | Người gửi | Tab "Tôi đã gửi": đang chờ ai (tên / nhóm), đã chờ bao lâu, nút **Nhắc qua bot** (mỗi yêu cầu tối đa 1 lần / 4 giờ). |
| (i) | Người duyệt vắng | Người duyệt của cấp có đơn nghỉ đã duyệt hôm nay → yêu cầu leo thang ngay lên bậc kế (COO / CEO) không chờ 48 giờ. Ủy quyền đích danh = **GAP-APR-04** (cần chỗ lưu – R2). |
| (j) | Dọn | Bỏ hộp GAP-F-08, chữ "dbo.…", mã `BusinessType` thô trên màn chạy thật → tên tiếng Việt. |
| (k) | Đo và giai đoạn sau | UAT: COO + trưởng mua hàng dùng 1 ngày; mục tiêu ≤ 2 lần bấm / yêu cầu bình thường, ≤ 30 giây / yêu cầu có cảnh báo. Thống kê tỉ lệ duyệt nguyên trạng theo loại (`ApprovalRequest/GetStats`). **Hậu kiểm** (tự duyệt loại hoàn tác được + tổng hợp cuối ngày + hoàn tác 24 giờ): chỉ bật sau UAT khi anh chốt danh sách loại / ngưỡng – chưa làm. **Trợ lý gợi ý quyết định** (Hermes): R2. |

**GAP-APR-04 (PROPOSED – R2):** ủy quyền duyệt cho người khác khi vắng cần lưu (người ủy quyền, người nhận, loại, từ – đến); không có bảng phù hợp – chờ anh duyệt thiết kế. Tạm: leo thang ngay khi người duyệt nghỉ (D-81 i).

## D-82 – Tài khoản ↔ con người ↔ nhân viên: `Employee.PersonId` + `User.AccountType` + vòng đời tài khoản tự động (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu): **duyệt migration 2 cột** `Employee.PersonId`, `User.AccountType`; đóng **GAP-ADM-03 / GAP-HR-02**; thay cách tra 3 bước của D-55 (b) và ghi chú "chưa có cột" của D-38. Việc làm: ROADMAP **HR-ACC-1** (Claude Code BE + FE – D-65).

**Lý do:** `User.PersonId → Person` có sẵn, `Employee` không có cột nối → hệ thống đoán nhân viên của tài khoản (liên kết bot → tên đăng nhập = mã NV → SĐT); đổi tên đăng nhập / mã / SĐT là mất liên kết; Nhân viên 360 đoán khác `HrRules.ResolveEmployeeAsync`; họ tên / SĐT / ngày sinh trùng ở Person và Employee; **nghỉ việc không khóa tài khoản**; không có chỗ thấy ai chưa có tài khoản / tài khoản mồ côi; D-79 chặn tự duyệt, D-81 (i) người duyệt vắng cần nối chắc. Sau này khách hàng cũng có tài khoản (cổng riêng) → không được coi mọi tài khoản là nhân viên.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Mô hình | **Person = con người** (thông tin cá nhân gốc); các **vai trò** gắn vào Person: `Employee.PersonId` (bây giờ), `CustomerContact.PersonId` (khi mở cổng khách – GAP-PORTAL-01). `User.PersonId` (có sẵn) = tài khoản của người đó. 1 Person ↔ tối đa 1 Employee đang làm, tối đa 1 User mỗi loại tài khoản (D-38). |
| (b) | Loại tài khoản | `User.AccountType`: `INTERNAL` (mặc định – mọi tài khoản hiện có: nhân viên, admin, hệ thống) · `CUSTOMER` (cổng khách – R2) · (sau `SUPPLIER`). Máy chủ kiểm lúc đăng nhập + claim trong JWT: tài khoản không phải `INTERNAL` **không gọi được API nội bộ** (kể cả khi bị gán nhầm nhóm quyền); tài khoản nội bộ không vào cổng khách. Nhân viên / hệ thống trong `INTERNAL` phân biệt bằng có liên kết Employee hay không (hiển thị, không lưu). |
| (c) | Migration | `Employee.PersonId uniqueidentifier NULL` + FK `Person(Id)` + chỉ mục duy nhất lọc (`PersonId IS NOT NULL AND IsDeleted = 0` – Claude Code xem có cần điều kiện trạng thái đang làm không, ghi PROGRESS). `User.AccountType nvarchar(20) NOT NULL DEFAULT 'INTERNAL'` + CHECK theo danh sách. File `DB/migrations/2026112x_hr_acc_person_link.sql`, chạy lại được. Bảng hệ thống khác không đổi. |
| (d) | Gắn dữ liệu cũ | Script DryRun: với mỗi Employee dùng 3 bước cũ (liên kết bot có UserId → `User.PersonId`; tên đăng nhập = mã NV; SĐT khớp đúng 1) → điền `PersonId`; báo cáo **khớp chắc / nhiều ứng viên / không khớp**; chạy lại không đổi gì. NS xử lý tay ở tab Đối chiếu. Employee chưa có Person: chỉ tạo Person khi cấp tài khoản. |
| (e) | Dữ liệu cá nhân | Person là gốc (họ tên, SĐT, ngày sinh, giới tính, địa chỉ); Employee giữ bản sao **cập nhật cùng transaction** (sửa ở màn nào cũng ghi cả hai) để báo cáo / SP cũ không vỡ. Email giữ ở Employee. Quyền xem thông tin cá nhân giữ D-68 (e). |
| (f) | Tuyển mới | NS tạo nhân viên, tick **"Cấp tài khoản web"** (hoặc nút trên Nhân viên 360) → **yêu cầu duyệt "Cấp tài khoản"** (`BusinessType = USER_ACCOUNT_CREATE`, nội dung ở `PayloadJson`, người duyệt **FIN-IT**) hiện trong Phê duyệt tổng (D-81) với **nhóm quyền gợi ý theo chức danh** (`BusinessRules:PositionDefaultGroups`, mã chức danh → mã nhóm). IT có thể đổi nhóm rồi Duyệt → tạo Person (nếu chưa) + User (`INTERNAL`, tên đăng nhập = mã NV, mật khẩu tạm, bắt đổi lần đầu) + liên kết; **gửi mật khẩu tạm qua bot** nếu nhân viên đã liên kết, không thì IT xem 1 lần trên màn. Người có Thêm `adm-user` vẫn tạo thẳng được (không qua duyệt). NS không tự cấp quyền. |
| (g) | Đổi bộ phận / chức danh | Nhóm gợi ý của chức danh mới khác nhóm hiện tại → tự tạo yêu cầu **"Đổi nhóm quyền"** (`USER_ACCOUNT_GROUP`) cho FIN-IT; trong lúc chờ giữ quyền cũ. |
| (h) | Nghỉ việc / quay lại | `Employee.Status` → Inactive / Resigned: **tự khóa tài khoản** (`User.IsActive = 0`), thu hồi liên kết bot (`IdentityStatus = Revoked`), vô hiệu phiên / token đang có, yêu cầu duyệt người này đang giữ → leo thang bậc kế (D-81 i), yêu cầu người này đã gửi → báo người duyệt; không cần IT xác nhận; ghi AuditChange. Quay lại Đang làm → yêu cầu **"Mở lại tài khoản"** (`USER_ACCOUNT_REOPEN`) cho FIN-IT. |
| (i) | Tra cứu | Một hàm duy nhất User → Person → Employee thay `HrRules.ResolveEmployeeAsync` và cách đoán của `Employee/GetOverview`; mọi nơi dùng chung (chấm công, đơn nghỉ / đổi ca, Việc của tôi, bot, chặn tự duyệt, người duyệt vắng, chuyến của tôi). Đoán theo SĐT / mã NV giữ **1 bản phát hành** làm dự phòng, mỗi lần dùng ghi nhật ký cảnh báo; sau đó bỏ. |
| (j) | Màn hình | Nhân viên 360 – khối Tài khoản: Chưa có / Đang chờ IT duyệt / Hoạt động / Đã khóa · tên đăng nhập · nhóm · lần đăng nhập cuối · nút theo quyền ([Đề nghị cấp] NS, [Tạo] / [Khóa] / [Đặt lại mật khẩu] IT). Tài khoản: cột Nhân viên (mã, đơn vị, trạng thái làm việc), nhãn Nhân viên / Hệ thống / Khách hàng, cảnh báo cố định **"Nhân viên đã nghỉ nhưng tài khoản còn mở"** (chỉ tiêu = 0), lọc "Chưa gắn". Nhân viên – tab **Đối chiếu** (NS + IT). Chức vụ: cột nhóm quyền gợi ý (đọc cấu hình). |
| (k) | Ngoài phạm vi (R2) | **GAP-PORTAL-01**: cổng khách hàng – `CustomerContact.PersonId`, đăng ký bằng email / SĐT → chờ kích hoạt → yêu cầu duyệt "Kích hoạt tài khoản khách hàng" cho KD phụ trách, API `/api/portal/*` riêng lọc theo khách hàng, tự khóa khi khách ngừng / người liên hệ nghỉ, màn riêng. Một người vừa nhân viên vừa người liên hệ khách: 2 tài khoản riêng. Chờ anh duyệt khi làm cổng. |

## D-83 – Chính sách giá → "Phụ lục điều chỉnh giá" trong hợp đồng (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu). Cơ chế đổi giá theo thời gian **giữ** (đổi giá giữa kỳ cần phụ lục hai bên ký, không làm lại hợp đồng), nhưng sửa cách làm. Việc làm: ROADMAP **UI-6.4** (cùng đợt UI-6).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Chỗ làm | Bỏ mục menu "Chính sách giá"; điều chỉnh giá ở tab "Loại suất & đơn giá" của trang chi tiết hợp đồng, nút "+ Điều chỉnh giá". |
| (b) | Cấp áp dụng | Chỉ theo **hợp đồng**; bỏ cấp theo khách. Thứ tự tra giá: phụ lục giá đang hiệu lực → giá gốc hợp đồng. |
| (c) | Căn cứ | **Bắt buộc đính kèm phụ lục đã ký** khi gửi duyệt; vẫn duyệt trước khi áp; chặn chồng thời gian; giá đơn cố định lúc chốt (BIZ-1.5). |
| (d) | Lịch sử | Tab giá hiện giá gốc → các lần điều chỉnh (thời gian, giá, chênh %, người duyệt, file). |
| (e) | Dữ liệu | Dùng bảng chính sách giá hiện có, `ContractId` bắt buộc – không thêm bảng / cột. Bản cũ theo khách → chuyển sang hợp đồng hiệu lực duy nhất; còn lại liệt kê chờ anh quyết. |

## D-84 – Dự báo suất ăn: màn theo tuần + hệ thống tự tạo, KD xác nhận (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu, duyệt mô phỏng `docs/frontend-handoff/assets/forecast-week-mockup.html`). Bổ sung D-76. Việc làm: ROADMAP **UI-6.5**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Lý do | Ma trận cũ khó dùng: 14–62 cột ngày tràn ngang, mỗi ô 3 số không chú thích, gộp hết theo khách, mặc định từ hôm nay nên nhiều ô "Thiếu dữ liệu", danh sách thô dài bên dưới. |
| (b) | Bố cục | Theo **tuần** (7 cột, mặc định tuần sau, ◀ ▶), dòng khách mở / gập → điểm giao · buổi, **một số mỗi ô** tô theo trạng thái (công bố / Nháp / khách đã đăng ký / thiếu dữ liệu) + chú thích màu, sửa trực tiếp; 3 bước Tạo gợi ý → Sửa → Công bố; tab Dự báo tuần · Độ chính xác · Lịch sử công bố. |
| (c) | Khách hiện | Tự động mọi khách có hợp đồng hiệu lực trong tuần (điểm giao + loại suất theo hợp đồng); người dùng không chọn khách / ngày. |
| (d) | Tự động | Thứ Tư 22:00 hệ thống tự tạo gợi ý tuần sau → Thứ Năm bot báo KD → KD sửa, Công bố → Thứ Sáu 12:00 nhắc → **16:00 tự công bố** nếu chưa. |
| (e) | Đăng ký khách | Ô có đăng ký / đơn đã xác nhận tự chuyển "đã đăng ký" (chỉ đọc); hệ thống dùng số đăng ký. |
| (f) | Dữ liệu | Không thêm bảng / cột. |
| (g) | **Mẫu thiết kế chuẩn** | Anh khen mô phỏng này → dùng làm **mẫu chuẩn cho mọi màn ma trận / kế hoạch / nhập số theo ngày** (kế hoạch SX, nhu cầu nguyên liệu, phân ca, đăng ký suất tuần…): (1) dòng giải thích mục đích màn; (2) dải **các bước đánh số** kèm nút hành động ngay tại bước; (3) chỉ số gọn đầu trang; (4) khoảng thời gian cố định dễ đọc (tuần) + ◀ ▶ thay ô chọn từ – đến; (5) nhóm dòng mở / gập + dòng tổng; (6) **một con số mỗi ô**, màu theo trạng thái + **chú thích màu** ngay trên bảng; (7) chi tiết phụ để ở chữ nhỏ / rê chuột; (8) sửa trực tiếp trong ô, không hộp thoại; (9) tab cho phần phụ (độ chính xác, lịch sử) thay vì xếp dọc trang. |

## D-85 – Đăng ký suất tuần theo mẫu chuẩn + xử lý điểm chưa có số lúc chốt (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu, duyệt mô phỏng `docs/frontend-handoff/assets/order-week-v2-mockup.html`). Bổ sung D-74. Việc làm: ROADMAP **UI-6.6**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Bố cục | Theo mẫu chuẩn D-84 (g): tuần ◀ ▶, 4 bước (Gửi phiếu → Nhận số → Kiểm tra & xác nhận → Hệ thống tự chốt), 4 chỉ số, tab **Tổng quan tuần** (mọi khách / điểm giao × ngày, màu trạng thái) · **Nhập số theo điểm giao** (buổi → lựa chọn × ngày, món là chữ nhỏ, ⚠ lệch, Điểm trước / sau) · **Lịch sử**. |
| (b) | Thao tác gộp | Gửi phiếu cho mọi điểm chưa đăng ký; tải nhiều phiếu một lần (tự nhận điểm qua mã ẩn); xác nhận nhiều điểm một lần; lấy số từ dự báo cho ô trống. |
| (c) | Chưa có số lúc chốt | **Không tự tạo đơn** (tiền tính theo số khách ký nhận – tự đặt thay khách dễ tranh chấp). 18:00 hôm trước nhắc; 20:00 vẫn chưa có → bot đỏ KD + Trưởng KD + COO. (Anh đồng ý theo đề xuất phương án a.) |
| (d) | Dữ liệu | Không thêm bảng / cột. |

## D-86 – Biểu đồ dùng Chart.js + màn Đối soát xác nhận hàng loạt (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu, duyệt mô phỏng `docs/frontend-handoff/assets/reconciliation-mockup.html`). Việc làm: ROADMAP **UI-6.7**, **UI-6.8**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Thư viện biểu đồ | **Chart.js 4.4.4** (có sẵn trong `package.json`, nạp qua `angular.json` scripts) cho **mọi** biểu đồ; bỏ SVG tự vẽ. Không cài thêm gói, không CDN. Hàm chung `UI.chart`, giữ chữ ký `UI.bars / lines / donut`. |
| (b) | Bố cục Đối soát | Mẫu D-84 (g); hai biểu đồ cạnh nhau: trái Đặt – Giao – Nhận theo ngày ăn (cột + đường), phải chuỗi 5 khâu (thanh ngang + hao hụt giữa khâu); bảng theo tab. |
| (c) | Giảm thao tác | Bỏ hai hộp thoại; bảng xác nhận ngay trên trang: phục vụ mặc định = khách nhận, **"Xác nhận tất cả dòng khớp"** 1 nút, chỉ sửa dòng có sự cố (Enter xuống dòng, lý do lỗi hiện khi cần); bot điểm phát "Đã phục vụ đủ" 1 chạm; khớp tự chốt 24 giờ. Lý do: tiền tính theo nhận − lỗi Delicare (D-77 d), số phục vụ chỉ để dự báo. |
| (d) | Dữ liệu | Không thêm bảng / cột. |

## D-87 – Bảng kê thanh toán: mọi khách một bảng, xuất hàng loạt; gửi khách để đợt sau (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu, duyệt mô phỏng `docs/frontend-handoff/assets/billing-mockup.html`). Bổ sung BIZ-3.2. Việc làm: ROADMAP **UI-6.9**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Nghiệp vụ | Cuối tháng tổng hợp tiền phải thu từng khách (suất tính tiền đã chốt đối soát × đơn giá cố định lúc chốt + phí thất thoát khay + VAT, trừ suất lỗi Delicare) để gửi khách xác nhận khối lượng → hóa đơn / công nợ ở phần mềm kế toán. |
| (b) | Thao tác | Bỏ "Lập bảng kê" từng khách; kỳ tháng ◀ ▶; một bảng mọi khách với trạng thái Sẵn sàng / Chờ đối soát / Không phát sinh, ⚠ lệch > 20 % so tháng trước; Excel / PDF trên từng dòng; chọn nhiều → Excel 1 file nhiều sheet, PDF 1 file nén; nút "Xuất tất cả khách sẵn sàng". Bot báo ngày 1 hằng tháng. |
| (c) | Gửi khách xác nhận | **Chưa làm đợt này.** Nút có trên giao diện, bấm hiện "Tính năng chưa được nâng cấp. Vui lòng liên hệ quản trị viên." Đợt sau chọn kênh: **email** từ hộp thư công ty (đính kèm PDF + Excel, kế toán đánh dấu khách đã xác nhận / phản hồi, lưu bằng tài liệu đính kèm), hoặc **Zalo OA** (khi có bot Zalo khách, D-06), hoặc **cổng khách hàng** (GAP-PORTAL-01, R2). Khi làm cần anh cho biết hộp thư gửi đi (Google Workspace / Microsoft 365 / khác – thông tin đăng nhập IT nhập vào cấu hình máy chủ, không ghi repo) và người nhận (đề xuất: liên hệ có vai trò Kế toán). |
| (d) | Dữ liệu | Không thêm bảng / cột. |

## D-88 – Hàng chỉ số tự co giãn theo số lượng + giao diện 100 % tiếng Việt (anh chốt 2026-11-23)

✅ **Anh yêu cầu 2026-11-23** (chat tài liệu – màn Nhóm món ăn có 2 thẻ chỉ số chỉ chiếm nửa màn; nhiều chỗ lẫn Active / Inactive và Hoạt động / Không hoạt động). Áp **mọi màn**. Việc làm: ROADMAP **UI-6.10**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Số thẻ chỉ số | **Không màn nào có đúng 1 thẻ** – có 1 thì ẩn cả hàng; tối thiểu 2. |
| (b) | Co giãn | 2 thẻ → mỗi thẻ 1/2; 3 → 1/3; 4 → 1/4 (tối đa 4 một hàng); ≥ 5 → xuống hàng, thẻ thứ 5 trở đi rộng 1/4. Máy tính bảng 2 cột; điện thoại 2 cột gọn. Bổ sung D-64 và D-80 d. |
| (c) | Ngôn ngữ | Mọi chữ người dùng thấy (giao diện, file xuất, PDF, thông báo, bot) **tiếng Việt, một cách gọi duy nhất** theo từ điển trạng thái chung; Active / Inactive → **Đang hoạt động / Ngừng hoạt động** (nhãn đã dùng ở UI-5). Chỉ giữ tiếng Anh cho mã chứng từ, đơn vị chuẩn, tên riêng. |
| (d) | Kiểm soát | Quét tự động mọi màn tìm từ tiếng Anh / mã trạng thái và màn có 1 thẻ chỉ số; mã trạng thái mới phải thêm vào từ điển trước khi lên giao diện. |

## D-89 – Thực đơn tuần: hệ thống tự lập nháp (chu kỳ 4 tuần), bếp chỉ sửa chỗ đánh dấu (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu, theo đề xuất "trải nghiệm tốt nhất"; bố cục mô phỏng `docs/frontend-handoff/assets/menu-week-mockup.html`). Việc làm: ROADMAP **UI-6.11**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Quy trình tuần | Thứ Hai hệ thống tự có Nháp tuần sau → bếp sửa ô đánh dấu → gửi duyệt → COO duyệt → thứ Năm công bố → phiếu đăng ký gửi khách → hết Chủ nhật tự hết hiệu lực; đổi món sau công bố qua Yêu cầu đổi món. |
| (b) | Tự lập nháp | Nhân bản **tuần cùng vị trí trong chu kỳ 4 tuần** (N − 4, cấu hình `MenuCycleWeeks`); thiếu lịch sử → tuần gần nhất. Cách tay vẫn có: nhân bản tuần chọn / tải Excel theo mẫu sheet "1. Menu" / khung trống mẫu chuẩn. |
| (c) | Đánh dấu | Ô trống · món chưa có công thức khóa · suất FC% vượt mục tiêu · món chính trùng trong 7 ngày (cảnh báo). Gửi duyệt khóa đến khi hết ô trống / thiếu công thức / FC vượt. |
| (d) | Sửa món | Bấm ô → 5 gợi ý (cùng nhóm → có công thức → chưa dùng 14 ngày → giữ FC), hiện FC mới; Enter sang ngày kế; Điền cả hàng; Chép ngày; không hộp thoại. |
| (e) | Dữ liệu | Không thêm bảng / cột. Mục tiêu: 5–10 phút / tuần. |

## D-90 – Không áp dụng thực đơn riêng cho từng khách (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu): tính năng thực đơn riêng theo khách **không áp dụng**. **Thay D-74 (f)** (phân công riêng cho khách ngoại lệ) và phần "thực đơn riêng" trong D-89. Việc làm: ROADMAP **UI-6.12** (+ sửa UI-6.11).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Quy tắc | Mỗi tuần **một thực đơn chung**; mọi khách dùng thực đơn chung Đã công bố hiệu lực tại ngày ăn. |
| (b) | Giao diện | Ẩn mục menu "Thực đơn riêng cho khách" (`#/menu-assignment`); bỏ ô chọn / nút tạo thực đơn riêng / tab Khách áp dụng ở màn Thực đơn tuần. |
| (c) | Dữ liệu | `MenuAssignment` cũ giữ nguyên, không dùng; không thêm / xóa bảng. |
| (d) | Giữ | Yêu cầu đổi món theo đơn / ngày / ca. |

## D-91 – Đổi món tại chỗ, tự duyệt khi an toàn, bỏ mục menu "Yêu cầu đổi món" (anh chốt 2026-11-23)

✅ **Anh chốt 2026-11-23** (chat tài liệu). Việc làm: ROADMAP **UI-6.13**; phần Zalo ghi ở **T41**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Đổi cho mọi khách | Bấm ô món trên Thực đơn tuần (đã công bố) → chọn món gợi ý → chọn lý do → Gửi; hệ thống tự xác định mọi đơn bị ảnh hưởng (hiện trước số khách / suất). |
| (b) | Khách xin đổi riêng | Trên trang chi tiết đơn; số suất mặc định cả lựa chọn; tùy chọn áp cho các đơn của khách trong khoảng ngày. |
| (c) | Duyệt | Tự duyệt khi cùng nhóm món + có công thức khóa + FC không vượt + trước giờ chốt; còn lại COO duyệt. Sau duyệt tự tính lại nhu cầu nếu kế hoạch chưa phát hành, đã phát hành thì báo bếp / kho. |
| (d) | Menu | Ẩn mục "Yêu cầu đổi món"; theo dõi ở tab "Đổi món" của Thực đơn tuần; duyệt ở Phê duyệt. |
| (e) | Kênh khách | Hiện tại khách gửi qua email / Zalo cá nhân / điện thoại → **nhân viên nhập** (3 thao tác). **Khách tự đổi qua bot Zalo: để sau, làm cùng bot Zalo khách (T41)**. Email không tự động (đọc sai rủi ro lớn); trợ lý AI soạn nháp từ email để R2. |
| (f) | Dữ liệu | Không thêm bảng / cột. |

## D-92 – Môi trường dev: chạy script DB ngay, không chờ backup + chuẩn "Hoàn thành" bắt buộc + kiểm điểm (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** (chat tài liệu): ứng dụng **đang phát triển, chưa triển khai thật lần nào** → mọi migration / seed / script dữ liệu **chạy thật (`DryRun=0`) trên DB dev ngay trong task**, **không chờ anh backup**, không ghi "chờ anh chạy DB" cho DB dev nữa. Anh yêu cầu Claude Code **kiểm điểm**: MENU-5 báo DONE nhưng anh mở vẫn thấy Mua hàng và Kho lẫn nhau (script `D79_menu_regroup.sql` chỉ chạy thử; menu dự phòng `catalog.js` vẫn nhóm cũ "Mua hàng & Kho", "Sản xuất & Giá thành", "Tích hợp & Chỉ số") – giao việc không trọn vẹn, không test kỹ các trường hợp, còn lỗi. Việc làm: ROADMAP **FIX-NOW-1** (làm ngay, trước mọi task).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | DB dev | Chạy thật mọi script đang chờ theo đúng thứ tự PROGRESS; chạy lại lần 2 phải = 0 việc; ghi kết quả từng script vào PROGRESS. Backup chỉ bắt buộc khi có môi trường thật (staging / production) – khi đó anh sẽ báo. |
| (b) | Chuẩn "Hoàn thành" (DoD) – task chỉ được ghi DONE khi đủ cả 7 | (1) script DB đã chạy thật trên DB dev, chạy lại = 0; (2) API + FE chạy trên DB dev, **kiểm bằng giao diện thật** (Chrome headless hoặc trình duyệt), có ảnh; (3) đối chiếu **từng dòng** AC / bảng anh chốt, ghi bằng chứng (ảnh, test, truy vấn); (4) mọi nguồn trùng được cập nhật đồng bộ (seed, script, `catalog.js`, CodeGen, tài liệu HDSD); (5) test bằng **tài khoản không phải admin** cho các vai trò liên quan + trường hợp biên / lỗi / không có quyền; (6) `dotnet test`, `full-flow.http`, build FE xanh, mở mọi màn liên quan không lỗi JS / 500 / trang trắng; (7) PROGRESS có mục **"Chưa làm / còn rủi ro"** ghi trung thực – còn mục nào thì trạng thái là `PARTIAL`, không phải DONE. |
| (c) | Kiểm điểm | Claude Code viết `docs/claude/RETRO_2026-11-24.md`: việc đã báo DONE mà chưa trọn, nguyên nhân gốc, cách sửa quy trình; rà lại **mọi task báo DONE từ 2026-11-21** theo DoD (b) và sửa hết chỗ thiếu trong FIX-NOW-1. |
| (d) | Ghi quy tắc | DoD (b) ghi vào `CLAUDE.md` (mục Definition of Done) để áp cho mọi task sau. |

## D-93 – Mục "Phê duyệt" nằm trong nhóm Điều hành, ngay dưới Bảng điều hành (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** (chat tài liệu). Thay vị trí "Phê duyệt ngay dưới Việc của tôi" của D-81 (a) / APR-1.1 và nhóm "Phê duyệt" thứ 2 của D-79 (e). Việc làm: ROADMAP **FIX-NOW-1 → FIX-1.4b** (làm cùng FIX-NOW-1).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Vị trí | Sidebar: **Việc của tôi** → nhóm **Điều hành**: Bảng điều hành · **Phê duyệt** (số "chờ tôi duyệt") · Chỉ số theo ngày · Chỉ số theo tháng → các nhóm còn lại như D-79 (e). Không còn nhóm "Phê duyệt" riêng trên sidebar. |
| (b) | Người không xem được Bảng điều hành | Người có quyền duyệt / đã gửi yêu cầu nhưng không có quyền Bảng điều hành (vd OPS-SCM-HEAD, FIN-HR, QA) vẫn thấy nhóm **Điều hành** với mục **Phê duyệt** (và chỉ số nếu có quyền) – điều kiện hiện mục giữ như APR-1.1. |
| (c) | DB / quyền | Nhóm `#/group/approve` và các dòng `#/wf-inbox?type=…` **giữ nguyên** làm quyền duyệt (IsActive = 1, D-81 a), chỉ không lên sidebar; màn Phân quyền vẫn hiện khối "Quyền duyệt". Thứ tự nhóm Phê duyệt (`OrderShow` 20) không còn ý nghĩa hiển thị – Claude Code có thể đặt về cuối cho khỏi nhầm. |
| (d) | Đồng bộ | Menu dự phòng `catalog.js` (FIX-1.4), `Menu5Groups` / test so khớp, HDSD `00_CHUNG`, `12_QUAN_LY_DUYET`, ROADMAP MENU-5.4 ghi chú theo D-93. |

## D-94 – Biểu đồ: làm lại toàn bộ bằng Chart.js ngay sau FIX-NOW-1 + chuẩn chung (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** (chat tài liệu: "rà soát và sửa lại toàn bộ biểu đồ, chuyển về Chart.js"). Bổ sung D-86 (a): việc **UI-6.7 chưa làm** (`core/ui.js` vẫn vẽ SVG tay: `UI.bars`, `UI.lines`, `UI.donut`) → tách thành task riêng **CHART-1**, làm ngay sau FIX-NOW-1. Chuẩn hiển thị dưới đây áp cho mọi biểu đồ hiện có và về sau.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Phạm vi | Mọi biểu đồ trên các màn Delicare (`assets/delicare/js` – danh sách 21 chỗ gọi ở ROADMAP CHART-1.2). **Không** tính: thanh tiến độ trong bảng / thẻ (tiến độ ca, độ phủ nguyên liệu, mức tồn, tải trọng xe, chỉ số % của 3 màn 360) – giữ thanh HTML; sơ đồ quan hệ bảng (`explorer.js`); biểu tượng SVG. Trang mẫu của theme W3CRM trong `src/app` (ApexCharts) không phải màn Delicare – không vẽ lại; nếu người dùng mở được qua đường dẫn thì gỡ khỏi route. |
| (b) | Thư viện | Chart.js 4.4.4 có sẵn (`package.json`), nạp `chart.umd.js` qua `angular.json` scripts; không cài thêm gói, không CDN, không ApexCharts cho màn Delicare. |
| (c) | Chuẩn chung | Một hàm `UI.chart`; giữ chữ ký `UI.bars / UI.lines / UI.donut` (+ thêm loại kết hợp cột + đường, thanh ngang, vùng ngưỡng, đường mục tiêu, kiểu thu nhỏ không trục). Bảng màu cố định theo nghĩa (Đặt / Kế hoạch – xanh nhạt, Giao – xanh dương, Nhận / Thực tế – cam, vượt ngưỡng – đỏ, mục tiêu – nét đứt xám); chú giải chấm tròn góc phải; rê chuột hiện **mọi chuỗi của cùng ngày**; trục số rút gọn **tiếng Việt** ("15 N", "1,2 tr", "3 tỷ" – D-88); số trong chú thích có dấu chấm nghìn; ngày dạng dd/MM; chiều cao cố định theo khung (không nhảy bố cục); co giãn theo bề rộng (390 / 1440); không có dữ liệu → chữ "Chưa có dữ liệu" thay biểu đồ trống; hủy biểu đồ cũ khi vẽ lại / rời màn. |
| (d) | Dễ đọc / truy cập | Mỗi biểu đồ có tiêu đề + `aria-label`, nút nhỏ **"Xem bảng số"** mở bảng số liệu của biểu đồ (thay cho người không xem được màu); màu phân biệt cả độ sáng, không chỉ sắc độ. |

## D-95 – Tab "Lịch sử" mọi trang chi tiết hiển thị dạng dòng thời gian (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý đưa vào task cho claude code thực hiện. áp dụng cho toàn bộ tab lịch sử trong màn hình chi tiết"). Mô phỏng `docs/frontend-handoff/assets/history-timeline-mockup.html`. Task ROADMAP **UI-6.14**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Phạm vi | Mọi tab Lịch sử trong trang chi tiết (3 màn 360, 14 trang UI-6, trang làm sau) – một hàm chung, không làm riêng từng màn. |
| (b) | Hiển thị | Dòng thời gian dọc, chấm màu theo loại hoạt động, nhóm theo ngày, mỗi hoạt động là một câu tiếng Việt có mã chứng từ bấm được; thay đổi dạng thẻ "cũ (gạch) → mới", quá 3 thì gọn; ý kiến duyệt dạng trích dẫn; tải 20 / lần. |
| (c) | Tên trường | Luôn tiếng Việt, giá trị mã đổi ra chữ, bỏ trường kỹ thuật – không bao giờ hiện tên cột DB (D-88). |
| (d) | Lọc | Chip theo loại (Thông tin · Trạng thái & duyệt · Hợp đồng, đơn, phản ánh · Tài liệu) + người thực hiện (có "Hệ thống"). |
| (e) | Gộp | Hoạt động của chứng từ liên quan nằm chung dòng thời gian; "Liên quan" chuyển sang cột phải 1/3 có nút Mở. |
| (f) | Dữ liệu | API gộp `Common/GetTimeline` đọc nhật ký thay đổi + lịch sử duyệt sẵn có, kiểm quyền từng chứng từ; không thêm bảng / cột. |

## D-96 – Màn "Đơn đặt suất" đổi thành "Đơn hàng theo ngày": theo dõi 1 ngày + xử lý phát sinh (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("Đồng ý đưa vào task cho claude code thực hiện"). Mô phỏng `docs/frontend-handoff/assets/order-day-mockup.html`. Task ROADMAP **UI-6.15**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Dữ liệu | Đơn đặt suất (Order / OrderLine) **bắt buộc giữ** – là gốc của kế hoạch SX, nhu cầu NL, đóng gói, giao, đối soát, bảng kê. Luồng trạng thái BIZ-2.1 không đổi. Không thêm bảng / cột. |
| (b) | Vai trò màn | Nhập số hằng tuần ở **Đăng ký suất tuần**; màn `crm-order` đổi tên **"Đơn hàng theo ngày"** chỉ để theo dõi 1 ngày ăn và xử lý việc phát sinh. |
| (c) | Bố cục | Mẫu D-84 (g): ngày ◀ ▶ + Hôm nay / Ngày mai, 4 bước, 4 chỉ số, một bảng khách → điểm giao × Sáng / Trưa / Tối + tiến độ 5 chấm + cột "Cần chú ý" có nút xử lý tại dòng. **Bỏ bảng thẻ Kanban**. |
| (d) | Tạo đơn | Chỉ còn **"Thêm đơn phát sinh"** (sự kiện, đặt thêm, đơn bù) có lý do; giá và món tự lấy; sau giờ chốt tự gửi duyệt. |
| (e) | Chốt tay | "Chốt đơn theo ngày" chuyển vào nút phụ cho người có quyền; job 20:00 là chính. |

## D-97 – Ẩn mục menu "Điểm giao hàng", điểm giao quản lý trong trang Khách hàng (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý đưa vào task cho claude code thực hiện"). Task ROADMAP **UI-6.16**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Lý do | Thêm / sửa điểm giao đang làm được ở 2 nơi (danh sách Điểm giao hàng + trang Khách hàng) – cùng bảng dữ liệu, thừa lối vào. Điểm giao luôn thuộc 1 khách → nhập trong trang khách. |
| (b) | Menu | `#/crm-location` ẩn (IsActive = 0, giữ dòng làm quyền), như Người liên hệ (MENU-5). Link cũ chuyển hướng. |
| (c) | Giữ lại | Trang chi tiết điểm giao (UI-6 #14) mở từ khách, đơn, chuyến giao, đối soát, phản ánh. Điều phối tra điểm giao bằng ô tìm trong Chuyến giao hàng. |
| (d) | Không trùng | Điểm dừng (lượt ghé trong chuyến – đã ẩn), Đơn giao hàng, Khay hộp theo khách là chứng từ, chỉ tham chiếu điểm giao – không đổi. |
| (e) | Dữ liệu | Không thêm bảng / cột. |

## D-98 – Form Món ăn gọn, tạo món kèm công thức, nhập công thức trong trang chi tiết món; giữ màn Công thức chế biến (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("Đồng ý đề xuất cho màn món ăn, giữ nguyên màn công thức chế biến"). Mô phỏng `docs/frontend-handoff/assets/dish-recipe-mockup.html`. Task ROADMAP **UI-6.17**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Form Món ăn | 5 ô: Tên món · Nhóm món (chọn danh mục) · Định lượng 1 suất + ĐVT · Mô tả · Trạng thái; mã tự sinh. Ẩn "Phân loại" (gõ tự do, trùng Nhóm món) và "Khẩu phần chuẩn" (trùng Định lượng) – không xóa cột, máy chủ tự ghi. Giá thành chuẩn chỉ đọc (tự tính từ công thức). |
| (b) | Tạo món | Hộp thoại có mục Công thức: Chép từ món có sẵn (mặc định) / Nhập mới / Để sau; nút "Lưu và mở công thức" tạo V1 Nháp và mở tab Công thức. |
| (c) | Trang chi tiết món | Tab Công thức nhập / sửa / gửi duyệt / duyệt / tạo phiên bản mới ngay trên bảng, tự tính giá vốn; cùng API với màn Công thức chế biến. |
| (d) | Màn Công thức chế biến | **Giữ nguyên** (anh chốt) – không đổi thành danh sách nhắc việc. |
| (e) | Luật chung | Trường đã có danh mục / bộ giá trị → bắt buộc chọn, không gõ tự do; rà mọi form; danh mục mới chưa có bảng → GAP chờ anh duyệt. Ghi `CLAUDE.md` §4.5 điểm 10. |
| (f) | Dữ liệu | Không thêm bảng / cột; script dọn dữ liệu cũ idempotent. |

## D-99 – Mua hàng liền mạch: đề nghị duyệt xong tự lập + tự duyệt đơn mua, hệ thống gợi ý nhà cung cấp, form chứng từ đúng chuẩn (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý tạo task cho claude code thực hiện"). Mô phỏng `docs/frontend-handoff/assets/supplier-pick-mockup.html`. Task ROADMAP **UI-6.18**. **Thay một phần quy tắc T15 "mọi PO phải duyệt"** (BUSINESS_RULES §4).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Hai chứng từ | Giữ riêng Đề nghị mua (nhu cầu nội bộ, duyệt 2 cấp D-46) và Đơn mua (cam kết với 1 NCC, căn cứ nhận hàng / công nợ); nối bằng link, không chuyển tay. |
| (b) | Tự lập PO | Duyệt cấp cuối đề nghị → hệ thống tự lập đơn mua theo NCC gợi ý (mỗi NCC 1 PO); dòng không có NCC đủ điều kiện → tab "Chọn nhà cung cấp". |
| (c) | Tự duyệt PO | PO tự lập từ đề nghị đã duyệt được tự duyệt khi đủ cả 3: NCC ưu tiên · giá không cao hơn lúc duyệt đề nghị · tổng < 50 triệu. Thiếu → duyệt như hiện có (≥ 50 tr Giám đốc). PO lập tay / sửa sau khi lập vẫn phải duyệt. |
| (d) | Gợi ý NCC | Lọc đủ điều kiện (hoạt động, giá hiệu lực, giao kịp, không sự cố mở) → NCC ưu tiên, trừ khi tăng giá ≥ 10 % và có NCC rẻ hơn đạt chuẩn → không thì giá thấp nhất trong NCC đúng hẹn ≥ 90 % → hòa thì giao nhanh hơn; dưới mức tối thiểu thì làm tròn lên. |
| (e) | Chọn tay | Màn "Chọn nhà cung cấp": tối đa 3 thẻ / dòng, bấm thẻ để chọn, "Theo gợi ý cho tất cả", "Áp cho cả nhóm", sửa giá trên thẻ; tự gom theo NCC và báo trước đơn nào tự duyệt / phải duyệt. Gửi NCC hàng loạt. |
| (f) | Form chứng từ | Trạng thái không bao giờ là ô nhập; số / người lập / ngày lập tự sinh, chỉ đọc; form tạo mới chứng từ có dòng phải nhập được dòng – áp mọi chứng từ (`CLAUDE.md` §4.5 điểm 11). |
| (g) | Dữ liệu | Không thêm bảng / cột. Gom nhiều đề nghị vào 1 PO → GAP-PUR-11 chờ duyệt. |

## D-100 – Bảng giá nhà cung cấp: form đúng đơn vị, giữ lịch sử giá, màn so sánh NCC × nguyên liệu; ô ngày hiệu lực chỉ chọn ngày (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("thời gian hiệu lực chỉ cần chọn đến ngày không cần giờ phút giây" → duyệt mô phỏng `docs/frontend-handoff/assets/price-form-mockup.html` → "đồng ý đưa vào task cho claude code thực hiện"). Task ROADMAP **UI-6.19**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Đơn vị giá | "Giá tính theo" là ô chọn đơn vị bắt buộc (ghi `PurchaseUomId`); hiện giá quy về ĐVT kho; đơn vị chưa quy đổi → chặn lưu. |
| (b) | Lịch sử giá | Đổi giá = giá mới có ngày áp dụng; giá cũ tự kết thúc ngày hôm trước (không báo trùng); giá đã dùng không ghi đè. Lịch sử giá là căn cứ "tăng giá so lần trước". |
| (c) | Form | Đơn giá bắt buộc > 0; nhãn tiếng Việt (Đặt tối thiểu, Số ngày giao); ngày giao trong tuần chọn bằng nút; công tắc ưu tiên báo NCC bị thay; không có ô trạng thái (tự theo ngày); cột phải lịch sử giá + so với NCC khác. |
| (d) | Màn Bảng giá | Giữ mục menu riêng, đổi thành bảng so sánh nguyên liệu × NCC, chip lọc việc cần làm, đặt ưu tiên / gia hạn hàng loạt, nhập báo giá Excel theo NCC. |
| (e) | Ngày | Mọi ô hiệu lực / ngày áp dụng / ngày cần hàng trong toàn ứng dụng chỉ chọn ngày (dd/MM/yyyy, không giờ phút); chỉ trường là thời điểm thật (giờ chốt, giờ giao / nhận, giờ đo nhiệt độ, chấm công…) mới có giờ. Ghi `CLAUDE.md` §4.5 điểm 12. |
| (f) | Dữ liệu | Không thêm bảng / cột; script dọn dữ liệu cũ (đơn vị trống, giá chồng khoảng). |

## D-101 – Form Nguyên liệu đúng logic: đơn vị chọn + quy đổi tại chỗ, loại bảo quản 3 mã, bỏ ô trùng (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý tạo task cho claude code thực hiện"). Task ROADMAP **UI-6.20**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Đơn vị | ĐVT kho / mua / xuất đều chọn từ danh mục; khác ĐVT kho → ~~nhập quy đổi ngay trong form~~ **(sửa theo D-103)** chỉ chọn đơn vị quy đổi được về ĐVT kho, thiếu thì "+ Tạo đơn vị đóng gói" (vd "thùng 10 kg"). |
| (b) | Bảo quản | Loại bảo quản chọn 1 trong 3 (Khô / thường · Mát 0–5 °C · Đông lạnh ≤ −18 °C) – khớp kiểm nhiệt độ nhận hàng; hạn dùng 1 công tắc + số ngày bắt buộc; quản lý lô tự bật khi có hạn dùng; kiểm tra khi nhận tự bật với hàng mát / đông lạnh. |
| (c) | Bỏ trùng | Một cờ hạn dùng; chỉ dùng "hao hụt sơ chế %" (ẩn tỷ lệ thu hồi); ẩn ô Công ty – máy chủ tự ghi. |
| (d) | Tồn | Tồn tối thiểu / an toàn ở nguyên liệu là mức chung; kho có định mức riêng thì dùng định mức kho – form ghi rõ và liệt kê kho có định mức riêng. |
| (e) | Dữ liệu | Không thêm bảng / cột; script chuẩn hóa loại bảo quản, cờ hạn dùng, đơn vị trống; phần không nhận diện được chờ anh / QA xác nhận. |

## D-102 – Nhóm nguyên liệu / nhóm món ăn quản lý ngay trong màn Nguyên liệu / Món ăn, ẩn mục menu riêng (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý, tạo task cho claude code thực hiện"). Mô phỏng `docs/frontend-handoff/assets/ingredient-group-mockup.html`. Task ROADMAP **UI-6.21**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Có cần nhóm | Có – dùng để gom / lọc ở chọn NCC, bảng giá, VAT theo nhóm, tồn kho, báo cáo; nhóm món cho thực đơn / gợi ý món. |
| (b) | Menu | Ẩn `#/scm-ingredient-cat`, `#/menu-dish-cat` (IsActive = 0, giữ làm quyền), như Người liên hệ / Điểm giao. |
| (c) | Quản lý | Cột trái trong màn Nguyên liệu / Món ăn: đếm, lọc, sắp thứ tự, đổi tên tại chỗ, ngừng dùng (khóa khi còn bản ghi đang dùng), thêm nhóm; form có "+ Thêm nhóm". |
| (d) | Gợi ý | Chọn nhóm nguyên liệu → gợi ý loại bảo quản + đơn vị kho theo đa số nguyên liệu cùng nhóm (tính khi mở form, không lưu). |
| (e) | Cấp nhóm | Chỉ 1 cấp, ẩn nhóm cha. Không thêm bảng / cột. |

## D-103 – Quy đổi đơn vị: giữ, gộp vào màn Đơn vị tính; đơn vị đóng gói ghi rõ kích cỡ (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý tạo task cho claude code thực hiện"). Task ROADMAP **UI-6.22**; sửa câu tương ứng ở UI-6.19, UI-6.20, D-101 (a).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Có cần | Bắt buộc giữ – mọi tính toán nhu cầu / mua / nhận / giá vốn quy về một đơn vị. |
| (b) | Giới hạn | Bảng quy đổi không gắn nguyên liệu → quy đổi chung cho mọi nguyên liệu; không có "quy đổi riêng của nguyên liệu". |
| (c) | Cách làm | Đơn vị đóng gói ghi rõ kích cỡ ("thùng 10 kg", "bao 25 kg", "khay 30 quả") – mỗi đơn vị một quy đổi đúng cho mọi nguyên liệu; ô chọn đơn vị chỉ hiện đơn vị quy đổi được về đơn vị kho, có "+ Tạo đơn vị đóng gói" tại chỗ. |
| (d) | Menu | Ẩn "Quy đổi đơn vị", quy đổi khai trong form Đơn vị tính; bỏ ô hiệu lực của quy đổi trên giao diện; chặn sửa hệ số đơn vị đã dùng. |
| (e) | Dữ liệu cũ | Liệt kê đơn vị đóng gói chưa ghi kích cỡ kèm nơi đang dùng (`UOM_REVIEW.md`) để anh / Mua hàng xác nhận rồi mới tách. |
| (f) | Chờ duyệt | Quy đổi theo từng nguyên liệu (quả trứng ≈ 60 g) cần thêm cột → GAP-UOM-01 PROPOSED. |

## D-104 – Kế hoạch sản xuất: màn "7 ngày tới", một kế hoạch / ngày, bỏ nút Tạo mới chung và ô Đơn vị (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý tạo task cho claude code thực hiện"). Task ROADMAP **UI-6.23**; mô phỏng `docs/frontend-handoff/assets/production-plan-days-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Một kế hoạch / ngày | Khóa kế hoạch = ngày sản xuất, đơn vị để trống – đúng như luồng tự lập sau chốt. `Generate` bỏ qua đơn vị gửi lên (chọn đơn vị từng sinh kế hoạch thứ 2 đủ món cả ngày → lệnh SX + giữ chỗ gấp đôi). |
| (b) | Bỏ cách tạo sai | Bỏ nút "Tạo mới" chung (máy chủ luôn chặn), bỏ hộp "Lập từ đơn hàng" + ô Đơn vị, bỏ dòng GAP-C-04 trên giao diện. |
| (c) | Màn chính | Tab "7 ngày tới" theo mẫu D-84 g: dải 4 bước có nút tại bước, 4 thẻ chỉ số, bảng ngày × (Đơn hàng · Kế hoạch theo ca · Món / lệnh), mỗi ngày đúng 1 nút việc cần làm; ô không sửa trực tiếp (sửa tay làm hệ thống không tự ra lệnh). |
| (d) | Lập / Tính lại | Máy chủ tự quyết: ngày đã chốt đủ → chạy luồng tự động (tự duyệt + ra lệnh khi đủ điều kiện, không thì giữ Nháp + lý do); ngày còn đơn chưa chốt → chỉ lập Nháp. |
| (e) | Ngày bị giữ | Hiện lý do + nguyên liệu thiếu + đơn mua đang về; người có quyền Duyệt được "Vẫn duyệt" (phần thiếu giữ chỗ bổ sung khi hàng về). |
| (f) | Dữ liệu cũ | Script idempotent xóa mềm kế hoạch trùng ở Nháp chưa có lệnh; bản đã có lệnh chỉ liệt kê để anh quyết. |
| (g) | Dữ liệu | Không thêm bảng / cột – API mới chỉ đọc / tổng hợp (`GetDays`, `GetShortage`) + `Recalculate` dùng lại `Generate` / `AutoPlanAfterLockAsync`. |

## D-105 – Sản xuất một mạch: lệnh chỉ sinh từ kế hoạch, "Bảng sản xuất ngày" Món × Ca, tự đóng lệnh, menu Sản xuất còn 4 mục (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý và tạo task cho claude code thực hiện"). Task ROADMAP **UI-6.24** (làm sau UI-6.23 / D-104).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Tạo lệnh tay | **Không cho.** Lệnh SX + mẻ chỉ sinh khi ra lệnh kế hoạch (giữ chỗ nguyên liệu, công thức khóa, truy xuất đơn → mẻ). Ngoại lệ đã có: đơn chốt muộn → hệ thống tự bổ sung; nấu thêm → mẻ bổ sung trong lệnh có sẵn (bắt buộc lý do). |
| (b) | Giao diện lệnh | Bỏ nút "Tạo mới" và form "Sửa" chung của lệnh; trong trang lệnh chỉ sửa tại chỗ Người phụ trách + Ghi chú. |
| (c) | Màn làm việc | Trang chi tiết kế hoạch thành "Bảng sản xuất ngày": ma trận Món × Ca, mỗi ô một số + tiến độ mẻ, màu theo trạng thái; bấm ô mở chi tiết lệnh (mẻ, giữ chỗ, phiếu xuất, chênh lệch). Bếp vẫn dùng bảng Mẻ nấu ca × dây chuyền. |
| (d) | Đóng lệnh | Hệ thống **tự đóng** ngay khi lệnh Hoàn thành + job cuối ngày quét lệnh sót (cờ bật / tắt, giờ cấu hình); chênh lệch vượt ngưỡng báo bot gộp theo ngày. Nút đóng tay giữ khi tắt tự động. |
| (e) | Menu | Sản xuất còn 4 mục: Kế hoạch sản xuất · Mẻ nấu · Hao hụt · Dây chuyền & trạm bếp. Ẩn Lệnh sản xuất, Sản lượng (giữ quyền + link cũ); gộp Dây chuyền + Trạm bếp một màn 2 tab. |
| (f) | Thông báo | Thông báo chặn đổi sang tiếng Việt nghiệp vụ, chỉ đường bấm ("Vào Kế hoạch sản xuất → chọn ngày → Ra lệnh"); sửa câu sai "tạo bằng MaterialRequirement/Calculate". |
| (g) | Dữ liệu | Không thêm bảng / cột; cờ / giờ tự đóng nằm trong cấu hình ứng dụng. |

## D-106 – Mẻ nấu: 1 chạm mỗi mẻ, chế độ Dây chuyền / Bếp trưởng, lưu mẫu theo món × ca, sản lượng & hao hụt nhập tại mẻ (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý theo đề xuất, tạo task cho claude code thực hiện"). Task ROADMAP **UI-6.25** (làm sau UI-6.24); mô phỏng `docs/frontend-handoff/assets/production-batch-v2-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Thao tác | Hộp **"Xong mẻ"** gộp nhiệt độ lõi + lưu mẫu + sản lượng (mặc định = kế hoạch) + hao hụt + kết thúc trong một giao dịch → tự Đạt (BIZ-2.7); nút "Xong & bắt đầu mẻ tiếp" cùng dây chuyền. 6 thao tác → 1 chạm + gõ nhiệt độ. |
| (b) | Màn | Một ngày + thẻ ca; 2 chế độ nhớ theo máy: **Dây chuyền** (đang nấu / tiếp theo / đã xong, nút to) và **Bếp trưởng** (cần làm ngay, theo giờ, sản lượng & hao hụt ca). Bỏ lưới mọi ca × dây chuyền và hàng nút ngày. |
| (c) | Lưu mẫu | **Theo món × ca** (lệnh SX) thay vì từng mẻ – áp cho tự Đạt và chặn xuất bến; không tích sẵn (hồ sơ ATTP). |
| (d) | QC | QA chỉ xử lý mẻ không tự Đạt, kèm lý do máy chủ trả; nút bổ sung tại chỗ. |
| (e) | Sản lượng | Không có màn riêng – nhập trong "Xong mẻ", xem ở tab Sản lượng & hao hụt ca. |
| (f) | Hao hụt | Nhập tại mẻ; màn Hao hụt giữ làm báo cáo nhiều ngày + nhập hao hụt không gắn mẻ (Khách trả lại). Tự ghi "Nấu dư" khi lệnh tự đóng nếu số đóng gói tin cậy (kiểm trước). |
| (g) | Dữ liệu | Không thêm bảng / cột; ngưỡng trễ trong cấu hình ứng dụng. |

## D-107 – Dây chuyền bếp gắn theo nhóm món (thêm cột `DishCategorie.ProductionLineId`); ra lệnh chia mẻ đúng dây chuyền; Trạm bếp thành "Bàn nấu" phụ (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý theo phương án bạn đề xuất"). Task ROADMAP **UI-6.26** (làm trước UI-6.25). **GAP-PRD-10 APPROVED:** thêm 1 cột `DishCategorie.ProductionLineId` (không FK vật lý).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Lỗi gốc | Ra lệnh chỉ nhận 1 dây chuyền tùy chọn cho cả lần ra lệnh, giao diện / luồng tự động không gửi → mọi món 1 mẻ, thời lượng mặc định, bảng mẻ "Chưa gán dây chuyền". |
| (b) | Dây chuyền | **Cần** – cơ sở chia mẻ theo công suất + xếp lịch + điều độ bếp + QR bot. Gắn theo **nhóm món** (món theo nhóm, nhóm con kế thừa nhóm cha); ra lệnh chọn dây chuyền theo từng món. |
| (c) | Phương án dữ liệu | Thêm cột ở nhóm món (có màn sửa, người dùng tự gán) – không dùng ánh xạ trong cấu hình ứng dụng. |
| (d) | Món chưa gán | Giữ cách cũ (1 mẻ) + cảnh báo; màn dây chuyền nhắc + "Gán nhanh" hàng loạt. |
| (e) | Lịch giữa các món | Giữ luật song song GAP-PRD-07; không đổi đợt này. |
| (f) | Trạm bếp | Không là danh mục quản lý riêng: tab "Bàn nấu" trong màn Dây chuyền (in QR, ghi kèm checklist); không hỏi trạm khi bắt đầu / xong mẻ; bỏ tọa độ / bán kính (không dùng). |

## D-108 – "Giá vốn & lãi gộp": gộp 3 màn Giá thành thành 1 báo cáo trong nhóm Điều hành; chi phí nguyên liệu hiện ngay trong Thực đơn tuần (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý theo đề xuất thiết kế và menu Giá vốn & lãi gộp này sẽ nằm trong điều hành"). Task ROADMAP **UI-6.27** (làm sau UI-6.24); mô phỏng `docs/frontend-handoff/assets/cost-margin-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Có cần | Số liệu giá thành **cần** (giá bán cố định theo hợp đồng → lãi lỗ nằm ở giá vốn); **3 màn riêng không cần**. |
| (b) | Menu | Bỏ nhóm "Giá thành"; **"Giá vốn & lãi gộp" trong nhóm Điều hành** (thứ tự theo D-109: sau Chỉ số kinh doanh, trước Phê duyệt) (dùng lại mã `cost-meal`); ẩn Giá thành chuẩn, Giá thành thực tế (giữ quyền + link cũ). |
| (c) | Màn | Kỳ tháng; 4 chỉ số (NL / suất, tỷ lệ NL / doanh thu ngưỡng 55 %, lãi sau NL, chi phí lỗi); tab Theo khách hàng / hợp đồng (đi xuống ngày → đơn, gợi ý phụ lục giá D-83) · Theo món (chuẩn vs thực tế, nguyên nhân) · Xu hướng (Chart.js). |
| (d) | Giá thành chuẩn | Chỉ tự tính (khóa công thức, đổi giá NCC); chặn thêm / sửa tay; mỗi món 1 bản đang hiệu lực. Xem ở Món ăn và **dòng "Chi phí NL / suất" trong Thực đơn tuần** (màu theo ngưỡng, bấm ngày đỏ → gợi ý món rẻ hơn cùng nhóm). |
| (e) | Giá thành thực tế | Xem trong Bảng sản xuất ngày (UI-6.24) và tab Theo món; giá vốn suất tự tính lại khi lệnh tự đóng. |
| (f) | Nhân công / chi phí chung | Đang = 0 → gọi đúng tên **"Lãi sau nguyên liệu"** cho đến khi có định mức; nhập định mức theo tháng trên giao diện = GAP-COST-01 PROPOSED. |
| (g) | Dữ liệu | Không thêm bảng / cột. |

## D-109 – "Chỉ số kinh doanh" (gộp chỉ số ngày + tháng, công tắc Theo ngày | Theo tháng); nhóm Điều hành sắp lại, Phê duyệt xuống cuối (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("gộp 2 màn hình chỉ số theo ngày và chỉ số theo tháng thành 1 màn hình là chỉ số kinh doanh…", "cho phê duyệt xuống cuối cùng sau giá vốn và lãi gộp", "tạo task"). Task ROADMAP **UI-6.28**. **Thay thứ tự của D-93** (Phê duyệt không còn ngay dưới Bảng điều hành).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Gộp màn | "Chỉ số theo ngày" + "Chỉ số theo tháng" → **"Chỉ số kinh doanh"** (mã `kpi-daily`), công tắc Theo ngày (30 ngày) / Theo tháng (12 tháng), nhớ theo máy; giữ chip mảng, thẻ chỉ tiêu, biểu đồ, nút làm mới (đúng job theo chế độ). |
| (b) | Menu Điều hành | **Bảng điều hành · Chỉ số kinh doanh · Giá vốn & lãi gộp · Phê duyệt**. |
| (c) | Quyền / link cũ | Ẩn `kpi-monthly` (giữ quyền); nhóm có quyền tháng được cấp quyền mục gộp; `#/kpi-monthly` mở chế độ tháng. |
| (d) | Dữ liệu | Không sửa máy chủ, không thêm bảng / cột. |

## D-110 – Kho gọn 5 mục; "Nhận hàng & kiểm tra" một form tại cửa kho; "Sổ kiểm tra hàng nhập" chỉ xem (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý tạo task cho claude code thực hiện các nội dung đã thống nhất"). Task ROADMAP **UI-6.29**; mô phỏng `docs/frontend-handoff/assets/qc-incoming-book-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Menu Kho | 12 → 5 mục: **Nhận hàng · Xuất kho sản xuất · Tồn kho · Kiểm kê · Kho & vị trí**. Khu bảo quản / Vị trí kệ → tab trong Kho & vị trí; Lô & hạn dùng / Sổ kho / Định mức tồn kho → tab / ô trong Tồn kho; Giữ chỗ → Xuất kho sản xuất; Chênh lệch tiêu hao → Bảng sản xuất ngày + Giá vốn & lãi gộp (không lên menu). Giữ quyền + link cũ. |
| (b) | Nhận hàng | Bắt đầu từ màn Kho ("Đơn mua hẹn giao hôm nay"); bỏ "Tạo mới" chung; bỏ tự chuyển sang màn QA. |
| (c) | Kiểm tra hàng nhập | **Một form "Nhận hàng & kiểm tra"** tại cửa kho: cảm quan / bao bì mặc định Đạt, kết quả gợi ý tự điền; QA "Kết luận & nhập kho" một lần; không có QA → "Gửi QA" vào Phê duyệt, QA chỉ xác nhận / sửa dòng có vấn đề, không nhập lại. |
| (d) | Lỗi | Mọi dòng tự đạt → **tự ghi sổ ngay** (trước đây chỉ Đạt, không vào tồn). |
| (e) | Sổ | Mục Chất lượng đổi thành **"Sổ kiểm tra hàng nhập"**: chỉ xem, mỗi dòng một nguyên liệu, gom theo ngày, tìm / lọc, chi tiết + lô đã đi đâu, tab Theo nhà cung cấp, in sổ kiểm thực bước 1. **Không sửa / xóa** (máy chủ chặn cả sửa ghi chú); sai sau nhập kho → tạm giữ lô / sự cố NCC / điều chỉnh tồn. |
| (f) | Dữ liệu | Không thêm bảng / cột. |

## D-111 – Kiểm tra ATTP theo ca / mẻ: ma trận "Hôm nay", "Đạt tất cả", lỗi trọng yếu phải chọn mẻ để giữ; Sổ kiểm thực bước 2 chỉ xem (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý tạo task cho claude code thực hiện"). Task ROADMAP **UI-6.30**; không có mô phỏng riêng (theo mẫu D-84 g + bố cục Sổ kiểm tra hàng nhập D-110).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Ý nghĩa | Kiểm thực bước 2 – hồ sơ ATTP bắt buộc; giữ nguyên luật máy chủ (ghi thêm, không sửa / xóa, hạn theo giờ xuất bếp, trọng yếu giữ mẻ). |
| (b) | Lỗi | Giao diện không gửi mẻ → trọng yếu Không đạt không giữ mẻ nào (báo sai); trạm bếp gán cứng; hiện cả bộ công đoạn / lưu mẫu không ghi được. Sửa hết. |
| (c) | Hôm nay | Ngày ◀ ▶; **ma trận Bộ kiểm tra × Ca** (x/y, giờ hạn, màu: chưa đến hạn / đến hạn / quá hạn / đạt hết / lỗi trọng yếu); form mặc định Đạt + **"Đạt tất cả"**, chỉ sửa ngoại lệ. |
| (d) | Trọng yếu | Không đạt → **bắt buộc chọn mẻ bị ảnh hưởng** (gợi ý mẻ đang nấu / chờ QC của ca) hoặc ghi lý do "không ảnh hưởng mẻ nào"; máy chủ giữ đúng các mẻ đã chọn. |
| (e) | Sổ | Tab **Sổ kiểm tra** chỉ xem: tra cứu theo ngày / bộ / ca / kết quả, in sổ kiểm thực bước 2; tab **Tỷ lệ đạt** (Chart.js + tiêu chí lỗi nhiều nhất). |
| (f) | Nhắc việc | Lượt quá hạn → tin bot gộp theo ca cho tổ trưởng + QA (nếu chưa có). |
| (g) | Dữ liệu | Không thêm bảng / cột. |

## D-112 – Nhật ký nhiệt độ: bảng "Hôm nay" theo khu, "Ghi một lượt", đo tay mỗi ca, báo cảm biến mất tín hiệu, Sổ nhiệt độ chỉ xem, một biểu đồ (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý tạo task cho claude code thực hiện"). Task ROADMAP **UI-6.31**; mô phỏng `docs/frontend-handoff/assets/temperature-log-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Ý nghĩa | Sổ nhiệt độ bảo quản – hồ sơ ATTP; giữ luật máy chủ (ngưỡng theo khu, chỉ ghi thêm, lõi / giao / nhận ghi ở nghiệp vụ riêng). |
| (b) | Hôm nay | Mỗi khu một thẻ (nhiệt độ mới nhất, ngưỡng, nguồn, đường 24 giờ, trạng thái); khối "Cần xử lý ngay"; 4 chỉ số. |
| (c) | Ghi tay | **"Ghi một lượt"**: mọi khu ghi tay trong một bảng, lưu một lần; ngoài ngưỡng bắt buộc khắc phục; khắc phục = ghi lần đo mới. |
| (d) | Lịch đo | Khu không có cảm biến **đo ít nhất 1 lần mỗi ca**, hạn 60′ đầu ca (cấu hình); cảm biến im quá 30′ (cấu hình) → "mất tín hiệu", chuyển đo tay; cả hai có tin bot. |
| (e) | Cảnh báo | Ghi tay ngoài ngưỡng cũng gửi tin bot như cảm biến. |
| (f) | Sổ / biểu đồ | Tab **Sổ nhiệt độ** chỉ xem (lọc, mặc định ẩn lõi / giao / nhận, in sổ); tab **Biểu đồ** chỉ một biểu đồ Chart.js (bỏ biểu đồ trùng). |
| (g) | Dữ liệu | Không thêm bảng / cột. |

## D-113 – Vệ sinh khay hộp: bảng 3 cột, "Đạt tất cả & kết luận", khay sạch cho ngày mai, Sổ vệ sinh chỉ xem; ẩn "Kiểm tra vệ sinh" và "Kiểm tra khay hộp thu hồi" (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý, tạo task cho claude code thực hiện"). Task ROADMAP **UI-6.32**; mô phỏng `docs/frontend-handoff/assets/cleaning-board-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Nghiệp vụ | Cần (khay quay vòng + ATTP); giữ luật máy chủ: kiểm tra tự lập mẻ, 6 bước lần lượt, khử khuẩn phải ghi hóa chất, chỉ ghi thêm. |
| (b) | Màn | Một màn "Vệ sinh khay hộp": thanh **khay sạch cho ngày mai** (sẵn sàng / cần / thiếu), 4 chỉ số, bảng 3 cột **Chờ kiểm tra → Đang vệ sinh → Hoàn tất hôm nay**. |
| (c) | Thao tác | Kiểm tra một form (kết quả một chạm, người kiểm = người đăng nhập, lập mẻ tự động); ghi bước mặc định Đạt, hóa chất điền sẵn, **"Đạt tất cả & kết luận"** một chạm (máy chủ một giao dịch); Không đạt → "Vệ sinh lại". |
| (d) | Sổ | Tab **Sổ vệ sinh** chỉ xem, in sổ – thay mục "Kiểm tra vệ sinh". |
| (e) | Menu | Ẩn "Kiểm tra vệ sinh" và "Kiểm tra khay hộp thu hồi" (giữ quyền + link cũ). Thu hồi khay hộp / Khay hộp theo khách rà ở nhóm Đóng gói & Giao hàng. |
| (f) | Dữ liệu | Không thêm bảng / cột. |

## D-114 – Sự cố nhà cung cấp: form gọn, hướng xử lý chuẩn, không xóa; Bộ kiểm tra ATTP thành tab cấu hình, bảo vệ bộ hệ thống, tạo phiên bản mới (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("tạo task"). Task ROADMAP **UI-6.33**; không có mô phỏng riêng.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Sự cố NCC – ý nghĩa | Cần: theo dõi lỗi NCC tới đóng, tự sinh khi nhập hàng không đạt, lập tay cho lỗi khác; dùng đánh giá / chọn NCC. |
| (b) | Sự cố NCC – màn | Chip trạng thái có số đếm, quá hạn lên đầu, mô tả ngắn trên dòng, nút bước tiếp trên dòng, lọc NCC / loại / mức độ. |
| (c) | Sự cố NCC – form | Thay form chung: NCC, Loại (danh mục), Mức độ (3 nút), Mô tả, chứng từ lọc theo NCC; không ô trạng thái / cách xử lý / ngày đóng / hạn (máy chủ tự điền). |
| (d) | Sự cố NCC – xử lý | "Đã xử lý" bắt buộc chọn **Hướng xử lý** (Đổi hàng · Trả hàng · Trừ tiền thanh toán · Cảnh cáo NCC · Khác) + ghi chú, lưu dạng chuẩn trong cách xử lý để thống kê. **Không xóa**; không sửa khi đã xử lý. |
| (e) | Bộ kiểm tra – vị trí | Ẩn mục menu; thành **tab "Bộ kiểm tra"** trong màn Kiểm tra theo ca / mẻ (quyền như cũ). |
| (f) | Bộ kiểm tra – luật | **Bộ hệ thống** (mã gắn cấu hình) không đổi mã / xóa / ngừng; khu vực, tần suất chọn từ danh mục; mã, phiên bản tự sinh; **"Tạo phiên bản mới"** chép tiêu chí, đặt ngày áp dụng; bộ tự tạo hạn = hết ca. |
| (g) | Dữ liệu | Không thêm bảng / cột; danh mục mới đặt trong cấu hình ứng dụng. |

## D-115 – Chia suất & đóng gói + Điều phối giao hàng một mạch: chỉ giao khi đủ toàn bộ thực đơn (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý tạo task"). Task ROADMAP **UI-6.34**; mô phỏng `docs/frontend-handoff/assets/packing-dispatch-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Luật gốc | Thực đơn nhiều món, món nhiều mẻ; **chỉ giao khi điểm giao đủ toàn bộ thực đơn**, không giao theo món hay theo mẻ xong trước. |
| (b) | Món mở chia | Chỉ khi **mọi mẻ của món trong ca đã Đạt**; bỏ "chia một phần"; mẻ nấu thêm → món quay lại chờ đủ mẻ. |
| (c) | Màn Chia suất & đóng gói | Ma trận điểm giao (nhóm theo chuyến) × món; "Xong món này", "Xong điểm giao"; chỉ gõ khi hỏng / thiếu; món ngoài lựa chọn = "không áp dụng". Lệnh đóng gói vẫn tự sinh theo mẻ làm dữ liệu nền; không tạo tay. |
| (d) | Màn Điều phối giao hàng | Cột chuyến + "Chưa gán chuyến"; chuyển xe bằng ô chọn; "Xếp lên xe" chỉ khi mọi điểm đủ thực đơn, rồi "Xuất bến". Chuyến tự lập sau chốt đơn 20:00 (cờ cấu hình). |
| (e) | Luật máy chủ | `Load` chặn khi thiếu (đóng GAP-C-03); xếp có điều kiện chỉ người có quyền + lý do; bot "Chuyến đủ hàng" + cảnh báo sát giờ xuất bến. |
| (f) | Menu | 5 → 2 mục thao tác: Chia suất & đóng gói · Điều phối giao hàng; ẩn Kết quả đóng gói, Đơn giao hàng, Xếp hàng lên xe (giữ quyền, link cũ chuyển đúng màn). |
| (g) | Dữ liệu | Không thêm bảng / cột; liên kết lệnh đóng gói ↔ đơn giao qua OrderId. |

## D-116 – Theo dõi giao hàng một màn (điều phối theo chuyến + chế độ tài xế) và Khay hộp theo khách gộp thu hồi; menu 6 → 2 (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý"). Task ROADMAP **UI-6.35**; không có mô phỏng riêng.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Hành trình | Xuất bến → đến điểm → bàn giao **và thu khay kỳ trước tại cùng điểm** → điểm kế → chuyến tự hoàn tất → khay vào "Chờ kiểm tra" của Vệ sinh khay hộp. |
| (b) | Theo dõi giao hàng – điều phối | Mỗi dòng một chuyến, dải điểm giao có trạng thái + trễ khung giờ; chi tiết chuyến toàn màn; tab Sổ giao nhận (thay Xác nhận đã giao) và khung Bản đồ (thay Vị trí xe). |
| (c) | Chế độ tài xế | Điện thoại, chỉ chuyến của mình; "Đã đến" gửi vị trí thật điện thoại; "Bàn giao" một form gồm số nhận, người nhận, nhiệt độ, ảnh / chữ ký và **thu khay** (điền sẵn số còn ở điểm). |
| (d) | Khay hộp theo khách | Số dư + quá hạn thu; tab Phiếu thu hồi (thay Thu hồi khay hộp, bỏ nút Kiểm tra) + tab Sổ; ghi tay chỉ Thất thoát / Điều chỉnh có lý do. |
| (e) | Luật máy chủ | Bàn giao + thu khay một giao dịch; giao thất bại → "Cần giao lại" ở Điều phối + bot; chặn ghi tay khay giao / thu; bot sắp trễ / trễ và khay quá hạn thu. |
| (f) | Menu | Còn Theo dõi giao hàng · Khay hộp theo khách; ẩn Vị trí xe, Xác nhận đã giao, Thu hồi khay hộp (Kiểm tra khay hộp thu hồi đã ẩn theo D-113). |
| (g) | Dữ liệu | Không thêm bảng / cột; cấu hình mới trong appsettings. |

## D-117 – Nhân viên: danh sách theo nghiệp vụ nhân sự, form "Thêm nhân viên" riêng, việc cần làm cho người mới, cho nghỉ việc đúng quy trình (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("tạo task"). Task ROADMAP **UI-6.36**; mô phỏng `docs/frontend-handoff/assets/employee-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Danh sách | 4 chỉ số bấm để lọc (Đang làm việc · Vào làm tháng này · Chưa có tài khoản · Chưa liên kết bot); lọc trạng thái (mặc định Đang làm việc), đơn vị dạng cây, chức vụ, tìm; cột có Ngày vào làm, Tài khoản, Bot; bỏ Công ty, Ngày sinh. |
| (b) | Thao tác | Chọn nhiều → Đề nghị cấp tài khoản / Tạo mã liên kết bot / Xuất Excel; nút Nhập từ Excel trên màn; tab Đối chiếu tài khoản chỉ hiện khi còn người chưa gắn. |
| (c) | Form Thêm nhân viên | 3 nhóm: Thông tin cá nhân (SĐT báo trùng ngay, giới tính ô chọn) · Công việc (đơn vị cây có tìm, chức vụ, ngày vào làm mặc định hôm nay) · Tài khoản & bot (hiện nhóm quyền gợi ý, tạo mã bot). Bỏ ô Mã, Trạng thái, Công ty. Lưu xong mở hồ sơ. |
| (d) | Người mới | Hồ sơ có dải "Việc cần làm cho người mới": tài khoản, bot, phân ca, giấy khám sức khỏe – tự tích khi xong. |
| (e) | Nghỉ việc | Hộp ngày nghỉ + lý do, báo trước hệ quả; máy chủ khóa tài khoản (đúng ngày nghỉ), hủy ca sau ngày nghỉ, chuyển yêu cầu duyệt; đổi trạng thái chỉ qua nút Cho nghỉ việc / Tạm nghỉ / Quay lại làm, không qua form Sửa. |
| (f) | Luật máy chủ | Bắt buộc họ tên; SĐT không trùng giữa người đang làm; công ty lấy theo đơn vị; trạng thái khi tạo luôn Đang làm việc. |
| (g) | Dữ liệu | Không thêm bảng / cột; ngày + lý do nghỉ ghi lịch sử thay đổi (cần cột riêng → GAP chờ anh duyệt). |

## D-118 – Phân ca: tuần Thứ 2 – CN, tô ca một chạm, sao chép tuần trước, thiếu người theo tổ × ca, trạng thái tuần và gửi thay đổi sau khi chốt (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý tạo task"). Task ROADMAP **UI-6.37**; không có mô phỏng riêng.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Tuần | Lưới theo tuần Thứ 2 – CN, mặc định tuần hiện tại; ngày đã qua khóa. |
| (b) | Thao tác | "Tô ca": chọn ca rồi bấm / kéo qua ô (1 chạm / ô, lưu theo lô); "Sao chép tuần trước" chỉ vào ô trống; phân hàng loạt chọn người theo tổ / chức vụ một chạm. |
| (c) | Thiếu người | Dòng tổng mỗi tổ theo ngày × ca "đã phân / cần", thiếu tô đỏ; mức cần đặt trong cấu hình theo tổ × ca (không thêm cột). |
| (d) | Theo người | Cột số ca / giờ công tuần, cảnh báo làm quá nhiều hoặc không có ngày nghỉ. |
| (e) | Trạng thái | Ô phân biệt nháp / đã chốt / đã vào ca / vắng / phép / đổi ca / đổi sau chốt; nhãn trạng thái tuần; "Chốt & gửi lịch", sau chốt sửa thì "Gửi N thay đổi" – bot báo đổi / hủy ca cho từng người. |
| (f) | Tự động | Thứ 6 15:00 nhắc trưởng đơn vị + nhân sự nếu tuần sau còn ca nháp / thiếu người. |
| (g) | Dữ liệu | Không thêm bảng / cột; giữ nguyên các luật chặn hiện có. |

## D-119 – Chấm công: tab Hôm nay, Bảng công tháng dạng ma trận + xuất Excel, Bổ sung giờ thực tế, xác nhận ngoài bán kính, tự chuyển Vắng (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý. tạo task"). Task ROADMAP **UI-6.38**; mô phỏng `docs/frontend-handoff/assets/attendance-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Bố cục | 3 tab: Hôm nay (mặc định) · Bảng công · Sổ chấm công (chỉ xem); bỏ khối "Ca hôm nay của tôi" (đã có ở Việc của tôi). |
| (b) | Hôm nay | Theo ca: Chưa vào ca (quá giờ) · Đã vào ca · Nghỉ phép · Cần xử lý; chấm hộ có giờ thực tế, báo vắng; bot báo trưởng đơn vị khi quá 15 phút còn người chưa vào ca. |
| (c) | Bảng công | Theo tháng, người × ngày nhóm theo tổ, ký hiệu ✓ M V P T !, cột tổng công / giờ / muộn / vắng / phép; dải "Cần xử lý trước khi xuất lương"; xuất Excel. |
| (d) | Bổ sung giờ | Quên ra / vào ca: nhập giờ thực tế + lý do, trong khung ca và ≤ 3 ngày; ghi thêm vào sổ, tính lại giờ công. |
| (e) | Ngoài bán kính | Có nút "Xác nhận hợp lệ" kèm lý do. |
| (f) | Vắng | Tự chuyển Vắng 23:30 hằng ngày, bỏ nút "Chốt vắng". |
| (g) | Dữ liệu | Không thêm bảng / cột; giữ nguyên luật chấm công hiện có. |

## D-120 – "Nghỉ & đổi ca": gộp Đơn xin nghỉ + Đơn đổi ca thành một mục, duyệt kèm ảnh hưởng, lịch nghỉ, tạo đơn 3 loại, người nhận đồng ý qua bot (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý. tạo task"). Task ROADMAP **UI-6.39**; mô phỏng `docs/frontend-handoff/assets/leave-swap-mockup.html`. **Thay D-55 (i)** (người nhận đồng ý ngoài hệ thống).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Menu | Nhân sự: một mục "Nghỉ & đổi ca" (ẩn Đơn đổi ca); Phê duyệt: một mục "Nghỉ & đổi ca" (quyền duyệt từng loại giữ nguyên); Chấm công và Phân ca vẫn là mục riêng. Nhân sự còn: Nhân viên · Phân ca · Chấm công · Nghỉ & đổi ca · Ca làm việc · Chức vụ. |
| (b) | Danh sách | Đơn nghỉ + đổi ca + nhường ca chung một danh sách, cột Ảnh hưởng, duyệt / hủy ngay trên dòng; 4 chỉ số gồm "Ca trống do nghỉ". |
| (c) | Duyệt | Hộp duyệt hiện phép năm còn lại, người cùng tổ nghỉ trùng, ca sẽ bỏ + tổ còn bao nhiêu người, người có thể thay; duyệt xong mở Phân ca. |
| (d) | Lịch nghỉ | Lịch 2 tuần ai nghỉ / đổi ca ngày nào; ngày tổ sẽ thiếu người tô đỏ. |
| (e) | Tạo đơn | Một nút, 3 loại: Xin nghỉ (hiện ảnh hưởng ngay) · Đổi ca (chọn thẻ ca mình → thẻ ca đồng nghiệp đã lọc) · Nhường ca. |
| (f) | Đồng ý | Đổi / nhường ca: người nhận đồng ý qua bot (hoặc web) trước, rồi mới tới người duyệt; quá 24 giờ tự hủy. |
| (g) | Dữ liệu | Không thêm bảng / cột; phép năm còn lại tính từ cấu hình 12 ngày / năm (phép riêng theo người → GAP chờ anh duyệt). |

## D-121 – Nhóm menu "Danh mục hệ thống": gom 11 danh mục + trang tổng có cảnh báo thiếu dữ liệu (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý"). Task ROADMAP **UI-6.40**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Nhóm mới | "Danh mục hệ thống", đặt ngay trên "Quản trị hệ thống". |
| (b) | 10 mục (sửa theo D-122) | Công ty & đơn vị (gộp Công ty + Sơ đồ tổ chức) · Chức vụ · Ca làm việc · Đơn vị tính · Kho & vị trí · Dây chuyền & bàn nấu · Xe giao hàng · Danh mục dùng chung · Địa giới hành chính · Danh mục chỉ số. |
| (c) | Không chuyển | Nguyên liệu, Món ăn, Khách hàng, Nhà cung cấp ở lại nhóm nghiệp vụ; các danh mục đã ẩn trong màn cha giữ nguyên; cấu hình kỹ thuật / bảo mật ở Quản trị. |
| (d) | Quyền | Chỉ đổi nhóm menu; giữ mã màn, link cũ và quyền từng mục như hiện tại. |
| (e) | Trang tổng | Mỗi danh mục một thẻ: số bản ghi, sửa gần nhất, cảnh báo thiếu dữ liệu bấm mở đúng màn. |
| (f) | Về sau | Danh mục mới / chuyển chỗ trong các task sau đặt vào nhóm này. |
| (g) | Dữ liệu | Không thêm bảng / cột. |

## D-122 – "Công ty & đơn vị": gộp Công ty + Sơ đồ tổ chức thành một màn cây / chi tiết (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý tạo task"). Task ROADMAP **UI-6.41**; mô phỏng `docs/frontend-handoff/assets/org-mockup.html`. **Sửa D-121 (b):** nhóm "Danh mục hệ thống" còn 10 mục – "Công ty" và "Đơn vị" thành một mục "Công ty & đơn vị".

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Gộp | Một mục "Công ty & đơn vị" (ẩn mục Công ty, link cũ mở đúng); quyền sửa công ty giữ theo quyền mục Công ty. |
| (b) | Bố cục | Cây bên trái (công ty → chi nhánh / bếp / phòng → tổ, nhãn "chưa có trưởng", số nhân viên); chi tiết bên phải theo nút chọn; bỏ bảng liệt kê trùng. |
| (c) | Công ty | Xem / sửa tên, mã số thuế, địa chỉ, SĐT, email – in ở đầu mọi phiếu in; không xóa. |
| (d) | Đơn vị | Thêm đơn vị con, sửa, chuyển sang đơn vị khác, đặt trưởng tại chỗ, ngừng hoạt động (chặn khi còn người / đơn vị con); tab Nhân viên · Đơn vị con · Kho · Lịch sử. |
| (e) | Form | Loại đơn vị là ô chọn tiếng Việt; trưởng đơn vị ô chọn có tìm; bỏ ô Công ty (lấy theo đơn vị cha). |
| (f) | Chỉ số | Đơn vị đang hoạt động · Nhân viên · Chưa có trưởng đơn vị · Nhân viên chưa gắn đơn vị. |
| (g) | Dữ liệu | Không thêm bảng / cột; giữ chống vòng lặp, khóa mã, chặn xóa khi đang dùng. |

## D-123 – Tài khoản: một đường cấp tài khoản cho nhân viên, tab "Chờ IT xử lý", danh sách có nhóm quyền / truy cập gần nhất, thao tác hàng loạt, không xóa (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("tạo task"). Task ROADMAP **UI-6.42**; mô phỏng `docs/frontend-handoff/assets/account-mockup.html`.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Cấp tài khoản | Tài khoản cho nhân viên chỉ một đường theo D-82 (tên = mã NV, tự gắn hồ sơ nhân viên); bỏ hộp "Tạo người dùng" cũ (tên tự do, chọn hồ sơ người). Tài khoản hệ thống (máy chấm công, tích hợp) chỉ quản trị tạo. Khách hàng để giai đoạn sau. |
| (b) | Chờ IT xử lý | Tab trên màn Tài khoản hiện yêu cầu cấp / đổi nhóm / mở lại của Nhân sự; IT duyệt & tạo tại chỗ (cùng luồng phê duyệt). |
| (c) | Danh sách | Cột người dùng (mã NV, chức vụ, đơn vị), nhóm quyền, truy cập gần nhất, bot, trạng thái; lọc loại / trạng thái / nhóm / đơn vị; nút "Thao tác" có chữ. |
| (d) | Hàng loạt | Chọn nhiều để thêm / bỏ nhóm quyền, khóa. |
| (e) | Chỉ số | Đang hoạt động · Chờ IT xử lý · Nghỉ việc nhưng còn mở (khóa ngay) · Không đăng nhập 60 ngày. |
| (f) | Không xóa | Tài khoản không xóa được, không dùng nữa thì khóa. |
| (g) | Dữ liệu | Không thêm bảng / cột; truy cập gần nhất lấy từ nhật ký truy cập. |

## D-124 – Nhóm quyền: gộp Nhóm quyền + Phân quyền thành danh sách → trang chi tiết; phân quyền 4 mức + Tùy chỉnh, lưu theo lô; thêm UserGroup.Code / Description / GroupBlock (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý" – duyệt cách A). Task ROADMAP **UI-6.43**; mô phỏng `docs/frontend-handoff/assets/group-mockup.html`. **GAP-PERM-03 APPROVED:** thêm 3 cột `UserGroup.Code`, `Description`, `GroupBlock` (không bảng mới, không FK); mã chuyển sang Code, tên đổi sang tiếng Việt.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Menu | Một mục "Nhóm quyền"; mục "Phân quyền" ẩn (giữ làm quyền, link cũ mở trang chi tiết nhóm). |
| (b) | Danh sách | Nhóm theo khối; tên tiếng Việt + mã nhỏ, mô tả công việc, số tài khoản, số màn, số loại duyệt, sửa gần nhất; chỉ số "Nhóm không có ai". |
| (c) | Chi tiết | Trang toàn màn: Phân quyền · Tài khoản · Xem trước menu · So sánh nhóm · Lịch sử; sửa tên / mô tả, sao chép quyền, tạo nhóm từ nhóm này, ngừng dùng (chặn khi còn người / đang là người duyệt). |
| (d) | Phân quyền | Mỗi màn 1 nút 4 mức (Không · Xem · Xem & sửa · Toàn quyền) + In / Xuất + Tùy chỉnh 7 ô; đặt cả nhóm menu một chạm; lưu theo lô có xem lại, không lưu từng ô. |
| (e) | Cấu trúc quyền | Giữ nguyên 7 quyền Truy cập · Thêm · Sửa · Xóa · In · Xuất · Nhập; 4 mức chỉ là phím tắt theo ký hiệu D-79 (X, S, Q, IX). Quyền duyệt giữ nguyên. |
| (f) | Mã nhóm | Máy chủ tìm nhóm theo Code (luồng duyệt, FIN-IT, nhóm gợi ý theo chức vụ); Code khóa khi đã dùng. |
| (g) | Dữ liệu | 3 cột mới trên UserGroup (GAP-PERM-03 APPROVED); UserRole, UserClaim, ApprovalStep không đổi. |

## D-125 – Tác động chéo của đợt UI-6 còn lại: giữ quyền khi gộp màn, đồng bộ bot, liên kết & số liệu chéo, chuỗi job + cấu hình, hồi quy sau mỗi đợt; thứ tự 7 đợt (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("nếu có thì thêm task vào để claude code thực hiện"). Task ROADMAP **UI-6.44 → UI-6.48** + mục **7j** trong "THỨ TỰ LÀM TIẾP".

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Quyền khi gộp / ẩn màn | Nhóm có quyền Xem ở mục bị ẩn được cấp Xem ở màn cha mới (không chép quyền thêm / sửa / xóa); kiểm tổng 19 vai trò trước / sau đợt – không ai mất lối vào. |
| (b) | Bot Telegram | Bot dùng đúng API / luật mới (Xong mẻ, chia suất, chỉ giao khi đủ thực đơn, bàn giao kèm thu khay, vị trí thật, lỗi trọng yếu chọn mẻ, Đạt tất cả, đổi ca chờ người nhận đồng ý); link mở web đổi sang màn mới. Sửa trong từng task, kiểm tổng cuối. |
| (c) | Liên kết & số liệu chéo | Cảnh báo, tìm kiếm, bảng điều hành, chỉ số, khuôn tóm tắt duyệt, đối soát / bảng kê / truy xuất, phiếu in, Việc của tôi theo màn và luật mới. |
| (d) | Job + cấu hình | Rà chuỗi job tối (20:00 → 22:00 → 23:30), chống chạy trùng, màn Job tự động đủ job mới; gom khóa cấu hình mới vào appsettings + bản production, có tài liệu khóa cấu hình. |
| (e) | Hồi quy | Sau mỗi đợt: cập nhật full-flow theo luật mới (không xóa bước để cho xanh), test + build xanh, chạy luồng đầu – cuối trên DB dev; dữ liệu mẫu / UAT cập nhật. |
| (f) | Thứ tự | 7 đợt: (1) Lịch sử, đơn hàng, điểm giao, món · (2) nguyên liệu, đơn vị, bảng giá, mua hàng · (3) sản xuất, giá vốn · (4) điều hành, kho, ATTP · (5) đóng gói & giao · (6) nhân sự · (7) quản trị & danh mục; rồi kiểm tổng và UI-6.3. |

## D-126 – Chế độ tự chạy cho Claude Code: làm hết 7 đợt UI-6 + phần chốt, tự chọn phương án tốt nhất, test – merge main – push sau mỗi task (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("thực hiện toàn bộ các task trong cả 7 đợt… tự đưa ra 3 đề xuất và luôn chọn đề xuất tốt nhất… không cần chờ xác nhận… test lại toàn bộ và merge code vào main, commit lên git"). Ghi ở ROADMAP mục 7j.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Phạm vi | Toàn bộ 7 đợt (UI-6.14 → UI-6.43) + phần chốt (UI-6.45 → 6.46 → 6.47 → 6.44 → 6.48 → UI-6.3), làm liên tục. |
| (b) | Khi có vấn đề | Tự nêu 3 phương án, chọn phương án tốt nhất, làm luôn; ghi PROGRESS "Quyết định tự chọn" để anh xem lại. Không dừng chờ anh. |
| (c) | Luật cứng vẫn giữ | Không commit bí mật; không thêm bảng / cột ngoài D-107, D-124 (cần thì chọn phương án không đổi cấu trúc + GAP PROPOSED); không xóa dữ liệu thật; DB dev chạy thật (D-92). |
| (d) | Mỗi task | Nhánh riêng → build + test + full-flow + build FE xanh → merge `main` → commit + push git. Hết mỗi đợt chạy hồi quy UI-6.48 trên `main`. |
| (e) | Không sửa được | Sau 3 cách thử: giữ chức năng cũ, để phần mới sau cờ cấu hình, ghi rủi ro, làm tiếp task sau – không dừng cả đợt. |
| (f) | Báo cáo | Chỉ báo anh khi xong toàn bộ: bảng tổng đầu PROGRESS (task · kết quả · commit · ảnh · quyết định tự chọn · rủi ro còn lại). |

## D-127 – Đợt hoàn thiện sau UI-6 (UI-6.49): bot theo luồng mới, số liệu KPI / đối soát, Nấu dư tự ghi, cờ đường lùi, cấu hình production, xếp có điều kiện, trang tài khoản, quyền lẻ, công cụ bổ sung dữ liệu (anh chốt 2026-11-24)

✅ **Anh chốt 2026-11-24** ("đồng ý"). Task ROADMAP **UI-6.49**, chạy theo chế độ tự chạy D-126. Nguồn: phần "Chưa làm / còn rủi ro" của bảng tổng D-126 + chat tài liệu rà 71 quyết định tự chọn (không có quyết định nào trái D-xx đã chốt; QĐ-26, 46, 47, 51, 59, 63, 68, 69, 71 cần làm tiếp – đưa vào đây).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Bot | Bot dùng đúng API web: Xong mẻ = Complete, giao kèm thu khay, lý do thất bại theo danh mục, gửi vị trí khi đến, Xếp lên xe có thông báo chặn, xin nghỉ hiện phép còn, ghi nhiệt độ một lượt. |
| (b) | Số liệu | Đối chiếu KPI / bảng điều hành 7 ngày trước – sau; đối soát / bảng kê với giao lại; truy xuất mẻ → điểm giao. |
| (c) | Nấu dư | Tự ghi khi lệnh tự đóng, theo suất đã chia (nguồn mới đáng tin). |
| (d) | Cờ & cấu hình | Mọi cờ đường lùi mặc định hành vi mới; khóa mới vào bản Docker / production; bot chưa vào ca 15 phút; màn Job tự động hiện cả nhắc việc chạy trong bot. |
| (e) | Xếp có điều kiện | Mục duyệt riêng "Xếp xe chưa đủ hàng" thay cho chỉ quản trị. |
| (f) | Tài khoản | Trang chi tiết tài khoản toàn màn như D-123. |
| (g) | Dữ liệu | Không sửa hộ dữ liệu thật; xuất Excel danh sách cần bổ sung cho NS / IT / Bếp trưởng; quyền lẻ chỉ lập bảng, không xóa. **GAP-LOG-DRV PROPOSED:** cột tài xế mặc định cho xe – chờ anh duyệt; tạm dùng tài xế chuyến gần nhất. |

## D-128 – Tài xế mặc định của xe (GAP-LOG-DRV) (anh duyệt 2026-11-25)

✅ **Anh duyệt 2026-11-25** ("đồng ý bạn làm tiếp đi" – sau báo cáo UI-6.49 nêu GAP-LOG-DRV chờ duyệt).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Cột | Thêm đúng 1 cột `dbo.Vehicle.DefaultDriverEmployeeId uniqueidentifier NULL` (→ Employee, không FK vật lý – D-30); migration `DB/migrations/20261125_01_vehicle_default_driver.sql` (chạy lại được). |
| (b) | Nhập | Màn Xe giao hàng: chọn tài xế mặc định – phải là nhân viên đang làm; xe cũ để trống (điều phối tự gán, không sửa hộ). |
| (c) | Tự lập chuyến | Sau chốt đơn: tài xế = tài xế mặc định (còn làm) → không có thì tài xế chuyến gần nhất (UI-6.49 (10)) → vẫn không có thì để trống + bot nhắc điều phối. |

## D-129 – Dữ liệu vận hành thật dùng làm dữ liệu demo / UAT trên DB dev (REAL-1) (anh chốt 2026-11-26)

✅ **Anh chốt 2026-11-26** ("Coi dữ liệu thật này là dữ liệu để demo… chuẩn hoá và cập nhật vào database dev để tôi UAT"). Nguồn: 26 file Excel ở `D:\Duan\Tai lieu nghiep vu du an\Delicare-Share` (thực đơn, báo giá, sổ bán hàng, tồn kho tháng 8); bản chuẩn hóa `Delicare-Share\Chuan-hoa-REAL1\` – không đưa vào repo. Task ROADMAP **REAL-1**; thay phần "danh mục công ty mẫu" của phương án giả lập đã bàn (SIM-1).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Mã | Nguyên liệu và khách **giữ mã kế toán** (AS0002…, KH00001…) để đối chiếu phần mềm kế toán; món `MON-xxxx`, NCC `NCC-<tên ngắn>`, điểm giao `DG-…` gán sẵn khi chuẩn hóa (bộ nhập giữ mã có sẵn – ngoại lệ có chủ đích của G1 D-63 cho dữ liệu nạp ban đầu). |
| (b) | Khách / điểm giao | Mỗi mã khách kế toán = 1 khách (bảng kê khớp sổ bán hàng); 16 điểm của Tool tổng hợp số suất gắn vào khách theo công trường (Gia Bình → SGC Cơ điện là giả định, KD xác nhận). |
| (c) | Định mức | Chỉ lấy định lượng có thật (thực đơn tuần 1 + 3: 109 món), quy về 100 suất; dòng chép nhầm (không có trong thành phần chuẩn của món ở Rule Menu) bị loại. Món khác chưa có công thức. |
| (d) | Giả định demo | Nhóm NL theo tiền tố mã, kiểu bảo quản / hạn dùng theo nhóm, hợp đồng tới 30/06/2027, khung nhận 10:30 – 11:30, dây chuyền 4 cái, tồn đầu kỳ = số 31/08 – liệt kê ở sheet *Gia dinh*, phải xác nhận khi chạy thật. |
| (e) | Dọn demo cũ | Không xóa cứng: hủy chứng từ tương lai theo máy trạng thái + ngừng / xóa mềm danh mục `[DEMO]`; sổ chỉ ghi thêm và chứng từ quá khứ giữ nguyên. Bản ghi REAL-1 gắn `Note = '[DEMO] REAL-1'`. |
| (f) | Không nạp | Sổ kế toán / ngân hàng / BCTC, lịch sử đơn tháng 1 – 8, nhân sự (file không có). **GAP-REAL-01 PROPOSED – BA/PO CONFIRM:** cột % VAT cho `SupplierMaterial`. |

## D-130 – Đưa bộ dữ liệu REAL-1 vào repo để dựng đồng nhất trên máy FE / server test (anh duyệt 2026-11-26)

✅ **Anh duyệt 2026-11-26** ("commit … phần công việc cập nhật dữ liệu … để bạn FE khi lấy code về còn biết để thực hiện trên máy local và trên server test … cho đồng nhất"; chọn "Có – commit vào repo"). **Thay điểm "KHÔNG chép file / dữ liệu này vào repo" của D-129 / ROADMAP REAL-1.**

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Dữ liệu nguồn | 15 tệp `Chuan-hoa-REAL1` + `_nguon/normalize.py` ở `DB/data/real1/` (có giá mua NCC / đơn giá hợp đồng thật – **repo không chia sẻ ra ngoài**; 26 tệp Excel gốc Delicare-Share vẫn ngoài repo). |
| (b) | Cách dựng | `node tools/real1/run-all.mjs` (chạy thử) → `--yes` (chạy thật): 2 script SQL (dọn `[DEMO]`, gắn nhãn) + 7 bước qua API (đủ phê duyệt, không chèn SQL trực tiếp); chạy lại = 0. Không có tài khoản `uat.*` → dùng quản trị. Server test: biến `REAL1_API`, `REAL1_SQL_*` (đăng nhập SQL). |
| (c) | Ngày | Tuần thực đơn đầu `REAL1_START` (mặc định 2026-11-23), các tuần dời theo – dựng sau giờ chốt thì đặt thứ Hai sắp tới. |
| (d) | Cấu hình | Định biên ca giả định 6 tổ bếp: `appsettings.Staging.json` (server test, có trong repo); máy dev / FE tự thêm vào `appsettings.Development.json` (.gitignore) theo `tools/real1/README.md`. |

## D-131 – Kết nối kế toán MISA AMIS: Delicare chỉ cấp dữ liệu đầu vào, AMIS hạch toán; menu "Kế toán" + 2 luồng kho (anh chốt 2026-11-26)

✅ **Anh chốt 2026-11-26** (chat tài liệu: "Delicare chỉ input dữ liệu đầu vào còn lại MISA thực hiện theo đúng nghiệp vụ MISA"; MISA bản online = AMIS Kế toán; làm cả Excel và API; duyệt 6 đề xuất + cấu trúc menu; "Đồng ý đưa vào task cho Claude Code thực hiện toàn bộ"). Nguồn: note lãnh đạo (4 phân hệ), 17 sổ kế toán thật tháng 08/2026 (`Delicare-Share\DB`), rà code các luồng đối soát / bảng kê / kho / đóng gói. Mô phỏng: `docs/frontend-handoff/assets/acc-misa/`. Task ROADMAP **ACC-1 … ACC-9**. **D-23 giữ nguyên** (không làm sổ sách, công nợ, thanh toán, lương trong Delicare); **GAP-ACC-01 làm ngay** (trước ghi R2).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Ranh giới | Delicare: chứng từ nghiệp vụ + kiểm soát vận hành. AMIS: hóa đơn (meInvoice), công nợ phải thu / phải trả, quỹ, ngân hàng, thuế, giá thành, BCTC, tạm ứng / hoàn ứng (AMIS Quy trình), ngân sách + cảnh báo vượt, đọc hóa đơn đầu vào. Ý lãnh đạo "AI đọc hóa đơn, ngân sách, tạm ứng, công nợ, dòng tiền" dùng tính năng AMIS, không xây lại. |
| (b) | Menu | Nhóm mới **Kế toán** (sau Kinh doanh): Chứng từ kế toán · Bảng kê thanh toán (chuyển từ Kinh doanh) · Khớp mã AMIS · Đối chiếu với AMIS · Khóa kỳ. Thêm: Kho › Trả hàng NCC; Đóng gói & Giao hàng › Định mức bao bì; Phê duyệt › Mở lại đối soát, Mở khóa kỳ (COO); kênh MISA AMIS ở Nhật ký & Tích hợp (FIN-IT). |
| (c) | Danh mục | **AMIS là nguồn chuẩn mã**; Delicare nhận danh mục từ AMIS (Excel / API); ghép mã = đổi mã Delicare theo mã AMIS (NL, khách, NCC); ĐVT trên chứng từ theo AMIS. Kho / thành phẩm theo buổi / lý do xuất khớp bằng cấu hình. GAP-ACC-02 (bảng khớp mã sửa trên giao diện) **không cần** nếu cách này đủ. |
| (d) | Bán hàng | **Phiếu bán hàng theo tháng × khách × loại suất**, chỉ từ bảng kê khách đã xác nhận (không theo ngày) – khớp bảng kê, hóa đơn, phí khay, VAT. |
| (e) | Chứng từ gửi AMIS | Mua hàng qua kho (số đạt × giá PO) · trả hàng NCC · xuất NVL theo buổi (đối tượng THCP = thành phẩm của buổi) · xuất bao bì · nhập kho thành phẩm (suất đạt) + xuất thành phẩm khác (suất bù, hủy, dư) · kho khác (kiểm kê, điều chỉnh, hủy lô) · bảng công (Excel). Excel theo mẫu AMIS + API cùng một nguồn dữ liệu; tính khi đọc, không bảng mới. |
| (f) | Xác nhận bảng kê | Gửi email, tự nhắc 3 ngày, kế toán ghi nhận hàng loạt. Link xác nhận cho khách **không làm** đợt này (cùng GAP-PORTAL-01). |
| (g) | Mở lại đối soát | Được khi kỳ chưa khóa, lý do bắt buộc, COO duyệt; kỳ đã khóa thì chứng từ điều chỉnh. |
| (h) | Khóa kỳ | Bắt buộc. FIN-ACC khóa, COO duyệt mở; lưu bằng `AuditChange`; chặn hủy / đảo / sửa nghiệp vụ trong kỳ đã khóa; sửa sau khi gửi → chứng từ điều chỉnh ở kỳ đang mở. |
| (i) | Trả hàng NCC | Luồng mới: Thủ kho lập → Mua hàng xác nhận (bot) → ghi sổ bút toán RETURN → "Trả lại hàng mua" trên AMIS. Đầu phiếu dùng `SupplierIssue`; thiếu cột → GAP PROPOSED. |
| (j) | Bao bì | **Quản qua kho, tự xuất theo định mức** khi ghi kết quả đóng gói; định mức = công thức của "món bao bì" theo buổi (duyệt / khóa như công thức); tự ghi sổ khi hết ca. |
| (k) | API | Làm khi có tài liệu API + thông tin kết nối AMIS (anh / IT đặt vào `Delicare-Share\MISA\`); job đêm mặc định tắt. |
| (l) | Đối chiếu | 8 chỉ tiêu theo kỳ; số chính thức là số AMIS (giá xuất AMIS bình quân ≠ giá lô Delicare là bình thường). |
| (m) | Màn kho | Trả hàng NCC và Bao bì có khung 390px (thủ kho dùng điện thoại). |


## D-132 – Nhận hàng theo nhà cung cấp: một form cho mọi đơn mua của NCC, bấm thẻ NCC / ô tìm, QR trên phiếu in đơn mua mở bot, chỉ hỏi lô / hạn dùng khi cần, nhiệt độ thùng xe một lần, "Nhận đủ – Đạt tất cả" (anh chốt 2026-11-26)

✅ **Anh chốt 2026-11-26** ("đồng ý tạo task"). Task ROADMAP **UI-6.50**; mô phỏng `docs/frontend-handoff/assets/receive-mockup.html`. Giữ nguyên luật UI-6.29 / D-110 và dữ liệu cấp AMIS (D-131).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Danh sách | Thẻ theo NCC (số đơn, số dòng, giờ hẹn, quá hẹn đỏ); 4 chỉ số; ô tìm theo tên NCC / số đơn mua / số hóa đơn NCC. Xe đến → bấm thẻ NCC (1 chạm). |
| (b) | Form gộp | Một form cho mọi đơn còn mở của NCC; dòng theo nguyên liệu (cộng các đơn); máy chủ chia về từng đơn – đơn cũ trước – và lập mỗi đơn một phiếu nhập trong một lần lưu. |
| (c) | Bớt nhập tay | Lô / hạn dùng chỉ hỏi khi nguyên liệu quản lý lô / hạn; lô trống = lô nội bộ; "áp dòng dưới"; nhiệt độ thùng xe nhập một lần; nút "Nhận đủ – Đạt tất cả". |
| (d) | QR | **Sửa 2026-11-26:** không làm trình quét QR trong web (phiếu đơn mua chưa có QR; Safari iPhone không có sẵn đọc QR; không cần vì đã có thẻ NCC). **Thêm QR vào phiếu in / PDF đơn mua** – link mở bot Telegram; camera mặc định iPhone / Android mở được, bot mở luồng nhận hàng gom theo NCC. Chỉ có tác dụng khi NCC mang đơn mua in theo. |
| (e) | Excel NCC | Mẫu "Phiếu giao hàng" gửi NCC; tải lên form để tự điền số giao / lô / hạn dùng (không lưu tệp). |
| (f) | Giữ nguyên | Tự đạt ghi sổ ngay, cần QA gửi QA, không đạt lập sự cố NCC; mỗi phiếu nhập một đơn mua (AMIS không đổi). |
| (g) | Dữ liệu | Không thêm bảng / cột. **GAP-PUR-BAR PROPOSED:** `SupplierMaterial.Barcode` để quét mã vạch thùng hàng – chờ anh duyệt. |

## D-133 – Trợ lý AI: Hermes làm trung tâm điều khiển, ToolGateway, 13 agent, kho tri thức trong app (anh chốt 2026-11-26)

✅ **Anh chốt 2026-11-26** (chat tài liệu: duyệt kiến trúc + mockup Trợ lý AI & Kho tri thức, "đồng ý tạo task cho Claude Code phát triển"). Tài liệu: `docs/claude/AI_AGENT_ARCHITECTURE.md`; mockup `docs/frontend-handoff/assets/ai-agent/`. Task ROADMAP **★ AI – AI-0 … AI-19** (thay T30–T35, T43, T44, T50, T51; T41 → AI-19). Bỏ "Hermes + quản lý agent" khỏi danh sách ĐỂ SAU của D-44 / D-45.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Kiến trúc | Thêm 1 project `AppDelicare.ToolGateway` (MCP `/mcp` + REST `/tools/*`), chỉ gọi Service sẵn có – không SQL riêng. Hermes chỉ nói chuyện với lõi qua ToolGateway, không chuỗi kết nối DB, tắt công cụ terminal / file / code / browser / web. Người dùng web vẫn gọi thẳng `api`. |
| (b) | Dữ liệu | **Không bảng / cột mới.** Tài khoản agent = `User` + `UserGroup AGENT_<MÃ>`; danh mục + công tắc = `IntegrationChannel HERMES` + `BotConfiguration`; đề xuất ghi = `ApprovalRequest` `AGENT_WRITE`; nhật ký + chi phí = `IntegrationLog`; tin chủ động = `OutboundMessage`; lịch sử ghi chú = `AuditChange`. |
| (c) | Agent | **13 agent**: VIVI (điều phối) + 11 agent phòng ban (AGENTS.md, thực đơn gộp vào PLAN) + **KNOW – Thủ thư tri thức** (mới). Lên 4 đợt: (1) chỉ đọc VIVI, WH, KITCHEN, QA, KNOW · (2) ghi 2 pha + PROC, SALES, LOG, HR · (3) PLAN, PKG, ACC · (4) CSKH Zalo (chờ D-06). Hết mỗi đợt dừng, anh xác nhận cửa qua. |
| (d) | Ghi | Mọi lệnh ghi = `propose_*` → người có quyền xác nhận (mục menu Phê duyệt › Lệnh của agent, bot Điều hành) → method Service thật; người thao tác = người duyệt; hết hạn 15′; idempotent. Agent không đi vòng qua được quy tắc nghiệp vụ nào. Quyền khi hỏi = quyền agent ∩ quyền người hỏi. |
| (e) | Thư viện | Duyệt dùng **SDK MCP chính thức cho C#** (`ModelContextProtocol`, `ModelContextProtocol.AspNetCore`), ghim phiên bản; không ổn định trên .NET 8 thì tự viết lớp JSON-RPC tối thiểu (AI-0). |
| (f) | Kho tri thức | **Phương án B**: thư mục markdown chuẩn Obsidian trên volume `knowledge`, màn "Kho tri thức" trong app, quyền theo mục `ObjectMenu` từng thư mục, SOP có duyệt, lịch sử trong `AuditChange`; Obsidian máy cá nhân chỉ là bản đồng bộ. Luật kho, nguồn dữ liệu, khi ghi / khi tra: `AI_AGENT_ARCHITECTURE.md` §7.4–7.8. |
| (g) | Giá trị mặc định | SOP rà soát 6 tháng, đào tạo 12 tháng; nhật ký 96 giữ 90 ngày rồi gộp tóm tắt tháng; bản tin ngày giữ 13 tháng; tối đa 5 ghi chú mỗi lượt tra. Đặt trong cấu hình `Knowledge:*` / `Agent:*` (ghi `CONFIG_KEYS.md`), đổi được không cần sửa code. |
| (h) | Mô hình | Sonnet cho VIVI và phân tích, Haiku cho việc theo lịch (biến môi trường, đổi được). Giới hạn chi tiêu cứng đặt ở nhà cung cấp; app cảnh báo khi dùng tới 80 % `Agent:MonthlyBudget`. |
| (i) | Người dùng bot Trợ lý đợt 1 | Ban GĐ + trưởng bộ phận (danh sách nhóm trong cấu hình). Người xác nhận từng loại đề xuất theo bảng §4 của tài liệu kiến trúc, cấp trên ma trận quyền cũ. |
| (j) | Thời điểm | Làm sau các mục đang có trong "THỨ TỰ LÀM TIẾP" của ROADMAP; đợt 1 chỉ đọc nên làm được trên DB dev / server test trước khi lõi chạy thật. |
| (k) | Thư mục agent (anh chốt 2026-11-28) | Giữ nguyên kiến trúc source: `AppDelicare.ToolGateway` (cổng mỏng MCP + REST, trong `AppDelicare/`) + nghiệp vụ agent ở `AppDelicare.Services/Implement/Agent/` + cấu hình Hermes riêng. **Đổi tên thư mục `agents/` → `app-delicare-agents/`** cho đồng nhất với `AppDelicare` (BE) / `app-delicare-client` (FE); làm sau đợt 2 – ROADMAP **AI-20**. Không tách project `AppDelicare.Agent`, không đổi tên ToolGateway. |

**PROPOSED – anh điền / xác nhận khi qua cửa đợt 1:** `Agent:MonthlyBudget` (ngân sách AI mỗi tháng – em chưa đặt số); tỉ lệ "đề xuất được duyệt không sửa" để qua cửa đợt 2 (đề xuất ≥ 80 %).

## D-134 – Đồng bộ menu / quyền / dữ liệu cấu hình cho mọi DB (máy FE, server test) qua quy trình cập nhật (anh duyệt 2026-11-27)

✅ **Anh duyệt 2026-11-27** (chat tài liệu). Anh thấy menu + phân quyền trên máy FE và server test vẫn là bản cũ, còn sai, trong khi máy anh đúng. Chat rà: **git không thiếu** – `main` = `origin/main` = `909d634` (đẩy 27/11 07:39), MENU-5, FIX-NOW-1 (D-93), CHART-1, UI-6.x, ACC, REAL-1, AI-0 … AI-6 đã gộp và đẩy. **Nguyên nhân:** menu / quyền nằm trong DB; `Deploy-Database.ps1` và docker `db-init` chỉ chạy `deploy/db/scripts.order` (SP + seed chỉ thêm dòng thiếu) – **50 script trong `DB/scripts/` không có dòng nào trong `scripts.order`**, nên chỉ DB máy anh (FIX-NOW-1 chạy tay) được áp; khối chuyển nhóm trong `ObjectMenu_seed.sql` bỏ qua mục có thứ tự lệch (DB chưa chạy MENU-2 / MENU-4); `UserRole_seed.sql` không thu quyền; `deploy/README.md` ghi lần cập nhật server gần nhất 17/11. Việc làm: ROADMAP **DEPLOY-SYNC-1** (làm ngay, trước mọi task).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Mục tiêu | Chỉ cần `git pull origin main` + `Deploy-Database.ps1` (Windows) hoặc `db-init` (Docker) là **mọi DB** (máy anh, máy FE, server test, DB mới) có menu, quyền và dữ liệu cấu hình **giống hệt nhau** và đúng bản chốt mới nhất. Không còn bước "chạy tay script X". |
| (b) | Phân loại script | **Cấu hình** (menu, nhóm quyền, ma trận quyền, mục duyệt, ẩn / đổi tên mục – chạy lại được, kết quả hội tụ) → vào `scripts.order` sau nhóm Seed, theo thứ tự thời gian. **Chuyển đổi dữ liệu** (đổi mã, dọn / gộp dữ liệu, gắn liên kết, dọn [DEMO], đóng đơn cũ …) → chạy **đúng 1 lần mỗi DB**, ghi nhận đã chạy theo cùng cơ chế với `DB/migrations` (`Migrations.ps1` / `migrations.sh`), không thêm bảng mới nếu cơ chế sẵn có đủ; cần bảng / cột thì ghi GAP chờ anh. Script nào không còn cần (đã bị script sau thay) ghi rõ lý do bỏ. |
| (c) | Hội tụ | Menu: nguồn duy nhất CodeGen (`Menu5Groups` + các thay đổi sau) sinh **trạng thái đích** (nhóm cha, thứ tự, tên, bật / tắt) và áp **không phụ thuộc thứ tự cũ**; mục admin tự tạo thêm (ngoài danh sách nguồn) giữ nguyên. Quyền: ma trận đích cho các nhóm chuẩn áp mỗi lần cập nhật (cả **cấp và thu**); nhóm quyền admin tự tạo không đụng. Chạy lại lần 2 = 0 thay đổi. |
| (d) | Tự kiểm | `DB/scripts/CHECK_menu_permission.sql` (hoặc tham số `-Check` của `Deploy-Database.ps1`): in mục menu / ô quyền / script chuyển đổi chưa chạy lệch so với đích – **0 dòng = đúng**; chạy cuối quy trình cập nhật, có lệch thì báo lỗi rõ. API: trang admin hiện cảnh báo khi DB lệch (mở rộng cảnh báo FIX-1.4). |
| (e) | Quy tắc về sau | Mọi task có script DB **phải** thêm vào `scripts.order` (cấu hình) hoặc danh sách chạy 1 lần (chuyển đổi) trong cùng commit; test tự động đỏ nếu có file trong `DB/scripts/` không được khai báo. Ghi vào `CLAUDE.md` mục Definition of Done (bổ sung D-92 b). |
| (f) | Nhánh | Máy FE / server test cập nhật từ **`main`**; nhánh `develop` (dừng 17/11) và `release/pilot` (dừng 19/11) ghi rõ trong `deploy/README.md` là không dùng (hoặc đưa về bằng `main` nếu quy trình server đang trỏ vào – Claude Code kiểm, ghi PROGRESS). |

## D-135 – RETAIL-1: backend module Bán lẻ + bật trang khách lẻ (anh giao 2026-11-27)

✅ **Anh giao 2026-11-27** ("làm hết cả be luôn đi phần này tôi care luôn"): làm cả backend module Bán lẻ (bảng mới riêng đã duyệt 2026-11-26 – tách đơn doanh nghiệp). Chỉ áp cho phần Bán lẻ.

| # | Nội dung | Quyết định / trạng thái |
|---|---|---|
| (a) | Bảng | `DB/migrations/20261127_01_retail_order.sql` (3 bảng, không FK vật lý, chỉ mục không unique) – chuyển từ DB/proposed cùng commit có API. CodeGen + SchemaMappingTests đọc bảng mới tạo bằng migration. |
| (b) | Trang khách | `portalEnabled = true` (anh hỏi vì sao vào trang là ra đăng nhập – cờ do RETAIL-1 rà soát đặt false). Nội dung chính sách / giới thiệu vẫn là bản nháp. |
| (c) | Bữa | Lưu NHÃN (Sáng / Trưa / Tối) ở RetailOrder.MealType, RetailProduct.MealTypes; máy chủ nhận cả mã ReferenceLists. **PROPOSED – BA/PO CONFIRM.** |
| (d) | Thực đơn tuần công khai | Chỉ `Menu.MenuType = COMMON` đã công bố của tuần (Chủ Nhật → tuần sau). **PROPOSED.** |
| (e) | Chống lạm dụng | Ô bẫy; 3 đơn / SĐT, 10 đơn / IP, 20 tra cứu / IP trong 60′ (BusinessRules:Retail); IP từ `X-Real-IP` khi kết nối từ mạng nội bộ. **PROPOSED.** |
| (f) | Người thao tác | Đơn WEB ghi dưới `SystemUsers:JobUserId` (system) – cấu hình bắt buộc trên server có trang khách. |
| (g) | Menu / quyền | Seed chỉ thêm `DB/seed/ObjectMenu_retail_seed.sql` trong scripts.order (D-134); ma trận quyền đề xuất như đầu `DB/scripts/RETAIL1_menu.sql` – **PROPOSED, anh duyệt khi UAT.** |
| (h) | Cần anh | STATUS_CATALOG (docs/reference) thêm `RetailOrder.OrderStatus`: New → Confirmed / Cancelled; Confirmed → Delivering / Cancelled; Delivering → Completed / Cancelled. Đề xuất: anh cho phép em thêm dòng này (giống ngoại lệ API Catalog). |
| (i) | Lỗi có sẵn phát hiện thêm | `AuthenticationController` khóa đăng nhập sai theo `RemoteIpAddress` – sau nginx là IP container nên mọi người dùng chung bộ đếm 50 lần. **Đề xuất:** dùng cùng cách lấy IP như RetailPortal (X-Real-IP khi từ mạng nội bộ) hoặc bật ForwardedHeaders. Chưa sửa (ngoài phần Bán lẻ). |

## D-136 – RETAIL-2: tài khoản khách lẻ + Đơn của tôi + tiến độ + theo dõi chuyến + nguồn gốc (anh giao 2026-11-27)

✅ **Anh giao 2026-11-27** ("làm thêm phần login / đăng ký tài khoản… Đơn của tôi đang giao / đã giao… truy xuất nguồn gốc trên từng đơn… đơn đang giao cho phép theo dõi chuyến… đang sơ chế / đang nấu / đang đóng gói / đang giao… be có rồi thì ghép còn không thì viết mới phần portal"), kèm tài liệu "Tài liệu chung" (chuỗi 9 khâu: đầu vào → chọn NCC → nhập & bảo quản → sơ chế & chế biến → bảo quản & đóng gói → vệ sinh dụng cụ → lưu mẫu → vận chuyển → thu hồi).

| # | Nội dung | Quyết định / trạng thái |
|---|---|---|
| (a) | Bảng / cột | Migration `DB/migrations/20261127_02_retail_customer.sql`: bảng **RetailCustomer** (tài khoản khách lẻ) + 2 cột **RetailOrder.RetailCustomerId**, **RetailOrder.DeliveryRouteId**; không FK vật lý, chỉ mục không unique, chạy lại được. **PROPOSED – BA/PO CONFIRM** (bảng / cột mới – anh duyệt; nằm cùng đợt Bán lẻ anh đã duyệt bảng riêng 2026-11-26). |
| (b) | Tách tài khoản nhân viên | Khách lẻ **không** vào `dbo.[User]` (User gắn nhóm quyền / menu nội bộ). Phiên khách ở header `X-Retail-Token` (HMAC, khóa suy ra từ `Jwt:SigningKey` theo nhãn riêng) – không bao giờ mở được API nội bộ (có test). Mật khẩu PBKDF2-SHA256 100.000 vòng (không MD5); đổi mật khẩu → phiên cũ hết hiệu lực. |
| (c) | Chưa có OTP | Chưa có cổng SMS → đăng ký không xác thực SĐT. Đơn đặt khi chưa đăng nhập **không tự gắn**, khách tự "Thêm đơn" bằng số đơn + phải trùng SĐT tài khoản. **Rủi ro:** người đăng ký trước bằng SĐT của người khác + biết số đơn sẽ thấy địa chỉ đơn đó. **Đề xuất:** thêm OTP khi có cổng SMS / Zalo ZNS (R2); trước đó chấp nhận vì số đơn chỉ chủ đơn có. **PROPOSED.** |
| (d) | Chống dò | Sai SĐT / sai mật khẩu báo như nhau; khóa tạm theo SĐT sau `LoginFailLimit` lần sai (`LoginLockMinutes`); tạo tài khoản tối đa `RegisterLimitPerIp` / IP / cửa sổ; ô bẫy. **PROPOSED.** |
| (e) | Tiến độ đơn | Đơn lẻ không gắn mẻ trực tiếp → suy theo **ngày nhận + bữa** từ dữ liệu bếp: Chờ xác nhận → Đã xác nhận → Đang sơ chế → Đang nấu → Đang đóng gói → Đang giao → Đã giao (RetailProgress). **PROPOSED – BA/PO CONFIRM.** |
| (f) | Theo dõi chuyến | Nhân viên gán chuyến ở màn **Đơn khách lẻ** (khối "Chuyến giao" trong chi tiết đơn, hoặc khi "Bắt đầu giao"); chỉ chuyến chưa hủy, cùng ngày nhận. Khách thấy số chuyến, trạng thái, tài xế, biển số, số điểm đã giao, vị trí gần nhất – **không** lộ tên / địa chỉ điểm giao khác. |
| (g) | Nguồn gốc | Mẻ nấu của ngày + bữa (món, giờ nấu, kết quả kiểm tra, nhiệt độ lõi, **đã lưu mẫu** – khâu lưu mẫu theo tài liệu chung), nguyên liệu theo lô (NCC, ngày nhận, hạn dùng, kiểm tra đầu vào). Không lộ PO / giá / khách khác. |
| (h) | Người thao tác | Ghi của khách (đăng ký, sửa hồ sơ, đổi mật khẩu, gắn đơn) dưới `SystemUsers:JobUserId`; khách thật ghi ở log. |
| (i) | Tra cứu công khai | Vẫn chỉ cần số đơn + SĐT, có thêm tiến độ + chuyến; **không** trả địa chỉ / ghi chú (test giữ). Địa chỉ chỉ hiện ở "Đơn của tôi" khi đã đăng nhập. |
| (j) | Loại tài khoản (anh chốt 2026-11-27) | **Cá nhân** bắt buộc SĐT (đăng nhập); **Doanh nghiệp** bắt buộc thêm tên doanh nghiệp + mã số thuế (10 số hoặc 10-3 số, không trùng) + email; mọi loại đăng nhập bằng SĐT. Migration `20261127_03_retail_customer_type.sql` thêm `RetailCustomer.AccountType / CompanyName / TaxCode` (anh duyệt, đã chạy DB dev). Loại tài khoản không đổi sau khi tạo; tài khoản cũ (NULL) coi là cá nhân. |

## D-137 – Kế hoạch mua tự động: job lập đề nghị theo hạn đặt, duyệt theo rủi ro, tự gửi NCC; nguyên liệu thay thế theo giá; chia đơn nhiều NCC (anh chốt 2026-11-28)

| Mục | Nội dung | Quyết định |
|---|---|---|
| (a) | Nguồn lập đề nghị | Kế hoạch mua 7 ngày chạy bằng job 14:00 + 20:15, tự lập / cập nhật đề nghị theo ngày cần khi đến hạn đặt; MrpJob 20:30 chỉ bù phần thiếu D+1. |
| (b) | Chống mua trùng | Mọi chỗ tính trừ tồn khả dụng + PO sắp về + dòng đề nghị đang mở. |
| (c) | Duyệt | Đề nghị do hệ thống lập: đúng định mức → tự duyệt + tự lập / duyệt PO; vượt → 1 cấp Trưởng mua hàng; ≥ ngưỡng GĐ → thêm COO. Đề nghị lập tay giữ 2 cấp. |
| (d) | Gửi NCC | PO đã duyệt tự gửi PDF (QR UI-6.50) qua email / Zalo lúc 15:00; không kênh / lỗi → chờ gửi tay + bot. |
| (e) | Nguyên liệu thay thế – GAP-PUR-SUB **APPROVED** | `RecipeLine.SubstituteGroup nvarchar(30)`, `RecipeLine.MaxSharePct decimal(5,2)`. So giá trên 1 kg dùng được (sau hao sơ chế); rẻ hơn ≥ 5% (cấu hình) → dùng tới mức tối đa; bếp trưởng khai trong công thức. Ví dụ thịt kho tàu: chuẩn thịt vai, thịt mông ≤ 50%. |
| (f) | Khách chỉ dùng chuẩn – GAP-PUR-STD **APPROVED** | `Contract.StandardIngredientOnly bit DEFAULT 0`. |
| (g) | Chia đơn nhiều NCC – GAP-PUR-SPLIT **APPROVED** | `SupplierMaterial.AllocationPct decimal(5,2)`; tổng = 100; chia theo tỷ lệ bù lệch lũy kế tháng ±15 điểm; tôn trọng mức mua tối thiểu; NCC bị loại chia lại. Để trống = chọn 1 NCC như cũ. |
| (h) | Màn | "Kế hoạch mua" ma trận nguyên liệu × 7 ngày (D-84 g) + chi tiết 5 bước, thay màn Kế hoạch mua 7 ngày; mockup `docs/frontend-handoff/assets/purchase-plan/`. |
| (i) | Phạm vi dữ liệu | Chỉ 4 cột trên (migration `20261128_01_purchase_plan.sql`), không thêm bảng. AMIS / truy vết lô không đổi. |

ROADMAP: UI-6.51.

## D-138 – Trung tâm Agent: một màn nhiều tab trong nhóm Điều hành, nền sáng theo luồng "Trung tâm điều hành" (Apps Script) (anh chốt 2026-11-28)

| Mục | Nội dung | Quyết định |
|---|---|---|
| (a) | Tên + vị trí menu | **"Trung tâm Agent"**, nằm trong nhóm **Điều hành**, dưới Phê duyệt: Bảng điều hành · Chỉ số kinh doanh · Giá vốn & lãi gộp · Phê duyệt · **Trung tâm Agent** (bổ sung D-109 / D-93). Bỏ nhóm sidebar "Trợ lý AI" (#/group/14) của AI-6; nhóm "Tri thức" giữ nguyên. |
| (b) | Một màn, 7 tab | `#/ai-agents?tab=` Tổng quan · Chat với agent · Giao việc · Luồng liên phòng · Lịch chạy · Nhật ký agent · Sử dụng & chi phí. Các mục `ai-agent-log`, `ai-schedule`, `ai-flow` thành tab: ẩn khỏi sidebar, **giữ dòng ObjectMenu làm quyền** (cách D-102). Tab hiện theo quyền Xem của mục tương ứng. |
| (c) | Giao diện | Nền sáng chung ứng dụng (D-88 / UI-1), robot theo màu từng agent, chỉ số gom **3 nhóm** tự xuống hàng (Cần xử lý hôm nay · Hoạt động agent · Chi phí AI), không vỡ ở 390 px. Mockup chuẩn: `docs/frontend-handoff/assets/ai-center/` (canvas `8sh6emCv38cCGohARWqH2n`, trang "Nền sáng – 4 màn chính"). Thay giao diện AI-6. |
| (d) | Giao việc ≠ Phê duyệt | Giao việc = sự cố agent phát hiện + việc nên làm + phụ trách theo vai trò + hạn + **điều kiện tự đóng**; yêu cầu duyệt (kể cả `AGENT_WRITE`) chỉ ở Phê duyệt, Giao việc chỉ dẫn link. Không thêm bảng: nguồn = `lay_su_kien` (AI-4) + ghi chú việc trong kho tri thức thư mục 98; "Đã xử lý" ghi chú vào ghi chú đó. Chỉ hiện việc người xem có quyền Xem màn nguồn. |
| (e) | Luồng liên phòng | Bảng 12 bước QT-SX-01 theo ngày, trạng thái Đạt / Đang chạy / Cần chú ý / Có vấn đề / Chờ dữ liệu **tính từ bảng sẵn có**; bước "Có vấn đề" / "Cần chú ý" tự sinh việc (d) cho agent phòng đó; chuỗi xử lý theo `CorrelationId` (AI-11). |
| (f) | Chat | Tab Chat toàn màn (danh sách agent · khung chat có nhãn nguồn · gợi ý · giới hạn quyền) **thay ngăn chat nổi** của AI-14; nút "Chat với agent" ở mọi nơi mở tab này đúng agent. |
| (g) | Chi phí AI tháng | Nhóm "Chi phí AI · tháng MM/yyyy" trên Tổng quan + khung chi tiết (đã dùng / ngân sách, mốc ngày, dự báo cuối tháng, so tháng trước, bình quân / lượt, theo agent). Nguồn: token trong payload `IntegrationLog` (AI-3 / AI-13, **không thêm cột**) × đơn giá model; đơn giá, tỷ giá USD → VND, ngân sách `Agent:MonthlyBudget` ở cấu hình (anh điền ngân sách; mockup mẫu 3.000.000 đ). Chỉ **CEO, COO, FIN-IT** thấy (mục quyền ẩn `ai-cost`). Cảnh báo 80 % như AI-13. |
| (h) | Thứ tự | AI-21 làm sau UI-6.51, **trước AI-9**; gộp phần màn của AI-11 (Luồng), AI-13 (thẻ chi phí), AI-14 (giao diện chat) vào khuôn AI-21. |

ROADMAP: AI-21 (+ ghi chú D-138 ở AI-11, AI-13, AI-14).

## D-139 – Bảng điều hành 3 tab (Tổng quan · Chỉ số kinh doanh · Giá vốn & lãi gộp) dùng chung bộ lọc; chọn ngày bằng lịch, mặc định hôm nay (anh chốt 2026-11-28)

| Mục | Nội dung | Quyết định |
|---|---|---|
| (a) | Gộp màn | "Chỉ số kinh doanh" (`kpi-daily`, D-109) và "Giá vốn & lãi gộp" (`cost-meal`, D-108) thành **tab** trong "Bảng điều hành" (`dash-exec?tab=overview|kpi|cost`). Hai mục ẩn khỏi sidebar, **giữ dòng ObjectMenu làm quyền** (cách D-102); tab chỉ hiện khi có quyền Xem mục tương ứng (API vẫn kiểm quyền). Link cũ `#/kpi-daily`, `#/kpi-daily?view=month`, `#/kpi-monthly`, `#/cost-meal` tự chuyển sang tab. |
| (b) | Menu Điều hành | **Bảng điều hành · Phê duyệt · Trung tâm Agent** – thay thứ tự D-109 và D-138 (a). |
| (c) | Bộ lọc chung | Một thanh lọc cho cả 3 tab: **ô ngày mở lịch** (bỏ combobox 10 ngày) + nút ◀ ▶ một ngày + nút "Hôm nay" · Ca · Chi nhánh (ngữ cảnh chung). Chọn được mọi ngày đã qua, tối đa **hôm nay + 7**. |
| (d) | Mặc định | **Mỗi lần mở từ menu = hôm nay** (không giữ ngày lần trước). Chuyển tab giữ ngày / ca đang chọn. Link có `?date=` (cảnh báo, bot) mở đúng ngày đó. |
| (e) | Tab Chỉ số kinh doanh | Giữ công tắc Theo ngày / Theo tháng; mốc = ngày đang chọn: 30 ngày kết thúc tại ngày chọn / 12 tháng kết thúc tại tháng của ngày chọn; áp chi nhánh. |
| (f) | Tab Giá vốn & lãi gộp | Tháng = tháng của ngày đang chọn (bỏ nút ◀ ▶ tháng riêng); giữ 3 tab con; "Xu hướng theo ngày" tô đậm ngày chọn. API `MealCost/GetMargin` / `GetList` thêm tham số chi nhánh (chỉ API, không đổi bảng). |
| (g) | Ca | 2 tab Chỉ số và Giá vốn không chia theo ca → ô Ca **mờ đi** + ghi chú "Không chia theo ca"; tab Tổng quan áp ca như hiện nay. |

ROADMAP: UI-6.52 (làm trước AI-21).

## D-140 – Tab "Kết quả kinh doanh" trong Bảng điều hành thay file Report_YYYYMM (2 lớp số Tạm tính Delicare / Chính thức AMIS) (anh chốt 2026-11-28)

Nguồn: `Delicare-Share\DB\Report_202608_sent.xlsx` (báo cáo KQKD quản trị tháng do kế toán dựng từ sổ MISA; **không đưa file vào repo** – số liệu tài chính thật, như D-129). Chat đã rà: 8 thẻ chỉ số so tháng trước, nhận xét, bảng quý, 12 biểu đồ 12 tháng, NVL 16 nhóm + Pareto, cơ cấu GVHB, KQKD chi tiết tháng / lũy kế, doanh thu theo bữa / khách.

| Mục | Nội dung | Quyết định |
|---|---|---|
| (a) | Vị trí | **Tab thứ 4 "Kết quả kinh doanh"** trong Bảng điều hành (`dash-exec?tab=pl`, bổ sung D-139); tháng = tháng của ngày đang chọn; so tháng trước + cùng kỳ; ô Ca mờ như D-139 g. Mục quyền ẩn `dash-pl`: Xem **CEO, COO, FIN-IT, FIN-ACC** (tab + API theo quyền). |
| (b) | Hai lớp số | **Tạm tính (Delicare)** cho tháng chưa khóa kỳ, cập nhật hằng ngày; **Chính thức (AMIS)** khi đã nhập sổ AMIS của tháng (thường sau khóa kỳ ACC-4). Mỗi thẻ / bảng ghi rõ lớp đang hiện; có công tắc xem lớp kia để so. Số chính thức là số AMIS (D-131 l). |
| (c) | Phần Delicare tự tính | Doanh thu theo khách × bữa (bảng kê đã xác nhận, chưa xác nhận thì từ đơn × đơn giá hợp đồng, ghi "chưa xác nhận"); số suất; NVL theo **nhóm nguyên liệu** (xuất kho × giá lô) + Pareto + so tháng trước; bao bì (ACC-6); %NVL / DT; lãi gộp theo NVL (dùng chung tính toán tab Giá vốn – không viết logic thứ hai). |
| (d) | Phần lấy từ AMIS | Nhân công trực tiếp, điện, nước, gas, khấu hao, chi phí bán hàng (641), QLDN (642), thu nhập / chi phí khác (711 / 811), bảng cân đối (ROA / ROE). Nhập **Excel sổ AMIS** hằng tháng (sổ chi tiết 511, 621, 622, 627, 641, 642, 711, 811 + BCĐKT – đúng mẫu anh đang xuất), dùng lại cơ chế nhập của Đối chiếu AMIS (ACC-8); API khi ACC-7 xong. Phân loại khoản mục theo **bảng quy tắc cấu hình** (tài khoản + từ khóa diễn giải → khoản mục, như sheet Ref), sửa được trên màn, dòng chưa phân loại hiện riêng để kế toán gán. |
| (e) | Lưu số | **Không thêm bảng / cột:** mỗi dòng KQKD là một chỉ tiêu `KpiMetricDefinition` (mã `PL_*`) lưu `KpiMonthlySnapshot` theo tháng; lớp tạm tính / chính thức phân biệt bằng mã (vd `PL_EST_*` / `PL_AMIS_*`) nếu bảng không có cột nguồn. Bảng quy tắc phân loại lưu cấu hình sẵn có (`BusinessRules` / file cấu hình). Không đủ chỗ lưu → ghi GAP PROPOSED chờ anh, không tự đổi cấu trúc. |
| (f) | Sửa tên / cách tính so với file | "Lợi nhuận ròng" → **Lợi nhuận trước thuế**; "Chi phí cố định" → **Chi phí bán hàng & quản lý**; "Bữa sáng" trong NVL → nhóm **Đồ ăn sáng mua sẵn**; ROA / ROE ghi rõ "theo tháng" (kèm số quy năm); một đơn vị hiển thị (trđ, 1 chữ số thập phân), số đầy đủ khi rê chuột. |
| (g) | Gộp khách | Hiện theo khách; gộp nhóm (SGC, Vinalpha, Vin) bằng cơ chế sẵn có nếu có (nhóm khách / điểm giao / ParentId). Nếu `Customer` chưa có cách gộp → **GAP-RPT-01 PROPOSED** (`Customer.ParentCustomerId`) chờ anh duyệt, không tự thêm. |
| (h) | Nhận xét | Tự sinh theo quy tắc (tăng / giảm so tháng trước, giá vốn tăng nhanh hơn DT, 3 nhóm chi phí tăng mạnh nhất); để Vivi viết sau (AI). |
| (i) | Lịch sử | Nhập lại 01 – 08/2026 từ dữ liệu sổ trong các sheet ẩn của file (DTKH, GVHB, DTBH, CP, TNK, Raw BCD) bằng công cụ nhập một lần, để có ngay xu hướng 12 tháng. |
| (j) | Thứ tự | Đợt 1 (c) → Đợt 2 (d, e, i) → Đợt 3 (h). Làm sau UI-6.52, **trước AI-21**. |

ROADMAP: RPT-1 (RPT-1.1 … 1.4).

## GAP-INT-05 – Kênh Zalo khách / NCC: phần còn thiếu sau AI-19, UI-6.51 – ghi chú thảo luận (PROPOSED – CHỜ THẢO LUẬN, 2026-11-28)

> Anh yêu cầu ghi lại để thảo luận sau, **chưa chốt**. Mọi đề xuất dựa trên kiến trúc đang có, không thêm bảng / cột (thiếu chỗ lưu thì ghi rõ để anh duyệt). Giá / gói Zalo, Viber là số tra cứu 11/2026 – kiểm lại khi làm.

**Đã có (không làm lại):**
- **AI-19 (D-133 đợt 4, D-06 / QĐ-149):** kênh `ZALO_OA` (bot `ZALO_KH`, **mặc định tắt tới khi có OA thật**) trong `AppDelicare.Messaging/Channels/Zalo` – webhook `/zalo/` kiểm chữ ký, gửi tin tư vấn (CS) trong khung tương tác, token OA mã hóa trong `ConfigJson`. Liên kết: `CustomerContact.UserId` → tài khoản `CUSTOMER`; KD cấp **mã liên kết** ở Khách 360 (72 giờ), khách gửi mã cho OA → `UserExternalIdentity` kênh ZALO. Hội thoại cú pháp số 0–6 (không lưu trạng thái, QĐ-151), câu tự do → Hermes CSKH. Ghi của khách = `propose_portion_confirm` / `propose_shortage_report` / `propose_complaint` → `AGENT_WRITE`, nhân viên có quyền xác nhận (QĐ-150). Khách chỉ thấy dữ liệu của chính mình.
- **UI-6.51 (D-137 d):** PO đã duyệt tự gửi 15:00 qua kênh `SUPPLIER_EMAIL` / `SUPPLIER_ZALO` (bản PDF, QR UI-6.50); không kênh / lỗi → "Chờ gửi NCC" + bot báo Mua hàng.
- **Chưa làm (PROGRESS AI-19):** tin chủ động ngoài khung tương tác (mẫu ZBS) → **nhắc khách chưa chốt 19:00** (AGENTS §2) chưa có; chưa thử với OA thật.

| # | Chủ đề | Ghi nhận | Đề xuất của chat (chưa chốt) – theo kiến trúc hiện tại | Phương án khác |
|---|---|---|---|---|
| (1) | Tin chủ động ngoài 48 giờ + nhắc 19:00 | Zalo: tin tư vấn trong 48 giờ kể từ tương tác cuối miễn phí; từ 01/01/2026 ZNS + tin UID gộp thành **ZBS Template** (gửi theo SĐT, mẫu Zalo duyệt, tính phí). API OA chỉ mở từ gói **Tăng trưởng** (4 gói từ 01/06/2026). | Thêm vào `ZaloChannel` chính sách gửi đã nêu ở BOT_SOURCE §8 (khung 48 giờ / mẫu ZBS): còn khung → tin CS; hết khung → mẫu ZBS ngắn mở lại hội thoại. Nhắc 19:00 = job sẵn có + `OutboundMessage` mẫu trung tính (D-62 c), lọc khách chưa chốt. Khách chốt hằng ngày → khung gần như luôn mở. | Chỉ gửi khi còn khung (khách im lặng > 48 giờ không được nhắc). |
| (2) | Nút bấm thay cú pháp số | Khách / NCC e ngại thao tác lạ; cú pháp số dễ gõ nhầm. | Formatter kênh Zalo vẽ cùng mẫu tin thành **nút tương tác của OA** (vd. "Mai 29/11 ca Trưa dự kiến 450 suất" [Đúng 450] [Sửa số] [Nghỉ]) + **menu cố định OA**; nút gửi về đúng lệnh số 0–6 đang có → không đổi `CustomerChannelService`, vẫn không lưu trạng thái. | Giữ cú pháp số. |
| (3) | Khách / NCC sợ link lừa đảo | Anh: gửi link qua Zalo khách / NCC rất cảnh giác. | **Không gửi link** trong tin cho khách / NCC: thao tác bằng nút trong chat OA; OA **xác thực doanh nghiệp**, tên trùng hợp đồng; hợp đồng + chân PDF ghi quy ước *"Delicare không gửi link, không xin OTP, không yêu cầu chuyển tiền qua Zalo"*. Mã liên kết KD cấp (AI-19) giữ nguyên, KD đưa **trực tiếp / qua điện thoại**. QR OA in trên hợp đồng / phiếu giao để khách tự tìm đúng OA. QR trên PDF PO (UI-6.50) ghi rõ "dành cho nhân viên nhận hàng Delicare". | Link thao tác + OTP (khách e ngại; D-136 c chưa có OTP). |
| (4) | Ai được chốt phía khách | AI-19: mọi người liên hệ đã liên kết đều đề xuất được (nhân viên vẫn xác nhận). | Giữ; nếu cần giới hạn "người chốt suất" → cờ ở `CustomerContact` – **chưa có cột** (anh duyệt) hoặc tạm JSON `Customer.ExternalData` (danh sách Id người liên hệ được chốt). | Không giới hạn (nhân viên xác nhận là đủ). |
| (5) | Nhóm Zalo cá nhân đang dùng (mỗi khách / NCC một nhóm) | Hệ thống không đọc / ghi nhóm của tài khoản cá nhân một cách chính thức; thư viện không chính thức đăng nhập Zalo cá nhân: **không dùng** (vi phạm điều khoản, dễ bị khóa). Zalo có GMF (nhóm do OA lập) – chưa rõ đưa OA vào nhóm có sẵn, đọc tin nhóm, chi phí. | Giữ nhóm để trao đổi. Khách vẫn nhắn trong nhóm → KD chuyển tiếp nội dung cho agent SALES (bot Trợ lý / Chat với agent – D-138 f) → `propose_order_change` (AI-10) → Phê duyệt › Lệnh của agent; không cần kênh mới. Nhóm nên do **tài khoản Zalo công ty** lập (hoặc trưởng KD làm phó nhóm). GMF: hỏi Zalo, thử 2–3 khách lớn sau go-live. | Bắt buộc chuyển sang OA / nhóm GMF. |
| (6) | Gửi kèm file (anh: phải có file PO / danh sách suất, không chỉ tin) | NCC đã có PDF PO (UI-6.50 / 6.51). Khách: chưa có file gửi qua Zalo. Zalo OA có API tải file + gửi tin file. | Mỗi lần gửi = **tin tóm tắt + file + nút**. `ZaloChannel` thêm gửi tin file (tải lên Zalo rồi gửi); `OutboundMessage.PayloadJson` mang mã tài liệu + mã băm (không thêm cột); file lưu tab **Tài liệu** của chứng từ (`CommonRegistry` đính kèm). Loại: PO (NCC – có sẵn), **danh sách suất ngày mai** theo điểm giao → ca → món / lựa chọn (D-74) – Claude Code kiểm đã có mẫu in chưa, chưa có thì dùng khuôn in sẵn có; biên bản giao / đối soát; thực đơn tuần. **PDF mặc định**; Excel danh sách suất khi khách yêu cầu (đánh dấu ở hồ sơ khách – `Customer.ExternalData`). | Chỉ tin, không file; hoặc gửi cả PDF + Excel cho mọi khách. |
| (7) | Gửi lại khi thay đổi | – | Đánh **số bản** ("thay bản 1"), số bản trong `PayloadJson` + AuditChange; nút của bản cũ hết hiệu lực (lệnh nhận kèm số bản, khác bản hiện tại → "đã có bản mới"). | Chỉ báo thay đổi bằng tin. |
| (8) | File có giá / tên nhân viên của khách | – | Chỉ gửi **1:1** cho người liên hệ đã liên kết (đúng mô hình AI-19), không vào nhóm; người đó tự chuyển tiếp. Bot của KD có nút **📎 Lấy file** cho khách làm việc qua nhóm. | Cho gửi vào nhóm. |
| (9) | Viber | Bot mới phải xin Viber duyệt (không cam kết), phí duy trì ~100 EUR / bot / tháng + phí tin chủ động ngoài phiên 24 giờ; ít người dùng ở VN. | **Không làm**; nếu có khách lớn yêu cầu: thêm `Channels/Viber` cùng giao diện `IChannelSender` (kiến trúc đã cho phép). Nội bộ giữ Telegram. | Làm luôn. |

**Cần kiểm khi làm (Claude Code / anh):** kiểu nút / số nút tối đa của tin OA và mẫu ZBS (có nút mở lại hội thoại không); dung lượng / định dạng file OA nhận (PDF chắc chắn, Excel cần kiểm); bảng giá gói OA + ZBS hiện hành; **anh**: OA thật, xác thực doanh nghiệp, gói Tăng trưởng trở lên, đăng ký mẫu ZBS (cần thời gian duyệt) → bật kênh `ZALO_OA` đã làm ở AI-19.

**Điểm anh cần chốt khi thảo luận:** (1) chính sách ZBS + nhắc 19:00 · (2) nút + menu OA thay cú pháp số · (3) không gửi link, quy ước chống lừa đảo · (4) có giới hạn "người chốt suất" không (nếu có: cột mới hay JSON tạm) · (5) nhóm cũ qua KD → agent SALES · (6) file PDF mặc định + Excel theo yêu cầu · (7) đánh số bản · (9) không làm Viber.

## D-141 – Kho tài liệu & tri thức: lưu toàn bộ tài liệu doanh nghiệp, phân quyền theo từng thư mục; HDSD cho mọi người dùng (anh chốt 2026-11-28)

✅ **Anh chốt 2026-11-28** (chat tài liệu: "đồng ý thiết kế và phải có phân quyền rõ ràng, hướng dẫn sử dụng có thể cho all user nhưng các mục khác chỉ có những ai có quyền"). Mở rộng D-133 (f). Chi tiết: `AI_AGENT_ARCHITECTURE.md` §7.9. Task ROADMAP **AI-22**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Phạm vi | Kho lưu toàn bộ tài liệu doanh nghiệp: công văn đến / đi, biên bản họp giao ban, báo cáo, hợp đồng khách hàng / NCC / lao động, hồ sơ nhân viên, chứng từ kế toán gốc, hướng dẫn sử dụng, cùng tri thức (SOP, bài học, quyết định, đào tạo). |
| (b) | Hai tầng | **Lưu trữ** (file gốc + phiếu mô tả frontmatter) và **Tri thức**, chung thư mục `knowledge` (phương án B). Không bảng / cột mới; file không lưu trong DB. |
| (c) | Nguồn chuẩn | Số liệu luôn từ lõi / AMIS; kho giữ bản gốc và tri thức, không nhập lại số liệu (chứng từ kế toán: hạch toán ở AMIS – D-131). |
| (d) | Phân quyền | Mỗi thư mục / vùng = một mục `ObjectMenu` cấp 2 nhóm "Tri thức", cấp trên ma trận quyền cũ (D-31); **mặc định từ chối**; tìm kiếm lọc theo quyền (không lộ tiêu đề); tải file gốc cần `AllowExport`; xóa = chuyển Lưu trữ. |
| (e) | Ai xem | **Hướng dẫn sử dụng, Đào tạo, Nội quy nhân sự: mọi tài khoản nội bộ.** Các mục khác chỉ nhóm được cấp (gợi ý mặc định ở bảng §7.9, admin chỉnh trên màn phân quyền). |
| (f) | Vùng cá nhân | Hồ sơ nhân viên + hợp đồng lao động: chỉ Nhân sự (+ CEO). **PROPOSED – BA/PO CONFIRM:** quản trị IT (`IsAdmin`) cũng không tự thấy vùng cá nhân / BOD nếu chưa được cấp đích danh. |
| (g) | Agent | **Sửa 2026-11-28 → xem (k).** Quyền agent ∩ người hỏi; vùng cá nhân chỉ agent HR khi người hỏi có quyền; BOD chặn mặc định (`Knowledge:AgentCanReadBod = false`). |
| (h) | Nhật ký truy cập | Mọi lần xem / tải hợp đồng, chứng từ gốc, hồ sơ cá nhân, BOD đều ghi nhật ký (bảng có sẵn). |
| (i) | Đi kèm | Sổ công văn (số tự cấp D-63, giao người xử lý + hạn); biên bản họp → việc giao thành việc theo dõi; tab "Tài liệu" trên trang chi tiết khách / hợp đồng / NCC / nhân viên; nhắc hết hạn hợp đồng 30 ngày; nút "?" mở HDSD đúng màn. |
| (j) | Lưu giữ | `retain_until` trên phiếu mô tả (chứng từ kế toán: kế toán trưởng xác nhận số năm theo quy định); hết hạn chỉ nhắc, không tự xóa. Đồng bộ Obsidian máy cá nhân không gồm vùng cá nhân, BOD, chứng từ, hợp đồng. |
| (k) | Agent dùng kho làm kho tri thức (anh chốt 2026-11-28) | Agent đọc **nội dung** tài liệu ở cả hai tầng (bản chữ trích từ file gốc), không chỉ phiếu mô tả; trích nguồn bắt buộc; số liệu vẫn chỉ từ lõi. Trích chữ: Word / Excel bằng OpenXml (có sẵn); **PdfPig** cho PDF có lớp chữ (**anh duyệt thư viện mới**, ghim phiên bản); scan / ảnh do mô hình AI đọc một lần lúc tải lên (không áp cho vùng cá nhân / BOD). KNOW tóm tắt tài liệu mới vào phiếu mô tả. Chi tiết `AI_AGENT_ARCHITECTURE.md` §7.10. |
| (l) | Hướng dẫn sử dụng trên giao diện (anh duyệt mockup 2026-11-28) | Nút "?" mọi màn → ngăn bên phải cao bằng màn hình, nổi đè, 3 tab Các bước (có "Chỉ cho tôi") · Câu hỏi thường gặp · Hỏi Vivi; thư viện HDSD "Màn tôi dùng / Tất cả"; bản điện thoại tấm trượt. Mockup `docs/frontend-handoff/assets/ai-agent/Help`, `Guides`, `HelpMobile` – §7.11. |

## D-142 – Bot Trợ lý trên giao diện, quyền "Dùng bot Trợ lý" theo ma trận cũ thay `Agent:AskingGroups`; đưa Trợ lý AI lên staging / production (anh chốt 2026-11-28)

✅ **Anh chốt 2026-11-28** (chat tài liệu: "đồng ý theo đề xuất. tạo task cho claude code thực hiện"). Task ROADMAP **AI-23**, **AI-24**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Ai được hỏi bot Trợ lý | Mục quyền **"Dùng bot Trợ lý"** (`ai-bot-tro-ly`) trên ma trận quyền cũ (Xem = được hỏi, cả Telegram và chat web); **bỏ** cấu hình `Agent:AskingGroups` (gán quyền theo mã nhóm trong cấu hình – trái D-31). Seed mặc định Ban GĐ + trưởng bộ phận. |
| (b) | Giao diện | Tab **"Bot Trợ lý"** trong Trung tâm Agent: trạng thái, link + QR, bật / tắt, chỉ số lượt hỏi / bị từ chối, token chỉ hiện đã / chưa cấu hình. Trang tài khoản: khối "Bot Trợ lý" (Mở bot, QR, hướng dẫn liên kết). Nhật ký agent lọc theo kênh. |
| (c) | Liên kết | Một liên kết Telegram dùng chung cho bot VH, DH, Trợ lý (liên kết qua bot Vận hành – code đã tra mọi kênh TELEGRAM). |
| (d) | Bị từ chối | Mã lỗi rõ + câu tiếng Việt: chưa liên kết · chưa được cấp quyền · bot đang tạm dừng. |
| (e) | Triển khai | ToolGateway, volume `knowledge`, 3 container Hermes vào compose staging / production theo mẫu `messaging`; ToolGateway không mở ra ngoài; bộ bot Trợ lý TEST / PROD riêng; khóa sinh trên server, không commit. Máy dev: messaging cổng 5140 (5130 là ToolGateway). |

## D-143 – Câu hỏi nhanh và bản tin không qua AI (0 token); AI chỉ cho câu hỏi tự do / "Phân tích thêm" / việc cần suy luận (anh chốt 2026-11-28)

✅ **Anh chốt 2026-11-28** (chat tài liệu: "đây chính là cơ chế tôi cần để tối ưu chi phí … dựng sẵn các câu hỏi và kịch bản trả lời cho từng agent"). Task ROADMAP **AI-25**. Nguồn dựng sẵn: `app-delicare-agents/QUICK_FORMAT.md`, `app-delicare-agents/<MÃ>/quick.yaml` (72 câu / 13 agent), `app-delicare-agents/ban-tin.yaml` (5 bản tin).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Hai đường | **Câu hỏi nhanh** (biết trước cách lấy câu trả lời): máy chủ chạy thẳng công cụ + mẫu trình bày, **0 token**, trả ngay, quyền của chính người hỏi. **Chat tự do**: qua Hermes + mô hình AI (quyền agent ∩ người hỏi). |
| (b) | Phân tích thêm | Dưới kết quả hỏi nhanh có nút "Phân tích thêm" – chỉ khi người dùng bấm mới gửi kết quả cho AI (tính token). |
| (c) | Bản tin | Bản tin sáng / chiều Ban GĐ, kho 05:30, bếp đầu ca, nhắc chốt suất 19:00 do `AppDelicare.Job` dựng từ câu nhanh theo mẫu, gửi qua bot; người nhận theo mục quyền `ai-ban-tin-*` trên ma trận cũ. Nhận xét AI cuối tin tắt mặc định (`Agent:BriefingAiComment = false`). |
| (d) | Lịch Hermes | Mọi việc báo cáo / nhắc theo giờ chuyển sang Job (mẫu, 0 token); sự kiện mỗi 5′ do Job gửi cảnh báo theo mẫu, AI chỉ khi bật `Agent:EventAiAnalysis`. Hermes chỉ còn việc cần suy luận (KNOW gộp nhật ký, rà SOP, tóm tắt tài liệu). |
| (e) | Bot Telegram | Câu nhanh có trên bot Vận hành / Điều hành (vốn không dùng AI) ở mục "Hỏi nhanh"; bot Trợ lý dành cho câu hỏi tự do. |
| (f) | Đo lường | Tab Sử dụng & chi phí tách Hỏi nhanh / Chat AI / Theo lịch + ước tính tiết kiệm. |
| (g) | Bảo trì | Thêm / sửa câu nhanh = sửa `quick.yaml` (review PR), không sửa code; test chặn công cụ sai, id trùng, lệnh ghi, màn không tồn tại. |

## D-144 – Màn Cấu hình menu dạng cây thư mục thu gọn theo nhóm; gom thay đổi lưu một lần; sửa lỗi tab Trung tâm Agent hiện ngoài menu (anh chốt 2026-11-29)

✅ **Anh chốt 2026-11-29** (chat tài liệu: duyệt mockup "Cấu hình menu (thiết kế lại)", "đồng ý. tạo task cho claude code thực hiện"). Mockup: `docs/frontend-handoff/assets/menu-config/Main.dc.html`. Task ROADMAP **UI-6.53**.

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Bố cục | Màn `adm-objectmenu` 3 tab: **Cây menu** (mặc định) · Danh sách (bảng cũ) · Lịch sử thay đổi (`AuditChange`). |
| (b) | Cây | 3 cấp nhóm › màn › tab của màn; mở / thu từng nhóm và từng màn có tab, Mở hết / Thu gọn hết; tìm không dấu; lọc Tất cả / Đang hiện / Đang tắt / Tab – mục quyền; tab hiện nhãn "Tab của màn · không lên menu". |
| (c) | Thao tác | Kéo thả trong nhóm / sang nhóm khác + ▲▼; bỏ popup Chuyển nhóm; khung chi tiết bên phải (tên, tên ngắn, nhóm, biểu tượng, hiện / tắt, đường dẫn chỉ đọc, số nhóm quyền, xem trước nhóm). |
| (d) | Lưu | Gom mọi thay đổi thành bản nháp, thanh "N thay đổi chưa lưu", Hoàn tác / Lưu một lần trong một giao dịch. |
| (e) | Dữ liệu | Chỉ cột có sẵn của `ObjectMenu`; không đổi `MetaLink`; seed không ghi đè thứ tự admin đã chỉnh. |
| (f) | Lỗi kèm | `core/app.js` vòng dự phòng thêm màn `extra` vào sidebar admin phải bỏ mục thuộc `CHILD` – 5 tab Trung tâm Agent không còn hiện ngoài menu (UI-6.53.0, làm ngay). |

## D-145 – Màn Phê duyệt: duyệt ngay trên dòng, chi tiết mở tại chỗ (mặc định ẩn), duyệt hàng loạt mọi loại; sửa lỗi 500 duyệt tài khoản (anh chốt 2026-11-29)

✅ **Anh chốt 2026-11-29** (chat tài liệu: "bỏ mục nội dung hiển thị bên trái … có tùy chọn xem chi tiết … show thêm nội dung ngay bên dưới … mặc định thì ẩn đi"; duyệt mockup "Phê duyệt (thiết kế lại)"). Mockup `docs/frontend-handoff/assets/apr-ui-2/`. Task ROADMAP **APR-UI-2**. **Thay một phần D-81** (APR-UI-1: ngăn xem nhanh bên phải, duyệt hàng loạt chỉ dòng `canBulk`).

| # | Điểm | Đã chốt |
|---|---|---|
| (a) | Bố cục | Bỏ ngăn xem nhanh bên cạnh; danh sách toàn chiều rộng; mỗi dòng có Xem chi tiết ▾ · Từ chối · Duyệt. |
| (b) | Chi tiết | Mở ngay dưới yêu cầu, mặc định ẩn: lý do, cảnh báo, thông tin chính, dòng chi tiết, thay đổi, ý kiến, mở chứng từ. |
| (c) | Ô chọn | Chỉ để duyệt / từ chối nhiều một lần; có Chọn tất cả theo bộ lọc; thanh cố định đáy màn khi đã chọn. |
| (d) | Hàng loạt | Mọi loại (thay giới hạn `canBulk`); yêu cầu có cảnh báo phải xác nhận "đã xem"; máy chủ kiểm lại quyền + quy tắc từng yêu cầu, báo kết quả từng dòng; loại bị cấm hàng loạt vì lý do nghiệp vụ khai cờ trên handler. |
| (e) | Lỗi 500 | Duyệt tài khoản lỗi do `FK_Employee_Person` (khóa ngoại di sản trên DB dev, không có trong DDL chuẩn) + thứ tự lưu của EF → sửa code: lưu Person trước trong cùng giao dịch; không xóa khóa ngoại; liệt kê khóa ngoại di sản thành GAP để anh quyết. |

## D-146 – Bộ tài khoản UAT theo vai trò: 19 nhóm chuẩn, mỗi nhóm 1 tài khoản gắn 1 nhân viên [UAT] + khách lẻ, dữ liệu chờ xử lý cho 5 luồng liên phòng (anh chốt 2026-11-29)

| Mục | Nội dung | Quyết định |
|---|---|---|
| (a) | Nhóm quyền | Dùng **19 nhóm chuẩn** MENU-5 (`MENU5_MATRIX.md`): CEO, CEO-PMO, COO, OPS-PLAN, OPS-SCM, OPS-WH, OPS-SCM-HEAD, OPS-KIT, OPS-LOG, OPS-POS, OPS-MNT, SAL-SALES, SAL-CON, SAL-HEAD, SAL-CS, FIN-ACC, FIN-HR, FIN-IT, QA. Không tạo nhóm mới; thiếu trên DB nào thì chạy seed / quy trình D-134. Không đổi cấu trúc bảng. |
| (b) | Tài khoản | Mỗi nhóm đúng **1 tài khoản `uat.<mã nhóm viết thường>`** (vd `uat.ops-wh`), chỉ thuộc nhóm đó. **Dùng lại** 17 tài khoản `uat.*` đang có (không tạo trùng), thêm `uat.ops-mnt`, `uat.sal-con`. Tài khoản lạ `uat.*` khác (vd `uat.kit`, `uat.sal`) → khóa, không xóa. |
| (c) | Nhân viên giả lập | 19 nhân viên nhãn **[UAT]**, mã `NV-UAT-01…19`, tên tiếng Việt giả, đúng `OrganizationUnit` + chức vụ theo ORG_STRUCTURE §1 (vd OPS-WH → OPS-SCM / Thủ kho, QA → QA-PROC); SĐT giả không trùng (`PhoneMatcher` khớp duy nhất), email `uat.<mã>@delicare.test`; gắn **Person + Employee + User (`AccountType` nhân viên)** theo D-82; không liên kết Telegram sẵn. |
| (d) | Trưởng đơn vị + duyệt | Gán trưởng: `uat.ceo` (công ty), `uat.coo` (khối Vận hành), `uat.sal-head` (khối Kinh doanh), `uat.ops-scm-head` (Mua hàng & Kho), `uat.fin-acc` (Kế toán), `uat.fin-hr` (HC-NS), `uat.qa` (khối QA) – không ghi đè trưởng thật đã có của đơn vị (chỉ gán khi trống, còn lại ghi trong UAT_ROLES). Mọi loại duyệt trong Approvers5 phải ra được ít nhất 1 tài khoản UAT; người gửi ≠ người duyệt (D-79 a5). |
| (e) | Ca làm | Xếp ca tuần hiện tại + tuần sau cho 19 nhân viên UAT (ca hành chính; OPS-KIT, OPS-WH, QA, OPS-LOG theo ca bếp) để thử chấm công, nghỉ, đổi ca. |
| (f) | Khách lẻ | Thêm `uat.khachle` – tài khoản khách lẻ (RETAIL-2), có 1 địa chỉ giao giả; không gắn nhân viên. |
| (g) | Dữ liệu chờ xử lý | Trên nền REAL-1, tạo sẵn chứng từ **đang chờ đúng vai trò** cho 5 luồng: (1) đơn → chốt → sửa sau chốt chờ SAL-HEAD; (2) kế hoạch SX chờ COO; (3) đề nghị mua chờ OPS-SCM-HEAD → PO chờ COO / CEO (≥ 50 tr); (4) phiếu nhận hàng chờ thủ kho + kiểm tra hàng nhập chờ QA; (5) mẻ nấu → đóng gói → chuyến giao chờ OPS-LOG; thêm đơn nghỉ chờ FIN-HR, tài khoản chờ FIN-IT, đơn khách lẻ chờ xác nhận. Tạo **qua API** (đủ bước duyệt như REAL-1), nhãn [UAT]. |
| (h) | Mật khẩu | **Không ghi vào repo / tài liệu.** Script đọc mật khẩu từ biến môi trường `UAT_PASSWORD` lúc chạy; bắt đổi mật khẩu lần đầu = tắt cho tài khoản UAT. Claude Code báo anh mật khẩu ngoài repo. |
| (i) | Cách chạy | `tools/uat/` (Node như `tools/real1`): `--dry-run` mặc định, `--yes` chạy thật, chạy lại = 0 thay đổi; DB dev + server test (biến `UAT_API`); **tự chặn nếu môi trường Production**. |
| (j) | Tài liệu | `docs/claude/UAT_ROLES.md`: mỗi vai trò – tài khoản, nhân viên, đơn vị, menu phải thấy / không được thấy (từ MENU5_MATRIX), việc duyệt, chứng từ chờ sẵn, luồng cần thử (link mục `UAT_CHECKLIST.md`). |

ROADMAP: UAT-ROLE-1.

## D-147 – Chat test UAT qua trình duyệt: tắt mã xác nhận chỉ ở Development + localhost; mật khẩu UAT để trong tệp cục bộ không commit cho chat đọc (anh chốt 2026-11-29)

Bối cảnh: chat (Claude) test toàn bộ thao tác người dùng bằng trình duyệt với 20 tài khoản UAT (UAT-RUN-1). Hai cản trở: (1) trang đăng nhập có **mã xác nhận** 4 ký tự – chat không được phép tự nhập mã xác nhận; (2) mật khẩu UAT do Claude Code tự sinh (`UAT_PASSWORD`), anh không giữ.

| Mục | Nội dung | Quyết định |
|---|---|---|
| (a) | Mã xác nhận | Thêm cấu hình `Auth:CaptchaEnabled` (mặc định **true**). Chỉ được tắt khi **đồng thời**: môi trường `Development` + yêu cầu đến từ localhost (127.0.0.1 / ::1). Staging / Production / máy khác: luôn bật dù cấu hình ghi false (kiểm ở máy chủ, không chỉ ẩn ô trên FE). Tắt bằng `appsettings.Development.local.json` (đã trong `.gitignore`), không sửa `appsettings.json` / `appsettings.Development.json` dùng chung. FE: API trả cờ `captchaRequired`; false thì ẩn ô Mã xác nhận. |
| (b) | Mật khẩu UAT | Giữ mật khẩu UAT hiện tại (hoặc đặt lại bằng `setup-roles`), ghi vào **`tools/uat/uat.local.env`** (mẫu `*.local.env` đã trong `.gitignore`) dạng `UAT_PASSWORD=…`; script `tools/uat/*` đọc tệp này nếu biến môi trường trống. **Không commit, không ghi vào tài liệu / PROGRESS / tin nhắn.** Chat đọc tệp này để đăng nhập, không lặp lại mật khẩu ở bất kỳ đâu. Chỉ dùng cho tài khoản `uat.*` trên DB dev. |
| (c) | Phạm vi test của chat | Chỉ `http://localhost:4200` (DB dev); dữ liệu chat tạo gắn nhãn [UAT]; thao tác gửi / duyệt / xóa chỉ trên dữ liệu [UAT]; kết quả là báo cáo lỗi + đề xuất, anh duyệt mới thành task. |
| (d) | Chạy song song | Claude Code tiếp tục task còn lại trên nhánh riêng; **khởi động lại ứng dụng UAT (`start-uat.ps1`) chỉ sau khi gộp `main`**, cập nhật commit đang chạy trong `UAT_ENV.local.md` (chat ghi commit vào từng lỗi). |

ROADMAP: UAT-PREP-1.

## D-148 – Bố cục lại tab "Kết quả kinh doanh" (Bảng điều hành): 5 khối gọn thay 9 khối xếp chồng (anh chốt 2026-11-29)

Mockup chuẩn: `docs/frontend-handoff/assets/rpt-2/index.html` (mở trực tiếp bằng trình duyệt, số mẫu tháng 08/2026). Chỉ đổi **giao diện** `modules/rpt.js` + CSS; API `Dashboard/GetPl`, `GetPlReport`, nhập sổ AMIS, quy tắc, xuất Excel / PDF giữ nguyên (thêm trường nếu thiếu, không đổi bảng).

| Mục | Quyết định |
|---|---|
| (a) Thanh điều khiển | Một hàng duy nhất: tiêu đề "Kết quả kinh doanh · tháng MM/yyyy" + mô tả so sánh · chuyển **Chính thức · AMIS / Tạm tính áp cho cả tab** (thẻ, bảng, xu hướng, chi tiết) · nhãn trạng thái kỳ / sổ AMIS · nút **"Thao tác ▾"** gom Nhập sổ AMIS (chỉ quyền Nhập), Xem số AMIS tháng, Quy tắc phân loại, Xuất Excel, In PDF (theo quyền). |
| (b) 6 thẻ chỉ số | Doanh thu · Giá vốn hàng bán · Lợi nhuận gộp · CP bán hàng & quản lý · Lợi nhuận trước thuế · Biên LN trước thuế; mỗi thẻ: giá trị (trđ), **đường 12 tháng thu nhỏ**, ± so tháng trước và cùng kỳ (màu theo tốt / xấu: chi phí tăng = đỏ; biên tính theo điểm %). Lớp Tạm tính: DT · NVL · Lãi gộp theo NVL · % NVL / DT · Bao bì · Số suất. **Bỏ 12 biểu đồ nhỏ.** |
| (c) Báo cáo KQKD một bảng | Cột: Chỉ tiêu · Tháng · % DT · Tháng trước · ± so tháng trước · Lũy kế năm · % DT (**bỏ nút Tháng / Lũy kế**). Dòng tổng đậm, LN trước thuế tô nổi; ▸ mở chi tiết khoản mục (kèm số tài khoản) ở Giá vốn, CP bán hàng & quản lý, Thu nhập / chi phí khác; nút "Mở tất cả / Thu gọn". ROA / ROE ở chân bảng (theo tháng + quy năm). Lớp Tạm tính: bảng rút gọn các chỉ tiêu Delicare có. |
| (d) Cột phải | 3 khung: **Nhận xét tháng** (comments RPT-1.4) · **Đối chiếu số liệu** (checks) · **Cơ cấu giá vốn** (thanh 100 % + 6 khoản lớn). |
| (e) Xu hướng | **Một biểu đồ Chart.js**: cột Doanh thu + cột GVHB (trục trái) + đường LN trước thuế (trục phải); nút **Giá trị / Tỷ lệ** (3 đường: biên LN gộp, % CP BH&QL / DT, biên LNTT) và **12 tháng / Theo quý** (**thay bảng theo quý**; quý thiếu tháng ghi "(n th)"). Tooltip số đầy đủ. |
| (f) Phân tích chi tiết dạng tab | **Doanh thu theo khách** (gộp nhóm; thanh cơ cấu bữa trong dòng, suất, doanh thu, % tổng, ± tháng trước, nhãn "chưa xác nhận") · **Nguyên vật liệu theo nhóm** (thanh tháng này / tháng trước, ±, % lũy kế Pareto, ngoài 80 % làm mờ; nút "Xem 12 tháng" mở bảng 12 tháng dạng màu nhiệt trong hộp thoại) · **Cơ cấu giá vốn** (bảng khoản mục + thanh %). Bỏ biểu đồ tròn doanh thu theo bữa và khối ghi chú AMIS cuối trang (đưa thành gợi ý trong thẻ "Chờ số AMIS"). |
| (g) Hiển thị | Màn 1440 thấy trọn khối a–c không cuộn; 390 px: thẻ 2 cột, bảng cuộn ngang, cột phải xuống dưới. Giữ quy ước D-140 f (tên chỉ tiêu, đơn vị trđ 1 chữ số, số đủ khi rê chuột). |

ROADMAP: RPT-2.

## D-149 – Màn "Kế hoạch mua" gộp màn Tính nhu cầu nguyên liệu: việc hôm nay trước, toàn cảnh 7 ngày sau, giải thích lịch tự động; đổi / chia nhà cung cấp ngay trên màn (anh chốt 2026-11-29)

Bối cảnh: anh thấy màn `scm-requirement` khó dùng – 2 tab cùng tính nhu cầu (Kế hoạch mua 7 ngày D-137 và Tính nhu cầu theo ngày sản xuất – MRP cũ) khác mốc ngày / nguồn đơn / cách lập đề nghị; 5 nút hành động; lịch tự động không hiện; hạn đặt không hiện; 6 trạng thái. Mockup chuẩn: `docs/frontend-handoff/assets/purchase-plan-2/index.html` (mở bằng trình duyệt, số mẫu). **Lõi tính (PurchasePlan, MrpJob, job 14:00 / 15:00 / 20:15 / 20:30) giữ nguyên.**

| Mục | Quyết định |
|---|---|
| (a) Một màn | Tên menu / tiêu đề "Kế hoạch mua" (giữ route + quyền `scm-requirement`). **Bỏ tab "Tính nhu cầu theo ngày sản xuất"** khỏi giao diện; chức năng còn cần (xem món / suất / nguyên liệu theo ngày sản xuất, **In phiếu trước sản xuất**, Tính bổ sung) chuyển vào **khung bên phải mở khi bấm tiêu đề cột ngày**. Nút "Tính nhu cầu" tay bỏ (job đã tính); API MaterialRequirement giữ cho job / bot. |
| (b) Dải lịch tự động | Đầu màn: 14:00 tính + lập đề nghị phần đến hạn · 15:00 gửi NCC · 20:00 khóa đơn · 20:15 tính lại · 20:30 bù thiếu ngày mai – mỗi mốc: đã chạy ✓ (kết quả ngắn) / lỗi ! (vd 1 PO gửi Zalo lỗi) / sắp tới / chờ; lấy từ nhật ký job sẵn có. |
| (c) 4 trạng thái | 🔴 **Cần làm** (phải đặt hôm nay + quá hạn) · 🟡 **Đang xử lý** (chờ duyệt + tự duyệt chờ gửi NCC) · 🟢 **Đã đặt** · ⚪ **Chưa tới hạn**; 4 thẻ đếm bấm để lọc + thẻ tiết kiệm thay thế. |
| (d) Tab "Việc hôm nay" (mặc định) | Nhóm Quá hạn / Phải đặt hôm nay / Đang xử lý; dòng: nguyên liệu (nhãn thay thế), số lượng, ngày cần, **hạn đặt**, NCC (bấm để đổi / chia), **nguồn số liệu** (● đơn chốt · ◐ đơn xác nhận · ○ dự báo), ước tính tiền, nút **Đặt ngay** / **Cách tính**. Điện thoại: chỉ tab này. |
| (e) Tab "Toàn cảnh 7 ngày" | Ma trận nguyên liệu × ngày cần hàng; ô: số lượng + "đặt trước dd/mm" hoặc trạng thái + nguồn số liệu; cột nguyên liệu ghi "NCC giao trước n ngày"; lọc theo trạng thái. |
| (f) Cách tính | Hộp thoại các bước (công thức → thay thế → trừ hàng đã có → nhà cung cấp → kết quả), nút **"? Cách tính"** đầu màn giải thích 5 dòng. Nút đầu màn chỉ còn: ? Cách tính · Đặt phần hôm nay · ⋯ (Tính lại ngay, Thời gian NCC giao, link Đề nghị mua / Đơn mua). |
| (g) Đổi / chia NCC | Mở từ tên NCC (✎) ở Việc hôm nay hoặc bước Nhà cung cấp trong Cách tính. Danh sách **mọi NCC có giá còn hiệu lực trong Bảng giá NCC** cho nguyên liệu (kể cả chưa chia; giá, mức mua tối thiểu, ưu tiên); chọn nhanh "Chỉ NCC X" / "Chia đôi" / nhập %; hiện số lượng + tiền từng NCC, cảnh báo **dưới mức tối thiểu**, tổng phải 100 %; lý do bắt buộc. Phạm vi: **Chỉ lần này** = `PurchasePlan/OverrideSplit` cho ngày cần (đề nghị cần Trưởng mua hàng duyệt như D-137; PO chưa gửi NCC → hủy và lập lại; đã gửi → báo hủy ở màn Đơn mua) · **Từ nay về sau** = ghi `SupplierMaterial.AllocationPct` (quyền sửa Bảng giá NCC; ghi `AuditChange`; đơn đã lập không đổi). |
| (h) Dữ liệu | Không thêm bảng / cột (`AllocationPct` có từ D-137 g). `OverrideSplit` mở rộng nhận NCC chưa có tỷ lệ + tham số `scope once | always`. |

ROADMAP: UI-6.54.

## PORTAL-CONTENT-1 – Nội dung trang khách lẻ sửa trên màn quản trị (anh duyệt 2026-12-08: "được hay làm đi")
- **PORTAL-CONTENT-2 (2026-12-08, anh yêu cầu "người không biết công nghệ cũng tự xử lý được"):** thêm phần TEXTS (chữ trên các trang – dùng cột SectionKey / ContentJson sẵn có, không đổi bảng); Zalo nhận số điện thoại; màn quản trị 1 nút Lưu / tab, không còn ô kỹ thuật (đường dẫn, số thứ tự).
| Mục | Nội dung |
|---|---|
| (a) Vấn đề | Thông tin công ty, đầu trang chủ, điểm nổi bật, các bước đặt hàng, giới thiệu, 6 chính sách, ghi chú thực đơn chỉ nằm trong `app-delicare-client/src/assets/portal/portal-data.json` – sửa phải sửa code + build lại web. |
| (b) Bảng mới (anh duyệt) | `DB/migrations/20261208_01_portal_content.sql` – `PortalContent` (SectionKey, Slug, Title, ContentJson, SortOrder, Status + cột audit). Không FK, chỉ mục không unique. 1 dòng / phần; chính sách 1 dòng / chính sách, Slug không trùng (kiểm ở Service). |
| (c) Dự phòng | Phần chưa soạn (hoặc API lỗi) → trang khách dùng file như cũ. Xóa phần = "Khôi phục mặc định". Đã có ≥ 1 chính sách trên hệ thống → danh sách chính sách lấy hoàn toàn từ hệ thống (màn quản trị tự đưa 6 chính sách mặc định vào lần sửa đầu). |
| (d) An toàn | Máy chủ chỉ giữ đúng trường trang khách dùng, cắt độ dài, biểu tượng theo mẫu `[a-z0-9_]`, Zalo phải `https://`; trang khách hiển thị chữ thuần (không innerHTML). Đọc công khai `RetailPortal/GetContent`; sửa qua `PortalContent/*` theo quyền màn. |
| (e) Quyền – PROPOSED – BA/PO CONFIRM | Màn `#/sal-portal-content` (Bán lẻ › Nội dung trang khách): SAL-HEAD Xem / Thêm / Sửa / Xóa; SAL-CS, CEO, COO Xem; admin toàn quyền. Đổi trên ma trận quyền như mọi màn. |

## ROLE-2 – 20 vai thực tế (D-202, mockup `vai-thuc-te` bản 2, anh duyệt 18/12/2026): các điểm em tự chọn – PROPOSED – BA/PO CONFIRM
> D-202 gốc nằm ở bản DECISIONS anh chưa commit (`Delicare-ai`). Bảng dưới chỉ ghi các chỗ mockup / D-202 chưa nói rõ, em chọn theo luật "3 phương án → chọn tốt nhất, làm luôn".

| # | Vấn đề | Em chọn (PROPOSED) | Phương án khác |
|---|---|---|---|
| (1) | Cây đơn vị theo 10 bộ phận | Mọi bộ phận là con trực tiếp của **Ban Giám đốc** (`CEO`); **giữ mã cũ** (khóa seed, dữ liệu đã gắn), chỉ đổi tên / loại / cha (ORG_STRUCTURE §1); 17 đơn vị cũ → **Ngừng hoạt động** (không xóa), nhân viên chuyển theo bảng ở ORG_STRUCTURE; thêm `SEC` "Bảo vệ"; `OPS-KIT-QA` giữ (là trạm bếp). Trưởng đơn vị cũ giữ (COO giao việc toàn công ty) | Mã mới cho 10 bộ phận (đổi mọi chỗ đã gắn – rủi ro cao); giữ khối OPS / FIN làm tầng giữa (lệch mockup) |
| (2) | Người ở nhóm Bảo trì (OPS-MNT) | → **Nhân viên bếp** (OPS-KIT); mất Sửa Dây chuyền / trạm (sang Bếp trưởng – D-202 c); ai là trưởng bảo trì thì quản trị thêm Bếp trưởng bằng tay | Tự thêm Bếp trưởng (cấp thêm duyệt công thức / SOP – vượt quyền); giữ nhóm OPS-MNT (trái D-202 i) |
| (3) | Trưởng kiểu cộng thêm (D-202 m) cho người thật | **Không tự gán** – nhóm trưởng mới 0 người; quản trị thêm trên màn Tài khoản (gợi ý chức danh `PositionDefaultGroups`: Kế toán trưởng → "FIN-ACC,FIN-ACC-HEAD", TP nhân sự → "FIN-HR,FIN-HR-HEAD", Quản lý bếp → "OPS-KIT,OPS-KIT-HEAD"). Hệ quả DB dev: toanuenvmk, bonnvmkt mất Sửa Khóa kỳ + duyệt kiểm kê cấp 2 tới khi được thêm Kế toán trưởng | Tự gán theo chức vụ (dữ liệu chức vụ DB dev chưa sạch – gán nhầm quyền khóa sổ) |
| (4) | tuantm (chức vụ GĐ vận hành, nhóm OPS-LOG + OPS-PLAN) | Chuyển máy móc: OPS-LOG + **SAL-SALES** (ROLE2_user_groups.sql); **quản trị xem lại** (có thể là COO) | Tự đổi sang COO (đoán vai) |
| (5) | OPS-KIT "Nhân viên bếp" với Công thức chế biến | **Giữ Sửa** `menu-recipe` như nền (lập / sửa phiên bản nháp); duyệt cấp 1 chỉ Bếp trưởng | Chỉ xem (bảng B mockup ghi "NV bếp xem") – mất ô ngoài danh sách D-202 i |
| (6) | Không tự duyệt (D-202 j) | Khi gửi duyệt: các cấp ĐẦU mà người lập là người duyệt **duy nhất** (không tính quản trị) → bước "Bỏ qua" có lý do, chuyển thẳng cấp sau; luôn giữ cấp cuối; chỉ khi `ApprovalBlockSelfApproval` bật (ApprovalRequestService.SelfOnlyLeadingStepsAsync) | Cho tự duyệt cấp 1 (trái D-202 j); chặn gửi (kẹt việc) |
| (7) | Mục ẩn GIỮ quyền (Mẻ nấu, Hao hụt, 4 mục duyệt QA ẩn – `IPermissionService.HiddenKeepRights`) | D79 + CHECK hội tụ **cả 6 mục này** (trước chỉ mục đang bật) – không thì người chuyển nhóm mất Xem Mẻ nấu / Hao hụt. Lần chạy DB dev: 7 ô cấp thêm (0 → 1), 0 ô thu | Script 1 lần riêng (không chặn lệch về sau) |
| (8) | Bot Điều hành | Seed chỉ **thêm** dòng thiếu (CEO, CEO-PMO, COO, FIN-ACC-HEAD); không thu bot của nhóm Nhân viên kế toán đã có trên DB | Thu luôn (mất kênh đang dùng) |
| (9) | OPS-SUPPORT "Hỗ trợ vận hành" | Nhóm khối **SYSTEM**, 0 quyền, **không** trong ma trận CodeGen – quản trị cấp tay ở Nhóm quyền; không có tài khoản uat.* (thử bằng admin) | Ma trận = admin (trùng IsAdmin, khó thu) |
| (10) | Nhóm ngừng (OPS-PLAN, OPS-SCM, OPS-KSTORE, OPS-POS, OPS-MNT, SAL-CON, SAL-CS) | Khối **LEGACY** (ẩn ô chọn), **giữ ma trận nền** làm vai soi quyền đọc 13 agent (`Seeds.Agents` dùng `MirrorMatrix`) → quyền agent trước = sau (610 dòng); 0 người | Xóa mềm nhóm (agent mất vai soi) |
| (11) | Tài khoản / nhân viên UAT của nhóm ngừng + uat.kit-plan, uat.wh-scm | Tài khoản **khóa** (setup-roles – tài khoản lạ), nhân viên [UAT] giữ ở bộ phận mới; 5 tài khoản mới uat.fin-hr-head, uat.fin-acc-head, uat.ops-kit-head, uat.sec-head, uat.sec (NV-UAT-23…27); trưởng FIN-HR / FIN-ACC / OPS-KIT chuyển sang tài khoản trưởng (`takeHead`) | Đổi tên tài khoản cũ sang vai mới (mất lịch sử UAT cũ) |
| (12) | Người nhận tin theo mã nhóm trong code / cấu hình | Mua hàng (PurchaseRequest, SupplierReturn, PackagingNorm) → SAL-SALES + SAL-HEAD (+ OPS-SCM-HEAD); đổi món sau chốt → SAL-SALES; tồn dưới tối thiểu → OPS-WH, OPS-SCM-HEAD, SAL-SALES, SAL-HEAD; kho bảo quản → OPS-WH, OPS-KIT; hao hụt → OPS-SCM-HEAD, SAL-HEAD, OPS-KIT; cặp kiêm nhiệm cần lý do: OPS-WH+QA, SAL-SALES+SAL-HEAD, OPS-KIT+COO, FIN-HR+FIN-IT, OPS-KIT+OPS-WH | – |
| (13) | Mục "Phê duyệt" của Nhân viên kinh doanh (mockup có, vì nhóm duyệt "Lệnh của agent") | **Giữ quy tắc KD-1.8 (D-165 n)**: người xử lý đơn chỉ duyệt lệnh agent thì không có mục Phê duyệt trên thanh bên (vẫn mở được link `#/wf-inbox?type=ai-agent-cmd`, chuông báo) → menu thật 30 mục / mockup 31 | Bỏ quy tắc D-165 n (đổi hành vi đã duyệt trước – chờ anh) |
| (14) | Cách tra "Bếp trưởng" trong test / code | Theo **quyền** (nhóm có Duyệt `#/wf-inbox?type=menu-recipe-l1`), không theo mã / tên nhóm; mã nhóm trưởng cố định: `OPS-KIT-HEAD`, `FIN-ACC-HEAD`, `FIN-HR-HEAD`, `SEC-HEAD` | – |
