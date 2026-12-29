# Kênh WEB – đặc tả điểm nối thông báo cho phần Firebase (bạn FE)

> D-208 (e)(f) · BOT-OFF-2 · 21/12/2026. Bot Telegram bị bỏ. Từ BOT-OFF-2, máy chủ ghi **mỗi người nhận 1 dòng** vào bảng `OutboundMessage` trên kênh `WEB`.
> Phần **Firebase** (PWA, service worker, xin quyền, lưu token, gửi FCM, hộp Thông báo) là của **bạn FE** (ngoại lệ D-65).
> Tài liệu này mô tả **những gì máy chủ đã ghi sẵn** để bạn đọc và gửi đi. Không có bảng / cột mới.

## 1. Kênh

| Cột `IntegrationChannel` | Giá trị |
|---|---|
| `ChannelCode` | `WEB` (duy nhất) |
| `ProviderCode` | `WEB` |
| `ChannelStatus` | `Active`. Đổi thành `Inactive` thì máy chủ **ngừng ghi** dòng WEB. |
| Tạo bởi | `DB/seed/Integration_Web_seed.sql` (khai trong `deploy/db/scripts.order`, chỉ thêm, chạy lại không đổi gì) |

Lấy Id kênh: `SELECT Id FROM dbo.IntegrationChannel WHERE ChannelCode = N'WEB' AND IsDeleted = 0`.

## 2. Một dòng `OutboundMessage` trên kênh WEB

| Cột | Ý nghĩa |
|---|---|
| `IntegrationChannelId` | Id kênh WEB |
| `RecipientExternalId` | **UserId** người nhận, dạng chuỗi Guid có gạch (`xxxxxxxx-xxxx-…`). Nhân viên **chưa có tài khoản** web thì để `NULL` và đọc `employeeId` trong PayloadJson. |
| `ExternalConversationId` | `NULL` (không dùng trên web) |
| `MessageType` | Mã mẫu (mục 4), ví dụ `WORK_TASK_ASSIGNED`, `MANUAL_TEXT` |
| `PayloadJson` | Xem mục 3 |
| `QueuedAt` | Thời điểm xếp tin, giờ Việt Nam |
| `MessageStatus` | `Queued` khi máy chủ ghi. Vòng đời ở mục 5. |
| `RetryCount` | 0. Bộ gửi FCM tự tăng nếu thử lại. |
| `IdempotencyKey` | `<khóa sự kiện>:W<người>`. `<người>` là UserId (chưa có tài khoản thì EmployeeId), dạng 32 ký tự không gạch. Dài tối đa 194 ký tự. Máy chủ dùng khóa này để **chống trùng**: cùng sự kiện, cùng người thì chỉ có 1 dòng. Giới hạn "Nhắc việc ≤ 1 lần / 2 giờ" và "dưới tồn báo 1 lần" đếm trên các dòng này. |
| `CorrelationId` | Mã sự việc (≤ 100). Các tin cùng sự việc có chung mã, ví dụ `WT-NUDGE:<Id việc>`, `minstock:<Id nguyên liệu>`. |
| `SentAt`, `ProviderMessageId`, `LastError` | Bộ gửi FCM ghi: lúc gửi, mã tin FCM, lỗi gần nhất (≤ 2000) |

Đã có index phục vụ đọc theo kênh + trạng thái (như các kênh khác). Nếu truy vấn "tin của tôi" chậm, báo em thêm index không unique (D-11 được phép).

## 3. `PayloadJson`

```json
{
  "template": "WORK_TASK_NUDGE",
  "data": { "title": "CV-261221-0003 · Kiểm lại khay sạch", "detail": "Hạn 15:00 21/12" },
  "buttons": [ { "text": "📋 Mở", "callback": "wt:view:…" } ],
  "scope": "PERSONAL",
  "level": "NORMAL",
  "notBefore": "2026-12-22T07:00:00",
  "userId": "8f1c…",
  "employeeId": "2b7d…"
}
```

