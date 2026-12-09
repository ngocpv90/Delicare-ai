# KD-1.9 – Kiểm một ngày Kinh doanh – Mua hàng theo 4 mốc giờ (09/12/2026)

Đóng vai theo mockup `docs/frontend-handoff/assets/viec-cua-toi-kd` (Lan = `uat.sal-sales`, Minh = `uat.sal-head`, Hùng = `uat.ops-scm`, + `uat.ops-wh` cho thẻ Kho) trên DB dev. Script lặp lại được: `tools/uat/kd-day.mjs --yes`.

**Cách tạo 4 mốc giờ (không có đồng hồ giả – "cấu hình mốc thử" theo ROADMAP):** script tự chạy một API (:5299) + ToolGateway (:5130) riêng cho từng mốc:
- **Trước 20:00** – cấu hình gốc (giờ thật ~15:40).
- **"20:30" (sau giờ chốt D-1)** – `BusinessRules:OrderCutoffHourPreviousDay` dời để đơn của ngày ăn dùng trong kịch bản đã qua giờ chốt (0 với ngày mai; −24 × (k − 1) khi lượt trước đã chốt hết đơn ngày mai và script lấy ngày D+k).
- **"00:10" ngày D** – dùng đơn của **hôm nay** (đã sang ngày ăn).
- **Thứ 6 20:00** – `BusinessRules:Order:WeeklyLockTime` = hôm nay 00:00 + admin chạy job `OrderWeekClose`.
Bot Zalo khách: script tạm bật kênh `ZALO_OA` + bot `ZALO_KH` qua API quản trị rồi trả lại Ngừng hoạt động; khóa bot / agent sinh ngẫu nhiên mỗi lần chạy, chỉ sống trong 2 tiến trình con. Máy dev không chạy messaging → không có tin thật.

**Kết quả lượt cuối: 23 / 24 bước đạt**, 1 lưu ý do dữ liệu demo (đơn 11/12 đã vào sản xuất). Lượt trước (ngày ăn 10/12) bước này đạt: agent KD đề xuất sau 20:00 → KD duyệt → XN-261209-195 chờ Trưởng KD.

## 1. Các bước (lượt cuối – ngày ăn "ngày mai" = 11/12 vì đơn 10/12 đã chốt ở lượt trước)

