# UAT-E2E theo vai trò – bộ hồi quy (D-163 a, m)

Mỗi đợt một thư mục `YYYY-MM-DD/`:

| File | Nội dung |
|---|---|
| `UAT_E2E_theo_vai_tro_<ngày>.xlsx` | Sheet Tổng hợp · Kịch bản (bước / vai trò / kỳ vọng / thực tế / kết quả / ảnh) · **Vấn đề cần trao đổi** (cột "Anh quyết định" ghi nhóm nguyên nhân N1 – N8 / SCB + task xử lý) · Quét màn hình |
| `shots/*.jpg` | Ảnh từng bước (JPEG nén – cột Ảnh của sheet Kịch bản / Vấn đề) |
| `sweep-shots/*.png` | Ảnh các lượt quét màn hình có lỗi |

- Đợt **2026-12-07**: 65 bước / 23 vai trò / 19 luồng – 42 đạt · 16 lưu ý · 5 lỗi · 2 bỏ qua; 76 vấn đề (8 Cao · 37 Trung bình · 31 Thấp) → D-163, ROADMAP FIX-E2E-1.
- Chạy lại sau FIX-E2E-1, ROLE-MULTI-1 và mỗi đợt SCB (chuẩn Hoàn thành CLAUDE.md §4.6 điểm 9): tài khoản `uat.<vai trò>` trên DB dev, đối chiếu `docs/claude/BUSINESS_FLOW_MAP.md`; báo cáo đợt mới cùng dạng + bảng trước / sau các vấn đề.
- Không có mật khẩu trong thư mục này.