| Trường | Ý nghĩa |
|---|---|
| `template` | Bằng `MessageType` |
| `data` | Dữ liệu của mẫu. Câu chữ hiển thị **dựng từ đây**: dùng `MessageTemplates.Render(payloadJson)` ở `AppDelicare.Services/Implement/Messaging/MessageTemplates.cs`, hàm này trả về tiêu đề, các dòng và nút. Tin `MANUAL_TEXT` đọc thẳng `data.text`. |
| `buttons` | Nút cũ của bot: `callback` là mã thao tác của bot, **web không dùng**; `url` (nếu có) mở được. Trên web, bấm tin thì mở màn theo mục 4 (D-208 f: nút trong tin → link mở màn). |
| `scope` | `PERSONAL` / `DEPARTMENT` / `CROSS_DEPARTMENT` / `APPROVAL` / `CRITICAL` |
| `level` | `URGENT` (KHẨN) / `NORMAL` / `DIGEST` (tổng hợp). Dùng để chọn kiểu đẩy: KHẨN có chuông. |
| `notBefore` | **Giờ yên lặng** (theo ca hoặc giờ hành chính 07:00–21:00, `Messaging:QuietHours`). Có giá trị thì **không đẩy FCM trước giờ này**; hộp Thông báo vẫn có thể hiện. `null` = gửi ngay. Tin KHẨN gửi cho người ngoài ca thì máy chủ **không ghi** dòng (trừ khi không ai đang trực). |
| `userId` / `employeeId` | Người nhận. Có tài khoản: `userId` (kèm `employeeId` nếu tài khoản gắn hồ sơ nhân viên). Chưa có tài khoản: chỉ có `employeeId`. |
| `incident` | (Chỉ tin sự việc) trạng thái nhận xử lý / ghi chú / đã xử lý. IncidentService cập nhật **mọi dòng** cùng `CorrelationId`, kể cả dòng WEB. |

## 4. Mã mẫu → mức · chỗ web hiện có · cách xử lý (67 mẫu)

Cột "Xử lý" lấy từ Claude Doc đánh giá D-208:
- **Push** = hộp Thông báo + đẩy điện thoại.
- **Hộp** = chỉ vào hộp.
- **Giữ** = web đã có chỗ xem (chuông, Việc của tôi, Tin báo); vẫn ghi vào hộp cho đủ lịch sử.
- **Bỏ** = mẫu chỉ có trên bot. Máy chủ sẽ ngừng phát ở BOT-OFF-4, nên **bỏ qua nếu gặp**.

"Chỗ web hiện có" là màn nên mở khi bấm tin. Mẫu ghi "—" thì mở Trang chủ (`#/home`).

