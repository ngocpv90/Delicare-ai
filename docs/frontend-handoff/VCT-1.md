# VCT-1 – Việc của tôi: thẻ bàn giao cho mọi vai + trang đầu theo vai (D-194 gói 5)

Giao diện đã làm trong engine (`modules/my-tasks.js`, `ghep.js` `hr-my`, `dash-tabs.js`, `core/app.js`). Tài liệu này ghi hợp đồng API để bot / màn khác dùng chung.

## API đổi (khung cũ, không route mới)

| Action | Thay đổi |
|---|---|
| `GET api/MyTask/GetMine` | `listTask[]` thêm `from` (người / bộ phận giao) và 5 nguồn mới (`listSource`): `PREP` Sơ chế, `APPROVAL` Chờ tôi duyệt, `COMPLAINT` Phản ánh, `CONTRACT` Hợp đồng, `DISPATCH` Điều phối giao hàng. Thêm `listWait[]` `{ id, title, holder, at, dueAt, isOverdue, link }` (yêu cầu mình gửi đang chờ) và `listNews[]` `{ title, detail, at, tone: ok/bad/info, link }` (kết luận 24 giờ). `listDone` tính cả khi chỉ có Chờ / Tin báo. |
| `GET api/User/GetCurrent` | `homeScreen`: `dash-exec` khi vai chính được **Xem + Xuất** `#/dash-exec`, còn lại `hr-my` (mọi người không phải admin, kể cả một vai). Admin: `null` (giao diện tự chọn). |
| `GET api/Common/GetAlerts` | Mã mới `MY_NEWS` (*Kết quả yêu cầu của bạn*, route `#/hr-my?tab=news`). Phản ánh quá hạn / đang mở chỉ tính cho người được **Sửa** `log-complaint`. |
| `GET api/ApprovalRequest/GetMyPending` | Kết quả không đổi; nhanh hơn (kế hoạch giữ chờ COO đọc theo kế hoạch Nháp, không quét chữ `AuditChange`). |

## Dòng việc mới – `kind` / nút

| kind | Nguồn | actionCode | Giao diện |
|---|---|---|---|
| `PREP_WEIGH` | PREP | OPEN `#/scm-today?tab=prep` | nút **Cân ngay** |
| `APPROVE_<BusinessType>` | APPROVAL | 1 yêu cầu duyệt được hàng loạt: `APPROVE` (`ApprovalRequest/Decide`, `actionParams.Id`); còn lại OPEN `#/wf-inbox?type=<screen>` | **Duyệt / Từ chối** tại chỗ hoặc **Xem & duyệt / Mở Phê duyệt** |
| `COMPLAINT_NEW` | COMPLAINT | `TAKE` – `actionApi = CustomerComplaint/Assign`, `actionParams.Id` | **Xem** + **Nhận xử lý** (form `Id`, giao cho chính người bấm) |
| `COMPLAINT_NEW_MORE` | COMPLAINT | OPEN `#/log-complaint` | **Mở Phản ánh** (phần còn lại ngoài 5 dòng) |
| `COMPLAINT_DUE` | COMPLAINT | OPEN `#/log-complaint?id=` | **Xử lý** (của mình, còn ≤ 4 giờ / quá hạn) |
| `CONTRACT_EXPIRING` | CONTRACT | OPEN `#/crm-contract?id=` | **Gia hạn** (hết hiệu lực ≤ 30 ngày) |
| `DISPATCH_UNROUTED` / `DISPATCH_NO_DRIVER` / `DISPATCH_READY` / `DISPATCH_FAILED` | DISPATCH | OPEN `#/log-today` | **Mở Giao hàng hôm nay** |

## Giao diện
- Khung 4 tab trong thẻ: **Cần làm n · Chờ người khác n · Tin báo n · Đã xong hôm nay n**; `#/hr-my?tab=news|wait|done` mở thẳng tab.
- Cần làm: bảng dòng Việc | Từ | Hạn | nút; gấp viền đỏ; ô **Nhóm việc** khi ≥ 2 nguồn; 20 dòng đầu + **Hiện thêm n việc**. Điện thoại (< 768 px): mỗi việc một khối, nhãn "Từ:", "Hạn:".
- Phần KD-1.5 (hero, đồng hồ chốt, Khách vừa gọi, tiến độ đội) giữ nguyên; "Của riêng tôi" thu gọn như cũ.
- Bảng điều hành: nút **Việc của tôi: n (n gấp)** đầu trang (người có quyền xem `hr-my`).
