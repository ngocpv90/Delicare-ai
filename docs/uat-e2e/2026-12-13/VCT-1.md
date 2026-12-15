# Biên bản nghiệm thu VCT-1 – Việc của tôi: thẻ bàn giao cho mọi vai + trang đầu theo vai (13/12/2026)

Nhánh `feat/VCT-1-viec-cua-toi` · DB dev `AppDelicare` · API 5125 + giao diện 4200 · Playwright có giao diện · ảnh ở `VCT-1/img/` (1366 + 390) · mockup `docs/frontend-handoff/assets/viec-cua-toi-ban-giao/index.html`.

## 1. Ma trận quyền (DB dev, chạy thật)

| Bước | Kết quả |
|---|---|
| `Seeds.Menu5.cs`: FIN-ACC bỏ quyền Xuất Bảng điều hành (giữ Xem) → `--layers security` | 6 tệp sinh lại (UserRole_seed, D79, CHECK, ConfigCheckSql, MENU5_MATRIX, HDSD 13) |
| `D79_permission_matrix.sql -v DryRun=0` lần 1 / lần 2 | 1 dòng / 0 dòng |
| `CHECK_menu_permission.sql` | 0 |

## 2. Trang đầu theo vai (G-UX-1)

`User/GetCurrent.homeScreen` (máy chủ quyết; Bảng điều hành chỉ khi vai chính được **Xem + Xuất** Bảng điều hành):

| Tài khoản | Trang đầu |
|---|---|
| uat.ceo · uat.coo · uat.ceo-pmo | `dash-exec` + nút **Việc của tôi: 2 (1 gấp)** (ảnh `06-coo-dash`) |
| uat.fin-acc · uat.ops-kit · uat.ops-wh · uat.ops-log · uat.qa · uat.sal-cs · uat.sal-head · uat.fin-hr · uat.ops-scm-head · uat.fin-it | `hr-my` |
| Kiêm nhiệm uat.kit-plan (chính OPS-KIT) · uat.wh-scm (chính OPS-WH) · uat.acc-hr (chính FIN-ACC) | `hr-my` |
| uat.ceo-coo (chính CEO) | `dash-exec` |

## 3. Đóng vai theo bảng B của mockup

| Vai | Tài khoản | Thấy ở Việc của tôi | Kiểm | Ảnh |
|---|---|---|---|---|
| Bếp / Tổ sơ chế | uat.ops-kit | Kho giao sơ chế SC-261213-0018 (quét lô LO-261210-TDK-12) → dòng **Cân sau sơ chế – 1 phiếu** · nút **Cân ngay** mở *Việc kho hôm nay › Sơ chế*; cân 9,4 → dòng mất, Kho có dòng *Nhập kho sau sơ chế* → uat.ops-wh nhập kho | Đạt | `15-ops-kit-can-so-che`, `16-ops-kit-mo-tab-so-che`, `03-ops-kit` |
| Kho bảo quản | uat.ops-kstore | Cấp / nhận dư / quá hạn giữ (58 dòng – dữ liệu thử nhiều kho bếp [DEMO]; 20 dòng đầu + **Hiện thêm**) | Đạt (chậm, xem mục 6) | `04-ops-kstore` |
| Kế hoạch | uat.ops-plan | *Chưa có kế hoạch – ngày 14/12, 16/12* (SX-1) + Tin báo / Chờ người khác khi gửi kế hoạch | Đạt | `05-ops-plan` |
| COO | uat.coo | Bảng điều hành + nút Việc của tôi; *Duyệt 3 Phiếu mua* (gộp theo loại, mở Phê duyệt) | Đạt | `06-coo-dash`, `06b-coo-viec` |
| CSKH | uat.sal-cs | 5 *Phản ánh mới …* (hạn gần nhất) + *Còn 62 phản ánh mới chưa ai nhận*; **Nhận xử lý** PA-261128-0023 tại chỗ → thông báo *Đã nhận xử lý…*, dòng thành *Phản ánh … đã quá hạn – Xử lý* của chính người nhận | Đạt | `01-sal-cs-can-lam`, `02-sal-cs-nhan-xu-ly` |
| Hợp đồng | uat.sal-con | Tab **Tin báo**: *Hợp đồng HD-261213-009 – … đã được duyệt – [UAT] Nguyễn Văn An*; chuông không còn phản ánh (chỉ Xem phản ánh) | Đạt | `07-sal-con-tin` |
| Điều phối | uat.ops-log | *9 chuyến hôm nay chưa có tài xế* · *1 điểm giao thất bại – cần giao lại* (+ đơn chưa xếp chuyến / chuyến đủ hàng khi có) | Đạt | `08-ops-log` |
| QA | uat.qa | Phản ánh mới (QA được Sửa phản ánh trên ma trận) + Kho | Đạt (xem mục 5) | `09-qa` |
| Trưởng mua & kho | uat.ops-scm-head | 29 việc Mua hàng + Kho, ô **Nhóm việc** | Đạt | `10-scm-head` |
| Trưởng KD | uat.sal-head | Phản ánh + phần KD-1.5 giữ nguyên | Đạt | `11-sal-head` |
| Kế toán | uat.fin-acc | Trang đầu Việc của tôi | Đạt | `12-fin-acc` |
| Quản trị | uat.fin-it | *Duyệt Cấp tài khoản: NV-00152…* (Duyệt / Từ chối tại chỗ) | Đạt | `13-fin-it` |
| Kiêm nhiệm | uat.kit-plan | Sản xuất + Kho, ô Nhóm việc | Đạt | `14-kiem-kit-plan` |

