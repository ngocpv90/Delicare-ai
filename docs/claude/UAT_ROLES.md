# UAT_ROLES – bộ tài khoản UAT theo vai trò (UAT-ROLE-1, D-146)

> Sinh bởi `node tools/uat/check-roles.mjs --doc` ngày 2026-12-23 trên DB dev (dữ liệu thật của lần chạy – chạy lại để cập nhật). **Không có mật khẩu** – anh gửi riêng ngoài repo.
> Tạo / sửa bộ tài khoản: `tools/uat/setup-roles.mjs`; chứng từ chờ sẵn: `tools/uat/seed-pending.mjs` (cả hai: thử mặc định, `--yes` chạy thật, chạy lại = 0 thay đổi, tự chặn Production).

Kết quả kiểm tra: **22/22 tài khoản đạt** (đăng nhập được, không bắt đổi mật khẩu, đúng 1 nhóm – tài khoản trưởng đơn vị 2 nhóm: nhóm nhân viên + nhóm trưởng (ROLE-2, D-202), đã gắn nhân viên, không thấy yêu cầu do chính mình gửi).

## Bảng tài khoản

| Vai trò (nhóm) | Tài khoản | Nhân viên | Đơn vị | Số màn | Kiểm |
|---|---|---|---|---|---|
| CEO – Tổng giám đốc | `uat.ceo` | NV-00156 [UAT] Nguyễn Văn An | CEO | 81 | Đạt |
| CEO-PMO – Trợ lý TGĐ | `uat.ceo-pmo` | NV-00157 [UAT] Trần Thị Bình | CEO | 75 | Đạt |
| COO – Giám đốc vận hành | `uat.coo` | NV-00158 [UAT] Lê Văn Cường | CEO | 78 | Đạt |
| FIN-HR-HEAD – Nhân sự, TP nhân sự | `uat.fin-hr-head` | NV-00301 [UAT] Đinh Thị Hằng | FIN-HR | 15 | Đạt |
| FIN-HR – Nhân sự | `uat.fin-hr` | NV-00172 [UAT] Hồ Văn Tuấn | FIN-HR | 15 | Đạt |
| FIN-ACC-HEAD – Kế toán trưởng, Nhân viên kế toán | `uat.fin-acc-head` | NV-00302 [UAT] Khúc Văn Lâm | FIN-ACC | 38 | Đạt |
| FIN-ACC – Nhân viên kế toán | `uat.fin-acc` | NV-00171 [UAT] Cao Thị Thảo | FIN-ACC | 38 | Đạt |
| SAL-HEAD – TP kinh doanh | `uat.sal-head` | NV-00169 [UAT] Mai Thị Quỳnh | SAL | 56 | Đạt |
| SAL-SALES – Nhân viên kinh doanh | `uat.sal-sales` | NV-00167 [UAT] Lý Thị Ngọc | SAL | 56 | Đạt |
| QA – Nhân viên QA | `uat.qa` | NV-00174 [UAT] Lương Văn Việt | QA | 35 | Đạt |
| OPS-KIT-HEAD – Bếp trưởng, Nhân viên bếp | `uat.ops-kit-head` | NV-00303 [UAT] Văn Thị Mai | OPS-KIT | 36 | Đạt |
| OPS-KIT – Nhân viên bếp | `uat.ops-kit` | NV-00163 [UAT] Bùi Thị Hoa | OPS-KIT | 35 | Đạt |
| OPS-SCM-HEAD – Quản lý kho | `uat.ops-scm-head` | NV-00162 [UAT] Đặng Văn Hải | OPS-SCM | 39 | Đạt |
| OPS-WH – Nhân viên kho | `uat.ops-wh` | NV-00161 [UAT] Vũ Thị Giang | OPS-SCM | 30 | Đạt |
| OPS-LOG – Quản lý giao vận | `uat.ops-log` | NV-00164 [UAT] Đỗ Văn Khánh | OPS-LOG | 27 | Đạt |
| OPS-DRV – Nhân viên giao vận | `uat.ops-drv` | NV-00292 [UAT] Tô Văn Yên | OPS-LOG | 5 | Đạt |
| SEC-HEAD – Quản lý bảo vệ | `uat.sec-head` | NV-00304 [UAT] Lã Văn Phong | SEC | 4 | Đạt |
| SEC – Nhân viên bảo vệ | `uat.sec` | NV-00305 [UAT] Âu Văn Thắng | SEC | 4 | Đạt |
| FIN-IT – Quản trị hệ thống | `uat.fin-it` | NV-00173 [UAT] Tạ Thị Uyên | FIN-IT | 100 | Đạt |
| Khách lẻ | `uat.khachle` (đăng nhập cổng khách lẻ bằng SĐT 0899000020) | – | – | – | Đạt |

