# MH-1 – Biên bản đóng vai trọn chuỗi Mua hàng (D-217) – 23/12/2026

- **Môi trường:** DB dev `(localdb)\MSSQLLocalDB` / AppDelicare, API :5125 + web :4200 từ nhánh `feat/MH-1-mua-hang` (đã gộp main bản phát hành 2026-12-23). Dữ liệu ghi nhãn `[DEMO] MH-1.10`.
- **Cách chạy:** `UAT_PASSWORD=… node tools/uat/mh-1-10-e2e.mjs --out docs/uat-e2e/2026-12-23/MH-1/sau-1.10` – mỗi bước bằng đúng tài khoản vai, không dùng admin.
- **Vai:** Kinh doanh `uat.sal-head` (lập phiếu, gửi NCC, tiếp nhận đề nghị) · CEO `uat.ceo` (duyệt) · COO `uat.coo` (thử duyệt – phải bị chặn) · Kho `uat.ops-wh` (đề nghị, nhận hàng).
- **Kết quả: 46 đạt / 0 lỗi.** Ảnh 1366 + 390: `sau-1.10/`.

| # | Kịch bản | Bước kiểm (đạt) |
|---|---|---|
| ① | Phiếu tuần → CEO duyệt → gửi NCC → kho nhận | ① Kinh doanh lập phiếu nguồn Theo tuần<br>① Người lập không tự duyệt được<br>① COO không duyệt được phiếu mua (chỉ CEO – MH-1.9) – Bạn không có quyền duyệt loại yêu cầu này<br>① CEO duyệt phiếu<br>① Duyệt xong có đơn mua cho NCC × ngày – PO-261223-0238<br>① Kinh doanh ghi đã gửi NCC<br>① Kho thấy 1 dòng còn phải nhận 20 – [20]<br>① Kho nhận đủ 20 → 1 phiếu nhận, đơn Đã nhận –  trạng thái đơn: Received |
| ② | Khách tăng suất → thiếu → GỘP vào đơn đã gửi → kho nhận 1 lần | ② Chuẩn bị: đơn gốc 30 duyệt<br>② Chuẩn bị: đơn gốc gửi NCC<br>② Phần thiếu thêm vào ngày đã gửi NCC: chưa chọn Gộp / Tách thì không lập được – Nhà cung cấp đã nhận đơn cho ngày giao này – chọn Gộp vào đơn đã gửi hay Tách đơn mới cho: PO-261223-0235 (CÔNG TY TNHH THỰC PHẨM THÀNH HUÂN · giao 26/12)<br>② Chọn GỘP → lập phiếu<br>② CEO duyệt phần gộp<br>② Tab gửi NCC: "Báo bổ sung" thêm 8, tổng 38, không tạo đơn thứ hai – Báo bổ sung · thêm 8 kg, tổng 38 kg<br>② Kinh doanh báo bổ sung NCC<br>② Kho thấy 1 dòng gộp còn phải nhận 38 – [[38,null]]<br>② Kho nhận 1 lần 38 → 1 phiếu nhận, không sự cố thiếu |
| ③ | Như ② nhưng TÁCH → kho nhận 2 lần | ③ Chuẩn bị: đơn gốc 25 duyệt<br>③ Chuẩn bị: đơn gốc gửi NCC<br>③ Chọn TÁCH → lập phiếu<br>③ CEO duyệt phần tách<br>③ Phần tách là đơn mua riêng<br>③ Kinh doanh gửi NCC đơn tách<br>③ Kho thấy 2 dòng: đơn gốc 25 + đơn tách 6 – [[25,false],[6,true]]<br>③ Kho nhận 2 lần → mỗi đơn 1 phiếu |
| ④ | Kho lập đề nghị → kinh doanh đưa vào phiếu / từ chối | ④ Kho lập đề nghị 2 mặt hàng<br>④ Kinh doanh thấy 2 dòng đề nghị của kho – 2 dòng<br>④ Từ chối không lý do bị chặn<br>④ Từ chối 1 mặt hàng có lý do<br>④ Đưa mặt hàng còn lại vào phiếu mua<br>④ Kho thấy "Kinh doanh từ chối" + lý do – Kinh doanh từ chối · [DEMO] tuần này đủ hàng<br>④ Kho thấy mặt hàng kia "Chờ CEO duyệt" + số phiếu – Chờ CEO duyệt · PM-261223-0240 |
| ⑤ | Phiếu lập tay | ⑤ Lập tay không có lý do bị chặn – Nhập lý do lập phiếu tay (CEO sẽ đọc khi duyệt)<br>⑤ Lập tay có lý do → Chờ CEO duyệt<br>⑤ CEO thấy lý do lập tay trên phiếu<br>⑤ CEO duyệt |
| ⑥ | NCC trễ hẹn | ⑥ Có tab "NCC trễ hẹn" trên Mua hàng<br>⑥ Hẹn lại không có lý do bị chặn – Nhập lý do hẹn lại ngày giao (ít nhất 3 ký tự) |
| ⑦ | CEO từ chối một phần | ⑦ Phiếu 2 ngày giao (2 nhóm)<br>⑦ Từ chối không lý do bị chặn – Từ chối phải ghi lý do<br>⑦ CEO duyệt nhóm 1<br>⑦ CEO từ chối nhóm 2 có lý do<br>⑦ Nhóm duyệt có đơn mua, nhóm từ chối không có + ghi lý do – [["APPROVED","PO-261223-0245","Approved"],["REJECTED","PO-261223-0246","Cancelled"]]<br>⑦ Đơn mua nhóm duyệt còn hiệu lực, đơn nhóm từ chối đã hủy – Approved / Cancelled<br>⑦ Phiếu ở trạng thái duyệt một phần – PARTIAL · Duyệt một phần |
| · | Chung | Không lỗi JS / máy chủ |

## Ghi chú
- ② "khách tăng suất" mô phỏng bằng phiếu Theo ngày cho phần thiếu thêm sau khi đơn gốc đã gửi NCC (cùng NCC × ngày giao) – phần tính thiếu từ số suất kiểm ở MH-1.2 (tab Nguyên liệu – test trong `Mh11CalcFixTests` + UAT MH-1.2).
- ⑥ "thiếu hiện lại khi NCC trễ hẹn": trên trình duyệt kiểm tab **NCC trễ hẹn** + **Hẹn lại** bắt buộc lý do; việc đơn quá hẹn không còn tính là hàng đang về (số thiếu hiện lại) kiểm bằng test `Mh11CalcFixTests` (không chờ được ngày qua trên DB dev).
- Lượt chạy đầu lỗi ở script (chọn kho nhận theo kho lần trước của NCC; trùng ô có đơn dở của lượt trước) – đã sửa script theo đúng cách form nhận hàng chọn kho và chỉ dùng ô kho chưa có hàng chờ nhận. Không phát hiện lỗi chương trình.

## Kiểm kèm
- `dotnet test` cả bộ 1381/1381 (sau gộp main) · full-flow `seed-demo` 260/260 (M11A, 20/04/2027) · ng build OK.
- responsive-audit 7 cỡ (390 · 768 · 820 · 1024 · 1180 · 1366 · 1440): `scm-purchase` (uat.sal-head 42, uat.ceo 42) · `scm-today` (uat.ops-wh 14) · `crm-order-week` (14) · `crm-order` (14) · `wf-inbox` (uat.ceo 7) – **133 lượt, 0 lỗi**.
