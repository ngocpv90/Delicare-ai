# UAT-E2E theo vai trò – bộ hồi quy (D-163 a, m)

Mỗi đợt một thư mục `YYYY-MM-DD/`:

| File | Nội dung |
|---|---|
| `UAT_E2E_theo_vai_tro_<ngày>.xlsx` | Sheet Tổng hợp · Kịch bản (bước / vai trò / kỳ vọng / thực tế / kết quả / ảnh) · **Vấn đề cần trao đổi** (cột "Anh quyết định" ghi nhóm nguyên nhân N1 – N8 / SCB + task xử lý) · Quét màn hình |
| `shots/*.jpg` | Ảnh từng bước (JPEG nén – cột Ảnh của sheet Kịch bản / Vấn đề) |
| `sweep-shots/*.png` | Ảnh các lượt quét màn hình có lỗi |

- Đợt **2026-12-07**: 65 bước / 23 vai trò / 19 luồng – 42 đạt · 16 lưu ý · 5 lỗi · 2 bỏ qua; 76 vấn đề (8 Cao · 37 Trung bình · 31 Thấp) → D-163, ROADMAP FIX-E2E-1.
- Đợt **2026-12-08** (FIX-E2E-1.8 – chạy lại sau FIX-E2E-1.1 – 1.7): 57 bước / 22 vai trò / 17 luồng – 47 đạt · 7 lưu ý · 1 lỗi (đã sửa, chạy lại đạt) · 2 bỏ qua; **73 / 76** vấn đề đợt 07/12 đã sửa (#5 → SCB-2.3, #52 giữ nguyên, #55 không lặp lại); 17 vấn đề mới (2 Cao · 7 Trung bình · 8 Thấp – 5 đã sửa ngay); quét mọi màn trên menu × 12 vai trò = 0 lỗi API. Sheet mới **Trước - sau 76 vấn đề**, **Quét quyền theo vai trò**.
- Chạy lại sau FIX-E2E-1, ROLE-MULTI-1 và mỗi đợt SCB (chuẩn Hoàn thành CLAUDE.md §4.6 điểm 9): tài khoản `uat.<vai trò>` trên DB dev, đối chiếu `docs/claude/BUSINESS_FLOW_MAP.md`; báo cáo đợt mới cùng dạng + bảng trước / sau các vấn đề.
- Không có mật khẩu trong thư mục này.
- Đợt **2026-12-09 – KHO-2.6** (một ngày Kho + Kho bảo quản, `tools/uat/kho-day.mjs`): 20 bước / 6 vai trò – 20 đạt; 1 lỗi Cao đã sửa ngay (nhận dư trả về Kho chọn nhầm kho bảo quản khác), 2 đề xuất; trước / sau số lần bấm Nhân viên kho 185 → ≈ 67 – 79 / ngày. Báo cáo `2026-12-09/KHO-2.6.md`.
- Đợt **2026-12-09 – KD-1.9** (một ngày Kinh doanh – Mua hàng, 4 mốc giờ bằng cấu hình mốc thử, `tools/uat/kd-day.mjs`): 24 bước / 6 vai (KD, Trưởng KD, Mua hàng, Kho, bot khách, agent KD) – 23 đạt, 1 lưu ý dữ liệu; bấm KD ~72 + 8 tin gõ tay → ≈ 28 – 32. Báo cáo `2026-12-09/KD-1.9.md`.