## Tài khoản kiêm nhiệm (ROLE-MULTI-1, D-163 l)

Chỉ tài khoản (không gắn nhân viên, không quản trị). Quyền = hợp 2 nhóm; trang đầu theo **Vai trò chính**.

| Tài khoản | Nhóm | Vai trò chính | Trang đầu | Kiểm |
|---|---|---|---|---|
| `uat.acc-hr` (Kế toán kiêm Nhân sự) | Nhân sự + Nhân viên kế toán | Nhân viên kế toán | home | Đạt |
| `uat.ceo-coo` (Giám đốc kiêm Giám đốc vận hành) | Giám đốc vận hành + Tổng giám đốc | Tổng giám đốc | home | Đạt |

Trưởng đơn vị gán khi đơn vị chưa có trưởng (cây ROLE-2): DLC / CEO = uat.ceo · SAL = uat.sal-head · OPS-SCM = uat.ops-scm-head · OPS-KIT = uat.ops-kit-head · FIN-ACC = uat.fin-acc-head · FIN-HR = uat.fin-hr-head · SEC = uat.sec-head · QA = uat.qa.
Ca: hôm nay → hết tuần sau – văn phòng ca HC (Hành chính 08:00–17:00, thứ 2–7), OPS-KIT / OPS-WH / OPS-LOG / QA ca bếp SANG_6H mọi ngày.

## Kế hoạch tuần – ai làm bước nào (KHT-7, D-228 – chỉ khi bật `BusinessRules:WeekPlan:Enabled`; kịch bản `tools/uat/kht-7-flow.mjs` bật · `kht-7-off.mjs` tắt · `kht-7-ui.mjs` giao diện · `kht-7-probe.mjs`)

| Bước | Tài khoản | Kết quả kỳ vọng |
|---|---|---|
| Lập kế hoạch tuần (4 cách: gợi ý cả tuần · khung trống · nhân bản · tự chọn từng món) → bước 1 → Gửi duyệt | `uat.sal-sales` | Tạo tuần đúng kiểu; Gửi duyệt → chờ COO |
| Tổng giám đốc duyệt khi COO chưa duyệt | `uat.ceo` | Bị chặn «Bạn không có quyền duyệt loại yêu cầu này» (cả gọi thẳng API) |
| COO duyệt cấp 1 thực đơn | `uat.coo` | Thực đơn **chưa** công bố, dòng đơn chưa gắn món |
| Một người duyệt cả hai cấp | `uat.ceo-coo` (kiêm nhiệm) | Cấp 2 bị chặn «cấp sau phải do người khác duyệt» |
| Tổng giám đốc duyệt cấp 2 | `uat.ceo` | Công bố; dòng đơn gắn món |
| Thực đơn chưa công bố: nhập / chép số suất, xác nhận thay khách | `uat.sal-sales` | Được |
| Thực đơn chưa công bố: gửi khách, tải phiếu gửi khách, đổi menu khách, trình kế hoạch | `uat.sal-sales` | Bị chặn ở máy chủ, câu báo rõ |
| Bước 3: Lấy menu riêng tuần trước cho tất cả khách (xem trước → áp → chạy lại) | `uat.sal-sales` | Chạy lại = 0 thay đổi; điểm tuần trước không có menu riêng → bỏ qua kèm lý do |
| Bước 4: trình kế hoạch → COO → Tổng giám đốc | `uat.sal-sales` → `uat.coo` → `uat.ceo` | Chờ duyệt thì KD sửa bị chặn, khách trả lời vẫn ghi; Đã duyệt |
| Đã duyệt, đổi 1 suất + 1 món trước 20:00 thứ Sáu | `uat.sal-sales` | Đang điều chỉnh, bảng thay đổi đúng 2 dòng (Thực đơn + Số suất), trình lại đủ 2 cấp |
| Xem tiền (doanh thu / lãi / FC %) ở bước 4 | `uat.ceo`, `uat.coo`, `uat.sal-head`, `uat.fin-acc` · `uat.sal-sales`, `uat.ops-kit` | Thấy · **dữ liệu trả về không có** tiền (không chỉ ẩn) |
| Tắt công tắc | mọi vai | Hai màn cũ y như trước: duyệt 1 bước, không khóa theo kế hoạch, Kế hoạch tuần báo «chưa được bật» |

