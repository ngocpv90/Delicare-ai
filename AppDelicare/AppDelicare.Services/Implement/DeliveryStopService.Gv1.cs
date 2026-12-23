using AppDelicare.Data.Repositories;
using AppDelicare.Services.Interface;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// GV-1 (D-213): thu khay riêng với giao suất (CollectTrays) và cập nhật lại số đã xác nhận (Correct). Không thêm bảng / cột:
    /// mỗi lần thu / sửa = một <c>DeliveryEvent</c> (TRAY_RETURN / TRAY_LEFT / CORRECTED, ảnh ở <c>PhotoUrl</c>), sổ bao bì chỉ ghi thêm (sửa = bút toán đảo).
    /// </summary>
    public partial class DeliveryStopService
    {
        /// <summary>Khóa WorkTask "lấy khay" của một điểm giao (GV-1.8 – Khay chờ thu giao tài xế).</summary>
        public static string TrayTaskKey(Guid locationId) => "TRAY:" + locationId.ToString("N");

        /// <summary>
        /// GV-1.2 (D-213 g, i, k, m): thu khay tại điểm – sau khi chuyến xuất bến, trước / cùng / sau khi giao suất, một phần, nhiều lần.
        /// Chuyến đang giao: tài xế của chuyến (hoặc điều phối). Chuyến đã kết thúc (khay ở Khay chờ thu): tài xế nào thu cũng được.
        /// Chặn duy nhất: thiếu ảnh biên bản, thu quá số khay đang ở điểm (D-213 n).
        /// </summary>
        public async Task<IResult<DeliveryRouteDetailModel>> CollectTrays(DeliveryStopTrayRequest request)
            => await ReplayAsync(request.ClientEventId) ?? await CollectTraysCore(request);

        /// <summary>
        /// GAP-GV-04 (D-213 p2): thao tác đã gửi trước đó (cùng mã máy tài xế – ExternalEventId CLIENT:…) → trả lại chuyến, không ghi lần nữa. Không có mã / chưa ghi → null.
        /// </summary>
        private async Task<IResult<DeliveryRouteDetailModel>?> ReplayAsync(string? clientEventId)
        {
            if (DeliveryCode.ClientRef(clientEventId) is not { } key)
            {
                return null;
            }
            var db = _unitOfWork.DbContext;
            var routeId = await db.DeliveryEvent.AsNoTracking().Where(e => e.ExternalEventId == key).Select(e => (Guid?)e.DeliveryRouteId).FirstOrDefaultAsync();
            return routeId == null ? null
                : Result<DeliveryRouteDetailModel>.Success(await DeliveryRules.RouteDetailAsync(db, routeId.Value, _rules), ConstantHelper.Message.OfflineReplayed);
        }

        private async Task<IResult<DeliveryRouteDetailModel>> CollectTraysCore(DeliveryStopTrayRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var actor = _currentActor.RequireActor();
                var db = _unitOfWork.DbContext;
                var stop = _unitOfWork.DeliveryStopRepository.GetSingle(s => s.Id == request.Id && !s.IsDeleted);
                var route = stop == null ? null : _unitOfWork.DeliveryRouteRepository.GetSingle(r => r.Id == stop.DeliveryRouteId && !r.IsDeleted);
                if (stop == null || route == null)
                {
                    return Fail(ConstantHelper.Message.StopNotFound);
                }
                if (route.Status is not (DeliveryRouteStatus.InTransit or DeliveryRouteStatus.Completed))
                {
                    return Fail(ConstantHelper.Message.TrayRouteNotStarted);
                }
                if (route.Status == DeliveryRouteStatus.InTransit && _services.GetService<IPermissionService>() is { } perms
                    && await DeliveryRules.DriverScopeErrorAsync(perms, db, actor.UserId, route) is { })
                {
                    return Fail(string.Format(ConstantHelper.Message.TrayNotYours, DeliveryRules.RouteNumber(route)));
                }
                var deliveryOrder = stop.DeliveryOrderId is { } doid ? _unitOfWork.DeliveryOrderRepository.GetSingle(d => d.Id == doid && !d.IsDeleted) : null;
                if (deliveryOrder == null)
                {
                    return Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                if (DeliveryRules.Clean(request.PhotoUrl) == null)
                {
                    return Fail(ConstantHelper.Message.PhotoRequired);
                }
                string? leave = DeliveryRules.Clean(request.LeaveReason);
                if (!request.ListReturn.Any(i => i.ReturnedQty > 0) && leave == null)
                {
                    return Fail(ConstantHelper.Message.TrayNothing);
                }
                Guid collector = route.Id;
                if (request.CollectorRouteId is { } cr && cr != Guid.Empty && cr != route.Id)
                {
                    var own = await db.DeliveryRoute.AsNoTracking().FirstOrDefaultAsync(r => r.Id == cr && !r.IsDeleted);
                    if (own == null)
                    {
                        return Fail(ConstantHelper.Message.RouteNotFound);
                    }
                    collector = own.Id;
                }
                DateTime now = _clock.Now;
                var warnings = new List<string>();
                string context = route.Status == DeliveryRouteStatus.Completed ? "lấy sau chuyến " + DeliveryRules.RouteNumber(route) : "tại điểm #" + stop.SequenceNo + " chuyến " + DeliveryRules.RouteNumber(route);
                var (error, total) = await ApplyReturnsAsync(db, deliveryOrder, collector, actor, now, request.ListReturn, warnings, context);
                if (error != null)
                {
                    return Fail(error);
                }
                if (total > 0)
                {
                    DeliveryRules.AddEvent(_unitOfWork, actor, now, route.Id, stop.Id, deliveryOrder.Id, DeliveryCode.EventTrayReturn,
                        $"Thu {total} khay" + (collector != route.Id ? " (chuyến khác lấy)" : string.Empty) + (DeliveryRules.Clean(request.Note) is { } n ? " – " + n : string.Empty),
                        DeliveryRules.Gps(request.Latitude, request.Longitude).Lat, DeliveryRules.Gps(request.Latitude, request.Longitude).Lng, request.PhotoUrl,
                        null, DeliveryCode.ClientRef(request.ClientEventId));
                }
                Guid? locationId = deliveryOrder.CustomerDeliveryLocationId ?? deliveryOrder.DeliveryLocationId;
                decimal left = (await PackagingRules.AtLocationAsync(db, deliveryOrder.CustomerId, locationId)).Values.Sum();
                if (leave != null && left > 0)
                {
                    DeliveryRules.AddEvent(_unitOfWork, actor, now, route.Id, stop.Id, deliveryOrder.Id, DeliveryCode.EventTrayLeft,
                        $"Còn {PackagingRules.Num(left)} khay để lượt sau: {leave}", null, null, total > 0 ? null : request.PhotoUrl);
                    warnings.Add(string.Format(ConstantHelper.Message.TrayLeftNoted, PackagingRules.Num(left)));
                }
                await _unitOfWork.DeliveryEventRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                _unitOfWork.CommitTransaction();
                if (left <= 0 && locationId is { } lid)
                {
                    await CloseTrayTaskAsync(lid);
                }
                var detail = await DeliveryRules.RouteDetailAsync(db, route.Id, _rules);
                detail!.ListWarning.InsertRange(0, warnings);
                return Result<DeliveryRouteDetailModel>.Success(detail, ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " CollectTrays: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }

            IResult<DeliveryRouteDetailModel> Fail(string message)
            {
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                return Result<DeliveryRouteDetailModel>.Fail(message);
            }
        }

        /// <summary>Đã lấy hết khay ở điểm → việc "lấy khay" đang mở của điểm tự xong (không cần người được giao bấm).</summary>
        private async Task CloseTrayTaskAsync(Guid locationId)
        {
            try
            {
                string key = TrayTaskKey(locationId);
                var db = _unitOfWork.DbContext;
                var open = await db.WorkTask.Where(t => !t.IsDeleted && t.SourceKey == key && (t.Status == WorkTaskCode.New || t.Status == WorkTaskCode.Doing)).ToListAsync();
                foreach (var t in open)
                {
                    t.Status = WorkTaskCode.AutoClosed;
                    t.DoneAt = _clock.Now;
                    t.ResultNote = "Đã lấy hết khay ở điểm";
                }
                if (open.Count != 0)
                {
                    await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[DeliveryStopService] đóng việc lấy khay {Location}", locationId);
            }
        }

        /// <summary>
        /// GV-1.4 (D-213 j): tài xế cập nhật lại số suất / khay đã xác nhận – lý do + ảnh mới + lịch sử (sự kiện CORRECTED, AuditChange tự động).
        /// Suất: sửa biên nhận + điểm dừng, phản ánh tự sinh chưa xử lý cập nhật theo số mới, đối soát tự lập (KD chưa xác nhận) tính lại. Khóa khi KD đã xác nhận / đã đóng đối soát.
        /// Khay: số mới so với số đã thu tại điểm trong chuyến – tăng = thu thêm, giảm = bút toán đảo (sổ chỉ ghi thêm). Khóa khi bếp đã kiểm phiếu thu hồi.
        /// </summary>
        public async Task<IResult<DeliveryRouteDetailModel>> Correct(DeliveryStopCorrectRequest request)
        {
            Guid? orderToReconcile = null;
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var actor = _currentActor.RequireActor();
                var db = _unitOfWork.DbContext;
                var stop = _unitOfWork.DeliveryStopRepository.GetSingle(s => s.Id == request.Id && !s.IsDeleted);
                var route = stop == null ? null : _unitOfWork.DeliveryRouteRepository.GetSingle(r => r.Id == stop.DeliveryRouteId && !r.IsDeleted);
                if (stop == null || route == null)
                {
                    return Fail(ConstantHelper.Message.StopNotFound);
                }
                if (_services.GetService<IPermissionService>() is { } perms && await DeliveryRules.DriverScopeErrorAsync(perms, db, actor.UserId, route) is { } scope)
                {
                    return Fail(scope);
                }
                var deliveryOrder = stop.DeliveryOrderId is { } doid ? _unitOfWork.DeliveryOrderRepository.GetSingle(d => d.Id == doid && !d.IsDeleted) : null;
                if (deliveryOrder == null)
                {
                    return Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                string reason = request.Reason?.Trim() ?? string.Empty;
                if (reason.Length < 3)
                {
                    return Fail(ConstantHelper.Message.StopReasonRequired.Replace("giao thất bại", "sửa số"));
                }
                if (DeliveryRules.Clean(request.PhotoUrl) == null)
                {
                    return Fail(ConstantHelper.Message.PhotoRequired);
                }
                DateTime now = _clock.Now;
                var changes = new List<string>();
                var warnings = new List<string>();

                // ---- Suất
                if (request.DeliveredQuantity != null || request.AcceptedQuantity != null)
                {
                    if (stop.StopStatus != DeliveryStopStatus.Delivered)
                    {
                        return Fail(ConstantHelper.Message.CorrectNotDelivered);
                    }
                    var pod = _unitOfWork.ProofOfDeliveryRepository.GetAll().Where(p => p.DeliveryOrderId == deliveryOrder.Id && !p.IsDeleted)
                        .OrderByDescending(p => p.ConfirmedAt).FirstOrDefault();
                    if (pod == null)
                    {
                        return Fail(ConstantHelper.Message.CorrectNotDelivered);
                    }
                    var order = await db.Order.AsNoTracking().FirstOrDefaultAsync(o => o.Id == deliveryOrder.OrderId);
                    var recon = await db.OrderReconciliation.AsNoTracking().FirstOrDefaultAsync(r => r.OrderId == deliveryOrder.OrderId && !r.IsDeleted);
                    if (recon != null && (recon.Status == ReconciliationStatus.Closed || recon.Remark != ConstantHelper.Message.ReconcileAutoCreatedRemark))
                    {
                        return Fail(string.Format(ConstantHelper.Message.CorrectMealsLocked, order?.OrderNumber ?? order?.OrderNo));
                    }
                    decimal oldDelivered = pod.DeliveredQuantity ?? pod.DeliveredQty ?? 0m, oldAccepted = pod.AcceptedQuantity ?? pod.AcceptedQty ?? 0m;
                    decimal delivered = request.DeliveredQuantity ?? oldDelivered, accepted = request.AcceptedQuantity ?? Math.Min(oldAccepted, delivered);
                    if (delivered <= 0 || accepted < 0 || accepted > delivered)
                    {
                        return Fail(ConstantHelper.Message.PodQuantityInvalid);
                    }
                    var loaded = await db.DeliveryLoading.AsNoTracking().Where(l => !l.IsDeleted && l.DeliveryOrderId == deliveryOrder.Id && l.DeliveryRouteId == route.Id && l.Status == DeliveryLoadingStatus.Loaded)
                        .OrderByDescending(l => l.LoadingTime).Select(l => l.LoadedQty).FirstOrDefaultAsync();
                    if (loaded is { } took && delivered > took)
                    {
                        return Fail(string.Format(ConstantHelper.Message.DeliverOverPicked, DeliveryRules.Num(took)));
                    }
                    decimal planned = stop.PlannedMealQty ?? deliveryOrder.MealQuantity ?? accepted;
                    var (reasonCode, reasonError) = ReferenceCatalogs.CheckColumn(_referenceLists, "CustomerComplaint.CategoryCode", request.RejectReasonCode);
                    if (reasonError != null)
                    {
                        return Fail(reasonError);
                    }
                    if (accepted != planned && reasonCode == null && accepted != oldAccepted)
                    {
                        return Fail(string.Format(ConstantHelper.Message.DeliverReasonRequired, DeliveryRules.Num(accepted), DeliveryRules.Num(planned)));
                    }
                    if (delivered != oldDelivered || accepted != oldAccepted)
                    {
                        decimal rejected = delivered - accepted;
                        pod.DeliveredQuantity = delivered; pod.DeliveredQty = delivered;
                        pod.AcceptedQuantity = accepted; pod.AcceptedQty = accepted;
                        pod.RejectedQuantity = rejected; pod.RejectedQty = rejected;
                        pod.PhotoUrl = DeliveryRules.Clean(request.PhotoUrl);
                        _unitOfWork.ProofOfDeliveryRepository.Update(pod);
                        stop.DeliveredMealQty = delivered;
                        stop.ShortageQty = (stop.PlannedMealQty ?? delivered) - delivered;
                        _unitOfWork.DeliveryStopRepository.Update(stop);
                        changes.Add($"giao {DeliveryRules.Num(oldDelivered)} → {DeliveryRules.Num(delivered)}, khách nhận {DeliveryRules.Num(oldAccepted)} → {DeliveryRules.Num(accepted)}");
                        // Phản ánh tự sinh (nguồn POD) chưa xử lý → theo số mới.
                        var auto = _unitOfWork.CustomerComplaintRepository.GetAll().Where(c => !c.IsDeleted && c.DeliveryOrderId == deliveryOrder.Id
                            && c.SourceChannel == DeliveryCode.ComplaintSourcePod && c.ComplaintStatus == ComplaintStatus.Open).OrderByDescending(c => c.ReceivedAt).FirstOrDefault();
                        string text = $"Bàn giao {deliveryOrder.DeliveryNumber ?? deliveryOrder.DeliveryNo} (chuyến {DeliveryRules.RouteNumber(route)}): khách từ chối {DeliveryRules.Num(rejected)} / {DeliveryRules.Num(delivered)} suất (đã sửa số: {reason})";
                        if (auto != null)
                        {
                            string old = auto.ComplaintStatus;
                            auto.Description = text;
                            if (rejected <= 0)
                            {
                                auto.ComplaintStatus = ComplaintStatus.Closed;
                            }
                            _unitOfWork.CustomerComplaintRepository.Update(auto);
                            DeliveryRules.AddHistory(_unitOfWork, actor, now, auto.Id, DeliveryCode.ComplaintComment, old, auto.ComplaintStatus, "Tài xế cập nhật lại số: " + text);
                            warnings.Add("Phản ánh " + auto.ComplaintNo + (rejected <= 0 ? " đã đóng – không còn suất bị từ chối" : " đã cập nhật theo số mới"));
                        }
                        else if (rejected > 0 && _rules.DeliveryAutoComplaintOnRejected)
                        {
                            var complaint = await DeliveryRules.NewComplaintAsync(_unitOfWork, _documentNumberService, _rules, actor, now, deliveryOrder.CustomerId, deliveryOrder.OrderId,
                                deliveryOrder.Id, route.Id, DeliveryCode.ComplaintSourcePod, reasonCode ?? DeliveryCode.ComplaintCategoryShortage, ComplaintSeverity.Medium, text);
                            warnings.Add("Đã tạo phản ánh " + complaint.ComplaintNo + " cho số suất bị từ chối");
                        }
                        if (recon != null)
                        {
                            orderToReconcile = deliveryOrder.OrderId;
                        }
                    }
                }

                // ---- Khay
                if (request.ListTray is { Count: > 0 } trays)
                {
                    Guid? locationId = deliveryOrder.CustomerDeliveryLocationId ?? deliveryOrder.DeliveryLocationId;
                    var collected = await PackagingRules.CollectedAsync(db, deliveryOrder.CustomerId, locationId, route.Id);
                    var day = route.DeliveryDate.Date;
                    bool inspected = await (from c in db.ContainerReturn.AsNoTracking()
                                            join d in db.DeliveryOrder.AsNoTracking() on c.DeliveryOrderId equals d.Id
                                            where !c.IsDeleted && c.Status == ContainerReturnStatus.Inspected && c.CustomerId == deliveryOrder.CustomerId
                                                  && (d.CustomerDeliveryLocationId ?? d.DeliveryLocationId) == locationId && c.ReturnDate >= day
                                            select c.Id).AnyAsync();
                    foreach (var item in trays)
                    {
                        string type = DeliveryRules.Clean(item.PackagingType) ?? await PackagingRules.DefaultTypeAsync(db, deliveryOrder.OrderId, _rules);
                        decimal had = collected.GetValueOrDefault(type);
                        decimal diff = item.ReturnedQty - had;
                        if (diff == 0)
                        {
                            continue;
                        }
                        if (item.ReturnedQty < 0)
                        {
                            return Fail(ConstantHelper.Message.ContainerQuantityInvalid);
                        }
                        if (inspected)
                        {
                            return Fail(ConstantHelper.Message.CorrectTraysLocked);
                        }
                        if (diff > 0)
                        {
                            var (error, _) = await ApplyReturnsAsync(db, deliveryOrder, route.Id, actor, now,
                                [new DeliveryReturnItem { PackagingType = type, ReturnedQty = (int)diff, DamagedQty = Math.Min(item.DamagedQty, (int)diff) }], warnings, "(sửa số) tại điểm #" + stop.SequenceNo);
                            if (error != null)
                            {
                                return Fail(error);
                            }
                        }
                        else
                        {
                            // Bút toán đảo: ghi IN âm (khay trở lại "còn ở điểm"), phiếu thu hồi chưa kiểm giảm số thu; phần bớt thành phiếu Chờ thu hồi.
                            decimal back = -diff;
                            var row = PackagingRules.Add(_unitOfWork, actor, now, PackagingTransactionType.In, type, -back, deliveryOrder, null, PackagingCondition.Good,
                                $"Đảo số thu khay (sửa số) tại điểm #{stop.SequenceNo} chuyến {DeliveryRules.RouteNumber(route)}: {reason}");
                            row.DeliveryRouteId = route.Id;
                            var returnedRows = (await (from c in db.ContainerReturn.AsNoTracking()
                                                       join d in db.DeliveryOrder.AsNoTracking() on c.DeliveryOrderId equals d.Id
                                                       where !c.IsDeleted && c.Status == ContainerReturnStatus.Returned && c.CustomerId == deliveryOrder.CustomerId
                                                             && (d.CustomerDeliveryLocationId ?? d.DeliveryLocationId) == locationId && c.ReturnDate >= day
                                                       orderby c.ReturnDate descending
                                                       select c.Id).ToListAsync());
                            int left = (int)back;
                            foreach (var id in returnedRows)
                            {
                                if (left <= 0)
                                {
                                    break;
                                }
                                var cr = _unitOfWork.ContainerReturnRepository.GetSingle(c => c.Id == id)!;
                                if (!string.Equals(cr.PackagingType ?? _rules.PackagingDefaultType, type, StringComparison.OrdinalIgnoreCase))
                                {
                                    continue;
                                }
                                int take = Math.Min(left, cr.ReturnedQuantity);
                                left -= take;
                                cr.ReturnedQuantity -= take;
                                cr.Quantity = cr.ReturnedQuantity;
                                cr.DamagedQuantity = Math.Min(cr.DamagedQuantity, cr.ReturnedQuantity);
                                if (cr.ExpectedQuantity > 0)
                                {
                                    int expectedBack = Math.Min(take, cr.ExpectedQuantity);
                                    cr.ExpectedQuantity -= expectedBack;
                                    _unitOfWork.ContainerReturnRepository.Add(new ContainerReturn
                                    {
                                        Id = Guid.NewGuid(), DeliveryOrderId = cr.DeliveryOrderId, CustomerId = cr.CustomerId, ReturnDate = day, PackagingType = cr.PackagingType,
                                        ExpectedQuantity = expectedBack, Status = ContainerReturnStatus.Expected, Note = "Khay ghi thu nhầm – còn ở điểm (sửa số)",
                                    });
                                }
                                if (cr.ReturnedQuantity == 0)
                                {
                                    cr.IsDeleted = true;
                                }
                                _unitOfWork.ContainerReturnRepository.Update(cr);
                            }
                        }
                        changes.Add($"khay {TypeLabel(type)} {PackagingRules.Num(had)} → {item.ReturnedQty}");
                    }
                }
                if (changes.Count == 0)
                {
                    return Fail(ConstantHelper.Message.CorrectNothing);
                }
                DeliveryRules.AddEvent(_unitOfWork, actor, now, route.Id, stop.Id, deliveryOrder.Id, DeliveryCode.EventCorrected,
                    $"Sửa số: {string.Join("; ", changes)} – lý do: {reason}", null, null, request.PhotoUrl);
                await _unitOfWork.DeliveryEventRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                if (orderToReconcile is { } oid)
                {
                    try
                    {
                        var figures = await db.ProofOfDelivery.AsNoTracking().Where(p => !p.IsDeleted && db.DeliveryOrder.Any(d => d.Id == p.DeliveryOrderId && d.OrderId == oid && d.Status == DeliveryOrderStatus.Delivered))
                            .SumAsync(p => p.AcceptedQuantity ?? p.AcceptedQty ?? 0m);
                        var r = await _services.GetRequiredService<IOrderReconciliationService>().Reconcile(new OrderReconcileRequest { OrderId = oid, ServedQuantity = figures, Remark = ConstantHelper.Message.ReconcileAutoCreatedRemark });
                        warnings.Add(r.ResponseCode == 200 ? "Đối soát đã tính lại theo số mới" : "Chưa tính lại đối soát: " + r.ResponseMessage);
                    }
                    catch (Exception ex)
                    {
                        Log.Warning(ex, "[DeliveryStopService] tính lại đối soát {Order}", oid);
                    }
                }
                var detail = await DeliveryRules.RouteDetailAsync(db, route.Id, _rules);
                detail!.ListWarning.InsertRange(0, warnings);
                return Result<DeliveryRouteDetailModel>.Success(detail, ConstantHelper.Message.CorrectDone);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Correct: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }

            IResult<DeliveryRouteDetailModel> Fail(string message)
            {
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                return Result<DeliveryRouteDetailModel>.Fail(message);
            }
        }
    }
}
