# GOLIVE-1.5 – Quét giao diện 24 vai × 7 cỡ (14/12/2026)

Máy chủ: API nhánh `feat/UF2-Y-van-de-vang` (DB dev), FE `ng serve` 4211. Công cụ: `tools/ui-check/responsive-audit.mjs` (mỗi màn quét với vai đầu tiên có màn đó; có luật chữ tiếng Anh / mã, chữ kỹ thuật, thẻ chỉ số).
Cỡ: 390 · 768 · 820 · 1024 · 1180 · 1366 · 1440.

## Kết quả

| Lượt | Vai | Số màn | Lượt đo | Lượt lỗi | Biên bản máy sinh |
|---|---|---:|---:|---:|---|
| 1 | 21 vai (uat.ceo … uat.ceo-coo) | 57 | 674 | 5 | [GOLIVE-1.5/RESP.md](GOLIVE-1.5/RESP.md) |
| 2 | uat.sal-sales, uat.fin-acc, uat.fin-it (lượt 1 đăng nhập không được) | 73 | 952 | 7 | [GOLIVE-1.5/RESP-2.md](GOLIVE-1.5/RESP-2.md) |
| Chạy lại | hr-attendance (FIN-HR), crm-contract (SAL-CON) | 2 | 28 | **0** | [RESP-lai-hr-attendance](GOLIVE-1.5/RESP-lai-hr-attendance.md), [RESP-lai-crm-contract](GOLIVE-1.5/RESP-lai-crm-contract.md) |
| Chạy lại | prod-book (FIN-ACC) sau sửa ACC2-E23-1 | 1 | 8 | **0** | [UF2-Y/RESP-prod-book-fin-acc](UF2-Y/RESP-prod-book-fin-acc.md) |

Không có lỗi tràn ngang, ra ngoài màn, chữ bị cắt, chồng nhau, vùng chạm < 44, ô nhập < 16 px, hộp thoại vượt màn, chữ tiếng Anh / mã, chữ kỹ thuật, thẻ chỉ số ở cả 24 vai.

## Lỗi đã gặp và xử lý

| Lỗi | Nguyên nhân | Xử lý |
|---|---|---|
| 3 lượt "đăng nhập không được" (uat.fin-acc, uat.fin-it, uat.sal-sales) | Lượt 1 chạy cùng lúc bộ `dotnet test` → localdb quá tải, đăng nhập quá thời gian | Quét lại riêng 3 vai (lượt 2) – đăng nhập được, 952 lượt đo |
| hr-attendance 820: lỗi JS + 500 `Employee/GetOverview`; crm-contract 1180: lỗi JS | Cùng lúc quá tải ở trên (API trả lỗi khi hết thời gian, màn vẽ lên khung đã đóng) | Quét lại đủ 7 cỡ: 0 lỗi |
| prod-book chi tiết mẻ (FIN-ACC) 403 `ProductionBatch/GetOverview` × 7 cỡ | Lỗi thật ACC2-E23-1: menu Mẻ nấu ẩn từ SX-1.4, máy chủ vẫn kiểm dòng quyền `prod-batch` | Sửa trong UF2-Y (Xem mẻ / sản lượng / hao hụt mở bằng quyền Xem Sổ sản xuất hoặc Bếp hôm nay + seed FIN-ACC Xem mẻ) – quét lại 0 lỗi |

Kết luận: **0 lỗi còn lại** sau khi sửa / quét lại. Quét quyền âm 24 vai đã làm ở UAT-FULL-2 mục G (0 màn bị chặn dù có trên menu).