## Đổi menu cả khách + Đơn hàng cả tuần – ai làm bước nào (MKT-5, D-227 – kịch bản `tools/uat/mkt-5-flow.mjs`, ảnh `tools/uat/mkt-shots.mjs`)

| Bước | Tài khoản | Kết quả kỳ vọng |
|---|---|---|
| Đổi menu cả khách: Xem trước → Áp dụng (5 điểm, Trưa T2–T5) | `uat.sal-sales` | Số ô xem trước = số ô áp (15); điểm chưa có số + ô có menu riêng bỏ qua kèm lý do; tổng suất / trạng thái không đổi; bấm lần 2 không đổi thêm; một việc «Báo lại khách» |
| Hoàn tác ngay | `uat.sal-sales` | Trả đúng menu cũ |
| Áp lại → tăng 100 → 120 → Hoàn tác | `uat.sal-sales` | 120 theo menu đã đổi; Hoàn tác bị từ chối, nêu điểm + ngày |
| Một phần 30 / 100 → tăng 120 | `uat.sal-sales` | 90 mặc định / 30 menu đổi |
| Đơn hàng cả tuần – xem 3 tab | `uat.ops-kit-head`, `uat.ops-scm-head`, `uat.coo` | 200; tổng = Đăng ký suất tuần; Theo món = món × suất tính tay |
| Xuất Excel tuần | `uat.sal-sales`, `uat.fin-acc` · `uat.ops-kit-head` | 200 (3 trang) · 403 (chỉ Xem) |
| Xem tuần khi không có quyền `crm-order` | `uat.ops-kit` | 403 |
| Số mua T2–T6 | `uat.ops-scm-head` (Mua hàng › Kế hoạch mua tuần) | Khớp tính tay từng nguyên liệu |

## Thực đơn tuần – ai làm bước nào (TDM-6, D-224 – kịch bản `tools/uat/tdm-6-week.mjs`)

| Bước | Tài khoản | Kết quả kỳ vọng |
|---|---|---|
| Lập tuần (Theo menu / Chọn từng món), Không phục vụ, gợi ý, gửi duyệt (tích đã xem) | `uat.sal-sales` (hoặc Bếp trưởng `uat.ops-kit-head`) | Gửi được dù còn ô trống; thiếu công thức khóa → chặn, nêu tên món |
| Đặt Không phục vụ / sửa thực đơn | `uat.ops-wh` | 403 – chỉ xem |
| Tự duyệt thực đơn mình lập | `uat.sal-sales` | Bị chặn |
| Duyệt & công bố; duyệt bổ sung món, đổi món / đổi cả menu vượt luật | `uat.coo` (từ 15:00 Thứ 6 tuần trước: `uat.ceo`) | Công bố; ô thay sau khi duyệt |
| Đăng ký suất, đổi món, đổi cả menu, bổ sung món, lấy menu riêng tuần trước | `uat.sal-sales` | Không phục vụ không nhận suất; bữa chưa có món nhận suất + cảnh báo đỏ |
| Xem số mua (Kế hoạch mua tuần) | `uat.ops-scm-head` | Cột Cần theo món sau đổi |

## Từng vai trò

### CEO · `uat.ceo`

