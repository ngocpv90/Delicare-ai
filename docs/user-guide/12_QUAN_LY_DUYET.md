---
screens: [wf-inbox]
roles: []
updated: 2026-12-23
---
# 12 – Quản lý duyệt (màn Phê duyệt tổng – D-81, bố cục APR-UI-2 / D-145)

## 1. Bạn là ai

- Người duyệt theo ma trận D-79 (MENU-5): **CEO** (việc lớn: hợp đồng; duyệt **phiếu mua** – chỉ CEO, D-217 k), **COO** (việc vận hành), **SAL-HEAD** (sửa đơn sau chốt), **OPS-SCM-HEAD** (kiểm kê cấp 1), **FIN-ACC** (kiểm kê cấp 2), **FIN-HR** (đơn nghỉ / đổi ca), **QA** (kết luận kiểm tra hàng nhập, Đạt / Tạm giữ / Loại mẻ làm tay, Giữ / thả lô). Bảng đủ ở mục 3.
- **Người gửi không duyệt bất kỳ cấp nào của yêu cầu mình** (D-79 a5 – thay D-52 d; cấu hình `BusinessRules:ApprovalBlockSelfApproval`, mặc định bật; tài khoản quản trị được miễn). Yêu cầu do bạn gửi không hiện trong *Chờ tôi duyệt*; hộp duyệt hiện nhãn **Bạn gửi – chờ người khác duyệt**; bấm Duyệt báo *Bạn là người gửi yêu cầu này – cần người khác duyệt*. Bạn vẫn **hủy** được yêu cầu của mình.
- **Tab Tất cả** của màn Phê duyệt (xem mọi yêu cầu): chỉ CEO, CEO-PMO, COO (quyền *Tất cả yêu cầu duyệt* – chỉ xem, **không** làm người có nó duyệt được mọi loại) và FIN-IT. Người duyệt khác thấy Chờ tôi duyệt / Tôi đã gửi / Tôi đã duyệt.
- Quyền duyệt = quyền **Truy cập + Sửa** trên mục menu **"Phê duyệt › …"** (`#/wf-inbox?type=<màn>`) do quản trị cấp (`01_QUAN_TRI.md`).
- Bot: đã ngừng (D-208) – duyệt trên màn **Phê duyệt** (`wf-inbox`), mở được trên điện thoại (mục 7).

## 2. Màn hình được dùng

**APR-UI-1 (D-81):** sidebar chỉ còn **1 mục "Phê duyệt"** nằm trong nhóm **Điều hành**, ngay dưới **Bảng điều hành** (D-93), có số **chờ tôi duyệt**; người không có quyền Bảng điều hành vẫn thấy nhóm Điều hành chứa mục này. Mục hiện cho người có ít nhất một quyền duyệt, người có quyền xem hộp chung, hoặc người đang có yêu cầu đã gửi. Các mục cũ "Phê duyệt › <loại>" vẫn giữ trong hệ thống làm **quyền duyệt** (cấp ở màn Phân quyền – khối *Quyền duyệt*, `01_QUAN_TRI.md` §4.5) nhưng không còn trên menu; link cũ `#/wf-inbox?type=…` vẫn mở được (áp làm bộ lọc).

