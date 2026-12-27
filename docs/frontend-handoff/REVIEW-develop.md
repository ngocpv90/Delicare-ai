# Nhận xét nhánh `develop` – GHEP-FE 2026-11-17

Nhánh `origin/develop` có 3 commit, @ `642cbbe`:
- `4dc00a5` Add Master Data catalogs
- `d10e1c1` fixx update
- `642cbbe` fix conflic (gộp `main` cũ @ `9d03b40` ngày 2026-11-15)

Nhánh này chậm **61 commit** so với `release/pilot`. Anh chốt 2026-11-17: **chỉ lấy màn Công ty**, không gộp phần còn lại. Việc ghép làm trên nhánh `ghep/2026-11-17`, không đẩy thẳng `main`.

## 1. Đã lấy

| Màn develop | Vào `release/pilot` thành | Ghi chú |
|---|---|---|
| `master-data/company` (`dm-cong-ty`) | `main/company`, route **`adm-company`** (menu `#/adm-company` đã có trong `ObjectMenu_seed.sql`) | Viết lại theo khung FE-1, giống `adm-position`: `CompanyService` riêng (thay `MasterDataService` chung), `RECORD_STATUSES` + `app-status-badge`, `app-page-header`, `toFormData`. Trường form giữ nguyên: Code, Name, TaxCode, Phone, Email, Status, Address, Note. Các trường này khớp `CompanyRequest`; ô tìm kiếm khớp `uspCompany_GetAll` (mã / tên / MST). |

## 2. Không lấy – màn trùng màn đã có

| Route develop | Màn đã có trên `release/pilot` |
|---|---|
| `dm-don-vi-to-chuc` | `adm-orgunit` |
| `dm-khach-hang` | `crm-customer` (có drawer 360°) |
| `dm-lien-he-khach-hang` | `crm-contact` |
| `dm-dia-diem-giao-hang` | `crm-location` |
| `nha-cung-cap` (develop xóa `main/supplier`) | `scm-supplier` (giữ `main/supplier`) |
| `dm-nguyen-lieu-ncc` | `scm-supplier-material` |
| `dm-nguyen-lieu` | `scm-ingredient` |
| `dm-nhom-nguyen-lieu` | `scm-ingredient-cat` |
| `dm-don-vi-tinh` | `scm-uom` (+ `scm-uom-conversion`) |
| `dm-kho` / `dm-khu-vuc-kho` / `dm-vi-tri-luu-tru` | `scm-warehouse` / `scm-zone` / `scm-location` |
| `dm-nhan-vien` | `adm-employee` |
| `dm-chuc-vu` | `adm-position` |
| `dm-phuong-tien` | `log-vehicle` |
| `dm-mon-an` / `dm-nhom-mon-an` | `menu-dish` / `menu-dish-cat` |

Lý do không lấy:
- **Route `dm-*` không có trong `ObjectMenu`.** `permission()` tra quyền theo `#/<screen-id>`, nên route `dm-*` luôn trả "không có quyền".
- **Form dùng cột chưa có trong DB.** Các cột này do script SQL của nhánh thêm (xem mục 3), ví dụ:
  - `Customer`: `CifNo`, `TaxNo`, `ProvinceId`, `Districtd`
  - `Employee`: `Title`, `RegionId`, `AreaId`, `BranchId`
  - `Vehicle`: `Brand`, `LoadCapacityKg`, `IsRefrigerated`

  Lưu sẽ lỗi hoặc mất dữ liệu.
- **Nếu lấy thì một danh mục sẽ có 2 màn.**

## 3. Không lấy – SQL và backend (trái luật dự án, CLAUDE.md / D-30)

- **`AppDelicare/Database/02_Area_Region.sql`, `03_MasterData.sql`:**
  - `CREATE TABLE` các bảng `Region`, `Area`, `OperationalLocation`, cùng các bảng tên khác lược đồ hiện tại: `UnitOfMeasure`, `Dish`, `DishCategory`, `IngredientCategory`. Bảng thật trong DB là `UnitMeasure`, `Dishe`, `DishCategorie`, `IngredientCategorie`, nên script sẽ tạo thêm 4 bảng trùng nghĩa.
  - 348 lệnh `ALTER TABLE … ADD` (thêm khoảng 40 cột vào bảng đang có, ví dụ `DeleteddBy`).
  - Dự án **chỉ dùng 124 bảng `dbo` hiện có**: không tạo bảng / cột, mọi thay đổi lược đồ phải được anh duyệt.
- **`01_StoredProcedures.sql`:** 2822 dòng SP sinh lại, ghi đè SP đang chạy. Trong đó có `uspLocationTracking_DeleteData` (`DELETE FROM AuditChange; DELETE FROM LocationTracking;` – xóa toàn bộ nhật ký).
  - SP mới phải nằm ở `DB/sp/<tên>.sql` và có dòng trong `deploy/db/scripts.order`.
- **Backend:**
  - Sửa 20 service (`CompanyService`, `SupplierMaterialService`, `StorageLocationService`, …) và `ImportController`, dựa trên các cột mới ở trên.
  - Backend trên `release/pilot` đã đủ API cho các danh mục này (`docs/frontend-handoff/P0-P2.md`).
- **`docker-compose.yml` / `AppDelicare/Dockerfile` ở gốc repo:** đã có bộ deploy chính thức `deploy/docker/` (T48.3).
- **`medical-examination` (màn mẫu phòng khám cũ):** không thuộc DELICARE.

## 4. Đề nghị cho dev FE

1. Tạo nhánh mới từ **`release/pilot`** (không làm tiếp trên `develop` cũ): `git fetch && git switch -c fe/<việc> origin/release/pilot`.
2. Chỉ sửa trong `app-delicare-client/`. Khi cần API / cột mới, ghi yêu cầu (màn, trường, lý do) để backend làm theo khung cũ. **Không commit SQL tạo / sửa bảng.**
3. Route = mã màn hình trong `ObjectMenu` (`#/crm-customer` → `path: 'crm-customer'`). Danh sách mã màn có trong `docs/frontend-handoff/README.md` và `DB/seed/ObjectMenu_seed.sql`.
4. Màn danh mục đã có (mục 2): muốn đổi giao diện thì sửa trực tiếp màn đó, không tạo màn song song.
5. DB server của dev FE cập nhật bằng `deploy/docker/update-db.sh` (xem `deploy/docker/README.md`). **Không chạy** `AppDelicare/Database/0x_*.sql` của nhánh `develop` lên DB nào.