- **Nhân viên:** NV-00156 [UAT] Nguyễn Văn An · đơn vị CEO · Tổng giám đốc
- **Menu thấy (13 nhóm, 81 màn):** Trang chủ · Phê duyệt · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Giao vận · Kế toán · Nhân sự · Danh mục & tài liệu · Quản trị hệ thống
- **Không thấy nhóm:** –
- **Việc duyệt:** Hợp đồng · Chính sách giá · Phiếu mua · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Đề nghị mua PM-261210-0012 – cần ngày 12/12/2026 – 1 dòng – ước tính 0 đ · Đề nghị mua PM-261212-0007 – cần ngày 17/12/2026 – 1 dòng – ước tính 0 đ · Đề nghị mua PM-261212-0022 – cần ngày 14/12/2026 – 4 dòng – ước tính 110.070 đ · Hợp đồng HD-261220-001 – [DEMO] Khách toàn luồng DEMOSQCNQ0 – hiệu lực 19/12/2026 · Đề nghị mua PM-261220-0002 – cần ngày 09/01/2027 – 2 dòng – ước tính 61.400.000 đ · Đề nghị mua PM-261220-0001 – cần ngày 09/01/2027 – 1 dòng – ước tính 1.000.000 đ · Đề nghị mua PM-261220-0003 – cần ngày 09/01/2027 – 1 dòng – ước tính 450.000 đ · Hợp đồng HD-261221-003 – [DEMO] Khách toàn luồng DEMOSQDCS9 – hiệu lực 20/12/2026 … (+7)
- **Luồng cần thử:** Duyệt / từ chối phiếu mua [UAT-L3PM] (Phê duyệt › Phiếu mua) · Bảng điều hành, Trợ lý (mục trên Phê duyệt) › ⋯ Báo cáo sử dụng ngày – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### CEO-PMO · `uat.ceo-pmo`

- **Nhân viên:** NV-00157 [UAT] Trần Thị Bình · đơn vị CEO · Trợ lý TGĐ
- **Menu thấy (12 nhóm, 75 màn):** Trang chủ · Phê duyệt · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Giao vận · Kế toán · Nhân sự · Danh mục & tài liệu
- **Không thấy nhóm:** Quản trị hệ thống
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Xem Bảng điều hành / báo cáo (chỉ xem) · Giao việc toàn công ty – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### COO · `uat.coo`

- **Nhân viên:** NV-00158 [UAT] Lê Văn Cường · đơn vị CEO · Giám đốc vận hành
- **Menu thấy (13 nhóm, 78 màn):** Trang chủ · Phê duyệt · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Giao vận · Kế toán · Nhân sự · Danh mục & tài liệu · Quản trị hệ thống
- **Không thấy nhóm:** –
- **Việc duyệt:** Đơn sửa sau chốt · Công thức · Thực đơn · Đổi món · Kế hoạch SX · Điều chỉnh tồn · Kiểm kê cấp 1 · Nghỉ / đổi ca · Mở lại đối soát · Mở khóa kỳ · Xếp xe thiếu thực đơn · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Công thức MON-0423-V2 – Chả rim mắm · Công thức MA-00558-V1 – [DEMO] Bò kho DEMOSQCNQ0BOKHO · Công thức MA-00559-V1 – [DEMO] Cơm trắng DEMOSQCNQ0COM · Điều chỉnh tồn [DEMO] Thịt bò DEMOSQCNQ0BO +50 [DEMO] kg SQCNQ0 – [DEMO] Kho hàng hóa DEMOSQCNQ0K – lô LO-261210-NC00331-01 – lý do: [DEMO] Tồn đầu kỳ (lô hết hạn) · Điều chỉnh tồn [DEMO] Thịt bò DEMOSQCNQ0BO +30 [DEMO] kg SQCNQ0 – [DEMO] Kho hàng hóa DEMOSQCNQ0K – lô LO-261210-NC00331-02 – lý do: [DEMO] Tồn đầu kỳ (lô KHONG_DAT) · Công thức MA-00568-V1 – [DEMO] Bò kho DEMOSQDCS9BOKHO · Công thức MA-00569-V1 – [DEMO] Cơm trắng DEMOSQDCS9COM · Điều chỉnh tồn [DEMO] Thịt bò DEMOSQDCS9BO +50 [DEMO] kg SQDCS9 – [DEMO] Kho hàng hóa DEMOSQDCS9K – lô LO-261211-NC00336-01 – lý do: [DEMO] Tồn đầu kỳ (lô hết hạn) … (+1)
- **Luồng cần thử:** Duyệt kế hoạch SX bị giữ lại (D+3) · Duyệt từng phần / từ chối phiếu mua [UAT-L3PM] · Duyệt đơn sửa sau chốt [UAT-L1] (cùng TP kinh doanh) · Duyệt / từ chối đơn nghỉ (cùng TP nhân sự) · KHO-FIX-2 (D-222): Xuất cho bếp chỉ xem (không quét, không ghi sổ – máy chủ chặn) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-HR-HEAD · `uat.fin-hr-head`