| screen-id | Menu › Mục | Dùng để |
|---|---|---|
| `wf-inbox` | Phê duyệt | Màn tổng: mọi việc chờ bạn duyệt, việc bạn đã gửi, việc bạn đã duyệt; tab Tất cả (CEO / CEO-PMO / COO / FIN-IT – chỉ xem) |
| `prod-plan` | Sản xuất › Kế hoạch sản xuất | Kế hoạch hệ thống giữ Nháp chờ COO cũng hiện trong màn Phê duyệt; nút **Sửa kế hoạch** mở màn này |
| `menu-menu` | Kế hoạch kinh doanh › Thực đơn tuần | Nút **Duyệt** thực đơn (COO) – thực đơn không có bước "gửi duyệt" nên không vào màn Phê duyệt |
| `menu-recipe` | Kế hoạch kinh doanh › Công thức chế biến | Duyệt cấp cuối = **khóa & áp dụng** luôn (BIZ-2.3) |
| `qc-inspection` | Chất lượng & ATTP › Kiểm tra hàng nhập | Nút **Kết luận** (quyền duyệt "Kiểm tra hàng nhập" – QA) – không vào màn Phê duyệt (D-81 g) |
| `prod-batch` | Sản xuất › Mẻ nấu | Nút **QC: PASS / HOLD / REJECT**, **Loại mẻ** (quyền duyệt "Mẻ nấu" – QA) |
| `scm-lot` | Kho › Lô hàng & hạn dùng | Nút **Tạm giữ / Mở giữ** lô (quyền duyệt "Giữ / thả lô" – QA) |

## 3. Các loại yêu cầu duyệt

| Loại (Loại nghiệp vụ) | Phát sinh khi | Cấp duyệt (mục "Phê duyệt › …") | Nhóm có quyền theo seed |
|---|---|---|---|
| Hợp đồng (CONTRACT) | KD **Gửi duyệt** hợp đồng | `crm-contract` | CEO |
| Đơn lệch > 30% (ORDER_DEVIATION) | **Không còn phát sinh** (BIZ-2.1: trước giờ chốt sửa số không đi duyệt, lệch > 30 % so TB 4 tuần chỉ cảnh báo). Yêu cầu loại này tạo trước đó vẫn duyệt / từ chối được | `crm-order` (Phê duyệt › Đơn đặt suất (sửa sau chốt)) | SAL-HEAD / COO |
| Đổi đơn sau giờ chốt (ORDER_CHANGE_AFTER_CUTOFF) | Yêu cầu đổi đơn sau 20:00 D-1 (nút **Yêu cầu sửa sau chốt** trong ngăn chi tiết đơn) | `crm-order` (Phê duyệt › Đơn đặt suất (sửa sau chốt)) | **SAL-HEAD (Trưởng KD) / COO** (D-79 d – thay SAL-CON) |
| **Phiếu mua** (PURCHASE_REQUEST, số `PM-…` – PM-1, D-180) | Mua hàng **Lập phiếu & gửi duyệt** ở màn Mua hàng | **Một cấp** `scm-pm` (Phê duyệt › Phiếu mua) – duyệt cả phiếu hoặc từng NCC × ngày giao; từ chối bắt buộc lý do (từ chối một nhóm → phiếu **Duyệt một phần**, đơn của nhóm đó hủy); phiếu **lập tay** hiện lý do người lập để CEO đọc; ngưỡng tự duyệt `BusinessRules:PurchaseSlipAutoApproveMaxAmount` = 0 (mọi phiếu đều duyệt) | CEO (MH-1.9, D-217 k – gán thêm nhóm khác trên ma trận quyền khi ủy quyền) |
| Đơn mua (PURCHASE_ORDER) | **Không còn phát sinh** – đơn mua sinh từ phiếu mua đã duyệt, không gửi duyệt riêng; bỏ ngưỡng 50 triệu (PM-1). Yêu cầu đề nghị mua / đơn mua tạo trước PM-1 vẫn duyệt / từ chối được (mở thẳng *Phê duyệt › Phiếu mua*) | – | – |
| Kiểm kê (STOCK_COUNT) | Kiểm kê chênh lệch > 2% | `scm-stockcount` (Phiếu kiểm kê – cấp 1) → `scm-stockcount-l2` (Phiếu kiểm kê – cấp 2) | OPS-SCM-HEAD / COO → FIN-ACC |
| Điều chỉnh tồn (STOCK_ADJUSTMENT) | Kho lập điều chỉnh tồn | `scm-adjustment` | COO |
| Công thức (RECIPE_VERSION) | Kế hoạch **Gửi duyệt** phiên bản công thức | `menu-recipe` | COO |
| **Hậu kiểm công thức** (RECIPE_REVIEW – CT-1, D-181) | Bếp trưởng **Áp dụng ngay** phiên bản công thức (bản mới đã dùng) | `menu-recipe` (Phê duyệt › Công thức) | COO: **Đồng ý** = giữ · **Từ chối** = *Hoàn tác về bản trước* (bắt buộc lý do). Thẻ ⚠ khi có nguyên liệu lệch trên đơn mua đã duyệt / đã gửi. Không duyệt hàng loạt |
| Đề xuất đổi món (MENU_CHANGE) | Lập đề xuất đổi món | `menu-change-request` | COO |
| Kế hoạch sản xuất | Nút **Duyệt** trên kế hoạch | `prod-plan` | COO |
| Thực đơn tuần | Nút **Duyệt** trên thực đơn | `menu-menu` | COO |
| Đơn nghỉ (LEAVE_REQUEST) | Nhân viên tạo đơn nghỉ | `hr-leave` | FIN-HR / COO |
| Đổi ca (SHIFT_SWAP) | Nhân viên tạo đơn đổi ca | `hr-swap` | FIN-HR / COO |
| Kết luận kiểm tra hàng nhập | Nút **Kết luận** trên phiếu QC đầu vào (không qua hộp duyệt) | `qc-inspection` | QA |
| Đạt / Tạm giữ / Loại mẻ làm tay | Nút QC trên mẻ (không qua hộp duyệt) | `prod-batch` (Phê duyệt › Mẻ nấu) | QA |
| Giữ / thả lô | Nút **Tạm giữ / Mở giữ** trên lô (không qua hộp duyệt) | `scm-lot` (Phê duyệt › Giữ / thả lô) | QA |
| Cấp tài khoản (USER_ACCOUNT_CREATE) | NS tích **Cấp tài khoản web** khi tạo nhân viên / **Đề nghị cấp tài khoản** ở hồ sơ | `adm-user` (Phê duyệt › Tài khoản) | FIN-IT |
| Đổi nhóm quyền (USER_ACCOUNT_GROUP) | Đổi chức danh mà nhóm gợi ý mới khác nhóm hiện tại | `adm-user` | FIN-IT |
| Mở lại tài khoản (USER_ACCOUNT_REOPEN) | Nhân viên nghỉ việc quay lại làm (trạng thái *Đang làm*) | `adm-user` | FIN-IT |

