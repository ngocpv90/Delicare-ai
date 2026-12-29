# Nạp dữ liệu thật lên hệ thống chạy thật (NAP-1.9 b)

Dành cho anh Phạm và người giữ máy chủ. Làm lần lượt từ mục 1 đến mục 8. Tài liệu chỉ nêu **tên** biến; giá trị khóa và mật khẩu chỉ nằm trong tệp `.env` trên máy chủ.

> **Điều kiện bắt đầu:** NAP-1 đã gộp và diễn tập đủ một ngày trên DB trống (NAP-1.9 a). Lúc viết tài liệu này, 4 đợt đã chạy thử bằng tệp nhỏ trên DB dev riêng, chưa thử với tệp thật. Câu SQL ở mục 6 đã chạy được trên DB trống và DB dev; các lệnh `docker` chưa chạy thử vì máy dev không có Docker.

Lệnh dưới đây chạy trong thư mục repo trên máy chủ (nơi có `docker-compose.yml` và `.env`).

## 0. Tóm tắt

| Bước | Việc | Ai |
|---|---|---|
| 1 | Ghi lại cấu hình đang dùng | Người giữ máy chủ |
| 2 | Sao lưu DB cũ, tệp đính kèm, `.env` | Người giữ máy chủ |
| 3 | Đổi `DB_NAME`, bật nạp lần đầu, dựng DB mới | Người giữ máy chủ |
| 4 | Cấu hình lại những thứ không tự có | Quản trị hệ thống |
| 5 | Nạp 4 đợt, sao lưu sau mỗi đợt | Quản trị nạp, COO duyệt đợt 3 và 4 |
| 6 | Kiểm sau nạp | Quản trị, Kế toán |
| 7 | Tắt nạp lần đầu, bật lại job | Người giữ máy chủ |
| 8 | Cách quay về | Khi có sự cố |

**Trong lúc nạp, không đẩy gì lên nhánh `product`.** Mỗi lần đẩy, máy chủ tự dựng lại và khởi động lại dịch vụ, kể cả job.

## 1. Ghi lại cấu hình đang dùng

```bash
grep -E '^(DB_NAME|APP_ENVIRONMENT|COMPOSE_PROFILES|MASTER_IMPORT_INITIAL_LOAD)=' .env
git log -1 --oneline
docker compose exec api sh -c 'grep -m1 "\"Prep\"" appsettings.json; env | grep "^BusinessRules__Prep" || echo "Khong ghi de Prep"'
```

Chép ba kết quả vào biên bản. Dòng `Prep` cho biết:
- `Mode`: `OFF` (tắt), `MEASURE` (chỉ đo) hoặc `FULL` (đầy đủ). Bản hiện tại trong mã nguồn là `FULL`.
- `FullSince`: ngày bắt đầu bắt buộc sơ chế. Bản hiện tại là 13/12/2026.

**Không đổi hai giá trị này giữa chừng.** Đợt 3 dựa vào đó để gắn công thức với mã đã sơ chế. Với tồn đầu kỳ dạng thô, khi đang `FULL`:

| Cột Ngày nhập trong bảng 22 | Hàng đi đường nào |
|---|---|
| Từ `FullSince` trở đi, hoặc để trống (tính là ngày duyệt) | Kho bấm **Giao sơ chế** ở *Việc kho hôm nay › Nhận hàng* |
| Trước `FullSince` | Xuất thẳng cho bếp |

## 2. Sao lưu

Dừng ghi trước, để bản sao lưu không lệch:

```bash
docker compose stop job api toolgateway
cp .env ~/env-truoc-nap-$(date +%Y%m%d-%H%M) && chmod 600 ~/env-truoc-nap-*
```

**DB cũ** – chạy trên SQL Server, thay `<DB_CU>` bằng giá trị `DB_NAME` đang dùng và `<THU_MUC>` bằng thư mục sao lưu:

```sql
BACKUP DATABASE [<DB_CU>] TO DISK = N'<THU_MUC>/<DB_CU>_truoc_nap.bak' WITH COPY_ONLY, CHECKSUM, INIT;
RESTORE VERIFYONLY FROM DISK = N'<THU_MUC>/<DB_CU>_truoc_nap.bak' WITH CHECKSUM;
```

Lệnh thứ hai phải báo tệp sao lưu hợp lệ. Chép thêm một bản ra máy khác.