- **Nhân viên:** NV-00301 [UAT] Đinh Thị Hằng · đơn vị FIN-HR · Nhân sự, TP nhân sự
- **Menu thấy (5 nhóm, 15 màn):** Trang chủ · Phê duyệt · Nhân sự · Danh mục & tài liệu · Quản trị hệ thống
- **Không thấy nhóm:** Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Giao vận · Kế toán
- **Việc duyệt:** Nghỉ / đổi ca · Lệnh agent (qua Nhân sự) · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Duyệt đơn nghỉ của uat.ops-kit · Giao việc cho phòng – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-HR · `uat.fin-hr`

- **Nhân viên:** NV-00172 [UAT] Hồ Văn Tuấn · đơn vị FIN-HR · Nhân sự
- **Menu thấy (5 nhóm, 15 màn):** Trang chủ · Phê duyệt · Nhân sự · Danh mục & tài liệu · Quản trị hệ thống
- **Không thấy nhóm:** Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Giao vận · Kế toán
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Nhân viên, phân ca, chấm công – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-ACC-HEAD · `uat.fin-acc-head`

- **Nhân viên:** NV-00302 [UAT] Khúc Văn Lâm · đơn vị FIN-ACC · Kế toán trưởng, Nhân viên kế toán
- **Menu thấy (11 nhóm, 38 màn):** Trang chủ · Phê duyệt · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Giao vận · Kế toán · Nhân sự · Danh mục & tài liệu
- **Không thấy nhóm:** Chất lượng & ATTP · Quản trị hệ thống
- **Việc duyệt:** Kiểm kê cấp 2 · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Chốt sổ tháng › Khóa kỳ · Duyệt kiểm kê cấp 2 – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-ACC · `uat.fin-acc`

- **Nhân viên:** NV-00171 [UAT] Cao Thị Thảo · đơn vị FIN-ACC · Nhân viên kế toán
- **Menu thấy (10 nhóm, 38 màn):** Trang chủ · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Giao vận · Kế toán · Nhân sự · Danh mục & tài liệu
- **Không thấy nhóm:** Phê duyệt · Chất lượng & ATTP · Quản trị hệ thống
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Chứng từ kế toán, đối soát, Khóa kỳ chỉ xem – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SAL-HEAD · `uat.sal-head`

- **Nhân viên:** NV-00169 [UAT] Mai Thị Quỳnh · đơn vị SAL · TP kinh doanh
- **Menu thấy (12 nhóm, 56 màn):** Trang chủ · Phê duyệt · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Giao vận · Kế toán · Danh mục & tài liệu · Quản trị hệ thống
- **Không thấy nhóm:** Nhân sự
- **Việc duyệt:** Đơn sửa sau chốt · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Duyệt đơn sửa sau chốt [UAT-L1] · Mọi việc của Nhân viên kinh doanh – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SAL-SALES · `uat.sal-sales`

- **Nhân viên:** NV-00167 [UAT] Lý Thị Ngọc · đơn vị SAL · Nhân viên kinh doanh
- **Menu thấy (12 nhóm, 56 màn):** Trang chủ · Phê duyệt · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Giao vận · Kế toán · Danh mục & tài liệu · Quản trị hệ thống
- **Không thấy nhóm:** Nhân sự
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Đơn hàng (người gửi đơn sau chốt [UAT-L1]) · Hợp đồng, CSKH, đối soát suất ăn · Kế hoạch: thực đơn tuần, kế hoạch sản xuất · Mua hàng: lập phiếu mua, gửi NCC (không tự duyệt) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### QA · `uat.qa`