- Hợp đồng · Chính sách giá: CEO (D-79 a6 – CEO chỉ duyệt việc lớn; quá hạn vẫn leo thang lên CEO). Mục *Phê duyệt › Chính sách giá* là quyền duyệt **Phụ lục điều chỉnh giá** của hợp đồng (UI-6.4, D-83 – đóng GAP-PERM-03): tóm tắt giá cũ → giá mới, chênh %, ngày áp dụng, có file phụ lục đã ký chưa; mục cũ *Đề nghị mua hàng* (`scm-pr`) ẩn (D-52 a).
- DB đang chạy: quyền duyệt đặt bằng `DB/scripts/D79_permission_matrix.sql` (thay `BIZ2_order_approvers.sql`).

- **Hạn theo mốc nghiệp vụ (FIX-E2E-1.2, D-163 b):** các loại sau có hạn = **mốc của chứng từ**, không phải 48 giờ:
  - Sửa / thêm đơn sau giờ chốt, lệch suất, đổi món: **giờ bếp bắt đầu nấu** ngày ăn (mặc định 05:00).
  - Đề nghị mua: **15:00 hôm trước ngày cần hàng** (giờ gửi nhà cung cấp); gửi sau 15:00 thì hạn là 00:00 ngày cần.
  - Hợp đồng: **00:00 ngày hiệu lực** (hợp đồng ghi lùi ngày hiệu lực → hạn 48 giờ như cũ).
  - Công thức: giờ khóa thực đơn tuần (chỉ khi bật khóa tuần).
  - Kế hoạch sản xuất bị giữ: giờ bắt đầu nấu ngày sản xuất; ngày đã qua giờ nấu thì kế hoạch rời hộp duyệt.

  Quá mốc → **không duyệt / từ chối được nữa**; mỗi giờ hệ thống chuyển yêu cầu sang **Hết hạn**, chứng từ trả về như khi người gửi hủy (đề nghị mua về Nháp, đơn giữ số cũ…) và **báo người gửi** (⌛ Hết hạn duyệt – thông báo). Đã qua giờ bắt đầu nấu thì không gửi duyệt sửa đơn của ngày đó được nữa.
