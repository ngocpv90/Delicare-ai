---
screens: [hr-my, dash-exec, kpi-daily, ai-tasks, menu-menu, menu-recipe, scm-requirement, scm-pr, scm-po, scm-supplier, scm-supplier-material, scm-ingredient, scm-gr, scm-supplier-return, scm-issue, scm-inv-balance, scm-stockcount, prod-plan, qc-inspection, qc-supplier-issue, log-packaging-norm, scm-uom, scm-warehouse, knowledge, knowledge?folder=30, knowledge?folder=40, knowledge?folder=60, knowledge?folder=70, knowledge?folder=80, knowledge?folder=99, knowledge?folder=15, knowledge?folder=40-hd, knowledge?folder=80-hdsd, scm-uom-conversion]
roles: [OPS-SCM, OPS-SCM-HEAD]
updated: 2026-11-28
---
# 04 – Mua hàng (nhu cầu nguyên liệu, đề nghị mua, đơn mua, nhà cung cấp)

## 1. Bạn là ai
> **BIZ-2.2 – PO tự duyệt:** lập PO từ đề nghị mua Đã duyệt → PO **tự Đã duyệt** khi đúng NCC gợi ý, đơn giá = bảng giá, số ≤ đề nghị, tổng < 50 triệu (ghi chú `[TU_DUYET]`). Thiếu đơn giá / ≥ 50 triệu → Nháp, gửi duyệt như cũ. Sửa dòng PO đã tự duyệt (chưa nhập hàng) → về **Nháp**, gửi duyệt lại.
> **BIZ-2.6 – QC xong tự nhập kho:** kết luận QC **Đạt / Đạt một phần** → hệ thống **tự Ghi sổ** phần đạt (lô, tồn, PO) ngay trong thao tác kết luận. **Không đạt** cả phiếu → không nhập, Ghi sổ tay để tạo sự cố NCC. Nút **Ghi sổ** chỉ còn dùng khi tự ghi sổ lỗi.


- Nhóm quyền: **OPS-SCM** (1.2 Mua hàng và Kho) – dùng chung với nhân viên kho (`05_KHO.md`). Trưởng bộ phận mua hàng được cấp thêm **"Phê duyệt › Đề nghị mua hàng (cấp 1)"**.
- Bot dùng: **Vận hành** (phân hệ 📦 Kho & mua hàng); trưởng bộ phận được cấp thêm bot **Điều hành**.
- Việc chính: tính nhu cầu nguyên liệu (MRP) cho ngày sản xuất, lập và gửi duyệt đề nghị mua, chuyển thành đơn mua (PO) theo NCC, gửi NCC, theo dõi hàng về, quản lý bảng giá NCC.