| # | Mốc | Vai trò | Việc | Kỳ vọng | Thực tế | Kết quả |
|---|---|---|---|---|---|---|
| 1 | Trước 20:00 | uat.sal-sales | Mở Việc của tôi | Thẻ việc khách mình phụ trách + tiến độ ngày mai | 8 việc (BOT_PROPOSAL, BOT_REFUSED, WEEK_NEW, CHANGE_RESULT) · 2 khách · 2/2 điểm có số · đã báo 2 | Đạt |
| 2 | Trước 20:00 | uat.sal-sales | Báo suất ngày mai: soạn tin 2 khách, sao chép 2 khách một lần | Tin theo khách (số + món), ghi "Đã báo" cả loạt; khách chưa có số bị bỏ qua | [UAT-E2E] Thử Luồng 300 · UAT-E2E Thử Luồng 2 320 · Đã ghi báo suất cho 2 khách (2 khách, bỏ qua 0) | Đạt |
| 3 | Trước 20:00 | khách (bot Zalo) | Người liên hệ Nguyễn Văn Thử liên kết bot Zalo bằng mã KD gửi | Bot nhận mã, chào đúng khách | Đã liên kết Zalo với Nguyễn Văn Thử – UAT-E2E Thử Luồng 2. DELI-CARE – gõ số để chọn: 1 · Đơn của tôi (7 ngày) 2 · Thực đơn theo đơn 3 <số đơn> · Xác nhận đơn (đổi số: 3 <số đơn> TRUA=120) 4 <số suất> | Đạt |
| 4 | Trước 20:00 | khách (bot Zalo) | Khách nhắn "3 DH-261208-0015 TRUA=165" | Bot ghi đề xuất, chờ KD duyệt (trước 20:00) | Đã gửi yêu cầu XN-261209-203: UAT-E2E Thử Luồng 2 báo số suất mới đơn DH-261208-0015 ngày 11/12. Nhân viên DELI-CARE sẽ xác nhận (trong giờ làm việc) và nhắn lại quý khách. | Đạt |
| 5 | Trước 20:00 | uat.sal-sales | Duyệt đề xuất bot: Khách gửi qua bot: UAT-E2E Thử Luồng 2 báo số suất mới đơn DH-261208-0015 ngày 11/12 | Đổi số + xác nhận đơn ngay (không cần Trưởng KD) | Lưu thông tin thành công · đơn Confirmed, TRUA = 165 | Đạt |
| 6 | Trước 20:00 | khách (bot Zalo) | Khách nhắn lại "TRUA=168" (vai "19:50"), KD chưa duyệt | Đề xuất chờ KD, thẻ ghi "duyệt trước 20:00 để không phải xin lãnh đạo" | Đã gửi yêu cầu XN-261209-204: UAT-E2E Thử Luồng 2 báo số suất mới đơn DH-261208-0015 ngày 11/12. Nhân viên DELI-CARE sẽ xác nhận (trong giờ làm việc) và nhắn lại quý khách. · thẻ: Khách nhắn bot Zalo – duyệt trước 20:00 để không phải xin lãnh đạo duyệt | Đạt |
| 7 | Trước 20:00 | uat.sal-sales | Nhập số đơn DH-261208-0016 (TRUA 160 → 162) + Xác nhận | Sửa tự do trước 20:00, đơn Đã xác nhận | Lưu thông tin thành công · Lưu thông tin thành công · Confirmed | Đạt |
| 8 | Trước 20:00 | agent KD | Agent KD đề xuất đổi DH-261208-0016 TRUA → 163 | Lập đề xuất chờ người duyệt (Lệnh của agent) | XN-261209-205 · Đổi số suất đơn DH-261208-0016 ngày 11/12  | Đạt |
| 9 | Trước 20:00 | uat.sal-sales | Duyệt lệnh agent (trước 20:00) | Áp số ngay vào đơn | Lưu thông tin thành công · TRUA = 163 | Đạt |
| 10 | Trước 20:00 | uat.ops-scm | Mở Việc của tôi (Mua hàng) | Thẻ đơn mua chờ gửi / NCC chưa xác nhận / thiếu sau chốt | 17 việc: PO_TO_SEND, PO_SUPPLIER_CONFIRM, STOCK_BELOW_MIN | Đạt |
| 11 | Trước 20:00 | uat.ops-scm | Sao chép tin + ghi đã gửi PO-261203-0004 (HKD ĐOÀN THỊ TÂM) | Tin đặt hàng soạn sẵn, ghi Đã gửi (người · kênh · giờ) | Kính gửi HKD ĐOÀN THỊ TÂM, · Đã ghi gửi đơn PO-261203-0004 cho HKD ĐOÀN THỊ TÂM qua Zalo | Đạt |
| 12 | Trước 20:00 | uat.ops-scm | NCC đã xác nhận | Ghi NCC xác nhận, thẻ việc biến mất | Đã ghi nhà cung cấp xác nhận đơn PO-261203-0004 | Đạt |
| 13 | Trước 20:00 | uat.ops-wh | Thẻ Kho trong Việc của tôi | Thẻ việc Kho (nhận hàng, xuất ca…) + cảnh báo dưới tồn tối thiểu chỉ xem | 50 việc: WH_RECEIVE, WH_SHIFT_POST, WH_QUICK_COUNT, WH_LABEL, STOCK_BELOW_MIN | Đạt |
| 14 | Sau 20:00 | khách (bot Zalo) | Khách nhắn "TRUA=169" sau 20:00 | Bot trả lời ngay "Đã quá thời gian thay đổi", không tạo đề xuất; KD có thẻ "Bot đã từ chối" | Đã quá thời gian thay đổi – đơn ngày 11/12/2026 giao theo số đã chốt · thẻ: [UAT-E2E] Nhà ăn ca 1: khách nhắn bot sau giờ chốt – bot đã từ chối (đơn DH-261207-0001) | Đạt |
| 15 | Sau 20:00 | uat.sal-sales | Duyệt đề xuất bot "19:50" lúc "20:10" | Không đổi đơn, tự gửi yêu cầu sửa sau chốt cho Trưởng KD, lý do "Khách báo qua bot lúc hh:mm", hạn 23:59:59 | Lưu thông tin thành công · XN-261209-206: Sửa đơn sau giờ chốt DH-261208-0015 – [UAT-E2E] Công ty Thử Luồng 2 – ngày ăn 11/12/2026 · hạn 2026-12-11 00:00:00 | Đạt |
| 16 | Sau 20:00 | uat.sal-sales | KD tự duyệt yêu cầu của mình | Bị chặn (không tự duyệt) | Bạn không có quyền duyệt loại yêu cầu này | Đạt |
| 17 | Sau 20:00 | uat.sal-head | Trưởng KD duyệt XN-261209-206 | Áp số mới vào đơn | Lưu thông tin thành công – đã sinh 7 lệnh sản xuất bổ sung (nấu ưu tiên) · TRUA = 168 | Đạt |
| 18 | Sau 20:00 | uat.sal-sales | Sửa thẳng số đơn DH-261208-0016 sau 20:00 | Bị chặn – phải gửi yêu cầu sửa sau chốt | Đã quá giờ chốt đơn (00:00 09/12/2026) cho ngày ăn 11/12/2026 – không sửa số suất được. Cần thay đổi trước 24:00 hôm nay: gửi yêu cầu sửa sau giờ chốt kèm lý do (Trưởng phòng Kinh doanh hoặc COO duyệt) | Đạt |
| 19 | Sau 20:00 | uat.sal-sales | Gửi yêu cầu sửa sau chốt DH-261208-0016 (+4, lý do "Khách báo muộn") | Thiếu lý do bị chặn; có lý do → chờ Trưởng KD / COO | không lý do: Sửa / thêm đơn sau giờ chốt phải ghi lý do · có lý do: Đã gửi duyệt sửa đơn sau giờ chốt (XN-261209-207) – số mới chỉ ghi khi được duyệt | Đạt |
| 20 | Sau 20:00 | uat.sal-head | Thẻ duyệt sửa sau chốt ([UAT] Lý Thị Ngọc · Khách đổi số sau giờ chốt – Khách báo muộn · Thiếu Cá rô phi lê 0,74 kg, Mông sấn 0,43 kg, Rau muống 0,28 kg, Chả mỡ 0,21 kg, Cùi dừa 0,12 kg (+4)) → Duyệt XN-261209-207 | Thẻ ghi đủ từ tồn / thiếu; duyệt → đơn đổi số | Lưu thông tin thành công – đã sinh 7 lệnh sản xuất bổ sung (nấu ưu tiên) · TRUA = 167 | Đạt |
| 21 | Sau 20:00 | agent KD | Agent KD đề xuất DH-261208-0016 → 168 sau 20:00, KD duyệt | Đề xuất có cảnh báo sau giờ chốt; KD duyệt → thành yêu cầu sửa sau chốt chờ Trưởng KD | Đơn đã chốt – duyệt lệnh này chỉ tạo yêu cầu sửa sau chốt (duyệt quá giờ chốt như web) · Đơn DH-261208-0016 đang Đang sản xuất – chỉ xin sửa sau giờ chốt cho đơn Nháp / Đã gửi / Đã xác nhận / Đã chốt · không có yêu cầu | Lưu ý (dữ liệu) |
| 22 | Sau 20:00 | uat.ops-scm | Sau khi duyệt tăng suất sau chốt | Không lập đề nghị NCC cho ngày mai; thiếu → thẻ "thiếu sau chốt" cho Mua hàng + Bếp trưởng (đủ từ tồn → không thẻ) | Không có thẻ thiếu (đủ từ tồn) | Đạt |
| 23 | 00:10 ngày D | uat.sal-sales | Đổi số đơn hôm nay DH-261207-0005 bằng 4 đường (sửa, yêu cầu sau chốt, agent, bot) | Cả 4 bị chặn "Đã quá thời gian thay đổi" | Chỉ sửa số suất khi đơn ở trạng thái Nháp / Đã gửi / Đã xác nhận (hiện tại: Đã chốt) / Đã quá thời gian thay đổi – đơn ngày 09/12/2026 giao theo số đã chốt / Đã quá thời gian thay đổi – đơn ngày 09/12/2026 giao theo số đã chốt / Không tìm thấy đơn «DH-261207-0 | Đạt |
| 24 | Thứ 6 20:00 | uat.sal-sales | Tuần 2026-12-14 qua mốc chốt (cấu hình thử Wednesday 00:00) | Nhãn "Đã chốt tuần", vẫn sửa được theo quy tắc ngày; job chốt tuần ghi nhận | weekLocked=true (2026-12-09T00:00) · job: Tuần 14/12 đã ghi nhận chốt trước đó · sau job weekLocked=true | Đạt |