## 4. Mã vấn đề

| Mã | Mức | Trạng thái | Bằng chứng |
|---|---|---|---|
| KIT-E12-1 | 🟡 | Đã đóng | nguồn PREP; mục 3 dòng Bếp |
| KSTORE-E15-1 | 🟡 | Đã đóng | dòng Kho bảo quản (KHO-6 + VCT-1 khung chung) |
| CS-E21-1 | 🟡 | Đã đóng | nguồn COMPLAINT + Nhận xử lý tại chỗ; test `MyTaskHandoffVct1Tests` |
| PLAN-E07-3 | 🟠 | Đã đóng | SX-1 (chưa có kế hoạch / chưa phát hành / chưa ra lệnh) + Chờ người khác / Tin báo của VCT-1 |
| SALCON-E02-1 | 🟡 | Đã đóng | Tin báo + chuông **Kết quả yêu cầu của bạn** (`MY_NEWS` → `#/hr-my?tab=news`); test |
| SALCON-E02-2 | ⚪ | Đã đóng | chuông phản ánh theo quyền **Sửa** `log-complaint` |
| G-UX-1 | 🟡 | Đã đóng | mục 2; test `Home_screen_is_dashboard_only_with_view_and_export_otherwise_my_tasks` |
| HR-3.18-1 | ⚪ | Chuyển GOLIVE-1.3 | người gửi đơn nghỉ đã có Tin báo kết quả; phần thông báo / cảnh báo ca đã qua trên màn duyệt đơn nghỉ nằm ở GOLIVE-1.3 |

## 5. Kiểm chung

| Mục | Kết quả |
|---|---|
| `dotnet test` | 1175 / 1175 đạt (gồm 3 test mới `Common/MyTaskHandoffVct1Tests`) |
| full-flow (`ci2.sh vct1`) | 238 / 238 đạt |
| `ng build` | đạt (lần 1 lỗi mạng tải font Google, chạy lại đạt) |
| responsive-audit `hr-my`, `dash-exec` × 6 vai × 7 cỡ | 49 lượt, 0 lỗi (đã sửa tràn 390 px ở bảng *Tình hình đơn hàng & giao nhận* – nhãn giao hàng xuống dòng) |
| Hiệu năng | `ApprovalRequest/GetMyPending` của COO 4,4 giây → 0,2 giây (bỏ `LIKE '%…%'` trên `AuditChange.Changes`, G7-1 một phần); Việc của tôi COO 0,26 giây |

## 6. Chưa làm / còn rủi ro

- **Kho bảo quản chậm ~11 giây** (`KitchenStoreService.GetTasksAsync` dựng từng kho bếp – DB dev có 55 kho bếp, phần lớn [DEMO]). Dọn dữ liệu [DEMO] ở GOLIVE-1.4; nếu còn chậm sau dọn → tính gộp một lần cho mọi kho.
- Việc Kho cũ (WH_SHIFT_POST theo từng kế hoạch cấp cũ) còn nhiều dòng cùng loại – nguồn có sẵn từ KHO-5, chưa gộp (đề xuất gộp ở GOLIVE-1.4 cùng dọn dữ liệu).
- Mẻ quá giờ (bảng A) chưa làm – GAP: chưa có giờ kế hoạch từng mẻ rõ ràng; Bếp hôm nay đã báo mẻ trễ.
- Tạm giữ QA (COO ≤ 2 giờ) và Ghi khắc phục hậu kiểm → QA-1.
- QA và Điểm phát (OPS-POS) được **Sửa** Phản ánh trên ma trận nên cũng thấy phản ánh mới (PROPOSED – anh muốn chỉ CSKH + Trưởng KD thì bỏ quyền Sửa trên ma trận, không sửa mã).
- uat.fin-it: lỗi 400 `CoreDataMergeConflict/GetById` (tải sẵn của khung chung, có từ trước) → GOLIVE-1.2.
