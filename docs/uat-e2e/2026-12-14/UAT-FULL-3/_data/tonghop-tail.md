## 6. Đối chiếu 28 mã còn mở của UAT-FULL-2

**Đã đóng:** 11 · **Đóng một phần:** 3 · **Còn:** 12 · **Không áp dụng:** 1 · **Chưa kiểm lại:** 1

| Mã cũ | Mức | Trạng thái 14/12 (UAT-FULL-3) | Bằng chứng / mã mới |
|---|---|---|---|
| WH2-E15-1 | 🔴 | **Đã đóng** | E15: ghi sổ PX-261213-0072 / 0073 ca Tối đạt |
| LOG2-E19-1 | 🔴 | **Đã đóng** | E19: chuyến theo ca (CX-261214-XE00107-02, XE00108-01), không còn chuyến cũ cả ngày |
| WH2-E15-3 | 🟠 | **Đã đóng** (Thạch) · cùng dạng còn ở Sa tế | MON-0553-V2 Thạch 100 / 100 suất; Sa tế 100 lọ / 100 suất → KIT3-E16-1 |
| QA2-E14-1 | 🟠 | Chưa kiểm lại | Lượt này không chạy tách lỗi sơ chế (E12–E13) |
| SCM2-E08-1 | 🟡 | **Đã đóng** | Thẻ "Ngày mai còn thiếu 13 nguyên liệu" số kiểu VN |
| SCM2-E10-1 | 🟡 | **Đã đóng** | PO-261214-0050…0055 tiền tròn đồng; mới: dòng 0,13–0,24 kg → SCM3-E10-1 |
| WH2-E11-1 | 🟡 | **Đã đóng** | 1 lần bấm Lưu → hộp hỏi phần thiếu |
| WH2-E11-2 | 🟡 | **Đã đóng** | Quýt thiếu 0,66 kg → sự cố NCC "Giao thiếu" tự lập |
| KIT2-E18-1 | 🟡 | **Đã đóng** | Chia suất số nguyên, 17/17 điểm |
| COO2-E19-2 | 🟡 | **Đã đóng** | Phê duyệt "Đang lọc: Xếp xe chưa đủ hàng", "Hợp đồng" |
| LOG2-3.7-1 | 🟡 | **Đã đóng** | Việc của tôi OPS-LOG có thẻ "48 đơn giao hôm nay chưa xếp chuyến", "Chuyến … đủ hàng – xếp lên xe" |
| G2-HN-1 | 🟡 | **Đã đóng** | Mua hàng mở < 3 s ở mọi vai; vấn đề hiệu năng mới → G3-HN-1 |
| G2-QY-2 | 🟡 | **Đã đóng** | Quét 663 lượt: 0 lỗi API (Sổ ATTP của OPS-LOG / OPS-WH không còn 403) |
| WH2-E15-2 | 🟡 | Đóng một phần | Ghi sổ đạt; danh sách còn lẫn [DEMO] → WH3-E15-1 |
| CS2-E21-1 | 🟡 | Còn | CS3-E21-1 |
| G2-QY-3 | ⚪ | Đóng một phần | QA, OPS-PLAN đã chặn; SAL-SALES, SAL-CON còn → G3-QY-1 |
| QA2-E14-2 | 🟡 | Còn | QA3-E14-1 |
| KSTORE2-E15-1 | 🟡 | Còn | KSTORE3-E15-1 |
| KSTORE2-E17-1 | 🟡 | Còn (dạng khác, nặng hơn) | KSTORE3-E17-1 🟠 – cơm đã nấu khai dư không tới kho |
| KSTORE2-E17-2 | 🟡 | Còn | KSTORE3-E17-2 |
| KSTORE2-E17-3 | 🟡 | Còn | Job 00:15 15/12 coi HSD 14/12 dùng được hết ngày (17 lô → Hết hạn); kho bảo quản vẫn tính quá hạn giữ từ giờ ghi trên lô – chưa sửa |
| SCM2-E10-2 | ⚪ | Còn | SCM3-E10-2 |
| ACC2-E23-1 | 🟡 | Còn | ACC3-E23-3 |
| ACC2-E23-3 | 🟡 | Còn (tăng 720 → 1.162 dòng) | ACC3-E23-1 |
| ACC2-E23-4 | ⚪ | Còn | ACC3-E23-4 |
| CEO2-E24-1 | 🟡 | Còn | CEO3-E24-1 (nay 99 % vs 0,8 %) |
| CEO2-E24-2 | 🟡 | Còn | CEO3-E24-2 |
| RET2-3.13-1 | ⚪ | Không áp dụng | Bán lẻ vẫn tạm tắt (GOLIVE-1) – probe SAL-SALES / SAL-CS bị chặn đúng |

## 7. Chưa làm / còn rủi ro

- E04–E07 chạy lượt tối 20:04–21:10, E22 lượt đêm 00:21 15/12. Chưa kiểm khách GIẢM suất sau chốt (không có đường – SALES3-E05-1).
- **E20 / E23 chưa kiểm trọn:** chưa có đơn nào "Đã giao" (cần giao đủ mọi ca) → Đối soát, Bảng kê, Chứng từ doanh thu chưa có dữ liệu thật của lượt này. Cần tài khoản tài xế `uat.*` hoặc cách cho điều phối ghi bàn giao thay.
- **E12–E13 (sơ chế, tách lỗi)** không chạy → QA2-E14-1 chưa kiểm lại.
- Dữ liệu [DEMO] của full-flow nằm chung DB dev làm sai nhiều số / thẻ (G5) – nên dọn trước UAT với người dùng thật.
- Chưa kiểm trên SQL Server 2022 thật (máy chưa có Docker).
