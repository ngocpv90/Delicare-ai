# XNK-1 – Biên bản đóng vai nhập kho / xuất kho theo ca (D-218) – 23/12/2026

> Khung do làn D soạn sẵn (XNK-1.7 / 1.8 / 1.9). **Phiên điều phối điền kết quả sau khi gộp C → A → B → D** vào `feat/XNK-1`. Ô "Kết quả" để trống = chưa chạy.

- **Môi trường:** DB dev `(localdb)\MSSQLLocalDB` / AppDelicare, API :5125 + web :4200 từ nhánh `feat/XNK-1` (sau gộp 4 làn). Dữ liệu ghi nhãn `[DEMO] XD XNK-1`.
- **Ngày thử:** `____-__-__` (ngày ăn chưa ai dùng, từ 2027-04-22 trở đi – xem §0).
- **Cách chạy kịch bản tự động (XNK-1.8):**
  ```
  node tools/uat/xnk-1-e2e.mjs --base http://localhost:5125 --day <ngày thử>                     # chỉ kiểm đăng nhập, quyền, dữ liệu ngày thử (không ghi)
  node tools/uat/xnk-1-e2e.mjs --base http://localhost:5125 --day <ngày thử> --merged all --yes \
       --fe http://localhost:4200 --out docs/uat-e2e/2026-12-23/XNK-1/<ngày thử>                  # chạy thật 10 kịch bản + ảnh 1366 / 390
  ```
  Mật khẩu tài khoản `uat.*`: biến `UAT_PASSWORD` (trống → `tools/uat/uat.local.env`, không commit). Kết quả: `<out>/ket-qua.md` (dán vào §2) + `ket-qua.json`.
  Bước phụ thuộc làn chưa gộp hiện **CHỜ** (không tính lỗi) – chạy lại với `--merged A,B,C` / `all` sau khi gộp. `--only 1,6` chạy riêng kịch bản.
- **Vai (tài khoản thật trên DB dev):** NV kho `uat.ops-wh` · Quản lý kho `uat.ops-scm-head` · NV bếp `uat.ops-kit` · Bếp trưởng `uat.ops-kit-head` · Trưởng KD (mua hàng) `uat.sal-head` / NV KD `uat.sal-sales` · CEO `uat.ceo` · COO `uat.coo` · QA `uat.qa`. Nhóm Kế hoạch (OPS-PLAN) đã ngừng (D-202 i) – kế hoạch sản xuất do KD phát hành, COO duyệt.
- **Kết quả:** __ đạt / __ lỗi / __ chờ / __ bỏ qua.

## 0. Chuẩn bị ngày thử

| Việc | Vai | Cách làm | Kết quả |
|---|---|---|---|
| Ngày ăn chưa dùng có đơn + kế hoạch sản xuất **đã phát hành, chưa xuất kho**, có ít nhất 1 hàng khô + 1 hàng cần sơ chế (có mã đã sơ chế), 1 nguyên liệu nằm ở 2 kho | KD `uat.sal-sales` (đơn, phát hành) · COO `uat.coo` (duyệt kế hoạch) | Màn Đăng ký suất tuần → Đơn ngày → Kế hoạch sản xuất (hoặc `tools/seed-demo/seed-demo.mjs --day <ngày>` bản cắt trước mục kho) | |
| Ra lệnh **lúc chưa có hàng** (tối hôm trước, sau 20:00) – tức là chưa nhận các nguyên liệu của kịch bản ① ② | KD / hệ thống | Phát hành kế hoạch trước khi chạy kịch bản | |
| `node tools/uat/xnk-1-e2e.mjs --day <ngày>` (không `--yes`) | – | Mục 0 phải đạt hết (đăng nhập, quyền đọc, ngày thử có mẻ) | |

## 1. Mười kịch bản (XNK-1.8)