| Mã mẫu | Nội dung – người nhận | Mức | Web hiện có | Xử lý |
|---|---|---|---|---|
| `CORE_TEMP_LOW` | Nhiệt độ lõi < 70 °C – trưởng ca, QA, bếp trưởng | KHẨN, sự việc | Màn Bếp hôm nay | Push + sự việc |
| `FOODSAFETY_CRITICAL` | Lỗi trọng yếu checklist ATTP – QA, trưởng ca, bếp trưởng, COO | KHẨN, sự việc | — | Push + sự việc |
| `IOT_OUT_OF_RANGE` | Nhiệt độ kho / khu ngoài ngưỡng – QA, kho | KHẨN, sự việc | Chuông (TEMPERATURE_OUT_OF_RANGE) | Push + sự việc |
| `QC_INCOMING_FAIL` | QC đầu vào không đạt – kho, QA, mua hàng | KHẨN, sự việc | Chuông (QC_INCOMING_PENDING) | Push + sự việc |
| `QC_REVIEW_FAIL` | QA hậu kiểm không đạt – phụ trách khu, QA | KHẨN | VCT (Ghi khắc phục) | Push |
| `QC_HOLD_DECIDE` | Tạm giữ khẩn cấp – COO quyết ≤ 2 giờ, quá hạn nhắc CEO (D-190) | KHẨN | VCT | Push |
| `TRIP_NOT_DEPARTED` | Xe chưa rời bếp quá giờ – điều phối | KHẨN, sự việc | Màn Giao hàng hôm nay | Push + sự việc |
| `STOP_LATE` | Điểm giao trễ – điều phối (D-198 k) | KHẨN, sự việc | Màn Giao hàng hôm nay | Push + sự việc |
| `DELIVERY_TEMP_LOW` | Nhiệt độ giao < 60 °C – điều phối | KHẨN, sự việc | — | Push + sự việc |
| `SHORTAGE_REPORTED` | Khách báo thiếu suất qua Zalo – bếp trưởng, điều phối, TP KD | KHẨN, sự việc | — | Push + sự việc |
| `INCIDENT_UNCLAIMED` | Sự việc quá hạn chưa ai nhận – COO, PMO | KHẨN | — | Push |
| `BATCH_LATE` | Mẻ trễ > 15′ – trưởng ca | KHẨN | Màn Bếp hôm nay | Push |
| `MENU_MISSING` | Thứ Tư 09:00 chưa có thực đơn tuần sau – Kế hoạch, COO | KHẨN | — | Push |
| `WEEK_PLAN_CUTOFF` | Thứ Sáu 20:00 chốt tuần mà kế hoạch tuần chưa duyệt / thực đơn chưa công bố – COO, Tổng giám đốc (+ người lập thực đơn) – bấm mở Kế hoạch tuần đúng tuần, bước 4 (bước 1 nếu thực đơn chưa công bố) | KHẨN | — | Push |
| `FOOD_COST_OVER` | Giá NCC đổi → thực đơn vượt FC % – Kế hoạch, COO | KHẨN | — | Push |
| `SYSTEM_JOB_FAILED` | Job tự động lỗi – IT | KHẨN | Màn Job tự động | Push |
| `AGENT_COST_ALERT` | Chi phí AI chạm ngưỡng – CEO, COO, FIN-IT | KHẨN | Màn Chi phí AI | Hộp |
| `AGENT_MONITOR_ALERT` | Agent lỗi / chậm – FIN-IT | KHẨN | Màn Giám sát agent | Hộp |
| `ORDERS_UNCONFIRMED` | 18:00 thẻ việc KD – NV KD | KHẨN | Chuông (SALES_TASKS), VCT | Giữ |
| `COMPLAINT_SLA` | Phản ánh sắp quá hạn – CSKH, TP KD | KHẨN | Chuông (COMPLAINT_OVERDUE) | Giữ |
| `SHIFT_CONFIRMED` | Phân ca đã xác nhận – nhân viên | Thường | Xem được lịch, không báo | Hộp |
| `SHIFT_CHANGED` | Ca đã chốt bị đổi / hủy – nhân viên | Thường | Không báo | Push (đổi ca sát giờ) |
| `SWAP_CONSENT` | Đề nghị đổi / nhường ca, có nút Đồng ý / Từ chối – người nhận | Thường | Nghỉ & đổi ca (Consent), không báo | Hộp + VCT |
| `APPROVAL_PENDING` | Cấp duyệt mới – người duyệt | Thường | Chuông, Phê duyệt | Giữ |
| `APPROVAL_RESULT` | Kết quả duyệt – người gửi | Thường | Tin báo (24 giờ) | Giữ |
| `APPROVAL_EXPIRED` | Yêu cầu hết hạn – người gửi | Thường | Tin báo | Giữ |
| `APPROVAL_OVERDUE` | Duyệt quá hạn, quá thêm 1 ngày → COO | Thường | Phê duyệt (cột quá hạn) | Hộp |
| `APPROVAL_DIGEST` | Tổng hợp duyệt cuối ngày | Tổng hợp | Phê duyệt | Bỏ |
| `LEAVE_HANDOVER` | Người duyệt sắp nghỉ còn việc chờ | Thường | — | Hộp |
| `PRODUCTION_VARIANCE` | Chênh tiêu hao vượt ngưỡng trong ngày – Bếp trưởng, COO | Thường | Sổ sản xuất | Hộp |
| `TEMPERATURE_DUE` | Khu chưa đo / cảm biến mất tín hiệu – trưởng ca, QA | Thường | Ghi ATTP hôm nay | Hộp |
| `CHECKLIST_DUE` | Kiểm tra ATTP theo ca quá hạn | Thường | Ghi ATTP hôm nay | Hộp |
| `QC_REVIEW_OVERDUE` | Hậu kiểm quá hạn – người có quyền Sửa Hậu kiểm | Thường | Hậu kiểm QA | Hộp |
| `QC_FIX_TASK` | QA giao việc khắc phục | Thường | VCT | Giữ |
| `SUPPLIER_ISSUE_OVERDUE` | Sự cố NCC quá hạn – QA, mua hàng | Thường | — | Hộp |
| `ROUTE_READY` | Chuyến đủ hàng / sắp xuất bến mà chưa đủ – điều phối | Thường | Chuông (ROUTE_NOT_READY) | Giữ |
| `TRIP_DEPARTED` | Xe xuất phát – điểm phát suất | Thường | — | Hộp |
| `PLAN_READY` | Khóa đơn → kế hoạch / lịch xe chờ duyệt | Thường | VCT (prod-plan) | Giữ |
| `SHORTAGE_MRP` | Thiếu nguyên liệu sau MRP – mua hàng, kho | Thường | Kế hoạch & phiếu mua | Hộp |
| `LOT_EXPIRING` | Lô cận / hết hạn – kho | Thường | Chuông | Giữ |
| `PO_LATE` | PO trễ hẹn giao – kho, mua hàng | Thường | — | Hộp |
| `COMPLAINT_NEW` | Phản ánh mới – CSKH | Thường | Chuông (COMPLAINT_OPEN) | Giữ |
| `ORDER_WEEK_MISSING` | Thứ Sáu khách chưa đăng ký suất tuần sau – NV KD | Thường | — | Hộp |
| `NOT_CHECKED_IN` | Chưa vào ca > 10′ – trưởng ca, nhân sự | Thường | Bảng công ngày | Hộp |
| `RETAIL_ORDER_NEW` | Đơn khách lẻ mới | Thường | Chuông | Giữ (Bán lẻ đang tắt) |
| `WORK_TASK_ASSIGNED` | Việc được giao (D-200 h) | Thường | Chuông (WORK_TASK) | Giữ + Push |
| `WORK_TASK_NUDGE` | Người giao nhắc việc | Thường | Chuông | Giữ + Push |
| `AGENT_ALERT` | Trợ lý AI cảnh báo chủ động | Thường | — | Hộp |
| `AGENT_BRIEFING` | 5 bản tin mẫu (sáng, chiều, KD, kho, bếp) | Thường | — | Hộp |
| `KNOWLEDGE_REVIEW_DUE` | Ghi chú tri thức quá hạn rà | Tổng hợp | — | Hộp |
| `KNOWLEDGE_TASK_DUE` | Việc công văn / biên bản sắp quá hạn | Thường | — | Hộp |
| `PURCHASE_DUE_NO_ORDER` | Tới hạn đặt chưa có đơn mua | Thường | Kế hoạch & phiếu mua | Hộp |
| `PURCHASE_SEND_FAILED` | Nhắc gửi đơn đã duyệt cho NCC | Thường | VCT | Hộp |
| `PURCHASE_SUPPLIER_UNCONFIRMED` | Đơn đã gửi sắp tới giờ giao chưa nhận | Thường | VCT (MarkSupplierConfirmed) | Hộp |
| `PURCHASE_SUBSTITUTION` | Ngày dùng nguyên liệu thay thế – Bếp trưởng | Thường | — | Hộp |
| `INGREDIENTS_TONIGHT` | 21:00 nguyên liệu cho sản xuất mai – kho | Thường | Việc kho hôm nay | Hộp |
| `MENU_PUBLISHED` | Thực đơn công bố | Tổng hợp | — | Hộp |
| `MANUAL_TEXT` | 27 tin chữ tự do (bảng dưới) + gửi tay từ màn Tin nhắn đi | Thường | — | Hộp, tách mã riêng |
| `MORNING_BRIEF` | Bản tin 07:00 | Tổng hợp | Bảng điều hành, Trang chủ | Bỏ |
| `DAILY_REPORT` | Báo cáo 17:00 | Tổng hợp | Bảng điều hành | Bỏ |
| `PERIOD_REPORT` | Báo cáo tuần / tháng | Tổng hợp | KPI | Bỏ |
| `DAY_CARD` | Thẻ ngày 07:00 ghim | Tổng hợp | Trang chủ (HOME-1) | Bỏ |
| `SHIFT_CARD` | Thẻ ca ghim 15′ trước ca | Thường | Trang chủ | Bỏ |
| `SYSTEM_TEST` | Tin thử kết nối bot | — | — | Bỏ |
| `STOCK_LOW` | Không nơi nào phát (dưới tồn đi qua MANUAL_TEXT) | — | Chuông (STOCK_BELOW_MIN) | Bỏ |
| `CONTAINER_LOSS` | Không nơi nào phát | — | — | Bỏ |
| `OUTBOUND_FAILING` | Không nơi nào phát | — | — | Bỏ |

