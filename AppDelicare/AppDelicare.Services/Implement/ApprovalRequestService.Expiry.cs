using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Approval;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// FIX-E2E-1.2 (D-163 b – N1): hết hạn duyệt theo mốc nghiệp vụ. Yêu cầu còn mở của loại có mốc (<c>BusinessRules:ApprovalMilestone:Types</c>) mà đã qua mốc
    /// → Hết hạn: chứng từ trả về như khi người gửi hủy (<see cref="IApprovalHandler.CancelAsync"/>), bước đang chờ Hết hạn, các bước sau Bỏ qua, ghi
    /// ApprovalDecision EXPIRE (sổ chỉ ghi thêm), báo người gửi APPROVAL_EXPIRED. Mỗi yêu cầu 1 transaction – lỗi 1 yêu cầu không chặn yêu cầu khác.
    /// </summary>
    public partial class ApprovalRequestService
    {
        public async Task<ApprovalExpireModel> ExpireByMilestoneAsync()
        {
            var result = new ApprovalExpireModel();
            var m = _rules.ApprovalMilestone;
            if (!m.Enabled || m.Types.Count == 0)
            {
                return result;
            }
            var types = m.Types.Keys.ToList();
            DateTime now = _clock.Now;
            var db = _unitOfWork.DbContext;
            var open = await db.ApprovalRequest.AsNoTracking()
                .Where(a => !a.IsDeleted && OpenStatuses.Contains(a.RequestStatus) && types.Contains(a.BusinessType) && a.BusinessId != null)
                .Select(a => new { a.Id, a.BusinessType, BusinessId = a.BusinessId!.Value, a.RequestedAt, a.DueAt }).ToListAsync();
            foreach (var r in open)
            {
                try
                {
                    DateTime? milestone = await ApprovalMilestones.ResolveAsync(db, _rules, r.BusinessType, r.BusinessId, r.RequestedAt);
                    if (milestone == null)
                    {
                        continue;
                    }
                    if (milestone > now)
                    {
                        if (r.DueAt != milestone && await RescheduleAsync(r.Id, milestone.Value))
                        {
                            result.Rescheduled++;
                        }
                        continue;
                    }
                    if (await ExpireOneAsync(r.Id, milestone.Value) is { } number)
                    {
                        result.Expired++;
                        result.ListNumber.Add(number);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(string.Concat("[", GetType().Name, "]", " ExpireByMilestone ", r.Id.ToString(), ": ", ex.ToString()));
                }
            }
            return result;
        }

        /// <summary>Yêu cầu cũ (hạn theo giờ) còn trong mốc → hạn của yêu cầu và cấp đang chờ = mốc.</summary>
        private async Task<bool> RescheduleAsync(Guid id, DateTime milestone)
        {
            var approval = _unitOfWork.ApprovalRequestRepository.GetSingle(a => a.Id == id && !a.IsDeleted);
            if (approval == null || !IsOpen(approval.RequestStatus))
            {
                return false;
            }
            approval.DueAt = milestone;
            _unitOfWork.ApprovalRequestRepository.Update(approval);
            var step = CurrentStep(_unitOfWork.ApprovalStepRepository.GetAll().Where(s => s.ApprovalRequestId == id && !s.IsDeleted).ToList());
            if (step != null)
            {
                step.DueAt = milestone;
                _unitOfWork.ApprovalStepRepository.Update(step);
            }
            await _unitOfWork.ApprovalRequestRepository.CommitAsync(ConstantHelper.TypeSave.Update);
            return true;
        }

        /// <summary>Chuyển 1 yêu cầu Hết hạn; trả số yêu cầu, null nếu đã đóng (lần chạy khác / người dùng vừa quyết).</summary>
        private async Task<string?> ExpireOneAsync(Guid id, DateTime milestone)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                await DbLocks.DocumentAsync(_unitOfWork.DbContext, "ApprovalRequest", id);
                var approval = _unitOfWork.ApprovalRequestRepository.GetSingle(a => a.Id == id && !a.IsDeleted);
                if (approval == null || !IsOpen(approval.RequestStatus) || approval.BusinessId is not { } businessId)
                {
                    _unitOfWork.RollbackTransaction();
                    return null;
                }
                Guid actor = _currentActor.RequireActor().UserId;
                DateTime now = _clock.Now;
                string note = string.Format(ConstantHelper.Message.ApprovalExpiredNote,
                    ApprovalMilestones.Describe(ApprovalMilestones.KindOf(_rules, approval.BusinessType), milestone));
                var handler = HandlerOf(approval.BusinessType);
                if (handler != null && await handler.CancelAsync(businessId, actor, note) is { } error)
                {
                    // Chứng từ đã đổi trạng thái theo đường khác – yêu cầu vẫn hết hạn (không còn ý nghĩa), chỉ ghi log.
                    Log.Warning("[ApprovalRequestService] ExpireByMilestone {No}: chứng từ không trả về được – {Error}", approval.RequestNo, error);
                }
                var steps = _unitOfWork.ApprovalStepRepository.GetAll().Where(s => s.ApprovalRequestId == approval.Id && !s.IsDeleted).OrderBy(s => s.StepNo).ToList();
                var step = CurrentStep(steps);
                if (step == null)
                {
                    step = new ApprovalStep { Id = Guid.NewGuid(), ApprovalRequestId = approval.Id, StepNo = approval.CurrentStepNo ?? 1, AssignedAt = approval.RequestedAt };
                    _unitOfWork.ApprovalStepRepository.Add(step);
                }
                else
                {
                    _unitOfWork.ApprovalStepRepository.Update(step);
                }
                step.DecisionStatus = Expired;
                step.DecidedAt = now;
                step.DecisionNote = note;
                foreach (var rest in steps.Where(s => s.Id != step.Id && s.StepNo > step.StepNo && s.DecisionStatus == StepWaiting))
                {
                    rest.DecisionStatus = StepSkipped;
                    _unitOfWork.ApprovalStepRepository.Update(rest);
                }
                _unitOfWork.ApprovalDecisionRepository.Add(new ApprovalDecision
                {
                    Id = Guid.NewGuid(), ApprovalRequestId = approval.Id, ApprovalStepId = step.Id, DecisionCode = "EXPIRE",
                    DecidedBy = actor, DecidedAt = now, Comment = note, PayloadHash = Hash(UnwrapPayload(approval.PayloadJson).State),
                });
                approval.RequestStatus = Expired;
                approval.CompletedAt = now;
                approval.DueAt = milestone;
                _unitOfWork.ApprovalRequestRepository.Update(approval);
                await SetRouteStatusAsync(approval.Id, Expired);
                await _unitOfWork.ApprovalRequestRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                if (handler != null)
                {
                    await NotifyExpiredAsync(approval, handler, businessId, note);
                }
                return approval.RequestNo ?? approval.Id.ToString("N")[..8];
            }
            catch
            {
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>
        /// FIX-E2E-1.3 (#8, D-163 d N3): đơn sau chốt được duyệt → báo Điều phối giao hàng (mục menu #/log-route). Đơn / phần suất tăng tự nằm ở "Chưa gán chuyến"
        /// (DeliveryRoute/GetReadyOrders – cùng nguồn Chia suất). Lỗi chỉ ghi log.
        /// </summary>
        private async Task NotifyDispatchAfterCutoffAsync(ApprovalRequest done)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var order = await db.Order.AsNoTracking().Where(o => o.Id == done.BusinessId && !o.IsDeleted)
                    .Select(o => new { o.OrderNumber, o.OrderNo, o.MealDate, o.CustomerId, o.Status }).FirstOrDefaultAsync();
                if (order == null || order.Status == OrderStatus.Cancelled)
                {
                    return;
                }
                string? customer = await db.Customer.AsNoTracking().Where(c => c.Id == order.CustomerId).Select(c => c.DisplayName ?? c.Name).FirstOrDefaultAsync();
                await BusinessNotifier.ToMenusAsync(_notifications, db, NotificationCatalog.RouteReady, ["#/log-route"],
                    new
                    {
                        title = $"Đơn sau chốt đã duyệt – ngày {order.MealDate:dd/MM}",
                        detail = $"{order.OrderNumber ?? order.OrderNo} · {customer} – xem \"Chưa gán chuyến\" ở Giao hàng hôm nay (cùng ca) để xếp chuyến",
                    },
                    $"{NotificationCatalog.RouteReady}:AFTERCUTOFF:{done.Id:N}");
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[ApprovalRequestService] NotifyDispatchAfterCutoff {Id}", done.Id);
            }
        }

        /// <summary>FIX-E2E-1.5 (D-163 e N4): một nguồn với GetDetail.canDecide – giao diện ẩn Duyệt / Từ chối khi false (người gửi, không có quyền cấp đang chờ).</summary>
        public async Task<bool> CanDecideAsync(Guid? approvalId)
        {
            if (approvalId is not { } id || _currentActor.Actor == null)
            {
                return false;
            }
            var detail = await GetDetail(id);
            return detail.ResponseCode == 200 && detail.Data?.CanDecide == true;
        }

        private async Task NotifyExpiredAsync(ApprovalRequest r, IApprovalHandler handler, Guid businessId, string note)
        {
            try
            {
                await BusinessNotifier.SafeEnqueueAsync(_notifications, new NotificationRequest
                {
                    Template = NotificationCatalog.ApprovalExpired,
                    UserIds = r.RequestedBy is { } uid ? [uid] : [],
                    Data = new { title = await handler.DescribeAsync(businessId), requestNo = r.RequestNo, comment = note },
                    IdempotencyKey = $"{NotificationCatalog.ApprovalExpired}:{r.Id:N}",
                    CorrelationId = "APR:" + r.Id.ToString("N"),
                });
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[ApprovalRequestService] NotifyExpired {Id}", r.Id);
            }
        }
    }
}