- Loại khác (nghỉ phép, đổi ca, đơn mua, kiểm kê, điều chỉnh tồn, tài khoản…): mỗi cấp **hạn 48 giờ**; quá hạn hiện nhãn **Quá hạn** nhưng **vẫn duyệt / từ chối được** (BIZ-1.6, D-77 f) – không phải hủy gửi lại; người gửi vẫn hủy được nếu muốn. Leo thang qua thông báo: quá hạn → báo người duyệt của cấp; quá thêm 24 giờ → báo **COO**; quá thêm 24 giờ nữa (48 giờ sau hạn) → báo **CEO**.
- Một người không duyệt hai cấp của cùng một yêu cầu (cấp sau phải do người khác).
- **Không duyệt yêu cầu về chính mình** (D-82 i): đơn nghỉ / đổi ca / tài khoản của chính nhân viên gắn với tài khoản người duyệt bị chặn – *Không duyệt yêu cầu về chính mình* – kể cả khi người khác lập hộ.
- **3 loại duyệt tài khoản (HR-ACC-1, D-82):** thẻ duyệt ghi nhân viên, đơn vị, chức danh, trạng thái làm việc, nhóm gợi ý theo chức danh, tên đăng nhập sẽ tạo (cảnh báo nếu trùng). Với **Cấp tài khoản** / **Đổi nhóm quyền**, IT **tích / bỏ nhóm quyền** ngay trên thẻ (ô *Nhóm quyền sẽ cấp*) rồi **Duyệt** – nhóm đã chọn được lưu vào yêu cầu. Duyệt **Cấp tài khoản** xong hiện hộp **Đã cấp tài khoản** (mật khẩu tạm 1 lần nếu nhân viên chưa liên kết bot). Từ chối: không tạo / giữ nguyên. Người duyệt nghỉ việc: yêu cầu đang giữ chuyển bậc kế ngay khi tài khoản bị khóa.

### Thực đơn tuần và đổi món (TDM, D-224)
- **Duyệt & công bố** thực đơn tuần: xem thanh cảnh báo (ô trống, Không phục vụ, trùng món, FC > 65 %) → tích **Tôi đã xem các cảnh báo** → Duyệt & công bố (hoặc Trả lại có lý do). Chỉ món chưa có công thức khóa làm không duyệt được. Không duyệt được thực đơn chính mình lập.
- Thứ Sáu tuần trước 09:00 hệ thống nhắc COO; chưa duyệt đến **15:00** thì **CEO duyệt thay** được.
- Yêu cầu **đổi món / đổi cả menu** vượt luật (khác nhóm, FC > 65 %, vượt trần, sau giờ chốt) và mọi yêu cầu **bổ sung món** về hộp Phê duyệt › Đổi món: tóm tắt ghi món / menu cũ → mới, ngày, bữa, số suất; duyệt xong thực đơn và đơn của mọi khách đổi theo.