**Tệp đính kèm** (ảnh ký nhận, hợp đồng quét):

```bash
for v in api-docs api-import knowledge; do
  n=$(docker volume ls -q | grep "_${v}$"); echo "$v -> $n"
  docker run --rm -v "$n":/d:ro -v "$HOME":/b alpine tar czf "/b/$v-truoc-nap.tar.gz" -C /d .
done
```

Mỗi dòng phải hiện đúng **một** tên ổ. Hiện hai tên thì dừng lại, chọn đúng ổ của hệ thống chạy thật.

## 3. Đổi sang DB mới

Sửa `.env`:

| Biến | Đặt thành |
|---|---|
| `DB_NAME` | Tên DB **mới, chưa tồn tại**, chỉ gồm chữ không dấu, số, `_`. DB cũ giữ nguyên |
| `ADMIN_PASSWORD` | Mật khẩu cho tài khoản `admin` của DB mới. Thiếu thì dừng giữa chừng |
| `DB_AUTO_SYNC` | `1` |
| `MASTER_IMPORT_INITIAL_LOAD` | `true` (chỉ trong thời gian nạp) |
| `APP_ENVIRONMENT` | `Production` để màn hiện nhãn "Hệ thống chạy thật" |

`DB_USER` phải có quyền tạo database.

Dựng DB và mở lại web, **chưa** bật job:

```bash
docker compose up -d api web toolgateway
docker compose logs db-sync | tail -20
docker compose exec api env | grep MasterImport
```

Đạt khi: nhật ký có dòng `CHECK menu / quyền: 0 lệch` và `== Xong.`; lệnh cuối hiện `true`. Đăng nhập lại bằng `admin`; phiên đăng nhập cũ hết hiệu lực. Mở **Quản trị hệ thống › Nhập dữ liệu gốc**, thấy `0 / 23 bảng đã nạp`.

So bảng mã chữ của hai DB, hai dòng phải giống nhau. Khác thì dừng, chưa nạp:

```sql
SELECT name, collation_name FROM sys.databases WHERE name IN (N'<DB_CU>', N'<DB_MOI>');
```

Đăng nhập được rồi thì xóa giá trị `ADMIN_PASSWORD` trong `.env`.

## 4. Dữ liệu tự có và dữ liệu phải làm lại

### Tự có sau khi dựng (đã đo trên DB trống ngày 25/12/2026)

| Dữ liệu | Số lượng | Lưu ý khi điền tệp |
|---|---|---|
| Công ty, đơn vị | 1 công ty `DLC`, 17 đơn vị | Bảng 01 dùng **đúng mã có sẵn**: `CEO`, `SAL`, `QA`, `SEC`, `FIN-ACC`, `FIN-HR`, `FIN-IT`, `OPS-SCM`, `OPS-KIT`, `OPS-LOG`, các tổ bếp `OPS-KIT-PREP / COOK / RICE / PORT / CLEAN / QA`. Dùng mã khác sẽ ra hai cây đơn vị |
| Đơn vị tính | `kg`, `g`, `l`, `ml` | Bảng 05 dùng lại các mã này |
| Ca | `SANG_6H`, `TRUA`, `TOI`, `DEM_23H` | Kiểm lại giờ ở *Danh mục & tài liệu › Ca làm việc* |
| Nhóm quyền, menu, ma trận quyền | Theo bản chuẩn | Quyền từng chỉnh trên màn ở DB cũ **không** sang DB mới |
| Trạm bếp | 6 | Chưa có tọa độ |
| Bộ kiểm tra an toàn thực phẩm, công đoạn | 8 bộ, 27 mục | – |
| Loại bao bì, danh mục chỉ số | 3, 11 | – |
| Kênh nhắn tin, bot, tài khoản của trợ lý | 4 kênh, 14 bot, 13 tài khoản | Khóa vẫn lấy từ `.env` |

### Phải làm lại (nằm trong DB cũ, không tự sang)

