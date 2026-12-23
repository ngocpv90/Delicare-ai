# AI-SUB-2 mục 8 – bộ 10 câu chạy trên MÁY CHỦ TEST có khóa API

Phần máy dev (subscription) **không đo được**: tiền thật theo `usage`, bộ nhớ đệm (prompt cache) của SDK Anthropic, giới hạn độ dài trả lời (`Agent:Assistant:MaxOutputTokens`) – cầu nối Agent SDK không áp `max_tokens`, đệm do Claude Code tự quản, chi phí ghi 0 đ.
Chạy trên server test (`Agent:ModelAccess` không đặt = `ApiKey`, toolgateway có `ANTHROPIC_API_KEY` workspace test, `Agent:ChatBackend = ToolGateway`).

Cách đọc kết quả: tab **Sử dụng & chi phí** (Theo mô hình, Theo lượt) + log toolgateway dòng `[Assistant] … token vào / ghi đệm / đọc đệm / ra` + bảng `IntegrationLog` (`OperationCode = 'agent_cost'`, cột `ErrorMessage` JSON có `Model`, `In`, `Out`, `Cw`, `Cr`, `Vnd`, `Src`).

| # | Tài khoản | Câu hỏi (bậc) | Đo gì | Đạt khi |
|---|---|---|---|---|
| 1 | uat.ceo | "Tồn kho hôm nay thế nào?" (mặc định) | Chi phí 1 câu Haiku, đơn giá | Dòng chi phí `claude-haiku-5-5`, `Src = PRICE`, `Vnd` = (vào thường × 0,10 + ghi đệm × 0,125 + đọc đệm × 0,01 + ra × 0,50) / 1e6 × `UsdToVnd` (sai ≤ 1 đ) |
| 2 | uat.ceo | Hỏi lại đúng câu 1 trong ≤ 5 phút | Đệm khối cố định + công cụ | Lượt 2: `token_doc_dem` ≥ 80 % phần cố định (≈ 6–7 nghìn token), `ghi_dem` ≈ 0 |
| 3 | uat.coo | "Hôm nay bếp chạy tới đâu, xe giao đã đi mấy chuyến?" (2 công cụ) | Đệm giữa các vòng gọi công cụ | Vòng 2 có `doc_dem` > 0 (đệm tự động phần hội thoại) |
| 4 | uat.ceo | "Phân tích nguyên nhân lãi gộp tháng này giảm" (từ khóa → Sonnet) | Chuyển bậc + đơn giá Sonnet | `Models = [sonnet]`, lý do `tu_khoa`, dòng chi phí `claude-sonnet-5-5` đúng đơn giá |
| 5 | uat.ops-plan | Câu cần > 3 vòng công cụ (vd "So kế hoạch 7 ngày với thực đơn, đơn ngày mai và thiếu hụt nguyên liệu") | Haiku → Sonnet sau `EscalateAfterToolRounds` | 2 dòng chi phí (lượt + `#1`), tổng tiền = tổng 2 dòng |
| 6 | uat.ceo | "Viết báo cáo chi tiết từng ngày của 30 ngày qua: đơn, suất, hao hụt, sự cố, KPI" (đặt tạm `Agent:Assistant:MaxOutputTokens = 300`) | Giới hạn độ dài trả lời | `StopReason = max_tokens`, câu trả lời kết thúc "_(Câu trả lời dài, đã cắt…)_", token ra ≤ 300 / vòng |
| 7 | uat.ceo (có quyền Sửa mục Trợ lý) | Câu 4 với bậc **top** (Phân tích sâu nhất) | Opus + đơn giá Opus | Dòng `claude-opus-5-5`; người không có quyền Sửa (uat.coo) chọn top → về Sonnet |
| 8 | uat.sal-head | Câu bất kỳ sau khi đặt hạn mức người này = 1.000 đ ở tab Chi phí & hạn mức | Hạn mức tính bằng tiền thật | Vượt 100 % → câu sau chỉ dùng Haiku (bậc fast) / bị chặn khi `Quota:HardBlock = true` |
| 9 | uat.ceo | Câu bất kỳ sau khi nâng tạm `Agent:MonthlyBudget` bằng đúng tổng tháng hiện tại | Chặn ngân sách cứng | Trả "hết ngân sách" (429), 0 lượt model mới; Hỏi nhanh vẫn chạy |
| 10 | uat.ceo | Đính tệp `Doanh thu T11 [DEMO].xlsx` → "Kiểm lỗi trong tệp" | Tệp + Sonnet (deep mặc định khi có tệp), chi phí | Tìm T11!F22 tổng bỏ sót 5.842.500; dòng chi phí Sonnet; token vào gồm kết quả `tep_*` đã cắt theo `ToolResultMaxChars` |

Sau khi chạy: ghi kết quả từng dòng (ảnh tab chi phí + trích log) vào `docs/uat-e2e/<ngày>/AI-SUB-2/may-chu-test.md`; trả lại `MaxOutputTokens`, hạn mức, ngân sách như cũ.
Lệnh chạy nhanh phần hỏi bằng lời (cùng bộ chấm với máy dev): `API_URL=https://<server-test>/api node tools/agent-eval/run.mjs --chat --model haiku --only <id> --verbose`.