### Kế hoạch tuần (KHT, D-228 – khi bật Kế hoạch tuần)
- **Thực đơn tuần – cấp COO / cấp Tổng giám đốc:** COO duyệt trước (chưa công bố), Tổng giám đốc duyệt sau (công bố). Một người không duyệt cả hai cấp. Nhóm duyệt thay Tổng giám đốc (nếu quản trị cấu hình) chỉ duyệt được từ 15:00 thứ Sáu tuần trước: từ giờ đó yêu cầu hiện trong **Chờ tôi duyệt** của họ với nhãn **Duyệt thay** (trước giờ đó không hiện); có cảnh báo thì ghi chú "đã xem" khi duyệt. Lịch sử ghi "Duyệt thay".
- **Kế hoạch tuần – cấp COO / cấp Tổng giám đốc:** mở thẳng Kế hoạch tuần › bước 4. Số đã đổi từ lúc trình (vd. khách trả lời) → bảng thay đổi hiện trước, phải tích **Tôi đã xem các thay đổi** mới duyệt được. Có cảnh báo → tích **Tôi đã xem các cảnh báo**. Trả lại bắt buộc lý do.
- Quá 20:00 thứ Sáu mà kế hoạch chưa duyệt: hệ thống **vẫn** mua / nấu / giao như thường; COO + Tổng giám đốc nhận một cảnh báo đỏ.

## 4. Thao tác từng bước – màn Phê duyệt (`wf-inbox`)

1. Bấm **Phê duyệt** trên sidebar. Đầu màn: 4 thẻ **Chờ tôi duyệt** (số có cảnh báo / bình thường) · **Quá hạn** · **Hết hạn trong 8 giờ** · **Tôi gửi đang chờ** (lâu nhất bao lâu). Ô **Tìm** (số chứng từ, khách, NCC, người gửi) lọc ngay tại chỗ. Danh sách tự làm mới 30 giây.
2. Tab **Chờ tôi duyệt** (APR-UI-2 – D-145): danh sách **toàn chiều rộng**, lọc nhanh theo phân hệ (Kinh doanh · Thực đơn · Mua hàng · Kho · Sản xuất · Chất lượng · Nhân sự · Quản trị hệ thống – có số). Xếp sẵn: **quá hạn → sắp hết hạn → cũ nhất**. Mỗi dòng: ô chọn · loại + số chứng từ + nhãn **✓ Bình thường** / **⚠ N cảnh báo** · tóm tắt · người gửi, giờ gửi, cấp · hạn (đỏ = quá hạn, cam = còn dưới 8 giờ) · 3 nút luôn thấy: **Xem chi tiết ▾ · Từ chối · Duyệt**.
3. **Duyệt ngay trên dòng**: yêu cầu bình thường bấm **Duyệt** là xong (1 lần bấm, không cần mở chi tiết). Dòng mờ dần rồi biến khỏi danh sách, hiện "Đã duyệt …", số trên tab / thẻ / sidebar giảm ngay.
4. **Xem chi tiết ▾**: khối chi tiết mở **ngay dưới dòng** (mặc định ẩn; bấm **Ẩn chi tiết ▴** để đóng): vì sao cần duyệt, cảnh báo, thông tin chính, các dòng chứng từ (ô bất thường tô màu, bảng dài cuộn ngang riêng), thay đổi trước → sau, tiến trình các cấp, ô **Ý kiến**, link **Mở chứng từ ↗**. Mở nhiều dòng cùng lúc được để so sánh. Nút **Duyệt & mở việc tiếp** (hoặc **Ctrl + Enter** trong ô ý kiến) duyệt xong tự mở chi tiết dòng kế.
5. **Yêu cầu có cảnh báo**: nút chính là **Xem & duyệt** → mở chi tiết; đọc cảnh báo, tích **Tôi đã xem cảnh báo** thì nút đổi thành **Duyệt**.
6. **Từ chối**: bấm **Từ chối** trên dòng → chi tiết mở, con trỏ ở ô **Ý kiến** – nhập lý do (bắt buộc; bỏ trống → báo "Nhập lý do từ chối") rồi bấm **Xác nhận từ chối** ngay cạnh ô. Kế hoạch sản xuất giữ Nháp không có Từ chối – bấm **Sửa kế hoạch**.
6a. **Duyệt / từ chối hàng loạt (mọi loại)**: tích ô chọn từng dòng hoặc **Chọn tất cả N yêu cầu đang lọc** (theo phân hệ / tìm kiếm đang áp) → thanh cố định ở đáy màn: **Đã chọn N yêu cầu · có M cảnh báo** · **Bỏ chọn** · **Từ chối N…** (một lý do chung, bắt buộc) · **Duyệt N**. Trong nhóm chọn có yêu cầu cảnh báo → hộp xác nhận liệt kê từng yêu cầu + cảnh báo, phải tích **Tôi đã xem các cảnh báo trên** mới bấm được **Duyệt**. Máy chủ kiểm lại quyền + quy tắc **từng yêu cầu** (mỗi yêu cầu xử lý riêng – một cái lỗi không chặn cái khác) và báo kết quả, vd. "Đã duyệt 7 / 8 – 1 không duyệt được: DN-… : Không còn chờ bạn duyệt"; dòng lỗi được giữ lại. Ô chọn bị tắt (di chuột xem lý do) ở loại phải xử lý từng cái – hiện có **Kế hoạch sản xuất** giữ Nháp chờ COO. Không có yêu cầu nào chờ bạn → không có ô chọn / nút.
7. Tab **Tôi đã gửi**: yêu cầu của bạn còn mở – đang chờ ai (tên người có quyền duyệt cấp đó), đã chờ bao lâu, cấp; nút **Nhắc người duyệt** (mỗi yêu cầu tối đa **1 lần / 4 giờ** – `ApprovalRemindHours`; bấm sớm hơn báo "Đã nhắc lúc … – nhắc lại được sau …") và **Hủy** (lý do bắt buộc).
8. Tab **Tôi đã duyệt**: 50 quyết định gần nhất (đã duyệt / từ chối, ý kiến). Tab **Tất cả** (CEO / CEO-PMO / COO / FIN-IT): mọi yêu cầu – chỉ xem.