| # | Kịch bản | Bước chính (vai) | Điểm kiểm D-218 | Kết quả |
|---|---|---|---|---|
| ① | Hàng khô | Trưởng KD lập phiếu mua → CEO duyệt → gửi NCC → NV kho nhận (lưu phiếu = vào tồn) | (b) vào tồn ngay · (c) phiếu ca tự thêm + dòng vết "Phiếu tự thêm … (vừa nhập kho)" · (i) chi tiết / bản in ghi người nhận từ NCC | |
| ② | Hàng sơ chế | Mua → NV kho nhận → giao sơ chế → NV bếp cân sau → NV kho bấm Nhập kho | (b) chỉ vào tồn khi nhập kho sau sơ chế; khai thiếu cờ → báo trên dòng · (c) phiếu ca có mã đã sơ chế · (i) người cân sau ≠ người nhập kho, cả hai hiện trên phiếu | |
| ③ | Hàng về sau 20:00 | Kế hoạch đã ra lệnh khi chưa có hàng → sáng hàng về (① ②) | (c) phiếu ca có hàng; mở lại màn / chạy bù **không cộng trùng** | |
| ④ | Hai kho | Nguyên liệu nằm ở 2 kho | (d) mỗi kho một phiếu cho ca; thiếu 1 món chỉ báo món đó | |
| ⑤ | Tăng / giảm suất | KD yêu cầu sửa sau chốt → Trưởng KD duyệt | (f) tăng → phiếu tự thêm · giảm → "bếp cần x, phiếu đang y" + Lấy số mới / Giữ số cũ · đã xuất dư → Giao dư | |
| ⑥ | Bếp nhận cả ca, có lệch, hai cách xử lý | NV kho ghi sổ ca → NV bếp **một nút** Nhận hàng cả ca (sửa 2 dòng −10 %) → Bếp trưởng bấm sau (báo đã nhận) → NV kho "Kho xuất sai" · Quản lý kho "Hao hụt" (lý do bắt buộc) | (g) một lần cả ca, cả NV bếp + bếp trưởng nhận được; chưa nhận vẫn nấu được · (h) > 2 % bắt buộc xử lý · (i) người bếp nhận + giờ + số nhận từng dòng trên chi tiết / bản in | |
| ⑦ | Xuất thêm + từ chối | NV bếp xin xuất thêm 2 lần → NV kho lập phiếu 1 / "Không xuất" phiếu 2 (lý do bắt buộc) | (a) bếp xin, kho lập hoặc từ chối có lý do · (k) phiếu tách giữ loại, số mẻ, lý do, người xin | |
| ⑧ | Hủy trước / sau khi nhận | NV kho hủy phiếu chưa nhận / phiếu đã nhận | (j) chưa nhận → hủy, về tồn, giữ chỗ lại · đã nhận / mẻ đã nấu → chặn, dùng Giao dư · (i) người hủy trên phiếu | |
| ⑨ | Quá hạn, chưa khai quy đổi, giao thiếu | NV kho nhận hàng quá hạn / đơn vị mua ≠ đơn vị kho / nhận 4 trên 10 | (l) quá hạn chặn cứng (< 30 ngày chỉ cảnh báo) · chưa khai quy đổi → nhập theo đơn vị kho · giao thiếu → chọn **từng món** Chờ giao bù / Đóng phần thiếu | |
| ⑩ | Sửa số nhận | Quản lý kho sửa số nhận phiếu ① (lý do) · thử sửa dòng sơ chế đã cân | (m) bút toán điều chỉnh, giữ lịch sử số cũ → mới; hàng sơ chế đã cân → chặn · (i) người sửa + số cũ → mới trên chi tiết / bản in | |
| · | Tem | In tem khi nhập kho | (n) số tem = số kiện, sửa được; "Đã in" chỉ khi người dùng xác nhận | |
| · | Chung | Ảnh 1366 + 390 các màn đã sửa; responsive-audit 7 cỡ | Không lỗi JS / 500, không chữ kỹ thuật, bảng gọn trên điện thoại | |

## 2. Kết quả tự động (dán `<out>/ket-qua.md`)

_(chưa chạy)_

## 3. UAT toàn luồng (XNK-1.9) – một ngày trọn vẹn theo đúng vai

Ngày ăn: `____-__-__` · mỗi bước bằng tài khoản của vai, ghi số chứng từ / ảnh ở cột Kết quả. Lỗi trong phạm vi MH-1 / XNK-1 sửa ngay rồi chạy lại từ bước lỗi.