| Việc | Ở màn | Khi nào |
|---|---|---|
| Tạo tài khoản quản trị và tài khoản COO | Quản trị hệ thống › Tài khoản | Trước đợt 1. **Người duyệt phải khác người nạp** |
| Duyệt yêu cầu cấp tài khoản nhân viên | Phê duyệt | Sau đợt 2, **trước đợt 3**: "nhân viên phụ trách" của khách chỉ gắn được khi người đó đã có tài khoản |
| Quyền đã chỉnh riêng | Quản trị hệ thống › Nhóm quyền | Trước đợt 1. Mở DB cũ để so |
| Thông báo trên trình duyệt | Mỗi người bấm bật lại trên máy của mình | Sau khi có tài khoản |
| Kênh Zalo khách và liên kết khách | Quản trị hệ thống › Kênh nhắn tin | Nếu đang dùng. Mã truy cập Zalo lưu trong DB cũ, phải kết nối lại |
| Ngân sách trợ lý đã đổi trên màn | Quản trị hệ thống › Chi phí & hạn mức | Không đổi lại thì dùng `AGENT_MONTHLY_BUDGET` |
| Danh mục và mã khớp AMIS | Kế toán › Khớp mã AMIS | Trước kỳ xuất kế toán đầu tiên |
| Tọa độ trạm và tờ QR chấm công | Danh mục & tài liệu › Công ty & đơn vị | Quét thử một tờ cũ; không nhận thì in lại |
| Chỉ tiêu chỉ số, định mức hao hụt, chính sách giá đã chỉnh | Màn tương ứng | Trước khi mở cho người dùng |
| Lịch job đã chỉnh | Quản trị hệ thống › Job tự động | Trước mục 7 |

Đơn hàng, phiếu mua, phiếu kho, chấm công cũ **không** sang DB mới. Cần tra thì mở DB cũ.

## 5. Nạp 4 đợt

Mỗi đợt: **Tải tệp lên → sửa hết lỗi → ghi lý do cho số cần xác nhận → sao lưu DB mới → nạp**. Màn bắt tích ô đã sao lưu. Còn một lỗi thì không dòng nào được ghi.

| Đợt | Bảng | Ai nạp | Ai duyệt |
|---|---|---|---|
| 1 | 01, 02, 05, 10, 11 | Quản trị | Không cần |
| 2 | 03, 04, 06 – 09, 12, 14 | Quản trị | Không cần |
| 3 | 13, 15 – 21 | Quản trị gửi duyệt | COO |
| 4 | 22, 23 | Quản trị gửi duyệt | COO |

Trước **mỗi** đợt, đổi `<N>` thành số đợt sắp nạp:

```sql
BACKUP DATABASE [<DB_MOI>] TO DISK = N'<THU_MUC>/<DB_MOI>_truoc_dot<N>.bak' WITH COPY_ONLY, CHECKSUM, INIT;
```

- Đợt 1 – 3 nạp sai: sửa tệp, nạp lại, hệ thống sửa theo mã.
- **Đợt 4 chỉ nạp được một lần.** Sai ít thì kiểm kê điều chỉnh; sai nhiều thì khôi phục bản trước đợt 4 (mục 8 b).
- Chốt số tồn và nạp đợt 4 **sau** giờ xuất kho cuối cùng, trước giờ nhận hàng đầu tiên.

### 5b. Lập thực đơn tuần đầu tiên (TDM, D-224)

Sau đợt 2 (món, công thức khóa, menu) và trước khi khách đăng ký suất:

1. *(Một lần)* chuyển đồ uống sang nhóm món **"Đồ uống"**: chạy `DB/scripts/TDM5_drink_groups.sql` với `@DryRun = 1`, gửi anh danh sách món để duyệt, rồi chạy `@DryRun = 0` (quay lại: `TDM5_drink_groups_rollback.sql`).
2. NV kinh doanh mở **Kế hoạch kinh doanh › Thực đơn tuần** → **+ Lập thực đơn** → chọn tuần đầu tiên (và các tuần kế, lập không theo thứ tự) → chọn kiểu **Theo menu** hoặc **Chọn từng món** → Hệ thống gợi ý → sửa ô cần thiết → đánh dấu bữa **Không phục vụ** (nếu có) → **Gửi duyệt** (tích đã xem cảnh báo).
3. COO **Duyệt & công bố**. Món chưa có công thức khóa → bếp trưởng khóa công thức trước (màn báo tên món).
4. Kiểm: Đăng ký suất tuần mở được tuần đó, bữa Không phục vụ bị khóa, Kế hoạch mua tuần có cột Cần.

## 6. Kiểm sau nạp

**Trên màn:** *Nhập dữ liệu gốc › Đối chiếu*, bấm **Nhập số kế toán** để ghi giá trị tồn trên sổ. Mọi dòng phải **Đạt**.

