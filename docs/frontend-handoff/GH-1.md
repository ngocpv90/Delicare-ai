# GH-1 – Giao hàng theo ca (D-194 gói 3) – ánh xạ màn → API

Mockup: `docs/frontend-handoff/assets/giao-hang-theo-ca/index.html`. Engine: `app-delicare-client/src/assets/delicare/js/modules/log-today.js` (nạp sau `log-track.js`).

| Màn (screen-id) | Chức năng | API (khung cũ) |
|---|---|---|
| Giao hàng hôm nay (`log-route`) | Bảng ngày × ca: chuyến, điểm, đủ thực đơn của ca, danh sách ca | `GET DeliveryRoute/GetDispatchBoard?date=` (thêm `listShift`, `shiftId/shiftName` ở chuyến + điểm, `vehicleId/driverId`) |
| | Đang giao / Đã xong / trễ theo ca | `GET DeliveryRoute/GetTrackBoard?date=` (`shiftId/shiftName`, `windowEnd` theo ca, `dispatchTemperature` = lần đo cuối) |
| | + Lập chuyến (bắt buộc Ca) | `GET DeliveryRoute/GetReadyOrders?DeliveryDate=&ShiftId=` · `POST DeliveryRoute/Create` (JSON: `shiftId`, `listOrderId`, `listDeliveryOrderId`) – nhiều ca → 400 `RouteMultiShift` |
| | Chuyển xe… / giao lại | `POST DeliveryRoute/MovePoint` (form) – khác ca → 400 |
| | Xe / tài xế… | `POST DeliveryRoute/Reassign` (form `Id, VehicleId, DriverId`) |
| | Xếp lên xe / xếp có điều kiện | `POST DeliveryRoute/Load` (JSON `id`, `overrideReason`) |
| | Xuất bến… | `POST DeliveryRoute/Dispatch` (form `Id, TemperatureC, CorrectiveAction`) |
| Chuyến của tôi (`log-my-trip`) | Chuyến của tài xế theo ca | `GET DeliveryRoute/GetMyTrack?date=` · `DeliveryStop/Arrive` · `DeliveryStop/Deliver` (hộp Bàn giao của `log-track.js`) · `DeliveryStop/Fail` |
| Sổ giao hàng (`log-execution`) | Chuyến theo tuần (7 × GetTrackBoard), Sổ giao nhận, Bản đồ | `GetTrackBoard`, `GetPodBook` |
| Chia suất & đóng gói (`log-packing-order`) | Nhóm điểm theo chuyến của ca + giờ xuất bến | `GET PackingOrder/GetBoard?date=&shiftId=` (dòng thêm `routeNo`, `routePlannedStart`) |
| (quản trị, một lần) | Chuyển dữ liệu cũ sang theo ca | `POST DeliveryRoute/ConvertToShifts` (form `DeliveryDate`, `DryRun` mặc định true) – quyền `log-route` Sửa |

Link cũ: `#/log-execution?mode=driver` → `log-my-trip`; `?tab=board` → `log-route?tab=run`.