- **Nhân viên:** NV-00174 [UAT] Lương Văn Việt · đơn vị QA · Nhân viên QA
- **Menu thấy (11 nhóm, 35 màn):** Trang chủ · Phê duyệt · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Giao vận · Danh mục & tài liệu · Quản trị hệ thống
- **Không thấy nhóm:** Kế toán · Nhân sự
- **Việc duyệt:** Kiểm tra hàng nhập · Mẻ nấu (QC) · Lô nguyên liệu · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Kiểm tra hàng nhập (phiếu nhận [UAT-L4QC]) · QC mẻ, nhiệt độ, vệ sinh khay – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-KIT-HEAD · `uat.ops-kit-head`

- **Nhân viên:** NV-00303 [UAT] Văn Thị Mai · đơn vị OPS-KIT · Bếp trưởng, Nhân viên bếp
- **Menu thấy (10 nhóm, 36 màn):** Trang chủ · Phê duyệt · Ban điều hành · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục & tài liệu · Quản trị hệ thống
- **Không thấy nhóm:** Khách hàng & NCC · Giao vận · Kế toán
- **Việc duyệt:** Công thức cấp 1 · Lệnh agent (qua Nhân viên bếp) · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** XNK-1 (D-218): nhận hàng cả ca cho bếp (như Nhân viên bếp) · Duyệt công thức cấp 1 (lập công thức chính mình → bỏ qua cấp 1, chuyển COO – D-202 j) · Món ăn, Định mức bao bì, Dây chuyền & trạm bếp, bảo trì thiết bị · Giao việc cho tổ bếp – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-KIT · `uat.ops-kit`

- **Nhân viên:** NV-00163 [UAT] Bùi Thị Hoa · đơn vị OPS-KIT · Nhân viên bếp
- **Menu thấy (10 nhóm, 35 màn):** Trang chủ · Phê duyệt · Ban điều hành · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Nhân sự · Danh mục & tài liệu · Quản trị hệ thống
- **Không thấy nhóm:** Khách hàng & NCC · Giao vận · Kế toán
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Bếp hôm nay, mẻ nấu, công đoạn, nhiệt độ lõi, lưu mẫu · XK-1 (D-195): Bếp hôm nay › Xin xuất thêm · XNK-1 (D-218): Bếp hôm nay › nhận hàng một lần cho cả ca (chỉ sửa dòng lệch); không tự xử lý lệch · Đơn nghỉ của mình đang chờ TP nhân sự · KHO-FIX-2 (D-222): không có tab Xuất cho bếp; Sơ chế – gõ số cân trên dòng (bật Prep:ScanAfterPrep → quét tem tới ô cân) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-SCM-HEAD · `uat.ops-scm-head`

- **Nhân viên:** NV-00162 [UAT] Đặng Văn Hải · đơn vị OPS-SCM · Quản lý kho
- **Menu thấy (10 nhóm, 39 màn):** Trang chủ · Phê duyệt · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Danh mục & tài liệu · Quản trị hệ thống
- **Không thấy nhóm:** Giao vận · Kế toán · Nhân sự
- **Việc duyệt:** Kiểm kê cấp 1 · Xếp xe thiếu thực đơn · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Việc kho hôm nay, Tình trạng kho, duyệt kiểm kê cấp 1, thiếu hàng lên xe · XNK-1 (D-218): sửa số nhận (lý do, lịch sử cũ → mới) · xử lý lệch bếp nhận · xem Người làm trên chi tiết / bản in phiếu nhận, phiếu xuất · Kế hoạch & phiếu mua, NCC chỉ xem (mua hàng sang Nhân viên kinh doanh – D-202 e) · KHO-FIX-2 (D-222): Xuất cho bếp như Nhân viên kho (quét, ghi sổ, hủy lần xuất) · Xuất bổ sung loại Khác cần lý do – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-WH · `uat.ops-wh`

