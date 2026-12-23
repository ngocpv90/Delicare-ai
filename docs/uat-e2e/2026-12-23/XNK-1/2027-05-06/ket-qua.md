| KB | # | Vai | Việc | Kỳ vọng | Thực tế | Kết quả | Làn |
|---|---|---|---|---|---|---|---|
| 0 | 1 | `uat.ops-wh` | Đăng nhập uat.ops-wh | Vào được, có token | OK · [UAT] Vũ Thị Giang | ĐẠT |  |
| 0 | 2 | `uat.ops-scm-head` | Đăng nhập uat.ops-scm-head | Vào được, có token | OK · [UAT] Đặng Văn Hải | ĐẠT |  |
| 0 | 3 | `uat.ops-kit` | Đăng nhập uat.ops-kit | Vào được, có token | OK · [UAT] Bùi Thị Hoa | ĐẠT |  |
| 0 | 4 | `uat.ops-kit-head` | Đăng nhập uat.ops-kit-head | Vào được, có token | OK · [UAT] Văn Thị Mai | ĐẠT |  |
| 0 | 5 | `uat.sal-sales` | Đăng nhập uat.sal-sales | Vào được, có token | OK · [UAT] Lý Thị Ngọc | ĐẠT |  |
| 0 | 6 | `uat.sal-head` | Đăng nhập uat.sal-head | Vào được, có token | OK · [UAT] Mai Thị Quỳnh | ĐẠT |  |
| 0 | 7 | `uat.ceo` | Đăng nhập uat.ceo | Vào được, có token | OK · [UAT] Nguyễn Văn An | ĐẠT |  |
| 0 | 8 | `uat.qa` | Đăng nhập uat.qa | Vào được, có token | OK · [UAT] Lương Văn Việt | ĐẠT |  |
| 0 | 9 | `uat.ops-wh` | NV kho mở Xuất cho bếp của ngày thử | Đọc được (Xem scm-issue) | {"data":{"date":"2027-05-06T00:00:00","shiftCode":"TRUA","hasKitchenStore":true,"kitchenStoreEnabled":false,"tolerancePercent":2,"canPost":true,"canSupply":true | ĐẠT |  |
| 0 | 10 | `uat.ops-scm-head` | Quản lý kho mở Xuất cho bếp | Đọc được | {"data":{"date":"2027-05-06T00:00:00","shiftCode":"TRUA","hasKitchenStore":true,"kitchenStoreEnabled":false,"tolerancePercent":2,"canPost":true,"canSupply":true | ĐẠT |  |
| 0 | 11 | `uat.ops-kit` | NV bếp mở khối Nhận hàng cả ca | Đọc được (Xem prod-kitchen-today) | Lấy thông tin dữ liệu thành công | ĐẠT |  |
| 0 | 12 | `uat.ops-kit-head` | Bếp trưởng mở khối Nhận hàng cả ca | Đọc được (Xem prod-kitchen-today) | Lấy thông tin dữ liệu thành công | ĐẠT |  |
| 0 | 13 | `uat.ops-wh` | NV kho mở khối Bếp nhận lệch | Đọc được | Lấy thông tin dữ liệu thành công | ĐẠT |  |
| 0 | 14 | `uat.ops-kit` | NV bếp KHÔNG được xử lý lệch (việc của kho) | Bị chặn quyền (403) / lỗi nghiệp vụ | {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"traceId":"fd630dcc5c8f42d1a488061571afb657"} | ĐẠT |  |
| 0 | 15 | `uat.ops-wh` | Danh sách người làm MaterialIssue (XNK-1.7) | Đọc được (Xem chứng từ) | Lấy thông tin dữ liệu thành công · 186 phiếu | ĐẠT | D |
| 0 | 16 | `uat.ops-wh` | Danh sách người làm GoodsReceipt (XNK-1.7) | Đọc được (Xem chứng từ) | Lấy thông tin dữ liệu thành công · 175 phiếu | ĐẠT | D |
| 0 | 17 | `uat.ops-kit` | Danh sách người làm MaterialIssue (XNK-1.7) | Theo quyền Xem scm-issue của NV bếp | Lấy thông tin dữ liệu thành công | ĐẠT | D |
| 0 | 18 | `uat.ops-wh` | Ngày thử 2027-05-06 có kế hoạch đã phát hành | Có mẻ + dòng nguyên liệu | 2 mẻ · 3 dòng · ca Trưa | ĐẠT |  |
| 1 | 1 | `uat.ops-wh` | Trước khi hàng về: [DEMO] Gạo DEMOXE06GAO cần 120, phiếu Nháp 70, còn thiếu 50 | Còn thiếu > 0 (ra lệnh lúc chưa đủ hàng) | [["[DEMO] Kho hàng hóa DEMOXE06K",70,50,"Chờ NCC giao, hẹn 06/05"]] | ĐẠT |  |
| 1 | 2 | `uat.sal-head` | Trưởng KD lập phiếu mua [DEMO] Gạo DEMOXE06GAO 30 | Phiếu Chờ CEO duyệt | Đã lập phiếu mua PM-261223-0328 (1 dòng) – đã gửi người có quyền duyệt (XN-261223-458) | ĐẠT |  |
| 1 | 3 | `uat.ceo` | CEO duyệt phiếu mua | Có đơn mua | Đã duyệt phiếu mua PM-261223-0328 | ĐẠT |  |
| 1 | 4 | `uat.sal-head` | Gửi NCC | Đơn Đã gửi NCC | Đã ghi gửi 1 đơn cho [DEMO] NCC toàn luồng DEMOXE06 qua Zalo | ĐẠT |  |
| 1 | 5 | `uat.ops-wh` | Form nhận ghi rõ loại hàng trên dòng | "Không cần sơ chế" | DRY · Không cần sơ chế | ĐẠT | C |
| 1 | 6 | `uat.ops-wh` | NV kho nhận [DEMO] Gạo DEMOXE06GAO 30 | Lưu phiếu nhận = vào tồn (Đã ghi sổ) | Đã lập 1 phiếu nhập: 1 đã ghi sổ · PN-261223-0115 · Đã ghi sổ | ĐẠT |  |
| 1 | 7 | `uat.ops-wh` | Chi tiết phiếu nhận ghi người nhận từ NCC (XNK-1.7) | [UAT] Vũ Thị Giang · Nhân viên kho · giờ | [UAT] Vũ Thị Giang (Nhân viên kho) 17:25 | ĐẠT | D |
| 1 | 8 | `uat.ops-wh` | Hàng khô: bước Nhập kho = chính lúc lưu phiếu nhận | [UAT] Vũ Thị Giang | [UAT] Vũ Thị Giang (Nhân viên kho) 17:25 | ĐẠT | D |
| 1 | 9 | `uat.ops-wh` | Lưu phiếu nhận → phiếu ca tự thêm ngay (không cần mở màn Xuất cho bếp) | Có số phiếu ca được thêm | tự thêm vào: PX-261223-0101 · mở màn chạy bù thêm 0 dòng | ĐẠT | A |
| 1 | 10 | `uat.ops-wh` | Phiếu ca tự thêm phần vừa về: Nháp 70 → 100 | +30, còn thiếu 20 | Nháp 100 · thiếu 20 | ĐẠT | A |
| 1 | 11 | `uat.ops-wh` | Dòng vết "Phiếu tự thêm … vừa nhập kho (số phiếu nhận)" trên màn + trên dòng phiếu | PN-261223-0115 | [DEMO] Gạo DEMOXE06GAO 30 [DEMO] kg XE06 – Phiếu tự thêm vừa nhập kho (PN-261223-0115) / Phiếu tự thêm vừa nhập kho (PN-261223-0115) | ĐẠT | A |
| 2 | 1 | `uat.ops-wh` | Trước khi hàng về: [DEMO] Rau cải DEMOXE06RC (sơ chế) cần 30, Nháp 27, thiếu 3 | Còn thiếu > 0 | [[27,3]] | ĐẠT |  |
| 2 | 2 | `uat.sal-head` | Trưởng KD lập phiếu mua mã thô của [DEMO] Rau cải DEMOXE06RC (sơ chế) 9 | Phiếu Chờ CEO duyệt | Đã lập phiếu mua PM-261223-0329 (1 dòng) – đã gửi người có quyền duyệt (XN-261223-459) | ĐẠT |  |
| 2 | 3 | `uat.ceo` | CEO duyệt phiếu mua | Có đơn mua | Đã duyệt phiếu mua PM-261223-0329 | ĐẠT |  |
| 2 | 4 | `uat.sal-head` | Gửi NCC | Đơn Đã gửi NCC | Đã ghi gửi 1 đơn cho [DEMO] NCC toàn luồng DEMOXE06 qua Zalo | ĐẠT |  |
| 2 | 5 | `uat.ops-wh` | Form nhận ghi rõ loại hàng trên dòng | "Cần sơ chế" | PREP · Cần sơ chế | ĐẠT | C |
| 2 | 6 | `uat.ops-wh` | NV kho nhận mã thô 9 | Phiếu nhận ghi sổ, tự giao tổ sơ chế – chưa vào tồn dùng được | Đã lập 1 phiếu nhập: 1 đã ghi sổ, 1 dòng đã giao Tổ sơ chế · PN-261223-0116 | ĐẠT |  |
| 2 | 7 | `uat.ops-wh` | Chưa sơ chế → phiếu ca KHÔNG thêm mã đã sơ chế | Nháp giữ 27 | Nháp 27 (thêm 0 dòng) | ĐẠT | A |
| 2 | 8 | `uat.ops-wh` | Lưu phiếu nhận tự giao tổ sơ chế (Prep FULL) | Có phiếu sơ chế | SC-261223-0040 | ĐẠT |  |
| 2 | 9 | `uat.ops-kit` | NV bếp cân sau sơ chế SC-261223-0040: 9 → 7.65 | Ghi số cân | Đã ghi 7,65 [DEMO] kg XE06 [DEMO] Rau cải DEMOXE06RC sau sơ chế – hao hụt 15 % (trung bình 30 ngày 10 %) | ĐẠT |  |
| 2 | 10 | `uat.ops-kit` | Người cân KHÔNG tự bấm Nhập kho (tách nhiệm) | Bị chặn | Nhập kho phiếu sơ chế SC-261223-0040 do Kho làm ở màn Kho hôm nay | ĐẠT |  |
| 2 | 11 | `uat.ops-wh` | NV kho bấm Nhập kho sau sơ chế | Lô mã đã sơ chế vào tồn | Đã nhập kho 1 phiếu; 0 phiếu chưa nhập | ĐẠT |  |
| 2 | 12 | `uat.ops-wh` | Chi tiết phiếu nhận: người cân sau sơ chế + người nhập kho sau sơ chế (XNK-1.7) | [UAT] Bùi Thị Hoa / [UAT] Vũ Thị Giang | [UAT] Bùi Thị Hoa (Nhân viên bếp) 17:25 / [UAT] Vũ Thị Giang (Nhân viên kho) 17:25 | ĐẠT | D |
| 2 | 13 | `uat.ops-wh` | Sau nhập kho: phiếu ca tự thêm mã đã sơ chế, Nháp 27 → 30 | +3, hết thiếu | Thành công · Nháp 30 · thiếu 0 | ĐẠT | A |
| 2 | 14 | `admin (chuẩn bị danh mục [DEMO] XD)` | Dựng danh mục [DEMO] XD: nhóm thịt có gà (Cần sơ chế) + heo (quên tích Cần sơ chế) | Tạo được | Đã tạo nhóm nguyên liệu – mã NN-00320 · gà có · heo có | ĐẠT |  |
| 2 | 15 | `uat.ops-wh` | Danh sách hàng khai sai danh mục có thịt heo | Vấn đề "quên tích Cần sơ chế" theo nhóm | [DEMO] XD THITHEO XD270506S0P: Danh mục khai thiếu: nhóm [DEMO] XD nhóm thịt XD270506S0P là hàng cần sơ chế nhưng mặt hàng chưa đánh dấu Cần sơ chế | ĐẠT | C |
| 2 | 16 | `uat.sal-head` | Trưởng KD lập phiếu mua [DEMO] XD THITHEO XD270506S0P 5 | Phiếu Chờ CEO duyệt | Đã lập phiếu mua PM-261223-0330 (1 dòng) – đã gửi người có quyền duyệt (XN-261223-460) | ĐẠT |  |
| 2 | 17 | `uat.ceo` | CEO duyệt phiếu mua | Có đơn mua | Đã duyệt phiếu mua PM-261223-0330 | ĐẠT |  |
| 2 | 18 | `uat.sal-head` | Gửi NCC | Đơn Đã gửi NCC | Đã ghi gửi 1 đơn cho [DEMO] NCC toàn luồng DEMOXE06 qua Zalo | ĐẠT |  |
| 2 | 19 | `uat.ops-wh` | Form nhận: dòng thịt heo báo khai sai + mặc định "Cần sơ chế" | Cảnh báo trên dòng, loại Cần sơ chế | Cần sơ chế · Danh mục khai thiếu: nhóm [DEMO] XD nhóm thịt XD270506S0P là hàng cần sơ chế nhưng mặt hàng chưa đánh dấu Cần sơ chế | ĐẠT | C |
| 3 | 1 | `uat.ops-wh` | Mở lại màn Xuất cho bếp 2 lần (chạy bù 2 lượt) | Không thêm dòng, số Nháp không đổi | lượt 1 thêm 0, lượt 2 thêm 0 · Nháp 100/30 → 100/30 | ĐẠT | A |
| 3 | 2 | `uat.ops-kit` | NV bếp không chạy bù phiếu kho (không có quyền Sửa Xuất kho) | Bị chặn quyền | {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"traceId":"27606739bcc04415825b5b67690137b7"} | ĐẠT | A |
| 4 | 1 | `admin (chuẩn bị danh mục [DEMO] XD)` | Dựng kho thứ 2 [DEMO] XD | Có kho | Đã tạo kho – mã KO-00345 | ĐẠT |  |
| 4 | 2 | `uat.sal-head` | Trưởng KD lập phiếu mua [DEMO] Gạo DEMOXE06GAO 10 (về kho 2) | Phiếu Chờ CEO duyệt | Đã lập phiếu mua PM-261223-0331 (1 dòng) – đã gửi người có quyền duyệt (XN-261223-461) | ĐẠT |  |
| 4 | 3 | `uat.ceo` | CEO duyệt phiếu mua | Có đơn mua | Đã duyệt phiếu mua PM-261223-0331 | ĐẠT |  |
| 4 | 4 | `uat.sal-head` | Gửi NCC | Đơn Đã gửi NCC | Đã ghi gửi 1 đơn cho [DEMO] NCC toàn luồng DEMOXE06 qua Zalo | ĐẠT |  |
| 4 | 5 | `uat.ops-wh` | NV kho nhận 10 vào kho 2 | Đã ghi sổ | Đã lập 1 phiếu nhập: 1 đã ghi sổ · PN-261223-0117 | ĐẠT |  |
| 4 | 6 | `uat.ops-wh` | Hàng về kho 2 → lên phiếu ca Nháp riêng của kho 2 (tự thêm khi lưu phiếu nhận) | Có phiếu Nháp ở kho 2 | tự thêm vào PX-261223-0112 · phiếu Nháp gạo: PX-261223-0101 (kho 1), PX-261223-0112 (kho 2) | ĐẠT | A |
| 4 | 7 | `uat.ops-wh` | Màn Xuất cho bếp có 2 khối kho, mỗi khối một nút Ghi sổ | 2 khối | [DEMO] Kho hàng hóa DEMOXE06K: 2 phiếu / [DEMO] XD Kho 2 XD270506S0P: 1 phiếu | ĐẠT | A |
| 4 | 8 | `uat.ops-wh` | Thiếu một món ([DEMO] Gạo DEMOXE06GAO còn thiếu 10) không mất cả phiếu | Chỉ món thiếu báo "Còn thiếu" + nguồn; món khác vẫn trên phiếu Nháp | [DEMO] Gạo DEMOXE06GAO: thiếu 10 · Chờ NCC giao, hẹn 06/05 · món khác trên phiếu: [DEMO] Rau cải DEMOXE06RC (sơ chế), [DEMO] Thịt bò DEMOXE06BO | ĐẠT | A |
| 5 | 1 | `uat.ops-kit` | NV bếp không bấm được Lấy số mới / Giữ số cũ (việc của kho) | Bị chặn quyền | {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"traceId":"d358e71ff3d445bba6c2498d6d928241"} | ĐẠT | A |
| 5 | 2 | `uat.ops-wh` | Ca chưa giảm suất: Lấy số mới báo không có gì để giảm, không đổi phiếu | 400 "Ca này không có phiếu xuất Nháp nhiều hơn…" | Ca này không có phiếu xuất Nháp nhiều hơn số bếp cần sau khi giảm suất | ĐẠT | A |
| 5 | 3 | `uat.ops-wh` | Màn Xuất cho bếp chưa có dải giảm suất | listDecrease rỗng | [] | ĐẠT | A |
| 5 | 4 | `uat.sal-sales` | KD gửi yêu cầu sửa sau chốt đơn DH-261223-0026 | Chờ Trưởng KD duyệt | Chưa tới giờ chốt đơn (20:00 05/05/2027) – sửa số suất trực tiếp, không cần duyệt – luồng sửa sau chốt chỉ mở 20:00–23:59 ngày trước ngày ăn; ngày thử 2027-05-06 chưa tới giờ chốt. Tăng / giảm suất + Lấy số mới / Giữ số  | BỎ QUA |  |
| 6 | 1 | `uat.ops-kit` | Chưa bấm nhận vẫn mở được Bếp hôm nay (vẫn nấu được, có nhắc) | Màn đọc được | Lấy thông tin dữ liệu thành công | ĐẠT |  |
| 6 | 2 | `uat.ops-wh` | NV kho quét tem hàng tươi / sơ chế trên 3 phiếu Nháp | Xác nhận lô | LO-261223-SC-29: Lưu thông tin thành công / LO-261223-SC-32: Lưu thông tin thành công / LO-261223-NC00388-02: Lưu thông tin thành công | ĐẠT |  |
| 6 | 3 | `uat.ops-kit` | NV bếp không ghi sổ xuất kho được | Bị chặn quyền | {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"traceId":"fea93b0752f2447c9f20878c63941f5d"} | ĐẠT |  |
| 6 | 4 | `uat.ops-wh` | NV kho ghi sổ xuất ca theo kho [DEMO] Kho hàng hóa DEMOXE06K | Phiếu Đã xuất | Đã ghi sổ 2 phiếu xuất của ca | ĐẠT | A |
| 6 | 5 | `uat.ops-wh` | NV kho ghi sổ xuất ca theo kho [DEMO] XD Kho 2 XD270506S0P | Phiếu Đã xuất | Đã ghi sổ 1 phiếu xuất của ca | ĐẠT | A |
| 6 | 6 | `uat.ops-wh` | NV kho không bấm Nhận hàng thay bếp | Bị chặn quyền | {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"traceId":"71c4d8718d574595859df6dac10bf423"} | ĐẠT | B |
| 6 | 7 | `uat.ops-kit` | NV bếp một nút "Nhận hàng cả ca" Trưa (3 phiếu, số điền sẵn, sửa 2 dòng −10 %: [DEMO] Rau cải DEMOXE06RC (sơ chế), [DEMO] Thịt bò DEMOXE06BO) | Một lần bấm; dòng lệch > 2 % báo kho | Đã nhận 3 phiếu xuất cho ca – 2 dòng lệch quá 2%, đã báo kho xử lý · 2 dòng lệch | ĐẠT | B |
| 6 | 8 | `uat.ops-kit-head` | Bếp trưởng bấm sau → báo "Ca này đã được … nhận lúc …" | Không nhận trùng, nêu tên + giờ | Ca này đã được [UAT] Bùi Thị Hoa (uat.ops-kit) nhận lúc 17:25 23/12 | ĐẠT | B |
| 6 | 9 | `uat.ops-wh` | Chi tiết phiếu xuất PX-261223-0100: người bếp nhận + giờ + số bếp nhận từng dòng (XNK-1.7) | [UAT] Bùi Thị Hoa · Nhân viên bếp | [UAT] Bùi Thị Hoa (Nhân viên bếp) 17:25 · [DEMO] Rau cải DEMOXE06RC (sơ chế): 27→24.3, [DEMO] Rau cải DEMOXE06RC (sơ chế): 3→3, [DEMO] Thịt bò DEMOXE06BO: 200→180 | ĐẠT | D |
| 6 | 10 | `uat.ops-wh` | Khối Bếp nhận lệch có đúng các dòng −10 % phải xử lý | 2 dòng mustResolve | [DEMO] Rau cải DEMOXE06RC (sơ chế) -10% true, [DEMO] Thịt bò DEMOXE06BO -10% true | ĐẠT | B |
| 6 | 11 | `uat.ops-wh` | NV kho xử lý "Kho xuất sai" [DEMO] Rau cải DEMOXE06RC (sơ chế) (sửa số xuất theo số bếp nhận, tồn đổi theo) | Đã sửa số xuất | Đã sửa số xuất [DEMO] Rau cải DEMOXE06RC (sơ chế): 27 → 24,3 [DEMO] kg XE06 (kho xuất sai) – tồn kho và giá vốn đã tính lại | ĐẠT | B |
| 6 | 12 | `uat.ops-scm-head` | Xử lý lại dòng đã xử lý | Bị chặn "đã được xử lý" | Dòng lệch này đã được xử lý | ĐẠT | B |
| 6 | 13 | `uat.ops-scm-head` | Hao hụt không lý do bị chặn | Báo nhập lý do | Nhập lý do xử lý lệch | ĐẠT | B |
| 6 | 14 | `uat.ops-scm-head` | Quản lý kho xử lý "Hao hụt" [DEMO] Thịt bò DEMOXE06BO có lý do | Đã ghi hao hụt | Đã ghi hao hụt [DEMO] Thịt bò DEMOXE06BO 20 [DEMO] kg XE06 | ĐẠT | B |
| 6 | 15 | `uat.ops-wh` | Sau xử lý: khối lệch hết dòng mở; lịch sử ghi cách xử lý + người xử lý | 0 dòng mở | 0 mở · [DEMO] Rau cải DEMOXE06RC (sơ chế): Kho xuất sai – [UAT] Vũ Thị Giang (uat.ops-wh) (Nhân viên kho) 17:25; [DEMO] Thịt bò DEMOXE06BO: Hao hụt – [UAT] Đặng Văn Hải (uat.ops-scm-head) (Quản lý kho) 17:25 | ĐẠT | B |
| 6 | 16 | `uat.ops-kit` | Bếp hôm nay sau khi nhận vẫn đọc được | Màn đọc được | Lấy thông tin dữ liệu thành công | ĐẠT |  |
| 7 | 1 | `uat.sal-head` | Trưởng KD lập phiếu mua [DEMO] Gạo DEMOXE06GAO 15 (bù phần thiếu 10 + 5 dự phòng xuất thêm) | Phiếu Chờ CEO duyệt | Đã lập phiếu mua PM-261223-0332 (1 dòng) – đã gửi người có quyền duyệt (XN-261223-462) | ĐẠT |  |
| 7 | 2 | `uat.ceo` | CEO duyệt phiếu mua | Có đơn mua | Đã duyệt phiếu mua PM-261223-0332 | ĐẠT |  |
| 7 | 3 | `uat.sal-head` | Gửi NCC | Đơn Đã gửi NCC | Đã ghi gửi 1 đơn cho [DEMO] NCC toàn luồng DEMOXE06 qua Zalo | ĐẠT |  |
| 7 | 4 | `uat.ops-wh` | NV kho nhận 15: 10 tự vào phiếu ca, 5 còn trống | Đã ghi sổ | Đã lập 1 phiếu nhập: 1 đã ghi sổ · tự thêm vào PX-261223-0113 | ĐẠT |  |
| 7 | 5 | `uat.ops-kit` | NV bếp xin xuất thêm 2 lần cho mẻ ME-270506-TRUA-01 | Phiếu Bổ sung Nháp chờ kho | Đã gửi yêu cầu xin xuất thêm cho [DEMO] XD Kho 2 XD270506S0P, [DEMO] Kho hàng hóa DEMOXE06K – kho sẽ lập phiếu xuất hoặc trả lời / Đã gửi yêu cầu xin xuất thêm cho [DEMO] XD Kho 2 XD270506S0P – kho sẽ lập phiếu xuất hoặc | ĐẠT |  |
| 7 | 6 | `uat.ops-wh` | Kho thấy khối "Bếp xin xuất thêm" | ≥ 2 yêu cầu của mẻ | PX-261223-0116 ([DEMO] XD XNK-1 xin lần 2), PX-261223-0115 ([DEMO] XD XNK-1 thiếu khi nấu), PX-261223-0114 ([DEMO] XD XNK-1 thiếu khi nấu) | ĐẠT |  |
| 7 | 7 | `uat.ops-wh` | Yêu cầu nhiều món → tách phiếu theo kho | ≥ 1 phiếu, mỗi kho một phiếu | PX-261223-0115, PX-261223-0114 | ĐẠT | A |
| 7 | 8 | `uat.ops-wh` | Phiếu PX-261223-0115 giữ loại / số mẻ / lý do / người xin | EXTRA · ME-270506-TRUA-01 · "thiếu khi nấu" · [UAT] Bùi Thị Hoa | EXTRA · Mẻ ME-270506-TRUA-01 – lệnh SX LS-261223-0045 – Bếp xin xuất thêm – Lý do: [DEMO] XD XNK-1 thiếu khi nấu · [UAT] Bùi Thị Hoa (Nhân viên bếp) 17:25 | ĐẠT | A |
| 7 | 9 | `uat.ops-wh` | Lập phiếu xuất thêm PX-261223-0115 (hàng sơ chế: chọn lô) khi chưa quét tem | Bị chặn – phải quét tem | Lưu thông tin thành công | ĐẠT |  |
| 7 | 10 | `uat.ops-wh` | Quét tem + ghi sổ PX-261223-0115 | Đã xuất | LO-261223-SC-29: Lưu thông tin thành công · Lưu thông tin thành công | ĐẠT |  |
| 7 | 11 | `uat.ops-wh` | Phiếu PX-261223-0114 giữ loại / số mẻ / lý do / người xin | EXTRA · ME-270506-TRUA-01 · "thiếu khi nấu" · [UAT] Bùi Thị Hoa | EXTRA · Mẻ ME-270506-TRUA-01 – lệnh SX LS-261223-0045 – Bếp xin xuất thêm – Lý do: [DEMO] XD XNK-1 thiếu khi nấu – Vượt định mức: [DEMO] Gạo DEMOXE06GAO (ngoài công thức của mẻ) · [UAT] Bùi Thị Hoa (Nhân viên bếp) 17:25 | ĐẠT | A |
| 7 | 12 | `uat.ops-wh` | Lập phiếu xuất thêm PX-261223-0114 (hàng khô: gợi ý lô → ghi sổ) | Đã xuất | Lưu thông tin thành công · Issued | ĐẠT |  |
| 7 | 13 | `uat.ops-wh` | "Không xuất" mà không lý do → bị chặn | Bắt buộc lý do | Hủy phiếu xuất phải ghi lý do | ĐẠT |  |
| 7 | 14 | `uat.ops-wh` | "Không xuất" PX-261223-0116 có lý do | Phiếu Hủy, bếp xem được lý do | Lưu thông tin thành công · bếp xem: Hủy · Mẻ ME-270506-TRUA-01 – lệnh SX LS-261223-0045 – Bếp xin xuất thêm – Lý do: [DEMO] XD XNK-1 xin lần 2 – Vượt định mức: [DEMO] Gạo DEMOXE06GAO (ngoài công thức của mẻ) Hủy: [DEMO]  | ĐẠT |  |
| 8 | 1 | `uat.ops-wh` | Hủy phiếu bếp đã nhận PX-261223-0100 | Bị chặn – dùng Giao dư | Bếp đã nhận phiếu này – không hủy được, trả hàng qua Giao dư | ĐẠT | B |
| 8 | 2 | `uat.ops-wh` | Hủy phiếu đã xuất bếp chưa nhận PX-261223-0114 | Về tồn (bút toán đảo) | Đã hủy phiếu xuất – hàng về tồn, giữ chỗ lại cho ca | ĐẠT | B |
| 8 | 3 | `uat.ops-wh` | Chi tiết phiếu hủy ghi người hủy + bút toán đảo (XNK-1.7) | [UAT] Vũ Thị Giang | [UAT] Vũ Thị Giang (Nhân viên kho) 17:25 · Hủy · bút toán 1 → 2 | ĐẠT | D |
| 9 | 1 | `admin (chuẩn bị danh mục [DEMO] XD)` | Dựng [DEMO] XD dầu ăn: kho theo kg, NCC bán theo thùng (1 thùng = 18 kg) | Có nguyên liệu + quy đổi + giá theo thùng | Lưu thông tin thành công · quy đổi có · Lưu thông tin thành công | ĐẠT |  |
| 9 | 2 | `uat.sal-head` | Trưởng KD lập phiếu mua [DEMO] Gạo DEMOXE06GAO 10 + dầu ăn 54 kg (= 3 thùng) | Phiếu Chờ CEO duyệt | Đã lập phiếu mua PM-261223-0333 (2 dòng) – đã gửi người có quyền duyệt (XN-261223-463) | ĐẠT |  |
| 9 | 3 | `uat.ceo` | CEO duyệt phiếu mua | Có đơn mua | Đã duyệt phiếu mua PM-261223-0333 | ĐẠT |  |
| 9 | 4 | `uat.sal-head` | Gửi NCC | Đơn Đã gửi NCC | Đã ghi gửi 1 đơn cho [DEMO] NCC toàn luồng DEMOXE06 qua Zalo | ĐẠT |  |
| 9 | 5 | `admin (chuẩn bị danh mục [DEMO] XD)` | Gỡ quy đổi thùng → kg sau khi đã đặt hàng (khai sai) | Đã gỡ | Xóa thông tin thành công | ĐẠT |  |
| 9 | 6 | `uat.ops-wh` | Form nhận: dầu ăn mua theo thùng, kho theo kg chưa khai quy đổi → bắt nhập số theo đơn vị kho | needsStockQuantity, đơn vị kho kg | [DEMO] XD thùng XD270506S0P → kho [DEMO] kg XE06 · hệ số chưa khai · bắt nhập true | ĐẠT | C |
| 9 | 7 | `uat.ops-wh` | Nhận hàng quá hạn | Bị chặn cứng, trả NCC | [DEMO] Gạo DEMOXE06GAO: hạn dùng 22/12/2026 đã qua ngày nhận 06/05/2027 – không nhận, để số nhận 0 và trả lại NCC | ĐẠT | C |
| 9 | 8 | `uat.ops-wh` | Nhận dầu ăn 2 thùng không nhập số kg | Bị chặn – nhập số theo đơn vị kho | [DEMO] XD dầu ăn XD270506S0P: chưa khai quy đổi [DEMO] XD thùng XD270506S0P → [DEMO] kg XE06 – nhập số theo đơn vị kho ([DEMO] kg XE06) | ĐẠT | C |
| 9 | 9 | `uat.ops-wh` | Nhận [DEMO] Gạo DEMOXE06GAO 4/10 (hạn còn 20 ngày) → Đóng phần thiếu; dầu ăn 2/3 thùng = 36 kg → Chờ giao bù | Phiếu nhận; cảnh báo sắp hết hạn; chọn từng món | Đã lập 1 phiếu nhập: 1 đã ghi sổ · PN-270506-0001 · [DEMO] XD dầu ăn XD270506S0P: chưa nhập hạn dùng – hệ thống tự tính = ngày nhận + hạn bảo quản / [DEMO] Gạo DEMOXE06GAO: hạn dùng 26/05/2027 – chỉ còn 20 ngày | ĐẠT | C |
| 9 | 10 | `uat.ops-wh` | Hạn dùng còn < 30 ngày chỉ cảnh báo (không chặn) | Có cảnh báo sắp hết hạn | [DEMO] XD dầu ăn XD270506S0P: chưa nhập hạn dùng – hệ thống tự tính = ngày nhận + hạn bảo quản / [DEMO] Gạo DEMOXE06GAO: hạn dùng 26/05/2027 – chỉ còn 20 ngày | ĐẠT | C |
| 9 | 11 | `uat.ops-wh` | Sau nhận: gạo hết "còn phải nhận" (đã đóng phần thiếu), dầu ăn còn 1 thùng chờ giao bù | gạo không còn · dầu còn 1 | gạo: đã đóng · dầu: 1 [DEMO] XD thùng XD270506S0P | ĐẠT | C |
| 9 | 12 | `uat.sal-head` | Đơn mua còn mở (dầu ăn chờ giao bù), dòng gạo ghi đóng phần thiếu | Nhận một phần | Nhận một phần PartiallyReceived · [DEMO] Gạo DEMOXE06GAO: [DONG_THIEU:6] Đóng phần thiếu 06/05 – NCC không giao bù / [DEMO] XD dầu ăn XD270506S0P:  | ĐẠT | C |
| 9 | 13 | `uat.ops-wh` | Tồn dầu ăn ghi theo đơn vị kho | 36 kg | LO-270506-NC00388-02 · tồn 36 [DEMO] kg XE06 | ĐẠT | C |
| 10 | 1 | `uat.ops-kit` | NV bếp không sửa được số nhận | Bị chặn quyền | {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Forbidden","status":403,"traceId":"b7beaa1426324526a2e677915588f768"} | ĐẠT | C |
| 10 | 2 | `uat.ops-scm-head` | Sửa số nhận không lý do | Bị chặn – lý do bắt buộc | Nhập lý do sửa số nhận (ít nhất 3 ký tự) | ĐẠT | C |
| 10 | 3 | `uat.ops-scm-head` | Quản lý kho sửa số nhận PN-270506-0001: 4 → 5 | Bút toán điều chỉnh, giữ số cũ → mới | Đã sửa số nhận [DEMO] Gạo DEMOXE06GAO: 4 → 5 [DEMO] kg XE06 · 4 → 5 (Δ 1) · Nhận một phần · [UAT] Đặng Văn Hải (uat.ops-scm-head) (Quản lý kho) 17:25 | ĐẠT | C |
| 10 | 4 | `uat.ops-wh` | Chi tiết phiếu nhận ghi người sửa số nhận + số cũ → mới (XNK-1.7) | [UAT] Đặng Văn Hải · Quản lý kho | [UAT] Đặng Văn Hải (Quản lý kho) 17:25 · 4 → 5 | ĐẠT | D |
| 10 | 5 | `uat.ops-wh` | Lịch sử sửa số nhận giữ lý do | Có dòng lịch sử + lý do | 4→5 [DEMO] XD XNK-1 cân lại thiếu 1 kg ([UAT] Đặng Văn Hải (uat.ops-scm-head) (Quản lý kho) 17:25) | ĐẠT | C |
| 10 | 6 | `uat.ops-scm-head` | Sửa số nhận: Hàng khô đã xuất cho bếp (phiếu ①) | Bị chặn, chỉ dẫn dùng kiểm kê / không sửa sau khi cân | Lô LO-261223-NC00388-04 đã xuất / chuyển – không sửa số nhận được nữa, dùng kiểm kê để điều chỉnh | ĐẠT | C |
| 10 | 7 | `uat.ops-scm-head` | Sửa số nhận: Hàng sơ chế đã cân sau sơ chế (phiếu ②) | Bị chặn, chỉ dẫn dùng kiểm kê / không sửa sau khi cân | Bếp đã ghi số cân sau sơ chế (phiếu SC-261223-0040) – không sửa số nhận được nữa, dùng kiểm kê | ĐẠT | C |
| in | 1 | `uat.qa` | QA hậu kiểm Đạt phiếu nhận (mới in được) | Đã kết luận | Đã hậu kiểm: Đạt | ĐẠT |  |
| in | 2 | `uat.qa` | QA hậu kiểm Đạt phiếu nhận (mới in được) | Đã kết luận | Đã hậu kiểm: Đạt | ĐẠT |  |
| in | 3 | `uat.qa` | QA hậu kiểm Đạt phiếu nhận (mới in được) | Đã kết luận | Đã hậu kiểm: Đạt | ĐẠT |  |
| in | 4 | `uat.ops-wh` | In phiếu nhận ⑨ (đã sửa số): có dòng người làm | [UAT] Vũ Thị Giang · [UAT] Đặng Văn Hải | HTTP 200 application/vnd.openxmlformats-officedocument.spreadsheetml.sheet · đủ tên | ĐẠT | D |
| in | 5 | `uat.ops-wh` | In phiếu nhận ② (sơ chế): có dòng người làm | [UAT] Vũ Thị Giang · [UAT] Bùi Thị Hoa | HTTP 200 application/vnd.openxmlformats-officedocument.spreadsheetml.sheet · đủ tên | ĐẠT | D |
| in | 6 | `uat.ops-wh` | In phiếu xuất ⑥ (bếp nhận): có dòng người làm | [UAT] Vũ Thị Giang · [UAT] Bùi Thị Hoa | HTTP 200 application/vnd.openxmlformats-officedocument.spreadsheetml.sheet · đủ tên | ĐẠT | D |
| in | 7 | `uat.ops-wh` | Danh sách Chứng từ kho › Nhập kho có cột Người làm (phiếu ①) | [UAT] Vũ Thị Giang | [UAT] Vũ Thị Giang (Nhân viên kho) 17:25 | ĐẠT | D |
| in | 8 | `uat.ops-wh` | Danh sách Chứng từ kho › Xuất kho có người bếp nhận (phiếu ⑥) | [UAT] Bùi Thị Hoa | [UAT] Bùi Thị Hoa (Nhân viên bếp) 17:25 | ĐẠT | D |
| in | 9 | `uat.ops-wh` | Màn scm-today?tab=out 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 10 | `uat.ops-wh` | Màn scm-today?tab=out 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 11 | `uat.ops-wh` | Màn scm-docs?tab=issue 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 12 | `uat.ops-wh` | Màn scm-docs?tab=issue 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 13 | `uat.ops-wh` | Màn scm-docs?tab=gr 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 14 | `uat.ops-wh` | Màn scm-docs?tab=gr 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 15 | `uat.ops-scm-head` | Màn scm-today?tab=out 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 16 | `uat.ops-scm-head` | Màn scm-today?tab=out 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 17 | `uat.ops-scm-head` | Màn scm-docs?tab=issue 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 18 | `uat.ops-scm-head` | Màn scm-docs?tab=issue 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 19 | `uat.ops-kit` | Màn prod-kitchen-today 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 20 | `uat.ops-kit` | Màn prod-kitchen-today 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 21 | `uat.ops-kit-head` | Màn prod-kitchen-today 1366 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
| in | 22 | `uat.ops-kit-head` | Màn prod-kitchen-today 390 | Không lỗi JS / 500, không chữ kỹ thuật | sạch | ĐẠT |  |
