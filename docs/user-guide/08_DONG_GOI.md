---
screens: [hr-my, ai-tasks, crm-customer, crm-order, sal-retail-order, menu-menu, menu-recipe, menu-dish, scm-issue, scm-inv-balance, prod-plan, prod-batch, prod-waste, qc-checklist-result, qc-temperature, qc-cleaning, qc-checklist, log-packing-order, log-route, log-execution, log-packaging-ledger, log-packaging-type, log-packaging-norm, hr-shift-assign, hr-attendance, hr-leave, hr-shift, prod-line, log-vehicle, knowledge, knowledge?folder=20, knowledge?folder=30, knowledge?folder=45, knowledge?folder=50, knowledge?folder=55, knowledge?folder=70, knowledge?folder=80, knowledge?folder=99, knowledge?folder=15, knowledge?folder=80-hdsd]
roles: [OPS-KIT, OPS-LOG]
updated: 2026-11-28
---
# 08 – Chia suất / đóng gói

## 1. Bạn là ai

- Người dùng: **Tổ Chia suất / Đóng gói** (OPS-KIT-PORT) và điều phối giao nhận khi lập lệnh đóng gói cho chuyến.
- Nhóm quyền: **OPS-KIT** (tổ Chia suất / Đóng gói) được **Thêm + Sửa** trên `log-packing-order`, `log-packing-result` (D-69); OPS-LOG, OPS-POS, SAL-CS như trước.
- Bot: đã ngừng (D-208) – đóng gói làm trên web.
- Việc chính: lập lệnh đóng gói từ mẻ **Đạt QC**, bắt đầu, ghi kết quả (đạt / hỏng / loại, loại khay).

## 2. Màn hình được dùng

<!-- MENU5:BEGIN – bảng sinh từ ma trận D-79 (tools/AppDelicare.CodeGen --layers security), không sửa tay -->
Quyền theo ma trận D-79 (đủ 20 nhóm: `docs/claude/MENU5_MATRIX.md`).