- **Nhân viên:** NV-00161 [UAT] Vũ Thị Giang · đơn vị OPS-SCM · Nhân viên kho
- **Menu thấy (10 nhóm, 30 màn):** Trang chủ · Phê duyệt · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Danh mục & tài liệu · Quản trị hệ thống
- **Không thấy nhóm:** Giao vận · Kế toán · Nhân sự
- **Việc duyệt:** Lệnh agent
- **Chứng từ đang chờ (lúc sinh tài liệu):** PO chờ nhận PO-261129-0028 (quá hạn) · PO chờ nhận PO-261205-0001 (quá hạn) · PO chờ nhận PO-261205-0003 (quá hạn) · PO chờ nhận PO-261207-0008 (quá hạn) · PO chờ nhận PO-261207-0009 (quá hạn) · PO chờ nhận PO-261214-0004 (quá hạn) · PO chờ nhận PO-261214-0005 (quá hạn) · PO chờ nhận PO-261214-0006 (quá hạn) … (+89)
- **Luồng cần thử:** Nhận hàng PO [UAT-L4NHAN] (đã gửi NCC) · XK-1 (D-195): Việc kho hôm nay › Xuất cho bếp – khối Bếp xin xuất thêm (Lập phiếu xuất / Không xuất) · Xuất kho, tồn kho, lô · Kho bảo quản hôm nay – nhận dư, cấp cho mẻ (gộp từ Nhân viên kho bảo quản – ROLE-2) · XNK-1 (D-218): nhận 2 loại hàng (khô vào tồn ngay · tươi qua sơ chế rồi Nhập kho) · phiếu xuất ca tự thêm khi hàng vào tồn · xử lý lệch bếp nhận > 2 % (Kho xuất sai / Hao hụt) · hủy phiếu chưa bếp nhận · cột Người làm ở Chứng từ kho – kịch bản tools/uat/xnk-1-e2e.mjs · KHO-FIX-2 (D-222): Việc kho hôm nay › Xuất cho bếp – quét tem cả ca (camera điện thoại / máy quét), Ghi sổ xuất ca một lần, Hủy lần xuất này · Quét tìm lô · quét ở Kiểm kê, Chuyển kho, Giao sơ chế, Cấp cho mẻ, Đề xuất hủy (có Chọn tay) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-LOG · `uat.ops-log`

- **Nhân viên:** NV-00164 [UAT] Đỗ Văn Khánh · đơn vị OPS-LOG · Quản lý giao vận
- **Menu thấy (10 nhóm, 27 màn):** Trang chủ · Phê duyệt · Khách hàng & NCC · Kế hoạch kinh doanh · Sản xuất · Chất lượng & ATTP · Giao vận · Kế toán · Danh mục & tài liệu · Quản trị hệ thống
- **Không thấy nhóm:** Ban điều hành · Kho · Nhân sự
- **Việc duyệt:** Xếp xe thiếu thực đơn · Lệnh agent · Duyệt SOP
- **Chứng từ đang chờ (lúc sinh tài liệu):** Chuyến CX-270511-XE00348-01 (2027-05-11) · Chuyến CX-270414-XE00332-01 (2027-04-14) · Chuyến CX-270317-XE00323-01 (2027-03-17) · Chuyến CX-270127-XE00322-01 (2027-01-27) · Chuyến CX-270224-XE00318-01 (2027-02-24) · Chuyến CX-261223-XE00111-02 (2026-12-23) · Chuyến CX-261223-XE00111-01 (2026-12-23) · Chuyến CX-270203-XE00309-01 (2027-02-03) … (+4)
- **Luồng cần thử:** Chuyến giao D+1 đang Kế hoạch – xếp xe, xuất phát · Điểm phát (gộp từ Điểm phát suất – ROLE-2), đối soát chỉ xem – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### OPS-DRV · `uat.ops-drv`

- **Nhân viên:** NV-00292 [UAT] Tô Văn Yên · đơn vị OPS-LOG · Nhân viên giao vận
- **Menu thấy (3 nhóm, 5 màn):** Trang chủ · Giao vận · Danh mục & tài liệu
- **Không thấy nhóm:** Phê duyệt · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Kế toán · Nhân sự · Quản trị hệ thống
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** GH-2 (D-198 f): Chuyến của tôi – điểm tiếp theo, bàn giao (ảnh tùy chọn), thu khay kỳ trước – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SEC-HEAD · `uat.sec-head`

- **Nhân viên:** NV-00304 [UAT] Lã Văn Phong · đơn vị SEC · Quản lý bảo vệ
- **Menu thấy (2 nhóm, 4 màn):** Trang chủ · Danh mục & tài liệu
- **Không thấy nhóm:** Phê duyệt · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Giao vận · Kế toán · Nhân sự · Quản trị hệ thống
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Trang chủ: công, nghỉ, việc được giao; Giao việc cho đội bảo vệ · Kho tri thức – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### SEC · `uat.sec`