## 2. Màn hình được dùng

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Quyền theo ma trận D-79 (đủ 20 nhóm: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | OPS-SCM | OPS-SCM-HEAD |
|---|---|---|---|
| Việc của tôi › Việc của tôi | `hr-my` | X | X |
| Phê duyệt › Đề nghị mua – cấp 1 | `wf-inbox?type=scm-pr-l1` | — | Duyệt |
| Phê duyệt › Phiếu kiểm kê – cấp 1 | `wf-inbox?type=scm-stockcount` | — | Duyệt |
| Phê duyệt › Xếp xe chưa đủ hàng | `wf-inbox?type=log-load-short` | — | Duyệt |
| Phê duyệt › Lệnh của agent | `wf-inbox?type=ai-agent-cmd` | Duyệt | Duyệt |
| Phê duyệt › Duyệt SOP | `wf-inbox?type=kb-sop` | — | Duyệt |
| Điều hành › Bảng điều hành | `dash-exec` | — | X |
| Điều hành › Chỉ số kinh doanh | `kpi-daily` | — | X |
| Điều hành › Hao hụt & nhà cung cấp | `dash-waste` | X + Thêm (IX) | X + Thêm (IX) |
| Điều hành › Giao việc | `ai-tasks` | S | S |
| Điều hành › Dùng bot Trợ lý | `ai-bot-tro-ly` | — | X |
| Thực đơn & Món ăn › Thực đơn tuần | `menu-menu` | X | X |
| Thực đơn & Món ăn › Công thức chế biến | `menu-recipe` | X | X |
| Mua hàng › Kế hoạch mua | `scm-requirement` | S (IX) | S (IX) |
| Mua hàng › Đơn mua hàng | `scm-po` | S (IX) | S (IX) |
| Mua hàng › Nhà cung cấp | `scm-supplier` | Q | Q |
| Mua hàng › Bảng giá nhà cung cấp | `scm-supplier-material` | Q | Q |
| Mua hàng › Đề nghị mua hàng | `scm-pr` | S (IX) | S (IX) |
| Mua hàng › Nguyên liệu | `scm-ingredient` | Q | Q |
| Quản lý Kho › Kho hôm nay | `scm-today` | — | X |
| Quản lý Kho › Kho bảo quản hôm nay | `scm-kstore` | — | X |
| Quản lý Kho › Chờ in tem | `scm-label` | — | X (In) |
| Quản lý Kho › Nhận hàng | `scm-gr` | X | S (IX) |
| Quản lý Kho › Sơ chế hôm nay | `scm-prep` | X | S (In) |
| Quản lý Kho › Trả hàng NCC | `scm-supplier-return` | Sửa | S (IX) |
| Quản lý Kho › Xuất kho | `scm-issue` | X | S (IX) |
| Quản lý Kho › Chuyển kho | `scm-transfer` | — | S (IX) |
| Quản lý Kho › Tồn kho | `scm-inv-balance` | X (IX) | Q (IX) |
| Quản lý Kho › Kiểm kê | `scm-stockcount` | — | S (IX) |
| Sản xuất › Kế hoạch sản xuất | `prod-plan` | X | X |
| Chất lượng & ATTP › Sổ kiểm tra hàng nhập | `qc-inspection` | X | X |
| Chất lượng & ATTP › Sự cố nhà cung cấp | `qc-supplier-issue` | X | X |
| Đóng gói & Giao hàng › Định mức bao bì | `log-packaging-norm` | X | X |
| Danh mục hệ thống › Đơn vị tính | `scm-uom` | Q | Q |
| Danh mục hệ thống › Kho & vị trí | `scm-warehouse` | X | Q |
| Tài liệu & Tri thức › Kho tri thức | `knowledge` | X | X |
| Tài liệu & Tri thức › Hướng dẫn sử dụng | `user-guide` | X | X |
| Tài liệu & Tri thức › 30 Thực đơn & Công thức | `knowledge?folder=30` | X | X |
| Tài liệu & Tri thức › 40 Kho & Truy xuất | `knowledge?folder=40` | X | S |
| Tài liệu & Tri thức › 60 Kế toán | `knowledge?folder=60` | — | X |
| Tài liệu & Tri thức › 70 Nhân sự | `knowledge?folder=70` | X | X |
| Tài liệu & Tri thức › 80 Đào tạo | `knowledge?folder=80` | X | X |
| Tài liệu & Tri thức › 99 Mẫu | `knowledge?folder=99` | X | X |
| Tài liệu & Tri thức › 15 Họp & giao ban | `knowledge?folder=15` | — | S (IX) |
| Tài liệu & Tri thức › 40 › Hợp đồng nhà cung cấp | `knowledge?folder=40-hd` | X (IX) | S (IX) |
| Tài liệu & Tri thức › 80 › Hướng dẫn sử dụng | `knowledge?folder=80-hdsd` | X | X |
<!-- MENU5:END -->

## 3. Việc trong ngày

| Giờ | Việc | Màn |
|---|---|---|
| 14:00 | Hệ thống **tính kế hoạch mua 7 ngày** và tự lập đề nghị cho phần **đến hạn đặt** (đúng định mức → tự duyệt + tự lập đơn mua) | tự động |
| Sau 14:00 | Mở **Kế hoạch mua › Gửi theo nhà cung cấp** (KHM-1): mỗi khối = 1 NCC × 1 ngày giao, bấm **nút chính** của khối (Lập đơn mua / Gửi duyệt / Xem tin & gửi NCC / NCC đã xác nhận) | `scm-requirement` |
| 15:00 | **Nhắc gửi NCC** (KD-1.6): bot + thẻ *Việc của tôi* "Gửi đơn … cho NCC" cho mỗi NCC còn đơn đã duyệt chưa gửi – bấm thẻ / link trong tin → mở thẳng **khối NCC** trên Kế hoạch mua → **Xem tin & gửi NCC** (sao chép tin + ghi đã gửi). Hệ thống **không tự gửi** và không tự đổi "Đã gửi NCC" (kênh thử LOG chỉ "giả lập gửi") | tự động nhắc, `scm-requirement` |
| 19:30 | **Rà bổ sung trước giờ chốt NCC** (KD-1.7): tính lại theo đơn hàng mới nhất → đề nghị bổ sung cho hàng giao **ngày mai**; bot + thẻ việc "Gửi bổ sung … trước 20:00"; đơn đã gửi mà nhu cầu **giảm ≥ 10%** → thẻ *Giảm SL đơn mua* (bấm → nhập lý do → giảm dòng, chỉ khi chưa nhận hàng) | tự động, `my-tasks` |
| 20:00 | **Giờ chốt đặt NCC cho hàng giao ngày mai** + khóa đơn ngày mai. Đơn mua giao ngày mai chưa gửi NCC lúc 20:00 → quá mốc (thẻ việc hiện "trước 20:00"); trợ lý AI không đề xuất đơn mới giao ngày mai sau mốc này | – |
| 20:15 | Tính lại theo đơn đã khóa – **chỉ lập đề nghị cho ngày giao từ ngày kia (T+2)**; phần thiếu của ngày mai không đặt được nữa → thẻ *Thiếu nguyên liệu sau giờ chốt* + báo bếp trưởng điều chỉnh món | tự động |
| 20:30 | MRP ngày mai: **chỉ cảnh báo thiếu** cho bếp trưởng / Kế hoạch mua (không tự lập đề nghị mua nữa) | tự động |
| Khi Kinh doanh xin đổi đơn sau giờ khóa | Hộp duyệt hiện dòng **Nguyên liệu: Đủ từ tồn / Thiếu …**; duyệt khi thiếu → báo bếp trưởng + Kế hoạch mua | `wf-inbox` |
| Khi đề nghị cần duyệt | **Trưởng mua hàng** duyệt ở Phê duyệt / Đề nghị mua → hệ thống tự lập PO | `scm-pr`, `wf-inbox` |
| Khi hàng về | Nhân viên kho **Nhận hàng** theo PO (xem `05_KHO.md`) | `scm-po` |

## 4. Thao tác từng bước

### 4.1 Kế hoạch mua – `scm-requirement` (UI-6.54, D-149 – 29/11/2026)

Một màn duy nhất (thay màn "Tính nhu cầu nguyên liệu" 2 tab). Hệ thống tự tính và tự đặt khi đến hạn – anh / chị chỉ xử lý phần **Cần làm**. Lõi tính không đổi: nhu cầu = số suất × định mức công thức; **phải mua = nhu cầu + tồn an toàn − tồn kho dùng được − đơn mua sắp về − đề nghị mua đang mở** (không mua trùng).

**Đầu màn (KHM-1, D-166 – 09/12/2026)** – tiêu đề là việc còn lại (vd **Còn 4 NCC cần gửi**, hết việc → *Đã gửi đủ NCC*), mô tả "đặt theo nhà cung cấp · đặt trước 2 ngày, muộn nhất 20:00 hôm trước ngày giao", 2 nút:
- **? Cách tính**: giải thích 5 dòng (nhu cầu, thay thế, phải mua, hạn đặt, buổi tối) + cách đổi / chia NCC.
- **⋯**: *Tính lại ngay* (quyền Thêm – chạy đúng luồng job 14:00), *Lập đơn phần đến hạn hôm nay (N)* (quyền Thêm; mờ khi không có phần đến hạn), *Bảng giá NCC*, *Đề nghị mua* (tra cứu), *Đơn mua hàng*. Bấm ra ngoài hoặc Esc để đóng.

**Dòng mốc giờ** – 4 mốc của người mua: **14:00** tính kế hoạch · **15:00** nhắc gửi (còn N NCC) · **19:30** tính lần cuối · **20:00** NCC chốt. Mốc đã chạy có ✓, mốc kế tiếp tô cam; mốc lỗi / quá giờ chưa chạy hiện ! (báo quản trị kiểm màn Job tự động). Số liệu lấy từ nhật ký job.

**3 số (bấm để lọc khối)**:

| Số | Gồm | Ai xử lý |
|---|---|---|
| ✉ **Cần gửi NCC** (kèm tổng tiền) | khối *Chờ gửi NCC* + *Đã duyệt – chờ lập đơn mua* + *Nháp – chờ gửi duyệt* | Người mua |
| 🕒 **Chờ duyệt** | khối có đơn / đề nghị đang chờ Trưởng mua hàng / Giám đốc vận hành duyệt | Người duyệt |
| ☎ **NCC chưa xác nhận** | khối đã gửi NCC, NCC chưa báo nhận – gọi trước 20:00 | Người mua |

**Tab Gửi theo nhà cung cấp** (mặc định; **điện thoại chỉ có tab này**) – mỗi **khối = 1 nhà cung cấp × 1 ngày giao**, sắp theo việc cần làm trước (báo giảm → cần gửi → chờ duyệt → đến hạn → đã gửi → chưa tới hạn → đã xác nhận). Đầu khối: tên NCC · ngày giao · số mặt hàng · số đơn mua / đề nghị · số Zalo / ĐT NCC · **nhãn trạng thái** · tổng tiền · **nút chính**. Bấm đầu khối để mở / gập bảng nguyên liệu (Số lượng · Đơn giá · Thành tiền · Ghi chú: số đơn mua / "đến hạn đặt dd/mm" / phần chia % / dùng thay / bổ sung 19:30).

| Nhãn khối | Nghĩa | Nút chính |
|---|---|---|
| **Báo giảm** (nền đỏ) | 19:30 tính lại thấy nhu cầu giảm ≥ 10 % so với đơn đã gửi | **Báo NCC giảm** – xem dòng cũ → mới, nhập lý do, giảm dòng (chỉ khi chưa nhận hàng) |
| **Chờ gửi NCC** | đơn mua đã duyệt, chưa gửi | **Xem tin & gửi NCC** – hộp tin soạn sẵn → *Sao chép & ghi đã gửi* (gộp các đơn của NCC trong ngày) |
| **Đã duyệt – chờ lập đơn mua** | đề nghị mua đã duyệt, chưa có đơn mua | **Lập đơn mua** – lập đơn cho NCC từ các dòng đề nghị (đúng định mức tự duyệt → chờ gửi NCC) |
| **Nháp – chờ gửi duyệt** | đơn mua còn Nháp | **Gửi duyệt** (quyền Sửa Đơn mua) |
| **Chờ duyệt** | đơn / đề nghị chờ Trưởng mua hàng / Giám đốc vận hành | – (chữ "Chờ Trưởng mua hàng duyệt") |
| **Đến hạn đặt – cần lập đơn** | phần thiếu đã tới hạn đặt, chưa có đề nghị | **Lập đơn ngay** (quyền Thêm) – lập đề nghị + đơn như job 14:00 |
| **Đã gửi 1 phần – còn phần đến hạn đặt** | khối có đơn đã gửi + phần thiếu mới đến hạn | **Lập đơn ngay** + nút phụ **NCC đã xác nhận** |
| **Đã gửi – chờ NCC xác nhận** | đã gửi, NCC chưa báo nhận | **NCC đã xác nhận** |
| **Chưa tới hạn** | dự kiến, hệ thống tự lập khi đến hạn đặt | – |
| **NCC đã xác nhận** | xong | – (ẩn khỏi số đếm) |

**Quá giờ NCC chốt** (từ 20:00 hôm trước ngày giao) – khối chưa gửi hiện dòng đỏ *Quá giờ NCC chốt 20:00 – gọi NCC hoặc lấy từ tồn*; khối *Chờ gửi NCC* vẫn có nút **Xem tin & gửi NCC (quá giờ chốt)**, khối *Đã duyệt – chờ lập đơn* / *Nháp* vẫn giữ nút kèm dòng cảnh báo.

**⋯ trên dòng nguyên liệu → ngăn phải "Đổi nhà cung cấp"** (quyền Sửa; dòng đã gửi NCC chỉ có nút *Cách tính*): chọn **Chuyển sang nhà cung cấp khác** hoặc **Chia nhiều nhà cung cấp theo %** (tổng 100 %), phạm vi *Chỉ lần này* / *Từ nay về sau*, **lý do** (bắt buộc) → **Chuyển**. Quy tắc như mục *Đổi / chia nhà cung cấp* bên dưới. Dòng không có NCC có giá → ghi chú "Chưa có NCC có giá hiệu lực – bấm ⋯ trên dòng để chọn NCC".

**Link mở thẳng khối** – thẻ *Việc của tôi*, tin nhắc 15:00 / 19:30 và trợ lý AI dùng `#/scm-requirement?sup=<NCC>&day=yyyy-mm-dd`: màn mở tab Gửi theo nhà cung cấp, cuộn tới khối, mở sẵn và tô viền.

**Tab Toàn cảnh 7 ngày** – ma trận nguyên liệu (theo nhóm, dòng thay thế ngay dưới dòng chuẩn) × 7 **ngày cần hàng**. Cột nguyên liệu ghi "NCC giao trước n ngày". Ô: số lượng + *Quá hạn – đặt ngay* / *Đặt hôm nay* / *đặt trước dd/mm* / trạng thái + nguồn số liệu, màu theo 4 nhóm. Chip màu trên bảng lọc theo nhóm. Bấm ô → **Cách tính**.

**Bấm tiêu đề cột ngày → khung ngày sản xuất** (thay tab cũ "Tính nhu cầu theo ngày sản xuất" – không cần bấm Tính nhu cầu, số đã được hệ thống tính sẵn):
- Kế hoạch sản xuất `KS-…` · số đơn đã chốt · số suất · số món (ngày chưa có kế hoạch → ghi rõ, hệ thống tự tính 20:30 ngày hôm trước).
- **🖨 In phiếu trước sản xuất** · **Tính bổ sung** (quyền Thêm; dùng khi đề nghị mua của kế hoạch ngày đó đã gửi duyệt – lập đề nghị bổ sung cho phần thiếu thêm, không đụng đề nghị cũ) · **Xem món & số suất** (tab thứ 2: món, số suất + dự phòng, phiên bản công thức).
- Bảng nguyên liệu cần trong ngày + trạng thái (4 nhóm + tên chi tiết).
- Link cũ / link từ bot dạng `#/scm-requirement?date=yyyy-mm-dd` mở thẳng khung ngày đó.

**Cách tính (bấm ô hoặc nút Cách tính)** – các bước: (1) **Nhu cầu theo công thức** – nguồn số liệu, món, số suất, phần chuẩn / phần thay (suất khách chỉ dùng chuẩn không thay); (2) **Nguyên liệu thay thế theo giá** (khi có) – so giá trên 1 kg dùng được (giá mua ÷ (1 − hao sơ chế)), rẻ hơn ≥ 5 % mới dùng thay tới mức tối đa của công thức; nút **Giữ 100 % chuẩn** / **Đổi tỷ lệ…** (bắt buộc lý do; vượt mức công thức → không tự duyệt); (3) **Trừ hàng đã có** → **= Phải mua**; (4) **Nhà cung cấp** – thanh chia %, bảng NCC (giá, mức tối thiểu, tỷ lệ, số lượng, tiền), nút **✎ Đổi / chia nhà cung cấp**; (5) **Kết quả** – đề nghị / đơn mua đã có (duyệt, gửi NCC) hoặc dự kiến. Nút **Đặt ngay** khi còn phần phải mua.

**Đổi / chia nhà cung cấp** (quyền Sửa Kế hoạch mua) – mở từ ⋯ trên dòng của khối NCC hoặc bước Nhà cung cấp trong Cách tính:
1. Danh sách **mọi NCC có giá còn hiệu lực trong Bảng giá NCC** cho nguyên liệu – kể cả NCC chưa được chia ("có giá, chưa chia"); mỗi dòng: giá, mức mua tối thiểu, nhãn ưu tiên, lý do nếu NCC không đạt (vd không giao kịp).
2. Chọn nhanh **Chỉ NCC X** / **Chia đôi A / B** hoặc nhập % từng NCC. Hệ thống hiện số lượng + tiền từng NCC, cảnh báo **dưới mức tối thiểu** (vẫn cho lưu, ghi chú ở phần chia), tổng phải **100 %**.
3. Chọn phạm vi:
   - **Chỉ lần này (ngày dd/mm)** – áp cho ngày cần đó. Đề nghị có phần chia sửa tay **không tự duyệt → Trưởng mua hàng duyệt**. Ô đã đến hạn đặt → lưu xong hệ thống lập đề nghị và gửi duyệt ngay (nút **Lưu và gửi duyệt**). Đã có đơn mua của kế hoạch **chưa gửi NCC** → hệ thống **hủy và lập lại** (các nguyên liệu khác của đơn đó cũng lập lại cùng lúc). Đơn đã **gửi NCC** (hoặc đang chờ duyệt) → không cho đổi, hủy / từ chối ở màn Đơn mua trước. Nút **Về tỷ lệ tính** bỏ phần sửa tay.
   - **Từ nay về sau** – lưu tỷ lệ cố định vào **Bảng giá NCC** (cần thêm quyền Sửa Bảng giá NCC; không có quyền thì lựa chọn này mờ). Áp dụng cho các lần tính sau; **đơn đã lập không đổi**. Lịch sử thay đổi ghi kèm lý do.
4. Nhập **lý do** (bắt buộc) → lưu. Số **phải mua** không đổi – chỉ đổi cách chia cho NCC.

### 4.2 Đề nghị mua – `scm-pr`
**Form đề nghị mua (UI-6.18, D-99):** số `MH-YYMMDD-NNNN`, ngày lập, người đề nghị **hệ thống tự điền** (chỉ đọc), luôn tạo **Nháp**, không có ô trạng thái. Nhập **Ngày cần hàng***, Ghi chú / lý do, **bảng nguyên liệu** (gõ tên để thêm dòng; số lượng; ĐVT – chỉ đơn vị quy đổi được; ngày cần từng dòng – trống = ngày cần chung). Mỗi dòng hiện **tồn hiện tại**, **NCC gợi ý · giá** (theo quy tắc gợi ý NCC), cảnh báo dưới tồn tối thiểu / "Cần chọn NCC: lý do"; cuối bảng **Tổng giá trị ước tính**. Nút **Lưu nháp** / **Gửi duyệt luôn**; chặn 0 dòng, số ≤ 0; nguyên liệu trùng tự gộp. Trang chi tiết đề nghị Nháp có nút **Sửa dòng**. **Duyệt cấp cuối → hệ thống tự lập đơn mua** (thông báo "MH-… đã duyệt → hệ thống lập PO-… (NCC, tiền, tự duyệt)"; dòng chưa lập được đơn hiện ở **Kế hoạch mua › khối NCC** nhãn *Đã duyệt – chờ lập đơn mua* → **Lập đơn mua**; dòng không có NCC có giá → ⋯ trên dòng để chọn NCC).

**Danh sách (DMTC-4.6, 10/12/2026 – khuôn danh sách gọn, màn tra cứu):** tab **Tất cả · Chờ duyệt · Đã duyệt chưa lập đơn** (đề nghị Đã duyệt – có nút **Lập PO**); nút lọc **Trạng thái · Người đề nghị** (có "Chưa ghi người đề nghị" cho đề nghị hệ thống sinh) **· Ngày cần** (Trước hôm nay / Hôm nay / Ngày mai / Từ ngày kia); ô tìm số đề nghị, người đề nghị; khung **Lọc theo nguyên liệu** giữ như cũ. Cột: Số đề nghị · Ngày · Ngày cần · Người đề nghị · Số dòng · Giá trị ước tính (giá NCC ưu tiên) · Trạng thái. Bấm dòng → **trang chi tiết đề nghị mua** (mục 4.6) có **‹ n / N ›**; **Danh sách** quay về đúng tab / lọc.

| Nút trên dòng | Khi nào | Kết quả |
|---|---|---|
| **Gửi duyệt** | Nháp | Gửi duyệt **2 cấp**: cấp 1 Trưởng mua hàng → cấp 2 Giám đốc vận hành |
| **Lập PO** | Đã duyệt | Mỗi NCC gợi ý một **PO Nháp**; báo danh sách PO + cảnh báo; chuyển sang màn Đơn mua |
| **Hủy** | Nháp / Đã duyệt | Bắt buộc lý do |

Đề nghị mua thường được **sinh từ MRP**. Tạo tay bằng **Tạo đề nghị mua** (đầu trang) tạo phần đầu phiếu, rồi mở phiếu (Nháp) → **Sửa dòng nguyên liệu**: thêm / sửa / xóa dòng (nguyên liệu, số lượng, đơn vị, ngày cần, ghi chú; mỗi nguyên liệu một dòng).

### 4.3 Đơn mua (PO) – `scm-po`
**Gửi đơn cho NCC (KHM-1, D-166):** việc chọn NCC, gửi duyệt, gửi NCC và ghi NCC xác nhận làm ở **Kế hoạch mua › Gửi theo nhà cung cấp** (mục 4.1) – màn Đơn mua không còn khối "Chọn nhà cung cấp / Chờ gửi NCC" ở đầu màn. Nút **Gửi NCC** trên dòng đơn mua mở thẳng khối NCC của ngày giao đó (người không có quyền Kế hoạch mua → mở hộp tin soạn sẵn như cũ). Màn này dùng để **tra cứu**, xem chi tiết, nhận hàng, hủy đơn.

**Danh sách (DMTC-4.5, 10/12/2026 – khuôn danh sách gọn):** tab **Tất cả · Chờ duyệt · Chờ nhận hàng** (Đã duyệt / Đã gửi NCC / Nhận một phần) **· Quá hẹn giao** (chờ nhận mà ngày giao dự kiến đã qua); nút lọc **Trạng thái · Nhà cung cấp · Ngày giao** (Trước hôm nay / Hôm nay / Ngày mai / Từ ngày kia) **· Loại đơn** (Đơn thường / Đơn bổ sung / Đơn gộp); ô tìm số PO, tên NCC. Khung **Lọc theo nguyên liệu** phía trên giữ như cũ (thêm cột SL nguyên liệu). Cột: Số PO (nhãn **Bổ sung cho …** / **Gộp**) · Nhà cung cấp · Ngày đặt · Giao dự kiến (nhãn đỏ **trễ n ngày** khi chưa nhận xong) · Giá trị · Trạng thái · Đề nghị mua (chỉ màn rộng). Bấm dòng → **trang chi tiết đơn mua** (mục 4.6) có **‹ n / N ›** đi qua các đơn trong danh sách đang lọc; **Danh sách** quay về đúng tab / lọc.

| Nút trên dòng | Khi nào | Kết quả |
|---|---|---|
| **In** | Mọi lúc | Tải Đơn đặt hàng NCC (có VAT theo cấu hình) |
| **Gửi duyệt** | Nháp | PO < 50 triệu: duyệt mục "Phê duyệt › Đơn mua hàng"; PO ≥ 50 triệu: "Phê duyệt › Đơn mua hàng (Giám đốc)". PO dưới ngưỡng tự duyệt (nếu cấu hình) được duyệt ngay |
| **Gửi NCC** (KD-1.6) | Đã duyệt | Mở hộp **Gửi đơn … cho NCC**: tin đặt hàng soạn sẵn (NCC, số đơn, ngày giao, từng dòng số lượng × đơn giá, tổng) + số Zalo / email của NCC (nút sao chép) + **Tải PDF** (bản in có QR). Chọn kênh (Zalo / Điện thoại / Email / Khác) → **Sao chép & ghi đã gửi**: tin vào bộ nhớ tạm để dán Zalo / email, hệ thống ghi **người, giờ, kênh** và chuyển **Đã gửi NCC**. Trình duyệt chặn sao chép → tin được bôi đen, nhấn Ctrl+C rồi bấm **Ghi đã gửi**. Không còn nút chỉ đổi trạng thái |
| **Gửi lại NCC** | Đã gửi NCC / Nhận một phần | Cùng hộp trên – ghi thêm lần gửi (giờ, kênh), không đổi trạng thái |
| **NCC đã xác nhận** | Đã gửi NCC | Khi NCC trả lời nhận đơn → ghi giờ + người ghi (bấm lại không ghi thêm). Đơn chưa xác nhận sát giờ giao → bot + thẻ việc "Gọi NCC xác nhận" |
| **Nhận hàng** | Đã duyệt / Đã gửi NCC / Nhận một phần | Nhân viên kho lập phiếu nhập (xem `05_KHO.md` mục 4.1) |
| **Đóng** | Nhận một phần / Đã nhận đủ | → Đóng (không nhận thêm) |
| **Hủy** | Nháp / Đã duyệt / Đã gửi NCC | Bắt buộc lý do; PO đã có phiếu nhập không hủy được |

**Gộp đơn theo nhà cung cấp + ngày giao (PUR-MERGE-1, D-152 – 03/12/2026):** mỗi NCC nhận **một đơn / ngày giao**, dù đề nghị đến từ nhiều lần chạy (14:00, 20:15, 20:30, "Đặt phần hôm nay", duyệt tay, màn Chọn nhà cung cấp).
- Khi hệ thống lập đơn từ đề nghị đã duyệt: đã có đơn **Nháp / Đã duyệt chưa gửi NCC** cùng NCC + cùng ngày giao → **thêm vào đơn đó** (cùng nguyên liệu thì cộng vào dòng sẵn có); chưa có thì lập đơn mới. Khác ngày giao → đơn khác.
- Đơn gộp có nhãn **Gộp** ở danh sách, **Gộp n đề nghị** ở trang chi tiết; mục *Đề nghị mua* liệt kê đủ các đề nghị; ghi chú đơn ghi từng lần gộp (tổng cũ → tổng mới).
- **Duyệt theo tổng sau gộp:** đơn Đã duyệt giữ Đã duyệt khi phần thêm đủ điều kiện tự duyệt (NCC ưu tiên, giá bảng giá) và tổng mới **dưới 50 triệu**; tổng mới ≥ 50 triệu, giá đổi hoặc phần thêm cần duyệt → đơn **về Nháp**, ghi "Về Nháp để duyệt lại", cần **Gửi duyệt** lại (≥ 50 triệu → Giám đốc duyệt). Không tách đơn để né ngưỡng, cũng không gộp để né.
- Đơn **đã gửi NCC** (hoặc đã bắt đầu nhận hàng) không bị sửa: phần phát sinh sau (vd bù thiếu 20:30) thành **Đơn bổ sung** – nhãn *Bổ sung cho PO-…* ở danh sách / chi tiết, bản in ghi **ĐƠN ĐẶT HÀNG BỔ SUNG – bổ sung cho đơn …**, gửi NCC riêng. Lần bù sau cùng ngày gộp tiếp vào đơn bổ sung chưa gửi.
- Đơn đang **Chờ duyệt** không nhận thêm dòng (phần mới vào đơn khác cùng ngày) – duyệt / từ chối xong lần sau mới gộp tiếp.
- Lập PO bằng nút **Tạo mới** (đặt tay hoàn toàn) không tự gộp.
- Quản trị tắt gộp bằng cấu hình `BusinessRules:PurchaseOrderMergeBySupplierDay = false` (quay về mỗi lần lập một đơn).

Sửa dòng PO Nháp: mở PO → **Sửa dòng hàng** (nguyên liệu, số lượng, đơn giá – trống = theo bảng giá NCC, ngày giao dự kiến).

### 4.4 Nhà cung cấp – `scm-supplier`, bảng giá – `scm-supplier-material`
- **Tỷ lệ chia NCC (UI-6.51, D-137 g):** ở màn Bảng giá NCC, dòng nguyên liệu có từ 2 NCC → link **Tỷ lệ chia NCC…** dưới đơn vị: nhập % từng NCC (tổng phải **100 %**; để trống tất cả = chọn 1 NCC như cũ). Mỗi lần đặt, số lượng chia theo tỷ lệ và **bù lệch lũy kế tháng** (tỷ lệ lần này = mục tiêu + (mục tiêu − lũy kế), tối đa ±15 điểm); phần dưới mức tối thiểu của NCC dồn cho NCC còn lại; NCC bị loại (hết giá, không kịp, sự cố nặng) → phần của NCC đó chia lại. Mỗi NCC một đơn mua. Ô giá hiện nhãn % chia.
- **Danh sách NCC (DMTC-3, D-174 – theo khuôn Món ăn / Nguyên liệu):** tab **Tất cả · Chưa có bảng giá · Sự cố đang mở · Giá sắp hết hiệu lực** (có dòng giá hết hạn trong 7 ngày). Cột Mã · **Nhà cung cấp** (+ địa chỉ một dòng) · **Nhóm hàng chính** (2 nhóm nguyên liệu nhiều dòng giá nhất) · **Mặt hàng có giá** (+ số ưu tiên) · **NL chỉ NCC này cấp** (số nguyên liệu chỉ NCC này có giá hiệu lực – nhãn cam khi ≥ 10: rủi ro nếu NCC ngừng giao) · Đơn mua đang mở (Đã duyệt / Đã gửi / Nhận một phần) · Sự cố đang mở (nhãn đỏ) · Trạng thái. Lọc: **Nhóm hàng** (mọi nhóm nguyên liệu trong bảng giá hiệu lực, chọn nhiều) · **Trạng thái** · **Đơn mua** (có / không đơn đang mở). Chân bảng "1–20 / n nhà cung cấp · [20] dòng/trang". Bỏ nút **Tổng quan** trên dòng (trùng tab Tổng quan của hồ sơ).
- **Bấm vào dòng NCC** → mở **hồ sơ nhà cung cấp** cả trang: **‹ Danh sách** quay về đúng tab / lọc / trang; **‹ n / N ›** (phím ← →) đi NCC trước / sau trong danh sách đang lọc.
- **Phần đầu hồ sơ:** tên, mã `NC-…`, loại NCC, trạng thái, MST, người liên hệ, điện thoại, địa chỉ; nút **Sửa**, **Thêm giá NL**, **Ghi sự cố**, ⋯ **In hồ sơ** / **Ngừng giao dịch** (nút hiện theo quyền). Không có "Tạo PO" – PO chỉ lập từ đề nghị mua.
- **4 thẻ chỉ số:** PO đang mở (số phụ: tổng giá trị) · Giao đúng hạn 90 ngày (số lần nhận) · Hàng bị loại 90 ngày (ngày nhận gần nhất) · Sự cố đang mở (/ tổng · số quá hạn).
- **Tab Tổng quan (UI-2R, D-69):** hai cột – **trái 1/3 "Thông tin nhà cung cấp"**: người liên hệ · điện thoại liên hệ + công ty · email · địa chỉ · loại NCC + số nguyên liệu / số ưu tiên · lần nhận hàng gần nhất (số phiếu); nhóm **Pháp lý** (tên đầy đủ, MST + sao chép, địa chỉ đăng ký), **Phân loại** (loại, trạng thái, bắt đầu giao dịch = PO / phiếu nhập sớm nhất), **Ghi chú**, **Hệ thống**. **Phải 2/3**: **Cần chú ý** (PO trễ hạn giao, sự cố quá hạn, lô tạm giữ / cận date, giá hết hiệu lực trong 15 ngày) → **Nguyên liệu cung cấp** (giá, hạn hiệu lực – tô cam khi còn ≤ 15 ngày, "thấp nhất trong N NCC", nhãn **Ưu tiên**; + Thêm giá, Xem bảng giá) cạnh **Đánh giá NCC** 90 ngày (giao đúng hạn, đạt QC, sự cố đúng hạn + số lần nhận / sự cố) → **Giá trị mua 6 tháng** (PO đặt và đã nhận – ghi sổ, triệu đồng; dòng tháng này) → **Đơn mua đang mở** (hẹn giao, giá trị, trạng thái hoặc "Trễ N ngày").
  - **Khối thông tin bên trái (UI-2R, dùng chung 3 màn chi tiết):** 6 dòng chính luôn hiện (điện thoại / email bấm để gọi / gửi thư); bên dưới là các **nhóm gập** – bấm tiêu đề nhóm (hoặc Tab + Enter) để mở / gập, dòng xám dưới tiêu đề là tóm tắt; trình duyệt **nhớ nhóm đang mở** cho lần sau. Ô trống không hiện; nhóm chưa có gì ghi "Chưa có thông tin · Bổ sung" (bấm Bổ sung = Sửa, chỉ khi có quyền sửa). Nút sao chép cạnh MST / CCCD. Màn rộng: khối này đứng yên khi cuộn; màn < 1200px: xếp trên cùng.
- **Các tab khác** (chỉ hiện khi có quyền xem màn tương ứng): **Bảng giá nguyên liệu** (lọc *Đang hiệu lực / Tất cả*, cột **Thấp nhất NCC khác** cùng nguyên liệu – tô đỏ khi NCC khác rẻ hơn, nút **Thêm giá NL**, **Ưu tiên**, **Sửa**) · **Đơn mua** (lọc ngày đặt, trạng thái) · **Nhận hàng và QC** (lọc ngày nhận) · **Lô nguyên liệu** (hạn dùng, QC, "cận date") · **Sự cố** (nút **Nhận xử lý / Đã xử lý / Đóng / Mở lại** như màn `qc-supplier-issue`) · **Tài liệu** · **Lịch sử** (+ Liên quan). Bấm dòng để mở chứng từ.
- **Bảng giá nhà cung cấp (`scm-supplier-material`) – bảng so sánh (UI-6.19, D-100):** chọn ngày xem giá (◀ ▶, Hôm nay); 4 thẻ: Nguyên liệu có giá / tổng · Chưa có NCC ưu tiên · Sắp hết hạn 7 ngày · Tăng giá ≥ 10%. Bảng **nguyên liệu (dòng, nhóm theo nhóm nguyên liệu – gập / mở) × nhà cung cấp (cột)**, mỗi ô **1 giá quy về ĐVT kho**; ô viền xanh = NCC ưu tiên, chấm xanh = rẻ nhất, rê chuột xem giá gốc + đơn vị, tối thiểu, số ngày giao, ngày giao, hiệu lực, % đổi lần trước. Chip **việc cần làm**: Chưa có giá · Chưa có NCC ưu tiên · Sắp hết hạn · Tăng giá ≥ 10% · NCC ưu tiên không còn rẻ nhất · Chưa quy đổi đơn vị. Bấm ô → form giá; ô trống **+ Thêm giá** (điền sẵn NCC + nguyên liệu); ★ trong ô = **Đặt ưu tiên**; chọn nhiều dòng → **Gia hạn hàng loạt**; **Nhập báo giá Excel**: chọn NCC → Tải mẫu (nguyên liệu đang có + giá hiện hành + cột Giá mới / Đơn vị / Áp dụng từ) → Tải lên → xem trước Tăng / Giảm / Mới / Lỗi → **Áp dụng** (mỗi dòng = giá mới); **Xuất Excel** bảng đang xem.
- **Form giá nguyên liệu của NCC (UI-6.19):** NCC* / Nguyên liệu* (gõ để tìm, mở từ trang NCC / nguyên liệu thì điền sẵn) · **Đơn giá*** (> 0) + **Giá tính theo*** (chỉ đơn vị quy đổi được về ĐVT kho; + tạo đơn vị đóng gói) – dưới ô hiện "= X đ / ĐVT kho" và "so với giá trước ±%" (tăng ≥ 10% → đỏ "đơn mua sẽ phải duyệt") · **Áp dụng từ ngày*** / Đến ngày (trống = chưa hết hạn) · Đặt tối thiểu · Số ngày giao · **Ngày giao trong tuần** (T2…CN / Hằng ngày) · Ưu tiên · Mã hàng của NCC · Yêu cầu chất lượng. Cột phải: **Lịch sử giá** (quy về ĐVT kho, %) + **So với NCC khác** (giá, ưu tiên, rẻ nhất, % đúng hẹn). **Luật lưu:** thêm giá mới → giá đang áp dụng của cùng NCC × nguyên liệu **tự kết thúc hôm trước** (không báo trùng); cùng ngày bắt đầu → "sửa giá ngày đó thay vì thêm"; **giá đã áp dụng không sửa đè** đơn giá / đơn vị – nút **Lưu giá mới từ ngày** (mặc định hôm nay); nút **Lưu thông tin phụ** chỉ đổi tối thiểu / ngày giao / mã hàng / yêu cầu / ngày kết thúc; bật ưu tiên → báo tên NCC bị bỏ ưu tiên.

### 4.5 Nguyên liệu, đơn vị – `scm-ingredient`, `scm-uom`, `scm-uom-conversion`
**Màn Đơn vị tính – gộp quy đổi (UI-6.22, D-103):** mục menu "Quy đổi đơn vị" đã ẩn. Danh sách: Mã · Đơn vị · Loại (**Gốc** / **Đóng gói**) · **= bao nhiêu đơn vị gốc** · **Đang dùng ở** (số nguyên liệu, giá NCC, dòng công thức, dòng chứng từ) · Trạng thái; lọc Tất cả / Gốc / Đóng gói. **+ Đơn vị gốc** (mã, tên, ký hiệu – kg, g, lít, ml là đơn vị chuẩn, khóa sửa). **+ Đơn vị đóng gói**: chọn loại bao bì (thùng / bao / khay / hộp / chai / can / túi / kiện / bình / lốc) + "1 đơn vị = [số] [đơn vị gốc]" → tên tự sinh (vd "thùng 10 kg"); đã có cùng kích cỡ → hệ thống chọn lại đơn vị đó. Đơn vị đã dùng không đổi được kích cỡ (tạo đơn vị mới). Bấm dòng để sửa; đơn vị gốc có link **Quy đổi khác** (giữa 2 đơn vị gốc khác loại – hiếm). Trong form Nguyên liệu, liên kết **+ Tạo đơn vị đóng gói** (cạnh nhãn Đơn vị mua) tạo ngay tại chỗ.

**Màn Nguyên liệu (DMTC-1, D-168 – thay cột nhóm bên trái):** bảng Mã · Tên (nhãn Cần sơ chế / Đã sơ chế) · Nhóm · ĐVT · Bảo quản · **NCC ưu tiên** (+ số NCC khác) · **Đơn giá / ĐVT** (giá đang hiệu lực của NCC ưu tiên; không có ưu tiên → NCC rẻ nhất) · **Dùng trong** (số món có công thức đang dùng). Cột giá / NCC chỉ hiện với người có quyền xem Bảng giá nhà cung cấp; cột Dùng trong chỉ hiện với người có quyền xem Công thức. Tab: **Tất cả · Chưa có giá NCC · Chưa dùng trong công thức · Chỉ 1 NCC**. Lọc: Nhóm · Bảo quản · Nhà cung cấp · Dạng · Trạng thái. **Quản lý nhóm** (nút trên đầu trang hoặc "Quản lý nhóm…" ở chân lọc Nhóm) mở hộp thoại: nhóm + số nguyên liệu, **+ Thêm nhóm**, ⋯ Đổi tên / Ngừng dùng (khóa khi nhóm còn nguyên liệu đang dùng) / Dùng lại; nhóm ngừng dùng không có trong ô chọn của form; tên nhóm không trùng, chỉ 1 cấp. Mục menu "Nhóm nguyên liệu" vẫn ẩn. Trong form nguyên liệu, chọn nhóm → **gợi ý loại bảo quản + đơn vị kho** theo đa số nguyên liệu cùng nhóm.

**Cách tìm và lọc (DMTC-1, D-168 – mọi danh sách):** ô tìm **không cần gõ dấu**, gõ nhiều từ bất kỳ thứ tự ("ca chim kho" ra "Cá chim kho …"; "suon" ra "Sườn …"), chữ khớp tô vàng. Nút lọc thả xuống chọn được **nhiều giá trị** (số bên cạnh = số dòng còn lại theo các lọc khác; > 8 lựa chọn có ô tìm; "Bỏ chọn"); lọc đang dùng hiện thành **thẻ có ✕** + "Xóa tất cả". Tab dưới tiêu đề là **việc cần xử lý** (có số). Mỗi trang 50 dòng (đổi 25 / 100 ở chân bảng). Bấm một dòng → trang chi tiết: nút **‹ n / N ›** (hoặc phím ← →) đi qua đúng các dòng **đang lọc**, **Danh sách** quay lại giữ nguyên tìm / lọc / tab / trang. Menu trái: nút **‹ Thu gọn** ở chân menu, hệ thống nhớ cho lần sau (máy tính).

**Form Nguyên liệu (UI-6.20, D-101; SCB-1.2) – 6 nhóm** (dùng chung cho Thêm / Sửa ở danh sách, nút Sửa trang chi tiết và "+ Tạo nguyên liệu mới" ở tab Công thức):
1. **Thông tin chung:** Tên* · **Nhóm nguyên liệu*** (chọn danh mục, + Thêm nhóm theo quyền) · Quy cách · Mã (tự sinh, chỉ đọc).
2. **Đơn vị:** **Đơn vị kho*** · Đơn vị mua · Đơn vị xuất – 2 ô sau **chỉ liệt kê đơn vị quy đổi được về đơn vị kho** (ghi "= N kg"), để trống = đơn vị kho.
3. **Bảo quản & ATTP:** **Loại bảo quản*** chọn 1 trong 3 – **Khô / thường**, **Mát 0–5 °C**, **Đông lạnh ≤ −18 °C** (mỗi loại ghi ngưỡng nhận hàng); **Quản lý hạn dùng** (1 công tắc) → **Hạn dùng (ngày)***; **Quản lý theo lô** tự bật khi có hạn dùng (tắt thì báo "xuất theo hạn dùng cần quản lý lô"); **Kiểm tra khi nhận** tự bật với Mát / Đông lạnh (chỉ QA tắt được, có cảnh báo ATTP); Điều kiện bảo quản (mô tả).
4. **Định mức:** **Hao hụt sơ chế %** (dùng khi công thức không ghi hao hụt riêng) · **Tồn tối thiểu**, **Tồn an toàn** (theo đơn vị kho) – kho có định mức riêng (màn Định mức tồn kho) thì dùng định mức kho; form liệt kê các kho đang có định mức riêng.
5. **Sơ chế & kho bảo quản (SCB-1.2, D-161):** nguyên liệu thô có ô **Cần sơ chế trước khi nấu** (hàng thô giao bếp sơ chế, cân lại rồi nhập kho dạng Đã sơ chế; công thức dùng dạng sơ chế) + **Giờ giữ tối đa ở kho bảo quản** (1–720 giờ, để trống = mặc định 24 giờ – cấu hình bản cài). Mã dạng Đã sơ chế / Đã nấu chỉ có ô giờ giữ, dạng chỉ đọc. Bản cài chưa bật quản lý sơ chế → dòng ghi "cài đặt ở đây sẽ áp dụng khi bật"; khi đã bật, lưu nguyên liệu thô có Cần sơ chế → **tự tạo mã dạng Đã sơ chế** (báo trong thông báo lưu).
6. **Ghi chú · Trạng thái** (Đang dùng / Ngừng dùng). Ngừng dùng nguyên liệu còn trong công thức / đề nghị / đơn mua chưa xong → vẫn lưu, báo *"Lưu ý: nguyên liệu còn trong …"* kèm số chứng từ.

**Một nguyên liệu – 3 dạng (SCB-1.2, D-161 a):** mã gốc = **Thô** (mua vào, có giá NCC); mã **Đã sơ chế** ("… (sơ chế)" – công thức dùng, nhập kho từ phiếu sơ chế) và **Đã nấu** ("… (đã nấu)" – chỉ khi có thành phẩm dư) là mã con, mã NL- tự sinh, kế thừa nhóm, đơn vị kho, bảo quản, luôn quản lý theo lô. Danh sách có cột **Dạng** (Thô · cần sơ chế / Đã sơ chế / Đã nấu) và dải lọc **Dạng nguyên liệu** (hiện khi đã có mã dạng con). Ô chọn nguyên liệu khi lập đề nghị mua / đơn mua / bảng giá NCC **chỉ có mã Thô**. Khi bản cài bật sơ chế mà còn nguyên liệu Cần sơ chế chưa có mã → dải cảnh báo + nút **Tạo mã sơ chế (N)** (quyền Thêm; chạy lại không tạo trùng). Trang chi tiết nguyên liệu → tab **Dạng & sơ chế**: 3 thẻ Thô → Đã sơ chế → Đã nấu (tồn mọi kho; dạng sơ chế: hao hụt sơ chế trung bình 30 ngày theo khối lượng, số phiếu, giá thực sau sơ chế = tiền hàng thô ÷ kg sau sơ chế; giờ giữ kho bảo quản), dạng chưa có mã → nút **Tạo mã …** (quyền Thêm); khối **Cài đặt sơ chế & kho bảo quản** và **Công thức dùng dạng sơ chế**. Mã gốc còn mã dạng con thì không xóa được. Ban đầu nguyên liệu thô nhóm Thịt …, gia cầm, thủy hải sản, rau củ được đánh dấu Cần sơ chế (gợi ý – bếp / mua hàng sửa ở form).

Lỗi thường gặp: *Chọn nhóm nguyên liệu trong danh mục*; *Giờ giữ tối đa ở kho bảo quản phải từ 1 đến 720 giờ*; *Chỉ tạo dạng sơ chế / đã nấu từ nguyên liệu thô (mã gốc)*; *Chọn đơn vị kho của nguyên liệu*; *Loại bảo quản phải là Khô / thường, Mát 0–5 °C hoặc Đông lạnh ≤ −18 °C*; *Đơn vị mua / xuất chưa quy đổi được về đơn vị kho*.

Danh mục chung. Lưu ý khi nhập nguyên liệu: kiểu bảo quản (Mát / Đông lạnh / thường – dùng để kiểm nhiệt độ nhận hàng), số ngày hạn dùng, tỷ lệ thu hồi, tồn an toàn. Quy đổi đơn vị phải có cho mọi cặp đơn vị công thức ↔ đơn vị tồn kho, thiếu thì MRP bỏ qua phần đó.
- *Nguyên liệu quản lý hạn dùng phải có số ngày hạn dùng lớn hơn 0*, *Tỷ lệ thu hồi phải trong (0, 100]*, *Hệ số quy đổi phải lớn hơn 0*, *Cặp quy đổi đơn vị này đã tồn tại*.

### 4.6 Trang chi tiết – đề nghị mua, đơn mua, nguyên liệu (UI-6)
Bấm một dòng ở **Đề nghị mua**, **Đơn mua** hoặc **Nguyên liệu** → mở **trang chi tiết toàn màn** (đường dẫn riêng, gửi được cho người khác; Ctrl + bấm hoặc bấm chuột giữa → mở tab mới). **← Danh sách** quay lại đúng bộ lọc, trang và vị trí cuộn đang xem. Quyền xem trang = quyền xem màn danh sách. Nút trên phần đầu là **đúng các nút trên dòng** của danh sách và chỉ hiện khi trạng thái / quyền cho phép (nút phụ nằm trong ⋯).
- **Đơn mua:** phần đầu số PO + trạng thái + nhãn "Giám đốc duyệt" (PO vượt ngưỡng), NCC, ngày đặt / giao dự kiến, đề nghị mua gốc (bấm để mở); **thanh tiến trình** Nháp → Chờ duyệt → Đã duyệt → Đã gửi NCC → Nhận một phần → Đã nhận đủ → Đóng (Hủy = đỏ). Nút **Nhận hàng**, **Gửi duyệt**, **Gửi NCC** / **Gửi lại NCC** (hộp sao chép tin – KD-1.6), **NCC đã xác nhận**, **Đóng PO**, **In đơn**; mục Thông tin đơn có **Gửi NCC** (giờ · kênh · người) và **NCC xác nhận**; ⋯ **Hủy đơn mua**, **Mở màn Phê duyệt**. 4 thẻ: Giá trị gồm VAT (chưa VAT) · Đã nhận % (số dòng còn chờ) · Phiếu nhập · Bị loại QC. Tab: Tổng quan · Dòng hàng (đặt / đơn giá / VAT / đã nhận / chờ QC / còn lại) · **Phiếu nhập & QC** (mỗi phiếu: kho, phiếu QC, kết quả, nhận / đạt / loại – bấm số phiếu mở trang phiếu nhập) · Duyệt (khi đã gửi duyệt) · Chứng từ liên quan · Tài liệu · Lịch sử.
- **Duyệt đề nghị mua (Phê duyệt › Đề nghị mua, FIX-E2E-1.6):** bảng dòng có **Nguyên liệu · Số lượng · Tồn hiện có · Nhà cung cấp · Đơn giá · Thành tiền · Ngày cần** (NCC + giá theo bảng giá NCC còn hiệu lực – ưu tiên NCC chính, rồi giá thấp nhất; chưa có giá thì ghi "Chưa có giá NCC") và **Thành tiền ước tính**; số tiền dạng 1.000.000.
- **Đơn mua tay:** **Ngày giao dự kiến không được trước ngày đặt hàng** (thêm mới và sửa).
- **Đề nghị mua:** tiến trình Nháp → Chờ duyệt → Đã duyệt → Đã lập PO (Từ chối / Hủy = đỏ); nút **Lập PO**, **Gửi duyệt**; ⋯ **Hủy**, **Mở màn Phê duyệt**. 4 thẻ: Số dòng · Giá trị ước tính · NCC gợi ý (số dòng chưa có giá) · PO đã lập. Tab: Tổng quan · Dòng đề nghị (NCC gợi ý, đơn giá, ước tính) · Đơn mua đã lập · Duyệt · Tài liệu · Lịch sử.
- **Nguyên liệu (hồ sơ – DMTC-1):** phần đầu tên, mã, nhóm, nhãn **Cần sơ chế** / **Dưới tồn tối thiểu** / **N lô sắp hết hạn**; nút **Sửa**, **Danh sách lô**; **Danh sách · ‹ n / N ›** (phím ← →). Cảnh báo: **chưa có giá NCC đang hiệu lực** (mã sơ chế: giá tính theo dạng thô – nút Xem dạng & sơ chế) · **NCC ưu tiên đắt hơn NCC rẻ nhất** (chênh %, nút Xem giá). Cột trái: **Thông tin chung** (mã, nhóm, ĐVT kho, quy cách, bảo quản, hạn dùng, tồn tối thiểu / an toàn, ghi chú) + **Chỉ số** (giá NCC ưu tiên, số NCC có giá, chênh rẻ nhất – đắt nhất, tồn khả dụng, giá mua gần nhất). Tab: **Giá nhà cung cấp** (rẻ → đắt, thanh so sánh, nhãn Ưu tiên / Rẻ nhất, giá hết hiệu lực, lịch sử giá mua theo đơn mua, nút **Bảng giá NCC**) · **Dùng trong món** (món có công thức đang dùng nguyên liệu này + định lượng; bấm tên món mở trang món nếu có quyền xem Món ăn) · **Tồn kho** (theo kho, lô còn tồn hết hạn trước xuất trước, giao dịch kho gần đây) · **Dạng & sơ chế** · Lô · Chứng từ liên quan · Tài liệu · Lịch sử.

### 4.7 Chọn nhà cung cấp theo giá thực sau sơ chế (SCB-1.5)
Điều hành › **Hao hụt & nhà cung cấp** (`dash-waste`): so các NCC của cùng một nguyên liệu theo **giá thực = giá mua ÷ (1 − hao hụt sơ chế)**, nhãn **rẻ nhất** / **ít mẫu**, biểu đồ hao hụt 6 tháng theo NCC, cảnh báo giao thiếu so phiếu giao NCC. Mua hàng / Trưởng mua hàng có nút **Xuất Excel** để gửi kèm khi đàm phán giá. Cách tính chi tiết: HDSD Ban điều hành mục *Hao hụt & nhà cung cấp*.

**Đề xuất chuẩn hao hụt (SCB-4.2, D-161 j):** tab **Chuẩn hao hụt** của màn này – hệ thống tính **trung vị** hao hụt đo 60 ngày theo nguyên liệu × NCC × khâu (sơ chế / giao); dòng đủ 8 phiếu trở lên chọn được. Tích dòng → sửa số ở ô **Đề xuất** nếu cần (mặc định = trung vị) → **Gửi đề xuất** → chọn ngày áp dụng → lãnh đạo duyệt ở **Phê duyệt › Chuẩn hao hụt**. Chuẩn được duyệt dùng làm dải cảnh báo (chuẩn ± 3 × độ lệch trung vị) trên màn và tin bot hằng sáng.

**Mua thẳng mã sơ chế sẵn (SCB-1.4b, D-162 f):** NCC giao hàng đã sơ chế → ô chọn nguyên liệu ở **Bảng giá NCC**, **Đề nghị mua**, **Đơn mua** cho chọn cả mã **… (sơ chế)** (không cho mã đã nấu). Nhận hàng mã sơ chế nhập kho thẳng, không qua phiếu sơ chế. So sánh: hồ sơ nguyên liệu tab **Dạng & sơ chế** – thẻ mã sơ chế hiện **Mua sơ chế sẵn** (giá NCC thấp nhất đang hiệu lực) và **Mua thô ÷ (1 − hao hụt)** (giá thô thấp nhất ÷ (1 − hao hụt TB 30 ngày)), kèm dòng "… đang rẻ hơn". Màn Hao hụt & nhà cung cấp có dòng nhãn **mua sơ chế sẵn** (hao hụt 0, giá thực = giá mua) cạnh các NCC hàng thô.

**Excel dưới tồn tối thiểu (SCB-1.4b, D-162 j):** Kho › Tồn kho → nút **Excel dưới tối thiểu** (gợi ý mua tới mức an toàn, NCC ưu tiên) – dùng để lên đề nghị mua bổ sung. Chi tiết: HDSD Kho mục 12.

### 4.8 Đơn mua tuần, đơn phát sinh, báo giá tháng (SCB-3)
Chỉ có khi công ty bật **đặt hàng theo tuần** (quản trị bật `Purchase:WeeklyOrder`). Tắt thì Kế hoạch mua chạy theo ngày như mục 4.1.

**Lịch một tuần:**
| Mốc | Việc |
|---|---|
| Ngày 25 (cấu hình) + cuối tháng | Hệ thống nhắc lấy báo giá tháng sau của các NCC → nhập vào **Bảng giá NCC** (Nhập báo giá Excel / Thêm giá, áp dụng từ ngày 1). |
| Trước tháng mới | **Bảng giá NCC → Báo giá tháng**: xem so với tháng trước (Tăng / Giảm / Giữ giá / Mới / Chưa báo giá) → **Chốt báo giá**. Chốt rồi thì giá trong tháng không sửa được; cần sửa → **Mở khóa** (bắt buộc ghi lý do). |
| Thứ 6 17:00 | Thực đơn tuần sau **khóa sửa** (Kế hoạch được nhắc từ 9:00 hôm trước). Sau mốc chỉ đổi món qua "Đổi món ngày này" có duyệt. |
| Thứ 7 17:00 | Hệ thống **tự chốt đơn tuần** `DT-YYMMDD-NNN`: lập đơn mua cho cả tuần T2 – CN theo từng NCC × ngày giao (thực đơn đã khóa × số suất khách đã chốt / gợi ý, trừ tồn). Mua hàng nhận thông báo kèm link. |
| Sau khi chốt | Duyệt đơn (đúng định mức tự duyệt), **gửi NCC** (Xuất Excel / tin nhắn), rồi **Ghi đã gửi NCC** một lần cho cả tuần. |
| Trong tuần | Khách **tăng** suất → job 14:00 tự lập **đơn phát sinh** (ghi lý do "Khách X +30 suất"); khách **giảm** → "Báo NCC giảm" như cũ (mục 4.1). |

**Tab Đơn tuần** (Kế hoạch mua → tab thứ 3):
1. ◀ ▶ chọn tuần (mặc định tuần sau). Nhãn **Nháp · tự chốt 17:00 Thứ 7 …** hoặc **Đã chốt DT-…**. Dòng nhỏ: thực đơn đã khóa chưa, báo giá tháng đã chốt chưa, bình quân suất / ngày.
2. Mỗi NCC một bảng: Nguyên liệu · Tồn · Giá · T2 … CN · Tổng · Thành tiền; các số đơn mua của NCC + trạng thái ở đầu bảng. **Bấm một dòng** → ngăn **Cách ra số** (từng ngày: nhu cầu thô = định lượng × suất, trừ tồn, làm tròn quy cách).
3. **Chốt đơn tuần ngay** – chốt sớm không chờ 17:00 Thứ 7 (thực đơn / báo giá chưa khóa thì vẫn chốt được nhưng có cảnh báo).
4. **Xuất Excel** – mỗi NCC một sheet, gửi NCC. **Ghi đã gửi NCC (n)** – chọn kênh (Zalo / Điện thoại / Email / Khác).
5. **Đơn phát sinh & báo giảm sau khi chốt** – liệt kê các đơn mua lập thêm / báo giảm, có lý do.
6. **Điều chỉnh dự kiến theo khách** – biết trước khách tăng / giảm (sự kiện, nghỉ lễ…) → **Điều chỉnh** ±% kèm **lý do** (bắt buộc). Chỉ áp lên số suất **gợi ý**; đơn khách đã xác nhận giữ nguyên. Đã chốt tuần rồi thì phần chênh đi bằng đơn phát sinh.

## 5. Trạng thái

| Chứng từ | Luồng |
|---|---|
| Nhu cầu nguyên liệu (từng dòng) | Đã tính → Thiếu / Đủ → Đã đề nghị mua |
| Đề nghị mua | Nháp → Chờ duyệt → Đã duyệt / Từ chối → Đã lập PO; Hủy |
| Đơn mua (PO) | Nháp → Chờ duyệt → Đã duyệt → Đã gửi NCC → Nhận một phần → Đã nhận đủ → Đóng; Hủy |

## 6. Lỗi / cảnh báo thường gặp

| Thông báo | Cách xử lý |
|---|---|
| Không có đơn Đã chốt cho ngày … – chốt đơn trước khi tính nhu cầu | Chờ 20:00 hoặc nhờ KD chốt đơn |
| Kế hoạch sản xuất … đã ở trạng thái … – không tính lại nhu cầu | Kế hoạch đã duyệt – dùng **Tính bổ sung** |
| Đề nghị mua … của lần tính trước đang ở trạng thái … – không tính lại được… | Dùng **Tính bổ sung**, hoặc từ chối / hủy đề nghị cũ |
| Không thiếu thêm so với các đề nghị mua đã lập – không lập đề nghị mua bổ sung | Đủ hàng |
| Cảnh báo: nguyên liệu … thiếu quy đổi đơn vị … | Thêm quy đổi đơn vị rồi tính lại |
| Cảnh báo: NCC … cần … ngày giao – đặt hôm nay không kịp ngày … | Đổi NCC ưu tiên / mua ngoài |
| Chưa có NCC đang hiệu lực cho: … – thêm bảng giá NCC rồi lập PO | Thêm dòng ở `scm-supplier-material` |
| PO tổng … đ ≥ 50.000.000 đ – cần Giám đốc duyệt | Bình thường – chờ Giám đốc |
| PO đã có phiếu nhập … – không hủy được (đóng PO bằng Close) | Dùng **Đóng** |
| PO còn phiếu nhập chưa ghi sổ: … | Nhân viên kho ghi sổ / hủy phiếu trước khi đóng |
| Nhà cung cấp đang ngừng giao dịch | Chọn NCC khác |
| Tỷ lệ dự phòng từ 0 tới 100 (%) / Chọn ít nhất một nguyên liệu | Sửa ô dự phòng / tick dòng |

## 7. Trên bot Telegram

Phân hệ **📦 Kho & mua hàng** (bot Vận hành):
- 🥬 **NL ngày mai** (`/nlmai`) – nhu cầu + thiếu hụt ngày mai.
- 🧾 **PO sắp về / trễ** (`/po`).
- 🚛 **Hàng về hôm nay** (`/hangve`).
- 📦 **Tồn dưới mức** (`/ton`), ⌛ **Cận date** (`/candate`).
- Thông báo: thiếu nguyên liệu sau MRP, PO trễ hẹn, 🔴 QC đầu vào không đạt.
- Duyệt đề nghị mua (cấp 1) trên bot: **⏳ Chờ tôi duyệt** – mức rủi ro **cao**, xác nhận 2 bước (xem `20_BOT_TELEGRAM.md`).