**Bằng SQL**, chỉ đọc, chạy trên DB mới bằng SQL Server Management Studio (cửa sổ dòng lệnh có thể hiện vỡ chữ dù dữ liệu đúng):

```sql
-- 1. Các lần nạp: đủ 4 đợt có hành động Loaded
SELECT CreatedDate, Action, JSON_VALUE(Changes, '$.wave') AS Dot, JSON_VALUE(Changes, '$.fileName') AS Tep
FROM AuditChange WHERE EntityName = 'MasterImport' AND Action IN ('Checked', 'Submitted', 'Returned', 'Loaded') ORDER BY CreatedDate;

-- 2. Số dòng từng nhóm, so với tệp (đơn vị, ĐVT gồm cả dòng tự có)
SELECT N'Nhân viên' AS Muc, COUNT(*) AS SoDong FROM Employee WHERE IsDeleted = 0
UNION ALL SELECT N'Đơn vị', COUNT(*) FROM OrganizationUnit WHERE IsDeleted = 0
UNION ALL SELECT N'Nhà cung cấp', COUNT(*) FROM Supplier WHERE IsDeleted = 0
UNION ALL SELECT N'Nguyên liệu trong tệp', COUNT(*) FROM Ingredient WHERE IsDeleted = 0 AND SourceIngredientId IS NULL
UNION ALL SELECT N'Mã đã sơ chế tự tạo', COUNT(*) FROM Ingredient WHERE IsDeleted = 0 AND SourceIngredientId IS NOT NULL
UNION ALL SELECT N'Giá nhà cung cấp', COUNT(*) FROM SupplierMaterial WHERE IsDeleted = 0
UNION ALL SELECT N'Món', COUNT(*) FROM Dishe WHERE IsDeleted = 0
UNION ALL SELECT N'Khách', COUNT(*) FROM Customer WHERE IsDeleted = 0
UNION ALL SELECT N'Điểm giao', COUNT(*) FROM CustomerDeliveryLocation WHERE IsDeleted = 0
UNION ALL SELECT N'Hợp đồng', COUNT(*) FROM Contract WHERE IsDeleted = 0;

-- 3. Món chưa có công thức đã khóa: phải 0 dòng
SELECT d.Code, d.Name FROM Dishe d WHERE d.IsDeleted = 0 AND NOT EXISTS (SELECT 1 FROM Recipe r WHERE r.DishId = d.Id AND r.IsDeleted = 0 AND r.Status = 'Locked');

-- 4. Hàng cần sơ chế chưa có mã đã sơ chế: phải 0 dòng
SELECT i.Code, i.Name FROM Ingredient i WHERE i.IsDeleted = 0 AND i.RequiresPrep = 1 AND i.SourceIngredientId IS NULL
  AND NOT EXISTS (SELECT 1 FROM Ingredient p WHERE p.SourceIngredientId = i.Id AND p.IsDeleted = 0);

-- 5. Khách thiếu điểm giao hoặc thiếu hợp đồng hiệu lực: phải 0 dòng
SELECT c.Code, c.DisplayName FROM Customer c WHERE c.IsDeleted = 0 AND (
  NOT EXISTS (SELECT 1 FROM CustomerDeliveryLocation l WHERE l.CustomerId = c.Id AND l.IsDeleted = 0)
  OR NOT EXISTS (SELECT 1 FROM Contract h WHERE h.CustomerId = c.Id AND h.IsDeleted = 0 AND h.Status = 'Active'));

-- 6. Tồn đầu kỳ: số lô và giá trị, so với sổ kế toán
SELECT COUNT(*) AS SoLo, SUM(QuantityIn * UnitCost) AS GiaTri FROM InventoryTransaction WHERE IsDeleted = 0 AND ReferenceType = 'OpeningStock';

-- 7. Tồn từng lô khác sổ kho: phải 0 dòng
SELECT l.LotNumber, b.Ton, s.So FROM MaterialLot l
CROSS APPLY (SELECT ISNULL(SUM(OnHandQuantity), 0) AS Ton FROM InventoryBalance WHERE MaterialLotId = l.Id AND IsDeleted = 0) b
CROSS APPLY (SELECT ISNULL(SUM(ISNULL(QuantityIn, 0) - ISNULL(QuantityOut, 0)), 0) AS So FROM InventoryTransaction WHERE MaterialLotId = l.Id AND IsDeleted = 0) s
WHERE l.IsDeleted = 0 AND ABS(b.Ton - s.So) > 0.001;

-- 8. Khay đầu kỳ: trong kho và ở khách, so với bảng 23
SELECT p.PackagingType, ISNULL(c.Code, N'(trong kho)') AS Khach,
  SUM(CASE WHEN p.TransactionType = 'OUT' THEN p.Quantity WHEN p.CustomerId IS NULL AND p.ReferenceNo NOT LIKE '%-CAN' THEN p.Quantity ELSE 0 END) AS SoLuong
FROM PackagingLedger p LEFT JOIN Customer c ON c.Id = p.CustomerId
WHERE p.IsDeleted = 0 AND p.ReferenceNo LIKE 'TON-DAU-KY-%' GROUP BY p.PackagingType, c.Code;

-- 9. Dữ liệu thử còn sót: phải 0 dòng
SELECT N'Khách' AS Muc, Code, DisplayName AS Ten FROM Customer WHERE IsDeleted = 0 AND DisplayName LIKE N'%[[]DEMO]%'
UNION ALL SELECT N'Món', Code, Name FROM Dishe WHERE IsDeleted = 0 AND Name LIKE N'%[[]DEMO]%'
UNION ALL SELECT N'Nguyên liệu', Code, Name FROM Ingredient WHERE IsDeleted = 0 AND Name LIKE N'%[[]DEMO]%'
UNION ALL SELECT N'NCC', Code, Name FROM Supplier WHERE IsDeleted = 0 AND Name LIKE N'%[[]DEMO]%';
```