- **Nhân viên:** NV-00305 [UAT] Âu Văn Thắng · đơn vị SEC · Nhân viên bảo vệ
- **Menu thấy (2 nhóm, 4 màn):** Trang chủ · Danh mục & tài liệu
- **Không thấy nhóm:** Phê duyệt · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Giao vận · Kế toán · Nhân sự · Quản trị hệ thống
- **Việc duyệt:** –
- **Chứng từ đang chờ (lúc sinh tài liệu):** –
- **Luồng cần thử:** Trang chủ: công, nghỉ, việc được giao · Kho tri thức – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

### FIN-IT · `uat.fin-it`

- **Nhân viên:** NV-00173 [UAT] Tạ Thị Uyên · đơn vị FIN-IT · Quản trị hệ thống
- **Menu thấy (13 nhóm, 100 màn):** Trang chủ · Phê duyệt · Ban điều hành · Khách hàng & NCC · Kế hoạch kinh doanh · Kho · Sản xuất · Chất lượng & ATTP · Giao vận · Kế toán · Nhân sự · Danh mục & tài liệu · Quản trị hệ thống
- **Không thấy nhóm:** –
- **Việc duyệt:** Tài khoản (tạo / mở lại / đổi nhóm)
- **Chứng từ đang chờ (lúc sinh tài liệu):** Cấp tài khoản – NV-00152 Nguyễn Văn A · Đổi nhóm quyền – NV-00292 [UAT] Tô Văn Yên
- **Luồng cần thử:** Duyệt yêu cầu tài khoản "[UAT] Ứng viên chờ tài khoản" · Tài khoản, nhóm quyền (khối Bảo vệ / Hệ thống; nhóm ngừng ẩn), cấu hình menu · Quản trị hệ thống › Vận hành trợ lý (AI-28.9b) – xem docs/claude/UAT_CHECKLIST.md – mục PHÊ DUYỆT TỔNG, PHÂN QUYỀN THEO TỪNG MÀN (MENU-5), TOÀN LUỒNG R1, TÀI KHOẢN ↔ CON NGƯỜI ↔ NHÂN VIÊN

## Luồng liên phòng có sẵn chứng từ chờ

| Luồng | Người gửi | Đang chờ | Nhãn |
|---|---|---|---|
| L1 đơn sau giờ chốt | uat.sal-sales | SAL-HEAD / COO (Phê duyệt › Đơn hàng) | [UAT-L1] |
| L2 kế hoạch SX bị giữ lại (D+3) | hệ thống (chốt đơn + tính kế hoạch) | COO (Phê duyệt › Kế hoạch sản xuất) | – |
| L3 phiếu mua (PM-1) | uat.sal-sales (NV kinh doanh – mua hàng, ROLE-2) | CEO (Phê duyệt › Phiếu mua – MH-1.9, D-217 k) | [UAT-L3PM] |
| L4 PO đã gửi NCC · phiếu nhận | uat.sal-sales lập phiếu → uat.coo duyệt phiếu · uat.ops-wh nhận | nhân viên kho nhận · QA kiểm tra hàng nhập | [UAT-L4NHAN] · [UAT-L4QC] |
| L6 nhập – xuất kho theo ca (XNK-1, D-218) | uat.ops-wh nhận / nhập kho / xuất · uat.ops-scm-head xử lý lệch | uat.ops-kit / uat.ops-kit-head nhận cả ca | XD (ngày từ 2027-04-22) |
| L5 kế hoạch D+1 phát hành → chuyến | uat.coo duyệt · uat.sal-sales phát hành | OPS-LOG xếp xe / xuất phát | – |
| Đơn nghỉ | uat.ops-kit | FIN-HR-HEAD / COO | [UAT] |
| Yêu cầu tài khoản | uat.fin-hr | FIN-IT | [UAT] Ứng viên chờ tài khoản |
| Đơn khách lẻ (web) | uat.khachle | bán hàng / CSKH xác nhận | [UAT] |