| Menu › Mục | screen-id | OPS-KIT | OPS-LOG |
|---|---|---|---|
| Trang chủ › Trang chủ | `home` | X | X |
| Trang chủ › Giao việc | `wf-task` | X | X + Thêm |
| Trang chủ › Trợ lý | `ai-bot-tro-ly` | X | X |
| Phê duyệt › Xếp xe chưa đủ hàng | `wf-inbox?type=log-load-short` | — | Duyệt |
| Phê duyệt › Lệnh của agent | `wf-inbox?type=ai-agent-cmd` | Duyệt | Duyệt |
| Phê duyệt › Duyệt SOP | `wf-inbox?type=kb-sop` | — | Duyệt |
| Ban điều hành › Hao hụt & nhà cung cấp | `dash-waste` | X | — |
| Ban điều hành › Bản tin bếp đầu ca | `ai-ban-tin-bep` | X | — |
| Khách hàng & NCC › Khách hàng | `crm-customer` | — | X |
| Khách hàng & NCC › Phản ánh khách hàng | `log-complaint` | — | S |
| Kế hoạch kinh doanh › Món ăn | `menu-dish` | X | — |
| Kế hoạch kinh doanh › Thực đơn tuần | `menu-menu` | X | X |
| Kế hoạch kinh doanh › Đăng ký suất tuần | `crm-order-week` | — | X |
| Kế hoạch kinh doanh › Đơn hàng theo ngày | `crm-order` | — | X |
| Kế hoạch kinh doanh › Kế hoạch tuần | `week-plan` | X | X |
| Kế hoạch kinh doanh › Công thức chế biến | `menu-recipe` | S | — |
| Kho › Việc kho hôm nay | `scm-today` | X | — |
| Kho › Kho bảo quản hôm nay (tab của Việc kho hôm nay, không lên menu) | `scm-kstore` | X | — |
| Kho › Sơ chế hôm nay (tab của Việc kho hôm nay, không lên menu) | `scm-prep` | S (In) | — |
| Kho › Tình trạng kho | `scm-inv-balance` | X | — |
| Kho › Chứng từ kho | `scm-docs` | X | — |
| Kho › Xuất kho (tab của Chứng từ kho, không lên menu) | `scm-issue` | X | — |
| Sản xuất › Kế hoạch sản xuất | `prod-plan` | X | X |
| Sản xuất › Bếp hôm nay | `prod-kitchen-today` | S | — |
| Sản xuất › Chia suất & đóng gói | `log-packing-order` | S | X |
| Sản xuất › Sổ sản xuất | `prod-book` | X (IX) | — |
| Chất lượng & ATTP › Ghi ATTP hôm nay | `qc-record` | S | S |
| Chất lượng & ATTP › Sổ ATTP | `qc-book` | X (IX) | X (IX) |
| Chất lượng & ATTP › Bộ kiểm tra ATTP | `qc-checklist` | X | — |
| Chất lượng & ATTP › Kiểm tra theo ca / mẻ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-checklist-result` | S | S |
| Chất lượng & ATTP › Nhật ký nhiệt độ (tab của Ghi ATTP hôm nay, không lên menu) | `qc-temperature` | S | S |
| Chất lượng & ATTP › Vệ sinh khay hộp (tab của Ghi ATTP hôm nay, không lên menu) | `qc-cleaning` | S | — |
| Giao vận › Kế hoạch giao vận | `log-plan` | — | S |
| Giao vận › Giao hàng hôm nay | `log-route` | — | S |
| Giao vận › Chuyến của tôi | `log-my-trip` | — | Sửa |
| Giao vận › Sổ giao hàng | `log-execution` | — | S |
| Giao vận › Khay hộp theo khách (tab của Sổ giao hàng, không lên menu) | `log-packaging-ledger` | — | S |
| Kế toán › Đối soát suất ăn | `crm-reconciliation` | — | X |
| Nhân sự › Phân ca | `hr-shift-assign` | X | — |
| Nhân sự › Chấm công | `hr-attendance` | X | — |
| Nhân sự › Nghỉ & đổi ca | `hr-leave` | X | — |
| Danh mục & tài liệu › Danh mục | `sys-catalog` | X | X |
| Danh mục & tài liệu › Kho tri thức | `knowledge` | X | X |
| Danh mục & tài liệu › Ca làm việc | `hr-shift` | X | — |
| Danh mục & tài liệu › Dây chuyền & trạm bếp | `prod-line` | X | — |
| Danh mục & tài liệu › Xe giao hàng | `log-vehicle` | — | Q |
| Danh mục & tài liệu › Loại hộp / khay | `log-packaging-type` | X | S |
| Danh mục & tài liệu › Định mức bao bì | `log-packaging-norm` | X | X |
| Danh mục & tài liệu › Hướng dẫn sử dụng | `user-guide` | X | X |
| Danh mục & tài liệu › 20 Kinh doanh & Hợp đồng | `knowledge?folder=20` | — | X |
| Danh mục & tài liệu › 30 Thực đơn & Công thức | `knowledge?folder=30` | S | — |
| Danh mục & tài liệu › 45 ATTP | `knowledge?folder=45` | X | X |
| Danh mục & tài liệu › 50 Sản xuất | `knowledge?folder=50` | S | — |
| Danh mục & tài liệu › 55 Giao vận | `knowledge?folder=55` | — | S |
| Danh mục & tài liệu › 70 Nhân sự | `knowledge?folder=70` | X | X |
| Danh mục & tài liệu › 80 Đào tạo | `knowledge?folder=80` | X | X |
| Danh mục & tài liệu › 99 Mẫu | `knowledge?folder=99` | X | X |
| Danh mục & tài liệu › 15 Họp & giao ban | `knowledge?folder=15` | S (IX) | X (IX) |
| Danh mục & tài liệu › 80 › Hướng dẫn sử dụng | `knowledge?folder=80-hdsd` | X | X |
| Quản trị hệ thống › Giao xử lý câu hỏi trợ lý | `ai-tasks` | S | S |
<!-- MENU5:END -->

## 3. Việc trong ca

| Thời điểm | Việc |
|---|---|
| Mẻ được QC **Đạt** | Lập lệnh đóng gói (tự chia theo đơn, hoặc lập tay từng đơn) |
| Bắt đầu chia suất | **Bắt đầu** lệnh |
| Xong | **Ghi kết quả** – số đạt + hỏng + loại phải bằng số kế hoạch |
| Trước giờ xe chạy | Mọi mẻ của ngày / ca phải **Đã đóng gói** và đã lưu mẫu, nếu không xe không xuất phát được |

## 4. Thao tác từng bước

### 4.1 Chia suất & đóng gói – `log-packing-order` (UI-6.34)
**Luật:** một thực đơn nhiều món, mỗi món nhiều mẻ – **chỉ giao khi điểm giao đã đủ toàn bộ thực đơn** (không giao theo món / mẻ xong trước). Lệnh đóng gói vẫn **tự sinh theo mẻ** khi mẻ đạt (dữ liệu nền); không lập tay.
1. Chọn **ngày** (‹ Hôm nay ›) và **nút ca** (giờ bắt đầu · số điểm giao còn cần chia). Ba tab: **Cần chia** · **Theo món** · **Đã đủ thực đơn** (GH-2, D-198 c – bỏ dải bước, thẻ chỉ số, dòng mô tả).
2. **Cần chia / Đã đủ thực đơn:** dòng = điểm giao **nhóm theo chuyến của ca** (tiêu đề nhóm: số chuyến · giờ xuất bến · xe · x/y điểm đủ; chuyến đi sớm trước, cuối "Chưa gán chuyến"); cột **Suất ca** (số suất của điểm trong ca) rồi mỗi món một cột (đầu cột "x/y mẻ đạt", món đếm theo cái / hộp / hũ… ghi kèm đơn vị). Điểm xong → "Đủ thực đơn" cho chuyến **của ca đó** (GH-1).
   - Ô **chờ mẻ** (xám): món chưa đủ mẻ đạt – khóa. Mẻ nấu thêm chưa đạt → món quay lại chờ cho điểm còn thiếu phần.
   - Ô **sẵn sàng** (viền xanh): bấm → hộp nhỏ, mặc định đủ số; chỉ gõ khi **hỏng / thiếu** (số + lý do). Món đếm theo phần / cái / hộp… (kể cả món không ghi đơn vị = suất) chỉ nhận **số nguyên** – số phần mỗi điểm đã làm tròn sẵn, tổng vẫn khớp số của ca (D-198 d).
   - Ô **đã chia** (✓ xanh nhạt) · **hỏng / thiếu** (đỏ, "thiếu N") · **không áp dụng** (món không thuộc lựa chọn của điểm).
   - **Xong điểm giao** (cột cuối) – ghi mọi món sẵn sàng của điểm. Đủ mọi món → nhãn **Đủ thực đơn**.
3. **Theo món:** mỗi món một dòng – mẻ đạt · phần cần · đã chia · tiến độ · nút **Xong món này · n điểm** (hỏi lại một lần) ghi đủ số cho mọi điểm giao của món.
4. Điện thoại: bảng thành thẻ từng điểm giao. Mẻ còn dư dưới 1 phần của món đếm được (vd 1.630,7 phần nấu, chia 1.630) vẫn coi là **đã đóng gói xong** – không chặn Xuất bến.
- Lỗi: *Món … chưa đủ mẻ đạt – chưa chia được*; lập tay: *Lệnh đóng gói do hệ thống tự sinh khi mẻ đạt.*
- Mục "Kết quả đóng gói" đã ẩn (link cũ mở màn này).

### 4.1b Phiếu chia theo gam (DLM, D-230 – chỉ khi quản trị bật)

- Tab **Phiếu chia** cho biết mỗi món chia bao nhiêu gam (hoặc mấy cái) một suất, bao nhiêu suất, tổng cân và giao cho ai.
- Dòng **nền cam** là điểm giao có định lượng riêng đã được duyệt: chia trước, để riêng thùng. Dòng dưới là phần chuẩn của **Các điểm còn lại**.
- **In phiếu** ra giấy A4, kèm **tem dán thùng** cho từng điểm có định lượng riêng.
- Số suất trên phiếu luôn là số suất của đơn. 200 suất × 350 g vẫn là 200 suất.

## 5. Trạng thái

| Chứng từ | Luồng |
|---|---|
| Lệnh đóng gói | Kế hoạch → Đang đóng gói → Đã đóng gói; Hủy |
| Mẻ | … Đạt → Đã đóng gói |

## 6. Lỗi / cảnh báo thường gặp

| Thông báo | Cách xử lý |
|---|---|
| Chưa có mẻ nào đạt kiểm tra chất lượng để đóng gói | Chờ QA cho Đạt |
| Chưa có đơn hàng đã chốt / đang sản xuất để đóng gói | Đơn chưa chốt – báo KD |
| Chỉ lập lệnh đóng gói từ mẻ Đạt QC (mẻ … đang …) | Mẻ chưa đạt |
| Tổng số phần các lệnh đóng gói của mẻ … vượt số phần đạt của mẻ | Giảm số phần |
| Mẻ … đã chia hết số phần đạt cho lệnh đóng gói | Không lập thêm |
| Đạt + hỏng + loại phải bằng số kế hoạch (… phần) | Sửa số cho khớp |
| Số lượng không được âm / Nhập số phần đóng lớn hơn 0 | Sửa số |
| Mẻ … chưa được đóng gói: … | Mẻ chưa đủ điều kiện ATTP (nhiệt độ lõi, sản lượng, lỗi trọng yếu) |
| Mẻ …: phải xong công đoạn Chia suất trước khi đóng gói | Mở mẻ → tab **Công đoạn** → **Xong** công đoạn Chia suất |
| Bạn không có quyền … trên màn hình Đơn đóng gói | Thiếu quyền Sửa – C-17 |

## 7. Định mức bao bì & tự xuất khi đóng gói (ACC-6, D-131 j) – `log-packaging-norm`

- Màn **Đóng gói & Giao hàng › Định mức bao bì**: ma trận vật tư bao bì (hộp, đũa thìa, cốc, găng tay… mã CC…) × loại suất (Sáng · Trưa · Tối · Đêm · Cơm suất), ô = **số dùng cho 100 suất**.
- **Kế hoạch** (OPS-PLAN) sửa trong ô → **Lưu bản nháp** → **Gửi duyệt** ở đầu cột (duyệt như công thức món ở Phê duyệt › Công thức). Duyệt xong mới áp dụng; dòng nhỏ "đang áp dụng: …" cho thấy số cũ. Đang chờ duyệt thì không sửa được.
- Bếp **ghi kết quả đóng gói** (màn chia suất & đóng gói) → hệ thống lập phiếu xuất bao bì Nháp theo ca cho số suất đạt (mỗi đơn tính 1 lần theo món đóng nhiều suất nhất). Ghi thêm trong ca → chỉ lập phiếu bổ sung phần suất mới. Thông báo sau khi ghi cho biết số phiếu đã lập hoặc "Chưa có định mức bao bì đã duyệt…" – câu này **chỉ nêu loại suất của ca vừa chia và chỉ báo ở lần chia đầu của ca**. Người có quyền Sửa Định mức bao bì (Kế hoạch) thấy dòng **Việc của tôi** "Chưa có định mức bao bì đã duyệt – suất …" khi ca hôm nay / ngày mai có giao mà loại suất chưa có định mức đã duyệt (bản đang chờ duyệt không nhắc) → **Lập định mức**.
- Nhân viên kho sửa / ghi sổ phiếu ở Kho; không ghi thì tự ghi sổ khi hết ca (23:30). Kế toán thấy chứng từ **Xuất bao bì** theo buổi.
- Thiếu vật tư bao bì → hệ thống thông báo Mua hàng phần thiếu của ca để đưa vào phiếu mua (nút 🛒 Tạo yêu cầu mua trên tin bot đã bỏ – D-208).
- Món bao bì (BB-…) không hiện ở danh mục món / chọn món thực đơn – chỉ sửa ở màn Định mức bao bì.
- Cơm suất (bán lẻ) chưa tự lập phiếu (ca không cho biết cơm suất) – kho lập tay.

## Loại hộp / khay và phí thất thoát (PKG-FEE, 28/11/2026)

- **Đóng gói & Giao hàng › Loại hộp / khay**: danh mục loại hộp / khay (Khay inox, Hộp giữ nhiệt, Thùng giữ nhiệt…) dùng khi giao, thu hồi, ghi thất thoát ở Sổ hộp khay.
- Mỗi loại có **phí thất thoát / cái** (đ). Bảng kê thanh toán tính phí cho phần hộp thất thoát **vượt ngưỡng** của khách (số giao × ngưỡng %) × phí của loại. Loại "chưa đặt" phí → bảng kê không tính tiền.
- Ai làm gì: **Giao vận** thêm / sửa / ngừng dùng loại; **Kế toán** sửa phí (không thêm / xóa); điểm phát, bếp, kinh doanh chỉ xem.
- Loại đã có giao dịch ở Sổ hộp khay: **không đổi mã, không xóa** – bấm **Ngừng dùng** (không chọn được cho giao dịch mới, số liệu cũ vẫn đúng tên và phí).