| # | Bước | Vai | Tài khoản | Màn (screen-id) | Kỳ vọng chính | Kết quả |
|---|---|---|---|---|---|---|
| 1 | Đăng ký suất tuần | NV kinh doanh | `uat.sal-sales` | Đăng ký suất tuần (`crm-order-week`) | Số suất tuần của khách, gửi tuần | |
| 2 | Đơn ngày | NV kinh doanh | `uat.sal-sales` | Đơn hàng theo ngày (`crm-order`) | Đơn xác nhận trước 20:00, chốt tự động | |
| 3 | Thiếu nguyên liệu | Trưởng KD | `uat.sal-head` | Mua hàng › Nguyên liệu (`scm-purchase`) | Thiếu = nhu cầu − tồn − đang về (MH-1.1) | |
| 4 | Phiếu mua | Trưởng KD | `uat.sal-head` | Mua hàng (`scm-purchase`) | Phiếu Chờ CEO duyệt | |
| 5 | CEO duyệt | CEO | `uat.ceo` | Phê duyệt › Phiếu mua (`wf-inbox?type=scm-pm`) | Có đơn mua cho NCC × ngày | |
| 6 | Gửi NCC | Trưởng KD | `uat.sal-head` | Mua hàng › Cần gửi NCC | Đơn Đã gửi NCC (người · kênh · giờ) | |
| 7 | Kế hoạch sản xuất + ra lệnh | NV KD (phát hành) · COO (duyệt khi bị giữ) | `uat.sal-sales` · `uat.coo` | Kế hoạch sản xuất (`prod-plan`) | Phiếu xuất theo ca tự lập, mỗi kho một phiếu | |
| 8 | Nhận hàng | NV kho | `uat.ops-wh` | Việc kho hôm nay › Nhận hàng (`scm-today`) | Hàng khô vào tồn; hàng tươi chờ sơ chế; quá hạn chặn; giao thiếu từng món | |
| 9 | Sơ chế | NV bếp | `uat.ops-kit` | Sơ chế (`scm-prep`) | Cân sau sơ chế | |
| 10 | Nhập kho | NV kho | `uat.ops-wh` | Việc kho hôm nay › Nhập kho | Vào tồn mã đã sơ chế; phiếu ca tự thêm; tem đúng số kiện | |
| 11 | Xuất cho bếp | NV kho / Quản lý kho | `uat.ops-wh` · `uat.ops-scm-head` | Việc kho hôm nay › Xuất cho bếp (`scm-today?tab=out`) | Theo tổng cả ca; Cần · Đã xuất · Còn thiếu + đang ở đâu; ghi sổ cả ca | |
| 12 | Bếp nhận | NV bếp / Bếp trưởng | `uat.ops-kit` · `uat.ops-kit-head` | Bếp hôm nay (`prod-kitchen-today`) | Một lần cả ca, sửa dòng lệch; kho xử lý lệch | |
| 13 | Nấu | NV bếp | `uat.ops-kit` | Bếp hôm nay › mẻ (`prod-batch`) | Mẻ Đang nấu → Hoàn thành, nhiệt độ lõi, lưu mẫu | |
| 14 | Đóng gói | NV bếp | `uat.ops-kit` | Lệnh đóng gói (`log-packing-order`) | Đủ suất theo điểm giao | |
| 15 | Giao hàng | Quản lý giao vận · Tài xế | `uat.ops-log` · `uat.ops-drv` | Xếp xe (`log-route`) · Chuyến của tôi (`log-my-trip`) | Xuất phát, bàn giao + ảnh biên bản | |
| 16 | Thu khay | Tài xế · NV kho | `uat.ops-drv` · `uat.ops-wh` | Thu hồi hộp / khay (`log-container-return`) | Số khay về khớp | |
| 17 | Chứng từ kế toán | Nhân viên kế toán | `uat.fin-acc` | Chứng từ kế toán (`acc-voucher`) | Phiếu nhập / xuất của ngày lên chứng từ, có người nhận / người xuất | |
| 18 | Chứng từ kho – người làm (XNK-1.7) | NV kho | `uat.ops-wh` | Chứng từ kho (`scm-docs`) – tab Nhập kho / Xuất kho, chi tiết, In phiếu | Cột Người làm; chi tiết + bản in có người nhận từ NCC, sửa số nhận, cân sau sơ chế, nhập kho, người xuất, bếp nhận (tên · vai trò · giờ); phiếu cũ "–" | |

## 4. Lỗi phát hiện

| # | Bước | Mô tả | Phạm vi (XNK-1 / MH-1 / khác) | Xử lý | Chạy lại |
|---|---|---|---|---|---|

## 5. Kiểm kèm

- `dotnet test` cả bộ: __ · full-flow `seed-demo`: __ · ng build: __
- responsive-audit 7 cỡ (`scm-today`, `scm-docs`, `scm-gr-detail`, `prod-kitchen-today`, …): __ lượt, __ lỗi
- SQL Server 2022 thật (Docker): __