## 2. Trước / sau – số lần bấm của nhân viên kinh doanh (7 khách / ngày, không tính gõ số)

| Việc | Trước (mockup) | App (đếm trên màn thật) |
|---|---|---|
| Báo suất ngày mai | 7 tin gõ tay + 7 lần ghi | **2** – thẻ Báo suất · Sao chép & ghi đã báo (cả loạt) |
| Xác nhận đơn | 7 × (mở đơn · Xác nhận) | **7** – nút Xác nhận trên thẻ |
| Duyệt đề xuất bot khách | — (gọi lại khách) | **1 / đề xuất** – Duyệt trên thẻ |
| Đổi số khi khách gọi | mở màn đơn · tìm · sửa · lưu (~5) | **~4** – Khách vừa gọi → Đổi số − / + → Lưu |
| Sửa sau 20:00 | gọi Trưởng KD | **3** – thẻ / Đổi số → chọn lý do → Gửi duyệt (tự đi Trưởng KD) |
| Chốt tuần Thứ 6 | nhắn từng khách | **0** – hệ thống ghi nhận + tự xác nhận điểm khách im lặng |
| **Cả ngày** | **~72 bấm + 8 tin gõ tay** | **≈ 28 – 32 bấm, 0 tin gõ tay** |

## 3. Vấn đề