**Cảnh báo máy chủ tính (D-81 f – chỉ đọc dữ liệu có sẵn; ngưỡng trong `BusinessRules`):** PO – giá dòng cao hơn lần mua trước cùng NCC ≥ 10 %, NCC không phải ưu tiên cho nguyên liệu, PO lập tay không từ đề nghị mua; ĐN mua – tồn + đề nghị vượt định mức tối đa; sửa đơn sau chốt – kế hoạch ngày ăn đã duyệt / phát hành (sẽ sinh mẻ bổ sung), lệch > 30 %; kiểm kê – dòng lệch > 5 %; đơn nghỉ – ca đã phân trong ngày nghỉ chưa có người thay; hợp đồng – giá suất thấp hơn giá vốn chuẩn bình quân; mọi loại – người gửi bị từ chối loại này ≥ 2 lần / 30 ngày; người duyệt cấp này đang nghỉ (đã báo bậc leo thang).

**Người duyệt nghỉ (D-81 i):** mọi người có quyền duyệt cấp đang chờ đều có đơn nghỉ **Đã duyệt** hôm nay → hệ thống báo ngay **COO** (COO cũng nghỉ → **CEO**) bằng thông báo, không chờ 48 giờ; yêu cầu hiện cảnh báo "Người duyệt cấp này đang nghỉ". Ủy quyền đích danh: GAP-APR-04 (chưa làm).

Đơn nghỉ / đổi ca vẫn duyệt được ngay trên `hr-leave` / `hr-swap` (tab **Xử lý đơn**).

## 5. Trạng thái yêu cầu duyệt

| Yêu cầu | Cấp duyệt |
|---|---|
| Chờ duyệt → Đang duyệt (đã qua ≥ 1 cấp) → Duyệt / Từ chối; Hủy | Chờ → Duyệt / Từ chối / Bỏ qua |

## 6. Lỗi / cảnh báo thường gặp

