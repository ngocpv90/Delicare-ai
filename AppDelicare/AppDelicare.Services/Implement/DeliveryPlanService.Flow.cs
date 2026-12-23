using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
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
    public partial class DeliveryPlanService
    {
        // ───────────────────────────── gửi duyệt / rút lại / công bố ─────────────────────────────

        /// <summary>GV-2.3: OPS-LOG gửi duyệt (lần đầu hoặc "Gửi duyệt lại" sau khi sửa bản đã công bố) – COO duyệt ở Phê duyệt › Kế hoạch giao vận.</summary>
        public async Task<IResult<DeliveryPlanDetailModel>> Submit(DeliveryPlanActionRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var actor = _currentActor.RequireActor();
                var plan = _unitOfWork.DeliveryPlanRepository.GetSingle(p => p.Id == request.Id && !p.IsDeleted);
                if (plan == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                if (plan.Status == DeliveryPlanStatus.Pending)
                {
                    _unitOfWork.RollbackTransaction();
                    return Fail(ConstantHelper.Message.ApprovalAlreadyPending);
                }
                if (!await _unitOfWork.DbContext.DeliveryPlanTrip.AsNoTracking().AnyAsync(t => !t.IsDeleted && t.DeliveryPlanId == plan.Id))
                {
                    _unitOfWork.RollbackTransaction();
                    return Fail(ConstantHelper.Message.PlanEmpty);
                }
                if (DeliveryRules.Clean(request.Note) is { } note)
                {
                    plan.Note = note;
                }
                // gửi trước rồi mới đổi trạng thái: nội dung duyệt (payload) dựng từ chuyến + điểm, không phụ thuộc trạng thái
                var (sent, error) = await _services.GetRequiredService<IApprovalRequestService>().CreateAsync(DeliveryPlanStatus.BusinessType, plan.Id);
                if (sent == null)
                {
                    _unitOfWork.RollbackTransaction();
                    _unitOfWork.DbContext.ChangeTracker.Clear();
                    return Fail(error ?? ConstantHelper.Message.InternalServer);
                }
                plan.Status = DeliveryPlanStatus.Pending;
                plan.SubmittedAt = _clock.Now;
                plan.SubmittedBy = actor.UserId;
                _unitOfWork.DeliveryPlanRepository.Update(plan);
                await _unitOfWork.ApprovalRequestRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                _unitOfWork.CommitTransaction();
                return await DetailAsync(plan.Id, string.Format(ConstantHelper.Message.PlanSubmitted, sent.RequestNo));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Submit: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                return Fail(ConstantHelper.Message.InternalServer);
            }
        }

        /// <summary>GV-2.3: rút lại yêu cầu đang chờ duyệt (để sửa) – hủy yêu cầu qua engine duyệt (handler trả kế hoạch về Nháp / Đã công bố – chưa áp dụng).</summary>
        public async Task<IResult<DeliveryPlanDetailModel>> Recall(DeliveryPlanActionRequest request)
        {
            string? error = await CancelPendingAsync(request.Id, DeliveryRules.Clean(request.Note) ?? "Quản lý giao vận rút lại để sửa");
            return error != null ? Fail(error) : await DetailAsync(request.Id, ConstantHelper.Message.PlanRecalled);
        }

        private async Task<string?> CancelPendingAsync(Guid planId, string reason)
        {
            var db = _unitOfWork.DbContext;
            var plan = await db.DeliveryPlan.AsNoTracking().FirstOrDefaultAsync(p => p.Id == planId && !p.IsDeleted);
            if (plan == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            if (plan.Status != DeliveryPlanStatus.Pending)
            {
                return ConstantHelper.Message.PlanNotPending;
            }
            var approvalId = await db.ApprovalRequest.AsNoTracking()
                .Where(a => !a.IsDeleted && a.BusinessType == DeliveryPlanStatus.BusinessType && a.BusinessId == planId
                    && (a.RequestStatus == ApprovalRequestService.Pending || a.RequestStatus == ApprovalRequestService.InProgress))
                .Select(a => (Guid?)a.Id).FirstOrDefaultAsync();
            if (approvalId != null)
            {
                var r = await _services.GetRequiredService<IApprovalRequestService>().Cancel(new ApprovalCancelRequest { Id = approvalId.Value, Reason = reason });
                return r.ResponseCode == 200 ? null : r.ResponseMessage;
            }
            // yêu cầu đã đóng mà kế hoạch còn "Chờ duyệt" (dữ liệu cũ) → trả về trạng thái sửa được
            using var tran = await _unitOfWork.OpenTransaction();
            _currentActor.RequireActor();
            var row = _unitOfWork.DeliveryPlanRepository.GetSingle(p => p.Id == planId)!;
            await ApplyDecisionAsync(planId, "CANCEL", Guid.Empty, row);
            await _unitOfWork.DeliveryPlanRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            _unitOfWork.CommitTransaction();
            return null;
        }

        /// <summary>
        /// GV-2.3 / 2.4: công bố (cũng là "Áp dụng luôn" sau khi sửa bản đã công bố). Công bố được lúc nào cũng được (D-213 m): đang chờ duyệt → hủy yêu cầu rồi công bố,
        /// chưa duyệt → công bố + ghi chú "chưa được duyệt". Ngày từ hôm nay đã có đơn chốt → sinh chuyến ngay theo kế hoạch (ngày chưa chốt sinh khi đơn được chốt).
        /// </summary>
        public async Task<IResult<DeliveryPlanDetailModel>> Publish(DeliveryPlanActionRequest request)
        {
            var db = _unitOfWork.DbContext;
            var current = await db.DeliveryPlan.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.Id && !p.IsDeleted);
            if (current == null)
            {
                return Fail(ConstantHelper.Message.RecordNotFoundMessage);
            }
            if (current.Status == DeliveryPlanStatus.Pending && await CancelPendingAsync(current.Id, "Công bố trước khi duyệt") is { } cancelError)
            {
                return Fail(cancelError);
            }
            bool approved;
            DateTime week;
            using (var tran = await _unitOfWork.OpenTransaction())
            {
                try
                {
                    var actor = _currentActor.RequireActor();
                    _unitOfWork.DbContext.ChangeTracker.Clear();
                    var plan = _unitOfWork.DeliveryPlanRepository.GetSingle(p => p.Id == request.Id && !p.IsDeleted)!;
                    approved = plan.Status == DeliveryPlanStatus.Approved || (plan.Status == DeliveryPlanStatus.Published && !plan.HasUnapplied && plan.ApprovedAt != null);
                    plan.Status = DeliveryPlanStatus.Published;
                    plan.PublishedAt = _clock.Now;
                    plan.PublishedBy = actor.UserId;
                    plan.HasUnapplied = false;
                    week = plan.WeekStart;
                    _unitOfWork.DeliveryPlanRepository.Update(plan);
                    await _unitOfWork.DeliveryPlanRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                    _unitOfWork.CommitTransaction();
                }
                catch (Exception ex)
                {
                    Log.Error(string.Concat("[", GetType().Name, "]", " Publish: ", ex.ToString()));
                    _unitOfWork.RollbackTransaction();
                    _unitOfWork.DbContext.ChangeTracker.Clear();
                    return Fail(ConstantHelper.Message.InternalServer);
                }
            }
            var made = new List<string>();
            var routes = _services.GetRequiredService<IDeliveryRouteService>();
            DateTime today = _clock.Today;
            for (int i = 0; i < 7; i++)
            {
                DateTime day = week.AddDays(i), next = day.AddDays(1);
                if (day < today || !await db.Order.AsNoTracking().AnyAsync(o => !o.IsDeleted && DeliveryRules.DispatchableOrderStatus.Contains(o.Status) && o.MealDate >= day && o.MealDate < next))
                {
                    continue;
                }
                if (await routes.GenerateFromPlanAsync(day) is { } m)
                {
                    made.Add(m);
                }
            }
            string message = string.Format(ConstantHelper.Message.DeliveryPlanPublished, week, week.AddDays(6)) + (approved ? string.Empty : ConstantHelper.Message.PlanPublishedNotApproved)
                + (made.Count > 0 ? ". " + string.Join(". ", made) : string.Empty);
            return await DetailAsync(request.Id, message);
        }

        public Task<string?> ApplyDecisionAsync(Guid id, string decision, Guid actorUserId) => ApplyDecisionAsync(id, decision, actorUserId, null);

        /// <summary>Kết quả duyệt (handler gọi, engine commit): Duyệt → Đã duyệt (bản đã công bố thì OPS-LOG bấm Công bố lại); Từ chối → Trả lại; Hủy → Nháp / Đã công bố – chưa áp dụng.</summary>
        private Task<string?> ApplyDecisionAsync(Guid id, string decision, Guid actorUserId, DeliveryPlan? row)
        {
            var plan = row ?? _unitOfWork.DeliveryPlanRepository.GetSingle(p => p.Id == id && !p.IsDeleted);
            if (plan == null)
            {
                return Task.FromResult<string?>(ConstantHelper.Message.RecordNotFoundMessage);
            }
            switch (decision)
            {
                case "APPROVE":
                    plan.Status = DeliveryPlanStatus.Approved;
                    plan.ApprovedAt = _clock.Now;
                    plan.ApprovedBy = actorUserId == Guid.Empty ? null : actorUserId;
                    break;
                case "REJECT":
                    plan.Status = DeliveryPlanStatus.Returned;
                    break;
                default:
                    plan.Status = plan.PublishedAt != null ? DeliveryPlanStatus.Published : DeliveryPlanStatus.Draft;
                    plan.HasUnapplied = plan.PublishedAt != null || plan.HasUnapplied;
                    break;
            }
            _unitOfWork.DeliveryPlanRepository.Update(plan);
            return Task.FromResult<string?>(null);
        }

        /// <summary>Nội dung được duyệt (JSON ổn định): chuyến (ngày, ca, xe, tài xế, giờ, vòng) + điểm (điểm giao, suất, thứ tự). Sửa sau khi gửi → khác hash → không duyệt được.</summary>
        internal static async Task<string?> PayloadAsync(DatabaseContext db, Guid planId)
        {
            var plan = await db.DeliveryPlan.AsNoTracking().FirstOrDefaultAsync(p => p.Id == planId && !p.IsDeleted);
            if (plan == null)
            {
                return null;
            }
            var trips = await db.DeliveryPlanTrip.AsNoTracking().Where(t => !t.IsDeleted && t.DeliveryPlanId == planId).ToListAsync();
            var ids = trips.Select(t => t.Id).ToList();
            var stops = await db.DeliveryPlanStop.AsNoTracking().Where(s => !s.IsDeleted && ids.Contains(s.DeliveryPlanTripId)).ToListAsync();
            var body = new
            {
                type = DeliveryPlanStatus.BusinessType,
                week = plan.WeekStart.ToString("yyyy-MM-dd"),
                trips = trips.OrderBy(t => t.DeliveryDate).ThenBy(t => t.ShiftId).ThenBy(t => t.VehicleId).ThenBy(t => t.LoopNo).ThenBy(t => t.Id).Select(t => new
                {
                    d = t.DeliveryDate.ToString("yyyy-MM-dd"),
                    s = t.ShiftId,
                    v = t.VehicleId,
                    e = t.DriverEmployeeId,
                    x = t.ExternalDriverName,
                    h = t.DepartTime?.ToString(@"hh\:mm"),
                    l = t.LoopNo,
                    p = stops.Where(s => s.DeliveryPlanTripId == t.Id).OrderBy(s => s.SequenceNo).Select(s => new { s.DeliveryLocationId, q = s.PlannedMealQty.ToString("0.###") }),
                }),
            };
            return Newtonsoft.Json.JsonConvert.SerializeObject(body);
        }

        // ───────────────────────────── tài xế: lịch tuần ─────────────────────────────

        /// <summary>GV-2.5: lịch tuần của tài xế đang đăng nhập (tài khoản → Person → Employee) từ kế hoạch đã công bố; chưa công bố → Published = false, danh sách trống.</summary>
        public async Task<IResult<DriverWeekModel>> GetMyWeek(DateTime? weekStart)
        {
            var db = _unitOfWork.DbContext;
            var actor = _currentActor.RequireActor();
            DateTime week = DeliveryPlanStatus.WeekOf(weekStart ?? _clock.Today);
            var model = new DriverWeekModel { WeekStart = week };
            var personId = await db.User.AsNoTracking().Where(u => u.Id == actor.UserId).Select(u => u.PersonId).FirstOrDefaultAsync();
            var plan = await db.DeliveryPlan.AsNoTracking().FirstOrDefaultAsync(p => !p.IsDeleted && p.WeekStart == week && p.PublishedAt != null);
            if (plan == null || personId == null)
            {
                return Result<DriverWeekModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            model.Published = true;
            var emps = await db.Employee.AsNoTracking().Where(e => e.PersonId == personId && !e.IsDeleted).Select(e => e.Id).ToListAsync();
            var trips = await db.DeliveryPlanTrip.AsNoTracking().Where(t => !t.IsDeleted && t.DeliveryPlanId == plan.Id && t.DriverEmployeeId != null && emps.Contains(t.DriverEmployeeId.Value))
                .OrderBy(t => t.DeliveryDate).ThenBy(t => t.DepartTime).ThenBy(t => t.LoopNo).ToListAsync();
            var ids = trips.Select(t => t.Id).ToList();
            var stops = await db.DeliveryPlanStop.AsNoTracking().Where(s => !s.IsDeleted && ids.Contains(s.DeliveryPlanTripId)).OrderBy(s => s.SequenceNo).ToListAsync();
            var locIds = stops.Select(s => s.DeliveryLocationId).Distinct().ToList();
            var locs = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => locIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.Name ?? l.Address);
            var vids = trips.Where(t => t.VehicleId != null).Select(t => t.VehicleId!.Value).ToList();
            var vehicles = await db.Vehicle.AsNoTracking().Where(v => vids.Contains(v.Id)).ToDictionaryAsync(v => v.Id);
            var sids = trips.Where(t => t.ShiftId != null).Select(t => t.ShiftId!.Value).ToList();
            var shifts = await db.Shift.AsNoTracking().Where(s => sids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
            foreach (var t in trips)
            {
                var mine = stops.Where(s => s.DeliveryPlanTripId == t.Id).ToList();
                model.ListTrip.Add(new DriverWeekTripModel
                {
                    Date = t.DeliveryDate,
                    ShiftName = t.ShiftId is { } s ? shifts.GetValueOrDefault(s) : null,
                    DepartTime = t.DepartTime,
                    VehicleName = VehicleName(t.VehicleId is { } v ? vehicles.GetValueOrDefault(v) : null),
                    LoopNo = t.LoopNo,
                    Points = mine.Count,
                    Meals = mine.Sum(s => s.PlannedMealQty),
                    ListPoint = [.. mine.Select(s => locs.GetValueOrDefault(s.DeliveryLocationId) ?? string.Empty)],
                });
            }
            return Result<DriverWeekModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
        }

        // ───────────────────────────── GV-2.1 tuyến cố định ─────────────────────────────

        public async Task<IResults<DeliveryTemplateModel>> GetTemplates()
        {
            var db = _unitOfWork.DbContext;
            var list = await db.DeliveryTemplate.AsNoTracking().Where(t => !t.IsDeleted).OrderBy(t => t.Name).ToListAsync();
            var ids = list.Select(t => t.Id).ToList();
            var stops = await db.DeliveryTemplateStop.AsNoTracking().Where(s => !s.IsDeleted && ids.Contains(s.DeliveryTemplateId)).OrderBy(s => s.SequenceNo).ToListAsync();
            var locIds = stops.Select(s => s.DeliveryLocationId).Distinct().ToList();
            var locs = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => locIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id);
            var custIds = locs.Values.Select(l => l.CustomerId).Distinct().ToList();
            var custs = await db.Customer.AsNoTracking().Where(c => custIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
            var vids = list.Where(t => t.DefaultVehicleId != null).Select(t => t.DefaultVehicleId!.Value).ToList();
            var vehicles = await db.Vehicle.AsNoTracking().Where(v => vids.Contains(v.Id)).ToDictionaryAsync(v => v.Id);
            var eids = list.Where(t => t.DefaultDriverEmployeeId != null).Select(t => t.DefaultDriverEmployeeId!.Value).ToList();
            var drivers = await db.Employee.AsNoTracking().Where(e => eids.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.FullName);
            var sids = list.Where(t => t.ShiftId != null).Select(t => t.ShiftId!.Value).ToList();
            var shifts = await db.Shift.AsNoTracking().Where(s => sids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
            var rows = list.Select(t => new DeliveryTemplateModel
            {
                Id = t.Id,
                Name = t.Name,
                ShiftId = t.ShiftId,
                ShiftName = t.ShiftId is { } s ? shifts.GetValueOrDefault(s) : "Mọi ca",
                DefaultVehicleId = t.DefaultVehicleId,
                VehicleName = t.DefaultVehicleId is { } v ? VehicleName(vehicles.GetValueOrDefault(v)) : null,
                DefaultDriverEmployeeId = t.DefaultDriverEmployeeId,
                DriverName = t.DefaultDriverEmployeeId is { } e ? drivers.GetValueOrDefault(e) : null,
                Status = t.Status,
                ListStop = [.. stops.Where(s => s.DeliveryTemplateId == t.Id).Select(s => new DeliveryPlanStopModel
                {
                    Id = s.Id,
                    LocationId = s.DeliveryLocationId,
                    LocationName = locs.TryGetValue(s.DeliveryLocationId, out var l) ? l.Name ?? l.Address : null,
                    CustomerName = locs.TryGetValue(s.DeliveryLocationId, out var l2) ? custs.GetValueOrDefault(l2.CustomerId) : null,
                    SequenceNo = s.SequenceNo,
                    Latitude = locs.TryGetValue(s.DeliveryLocationId, out var l3) ? l3.Latitude : null,
                    Longitude = locs.TryGetValue(s.DeliveryLocationId, out var l4) ? l4.Longitude : null,
                })],
            }).ToList();
            return new Results<DeliveryTemplateModel>(rows, rows.Count) { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully };
        }

        public async Task<IResult<DeliveryTemplateModel>> SaveTemplate(DeliveryTemplateSaveRequest request)
        {
            string? name = DeliveryRules.Clean(request.Name);
            if (name == null)
            {
                return Result<DeliveryTemplateModel>.Fail(ConstantHelper.Message.TemplateNameRequired);
            }
            string status = request.Status == "Inactive" ? "Inactive" : "Active";
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _currentActor.RequireActor();
                var db = _unitOfWork.DbContext;
                if (await db.DeliveryTemplate.AsNoTracking().AnyAsync(t => !t.IsDeleted && t.Name == name && t.Id != request.Id))
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<DeliveryTemplateModel>.Fail(string.Format(ConstantHelper.Message.TemplateNameDuplicate, name));
                }
                DeliveryTemplate tpl;
                if (request.Id is { } id)
                {
                    tpl = _unitOfWork.DeliveryTemplateRepository.GetSingle(t => t.Id == id && !t.IsDeleted)!;
                    if (tpl == null)
                    {
                        _unitOfWork.RollbackTransaction();
                        return Result<DeliveryTemplateModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                    }
                    foreach (var s in _unitOfWork.DeliveryTemplateStopRepository.GetAll().Where(s => s.DeliveryTemplateId == id && !s.IsDeleted).ToList())
                    {
                        s.IsDeleted = true;
                        _unitOfWork.DeliveryTemplateStopRepository.Update(s);
                    }
                }
                else
                {
                    tpl = new DeliveryTemplate { Id = Guid.NewGuid() };
                    _unitOfWork.DeliveryTemplateRepository.Add(tpl);
                }
                tpl.Name = name;
                tpl.ShiftId = request.ShiftId;
                tpl.DefaultVehicleId = request.DefaultVehicleId;
                tpl.DefaultDriverEmployeeId = request.DefaultDriverEmployeeId;
                tpl.Status = status;
                if (request.Id != null)
                {
                    _unitOfWork.DeliveryTemplateRepository.Update(tpl);
                }
                int seq = 0;
                foreach (var l in request.ListLocationId.Distinct())
                {
                    _unitOfWork.DeliveryTemplateStopRepository.Add(new DeliveryTemplateStop { Id = Guid.NewGuid(), DeliveryTemplateId = tpl.Id, DeliveryLocationId = l, SequenceNo = ++seq });
                }
                await _unitOfWork.DeliveryTemplateRepository.CommitAsync(request.Id == null ? ConstantHelper.TypeSave.Insert : ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                var row = (await GetTemplates()).ListData.FirstOrDefault(t => t.Id == tpl.Id);
                return Result<DeliveryTemplateModel>.Success(row!, ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " SaveTemplate: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                return Result<DeliveryTemplateModel>.Fail(ConstantHelper.Message.InternalServer);
            }
        }

        public async Task<IResult<bool>> DeleteTemplate(Guid id)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                _currentActor.RequireActor();
                var tpl = _unitOfWork.DeliveryTemplateRepository.GetSingle(t => t.Id == id && !t.IsDeleted);
                if (tpl == null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<bool>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                tpl.IsDeleted = true;
                _unitOfWork.DeliveryTemplateRepository.Update(tpl);
                foreach (var s in _unitOfWork.DeliveryTemplateStopRepository.GetAll().Where(s => s.DeliveryTemplateId == id && !s.IsDeleted).ToList())
                {
                    s.IsDeleted = true;
                    _unitOfWork.DeliveryTemplateStopRepository.Update(s);
                }
                await _unitOfWork.DeliveryTemplateRepository.CommitAsync(ConstantHelper.TypeSave.Delete);
                _unitOfWork.CommitTransaction();
                return Result<bool>.Success(true, ConstantHelper.Message.DeleteSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DeleteTemplate: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                return Result<bool>.Fail(ConstantHelper.Message.InternalServer);
            }
        }
    }
}