| # | Mức | Vấn đề | Xử lý |
|---|---|---|---|
| 1 | Thấp | Hạn yêu cầu sửa sau chốt hiện "00:00" ngày ăn thay vì "23:59:59" ngày trước (cùng thời điểm, lệch 1 giây khi hiển thị) | Giữ – ghi chú HDSD "hạn trước 0 giờ ngày ăn" (PROPOSED nếu anh muốn hiện 23:59) |
| 2 | Thấp | Đề xuất agent KD cho đơn **đã chốt** lập trước giờ chốt (chỉ xảy ra khi đơn bị chốt sớm – ở đây do mốc thử) vẫn ghi "duyệt trước 20:00 để không phải xin lãnh đạo" trên thẻ | Chỉ gặp khi giả lập; đề xuất hết hạn sau 15 phút (`Agent:ProposalTtlMinutes`) |
| 3 | Lưu ý | `uat.sal-sales` chỉ phụ trách 2 khách (mockup 7) – loạt "báo khách" kiểm với 2 khách | Dữ liệu UAT |
| 4 | Lưu ý | Job chốt tuần chạy thử đã **tự xác nhận 140 đơn** tuần 14/12 của khách chưa trả lời trên DB dev (đúng nghiệp vụ, sớm 2 ngày so với Thứ 6 thật) | Dữ liệu dev |

## 4. Ảnh (1180 · 820 · 390)

`shots/kd19-<màn>-<tài khoản>-<cỡ>.jpg`: Việc của tôi (uat.sal-sales, uat.sal-head, uat.ops-scm), Đăng ký suất tuần (uat.sal-sales).

## 5. Quét giao diện

`responsive-audit.mjs` hr-my + crm-order-week (uat.sal-sales 8 lượt, uat.sal-head 8) + hr-my (uat.ops-scm 4) → **20 lượt, 0 lỗi**.