### Tin chữ tự do `MANUAL_TEXT`

Câu chữ nằm sẵn ở `data.text`. Nhận biết từng loại tin theo **tiền tố của `IdempotencyKey`**: tạm thời vẫn dùng chung mã `MANUAL_TEXT` vì BOT-OFF không sửa 134 chỗ gọi. Việc tách mỗi loại một mã mẫu riêng nằm ở GAP-BOTOFF-3.

| Tiền tố khóa | Tin | Mở màn |
|---|---|---|
| `ACCOUNT_CREATED:`, `ACC_PW_TEMP:` | Mật khẩu tạm | **Không bao giờ có trên kênh WEB** (máy chủ chặn bằng `NotificationRequest.Secret`). Thay vào đó IT xem 1 lần trên màn Tài khoản. |
| `ACC_PW_ONBEHALF:` | Mật khẩu của bạn được đổi hộ (không chứa mật khẩu) | `#/home` |
| `ACCOUNT_LOCK_DAILY:` | Tự khóa tài khoản người nghỉ | `#/adm-user` |
| `SHIFT_WEEK_REMIND:MGR:` | Lịch ca tuần sau còn nháp / thiếu người | `#/hr-shift-assign` |
| `SWAP_CONSENT_RESULT:` | Kết quả đồng ý đổi ca | `#/hr-leave` |
| `ORDER_MISSING_CUTOFF:`, `ORDER_WEEK_AUTO:` | Điểm giao chưa có số sau chốt · chốt tuần tự xác nhận | `#/crm-order` · `#/crm-order-week` |
| `MENU_SUBMIT:`, `MENU_CHANGE_RELEASED:` | Thực đơn tuần gửi duyệt · đổi món sau phát hành | `#/menu-menu` · `#/menu-change-request` |
| `BILLING_MONTH:`, `BILLING_REMIND:`, `BILLING_DISPUTE:` | Bảng kê tháng · nhắc khách · khách phản hồi lệch | `#/crm-billing` |
| `ACC_VOUCHER_DIGEST:`, `ACC_PERIOD_REMIND:` | Chứng từ bị chặn · nhắc chốt sổ | `#/acc-voucher` · `#/acc-period` |
| `PR_AUTO_PO:`, `PACKAGING_SHORT:`, `PACKAGING_POST_FAIL:` | Đơn mua tự lập · thiếu bao bì · phiếu xuất bao bì chưa ghi sổ | `#/scm-po` · `#/log-packaging-norm` |
| `SUPPLIER_RETURN:` | Trả nhà cung cấp | `#/scm-supplier-return` |
| `RECON_PROMPT:` | Nhắc đối soát "đã phục vụ đủ?" (nút Đã phục vụ đủ chưa có trên web – GAP-BOTOFF-2) | `#/crm-reconciliation` |
| `MINSTOCK:` | Dưới tồn tối thiểu (báo 1 lần / lần chạm ngưỡng) | `#/scm-inv-balance` |
| `KSHOLD:`, `KLEFT:`, `KRECV:`, `PCHK:` | Quá hạn giữ ở kho bếp · bếp giao dư · bếp cân lệch khi nhận · cân kiểm sơ chế lệch | `#/scm-kstore` · `#/scm-prep` |
| `WASTEALERT:` | Hao hụt bất thường trong ngày | `#/prod-waste` |

