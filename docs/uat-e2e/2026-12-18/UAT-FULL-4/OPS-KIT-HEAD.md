# UAT-FULL-4 – OPS-KIT-HEAD (uat.ops-kit-head) – 18/12/2026

**Kết luận vai:** Đạt (mục 3) – menu 20/20, Giao việc có; dữ liệu công thức sai thuộc khâu này (KIT4-E08-1, KIT4-E15-1).

**Nhận thêm việc của vai cũ (D-202):** OPS-MNT; Món ăn / bao bì / dây chuyền

## Mục 3 – menu, trang đầu, quyền âm

- Đăng nhập form thật (có mã xác nhận): đạt · trang đầu `#/quan-tri/trang-chu`
- Menu: **20** mục / mong đợi 20 (UAT_ROLES) → khớp
- Mục menu: Trang chủ · Giao việc · Hao hụt & nhà cung cấp · Phê duyệt0 · Thực đơn tuần · Món ăn · Việc kho hôm nay · Tình trạng kho · Chứng từ kho · Bếp hôm nay · Chia suất & đóng gói · Kế hoạch sản xuất · Sổ sản xuất · Ghi ATTP hôm nay · Sổ ATTP · Phân ca · Chấm công · Nghỉ & đổi ca · Danh mục · Kho tri thức
- Trang đầu: [087-ops-kit-head-trang-dau-1366.png](img/flow/087-ops-kit-head-trang-dau-1366.png), [087-ops-kit-head-trang-dau-390.png](img/flow/087-ops-kit-head-trang-dau-390.png)

| Dán URL màn không có quyền | Kết quả |
|---|---|
| `#/quan-tri/acc-voucher` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/adm-user` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |
| `#/quan-tri/scm-po` | Chặn đúng – "Tài khoản chưa được cấp quyền truy cập màn hình này" |

## Vấn đề của vai

| Mã | Mức | Màn | Mô tả | Nghi nguyên nhân | Mã cũ |
|---|---|---|---|---|---|
| KIT4-E08-1 | 🟠 | Món ăn / Kế hoạch & phiếu mua | Công thức đang khóa có định mức sai đơn vị (cùng dạng KIT3-E16-1): MON-0564-V2 Bún chả nướng "Bún tươi 28.000 kg / 100 suất" → kế hoạch mua T7 19/12 cần 152.600 kg bún (hiện ở Kế hoạch & phiếu mua và thẻ Việc tôi cần làm của sal-sales "Bún tươi 152.600 kg"); quét DB còn MON-0574-V2 "Xôi 5.500 Suất / 100 suất", MON-0374-V2 "Tỏi gà 4.400 Gói / 100 suất". | Dữ liệu công thức nhập (g → kg / nhầm đơn vị); bản sửa UAT-FULL-3-FIX chỉ sửa dữ liệu MON-0087 – không có chặn định mức / suất bất thường khi Gửi duyệt / Khóa công thức (RecipeService – Submit / Lock) hay cảnh báo ở Kế hoạch mua. | KIT3-E16-1 |
| KIT4-E15-1 | 🟡 | Món ăn (DB) | Củ đậu MON-0546-V2 (đang khóa) vẫn chỉ có nguyên liệu "Ổi 10 kg / 100 suất". | Dữ liệu công thức. | KIT3-E15-1 |