Câu 7 và 8 chỉ đúng khi chưa phát sinh giao dịch, nên chạy ngay sau đợt 4.

**Thử một vòng nhỏ:** mở công thức một món, một hợp đồng, một lô tồn đầu kỳ; giao sơ chế một lô rồi bấm Hoàn tác.

## 7. Khóa lại và mở cho người dùng

1. `.env`: `MASTER_IMPORT_INITIAL_LOAD=false`.
2. `docker compose up -d api`, rồi `docker compose exec api env | grep MasterImport` phải hiện `false`.
3. Mở màn nhập: đợt 3, 4 báo đã tắt nạp lần đầu.
4. Sao lưu DB mới một bản "đã nạp xong". Đổi tên DB trong lịch sao lưu hằng đêm sang DB mới.
5. Bật job: `docker compose --profile job up -d job` (đang dùng `COMPOSE_PROFILES` có `job` thì `docker compose up -d` là đủ).
6. Hôm sau xem **Quản trị hệ thống › Job tự động**: không có job lỗi.

## 8. Cách quay về

| Tình huống | Làm gì | Mất gì |
|---|---|---|
| a. Nạp báo lỗi giữa chừng | Không cần làm gì, cả đợt đã tự hoàn tác. Sửa tệp, nạp lại | Không |
| b. Một đợt đã nạp nhưng sai nhiều | Dừng `job api toolgateway`, khôi phục bản `truoc_dot<N>`, `docker compose up -d api web toolgateway` | Mọi thứ nhập sau bản sao lưu đó |
| c. Bỏ DB mới, về hệ thống cũ | Dừng `job api toolgateway`, `.env`: `DB_NAME` về tên cũ, `MASTER_IMPORT_INITIAL_LOAD=false`, rồi `docker compose up -d` | Dữ liệu phát sinh ở DB mới. **Không xóa DB mới**, giữ để đối chiếu |

Khôi phục ở tình huống b:

```sql
ALTER DATABASE [<DB_MOI>] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
RESTORE DATABASE [<DB_MOI>] FROM DISK = N'<THU_MUC>/<DB_MOI>_truoc_dot<N>.bak' WITH REPLACE, CHECKSUM;
ALTER DATABASE [<DB_MOI>] SET MULTI_USER;
```

Đọc lại tên DB **hai lần** trước khi chạy: `WITH REPLACE` ghi đè DB đang có. Đổi tên DB không chạm tới tệp đính kèm, nên về DB cũ vẫn mở được ảnh và hợp đồng cũ.

Sau khi người dùng đã làm việc trên DB mới, tình huống c làm mất số liệu trong ngày. Nên quyết định có quay về hay không **trước giờ mở cho người dùng**.