Các screen-id trên lấy theo `APP.register(...)` hiện có. Một số màn đã gộp thành tab ở MENU-6, nên bạn FE kiểm lại đường mở thật trong `catalog.js`. Không chắc thì mở `#/home`.

## 5. Vòng đời `MessageStatus` trên kênh WEB

```
Queued ──(bộ gửi FCM đẩy được)──► Sent ──(người dùng mở / đánh dấu đã đọc)──► Read
   │                                  
   └──(FCM lỗi, hết lượt thử)──► Failed          Cancelled = máy chủ hủy (hiếm)
```

- **`Queued`**: máy chủ ghi. Chưa có bộ gửi thì dòng nằm chờ. Hộp Thông báo vẫn hiện được ngay.
- **`Sent` / `Failed`**: do bộ gửi FCM ghi, kèm `SentAt` / `LastError`. Mẫu thuộc nhóm **Hộp** (không đẩy) thì có thể chuyển thẳng `Queued → Sent` khi đưa vào hộp, hoặc giữ `Queued` cho tới khi đọc. Bạn FE chọn một cách và ghi lại.
- **`Read`**: giá trị **mới** (D-208 f, PROPOSED). Chưa có trong `STATUS_CATALOG.md`, thêm vào từ điển trạng thái trước khi hiện lên giao diện (CLAUDE.md 4.5-1). Gợi ý chữ hiển thị: Chưa đọc / Đã đọc.
- Cập nhật trạng thái: theo máy trạng thái, **không xóa dòng** (bảng này là lịch sử gửi).