| Hiện tượng / thông báo | Cách xử lý |
|---|---|
| Không thấy yêu cầu trong "Chờ tôi duyệt" | Chưa tới cấp của bạn, hoặc bạn không có quyền mục "Phê duyệt › …" tương ứng – xem tab "Đang chờ" |
| Bản ghi nghiệp vụ hiện "–" ở yêu cầu điều chỉnh tồn | Điều chỉnh tồn chỉ tạo bút toán sau khi duyệt – xem chi tiết đề xuất trong yêu cầu. Đơn mua / đơn lệch / sửa đơn sau chốt mở được chứng từ; sửa đơn sau chốt hiện bảng **Đề xuất sửa đơn** (đang đặt → đề xuất) |
| Bạn không có quyền duyệt loại yêu cầu này | Xin quản trị cấp mục "Phê duyệt › …" |
| Yêu cầu có cảnh báo – cần xác nhận đã xem cảnh báo trước khi duyệt | Duyệt hàng loạt có yêu cầu cảnh báo: tích **Tôi đã xem các cảnh báo trên** trong hộp xác nhận |
| Nhập lý do từ chối (dùng chung cho các yêu cầu đã chọn) | Từ chối hàng loạt bắt buộc lý do |
| Đã duyệt x / y – … không duyệt được: … | Các dòng lỗi vẫn ở lại danh sách (đã xử lý bởi người khác / hết quyền / chứng từ đổi) – đọc lý do từng dòng |
| Kế hoạch sản xuất phải mở xem và phát hành từng kế hoạch | Ô chọn của kế hoạch SX bị tắt – bấm **Sửa kế hoạch** / **Duyệt** trên dòng |
| Bạn đã quyết định cấp … của yêu cầu này – cấp sau phải do người khác duyệt | Chuyển người khác duyệt |
| Bước duyệt cấp … đã quá hạn (…) – người gửi hủy yêu cầu và gửi duyệt lại | Báo người gửi hủy và gửi lại |
| Yêu cầu đã quá hạn duyệt (giờ … ) – hệ thống sẽ chuyển Hết hạn, người gửi lập lại nếu còn cần | Đã qua mốc nghiệp vụ – không duyệt nữa; trong 1 giờ yêu cầu tự Hết hạn |
| Đã qua giờ bắt đầu nấu … – không gửi duyệt được nữa | Bữa đó đã bắt đầu nấu – không sửa đơn được |
| Nội dung chứng từ đã thay đổi sau khi gửi duyệt – gửi duyệt lại | Người gửi gửi duyệt lại |
| Yêu cầu không còn chờ duyệt (trạng thái: …) | Đã có người xử lý – làm mới |
| Chỉ người gửi yêu cầu được hủy / Phải ghi lý do hủy… | |
| Chưa cấu hình bước duyệt cho loại … | Báo IT |
| Trang hợp đồng / đơn / PO không có nút **Duyệt / Từ chối** dù bạn có quyền duyệt | Máy chủ trả "được quyết định" theo cấp đang chờ: bạn là người gửi, đã duyệt cấp trước, hoặc chưa tới cấp của bạn → nút ẩn (FIX-E2E-1.5). Nút **Tạo mới** cũng chỉ hiện khi có quyền Thêm trên màn |
| Không thấy nút **Duyệt** kế hoạch / thực đơn / **Khóa & áp dụng** công thức | Tài khoản không có quyền Duyệt loại đó (mục Phê duyệt tương ứng trên ma trận quyền) – nút chỉ hiện với người được duyệt |

## 7. Duyệt trên điện thoại (bot Telegram đã ngừng từ 21/12/2026 – D-208)

- Mở màn **Phê duyệt** (`wf-inbox`) trên điện thoại (giao diện co giãn) – cùng danh sách, cùng thẻ duyệt, cùng chốt chặn như trên máy tính (mục 4).
- Tin "Chờ bạn duyệt" khi có yêu cầu mới, tin người gửi bấm **Nhắc người duyệt**, **tổng hợp cuối ngày** (từ `Messaging:ApprovalDigestHour` = 18 giờ, 1 lần / ngày), kết quả duyệt cho người gửi, quá hạn (24 giờ báo COO, 48 giờ báo CEO), người duyệt nghỉ → báo ngay bậc kế: nhận qua thông báo web (`00_CHUNG.md` mục **Thông báo sau khi bỏ bot**).
- Không còn bước liên kết tài khoản Telegram cho người duyệt.