Bảng trên liệt kê các tiền tố em tìm được trong mã (`grep NotificationCatalog.ManualText`). Gặp tiền tố khác thì hiện `data.text` và mở `#/home`.

## 6. Không làm / lưu ý

- **Mật khẩu không bao giờ vào kênh WEB.** Tin có mật khẩu gắn `Secret = true` và máy chủ bỏ qua kênh WEB.
- **Tin thử kênh** (`SYSTEM_TEST`) không vào WEB.
- **Chống trùng:** đừng tạo dòng WEB từ phía FE. Muốn gửi lại tin lỗi thì cập nhật chính dòng đó (`RetryCount`, `MessageStatus`).
- **Token FCM:** lưu ở `UserExternalIdentity`, kênh `FCM_WEB` (mỗi máy 1 dòng, token hỏng thì `Revoked` – D-208 f). Token dài hơn 255 ký tự thì ghi GAP.
- **API đọc hộp Thông báo / đánh dấu đã đọc** chưa có. Bạn FE cần thì báo em: em thêm action theo khung cũ, ví dụ `OutboundMessage/GetMine` và `OutboundMessage/MarkRead`, chỉ trả dòng của chính người đăng nhập.
- **Dòng Telegram:** cho tới BOT-OFF-3, người đã liên kết bot vẫn có thêm dòng kênh `TELEGRAM_*`. **Chỉ đọc dòng của kênh WEB.**
- **Khối lượng trên DB dev:** xem mục 7.

## 7. Khối lượng trên DB dev (21/12/2026, sau BOT-OFF-2)

| Lúc | Dòng WEB | Ghi chú |
|---|---|---|
| Lần chạy đầu của job Kiểm tra định kỳ (12:04) | 414 (40 người) | Dồn từ dữ liệu cũ: `PO_LATE` 192, `APPROVAL_OVERDUE` 61, `CHECKLIST_DUE` 48, `AGENT_ALERT` 38, `ROUTE_READY` 23… Mỗi việc chỉ báo **1 lần** (khóa theo chứng từ). Các lần chạy 5 phút sau đó ghi 0 dòng. |
| Một lượt full-flow (255 request, 1 ngày nghiệp vụ đầy đủ) | 156 | `MENU_PUBLISHED` 30, `MANUAL_TEXT` 25 (dưới tồn 24), `FOODSAFETY_CRITICAL` 23, `APPROVAL_PENDING` 23, `CORE_TEMP_LOW` 23, `TRIP_DEPARTED` 9, `APPROVAL_RESULT` 8, `PLAN_READY` 8, `COMPLAINT_NEW` 6… |
| Tin có mật khẩu trên WEB | **0** | Đã kiểm bằng truy vấn sau full-flow. |

Ước lượng một ngày vận hành thật: khoảng **150–300 dòng / ngày** cho 40 người nhận. Trung bình mỗi người dưới 10 tin, nên quota FCM miễn phí là đủ.
