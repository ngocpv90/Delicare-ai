using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Implement.Messaging;
using AppDelicare.Services.Interface;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// ACC-3 (D-131 f): bước 3 – 4 của bảng kê: gửi khách xác nhận (email – cần hộp thư gửi IT cấu hình như D-87 c; chưa có → báo chưa nâng cấp),
    /// kế toán ghi nhận hàng loạt "khách đã xác nhận" (chỉ khách Sẵn sàng – đã chốt hết đối soát) → phiếu bán tháng Sẵn sàng ở Chứng từ kế toán (ACC-2);
    /// "khách phản hồi lệch" kèm ghi chú bắt buộc. Lưu bằng AuditChange (BillingConfirmation) – không bảng mới. Link xác nhận cho khách không làm (GAP-PORTAL-01).
    /// </summary>
    public partial class BillingStatementService
    {
        private async Task<(BillingMonthModel? Month, string Key)> MonthModelAsync(DateTime? month)
        {
            var (from, _) = MonthOf(month);
            var m = (await GetMonthOverview(new BillingMonthRequest { Month = from })).Data;
            return (m, from.ToString("yyyy-MM", CultureInfo.InvariantCulture));
        }

        public async Task<IResult<int>> ConfirmCustomers(BillingConfirmRequest request)
        {
            try
            {
                var actor = _currentActor.RequireActor();
                var (m, key) = await MonthModelAsync(request.Month);
                if (m == null)
                {
                    return Result<int>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var ids = request.ListCustomerId.ToHashSet();
                var ok = m.ListCustomer.Where(c => ids.Contains(c.CustomerId) && c.Status == StatusReady && c.ConfirmState != BillingConfirmation.StateConfirmed
                    && c.ConfirmState != BillingConfirmation.StateInvoiced).ToList();
                if (ok.Count == 0)
                {
                    return Result<int>.Fail(ConstantHelper.Message.BillingConfirmNothing);
                }
                var db = _unitOfWork.DbContext;
                foreach (var c in ok)
                {
                    db.AuditChange.Add(BillingConfirmation.Log(c.CustomerId, BillingConfirmation.Confirmed, key, string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(), actor.UserId, _clock.Now, Channel(request.Channel)));
                }
                await db.SaveChangesAsync();
                AccountingVoucherService.InvalidateCache();
                int skipped = ids.Count - ok.Count;
                return Result<int>.Success(ok.Count, string.Format(ConstantHelper.Message.BillingConfirmed, ok.Count) + (skipped > 0 ? string.Format(ConstantHelper.Message.BillingConfirmSkipped, skipped) : string.Empty));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ConfirmCustomers: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<int>> DisputeCustomer(BillingConfirmRequest request)
        {
            try
            {
                var actor = _currentActor.RequireActor();
                if (string.IsNullOrWhiteSpace(request.Note))
                {
                    return Result<int>.Fail(ConstantHelper.Message.BillingDisputeNoteRequired);
                }
                var (m, key) = await MonthModelAsync(request.Month);
                var ids = request.ListCustomerId.ToHashSet();
                var rows = m?.ListCustomer.Where(c => ids.Contains(c.CustomerId) && c.Status != StatusNone).ToList() ?? [];
                if (rows.Count == 0)
                {
                    return Result<int>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var db = _unitOfWork.DbContext;
                foreach (var c in rows)
                {
                    db.AuditChange.Add(BillingConfirmation.Log(c.CustomerId, BillingConfirmation.Disputed, key, request.Note.Trim(), actor.UserId, _clock.Now, Channel(request.Channel)));
                }
                await db.SaveChangesAsync();
                AccountingVoucherService.InvalidateCache();
                await NotifyDisputeAsync(rows, key, request.Note.Trim());
                return Result<int>.Success(rows.Count, string.Format(ConstantHelper.Message.BillingDisputed, rows.Count));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " DisputeCustomer: ", ex.ToString()));
                throw;
            }
        }

        private static string? Channel(string? ch) => BillingConfirmation.Channels.Contains((ch ?? string.Empty).ToUpperInvariant()) ? ch!.ToUpperInvariant() : null;

        /// <summary>
        /// ACC-UI-1 (D-204 h, bảng A ⑫): khách phản hồi lệch → tin bot Điều hành cho NV kinh doanh phụ trách (Customer.UserAssignId); khách chưa có người phụ trách → TP kinh doanh (SAL-HEAD).
        /// Mở lại đối soát vẫn COO duyệt (D-131 g). Lỗi gửi tin không chặn việc ghi nhận.
        /// </summary>
        private async Task NotifyDisputeAsync(List<BillingMonthCustomerModel> rows, string month, string note)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var heads = await RecipientResolver.UsersInGroupsAsync(db, ["SAL-HEAD"]);
                foreach (var r in rows)
                {
                    var to = r.SalesUserId is { } u ? new List<Guid> { u } : heads.ToList();
                    if (to.Count == 0)
                    {
                        continue;
                    }
                    string text = $"⚠️ Khách {r.CustomerName} phản hồi lệch bảng kê tháng {month[5..]}/{month[..4]}: {note}\nKiểm tra đối soát các ngày bị lệch; cần mở lại đối soát thì gửi COO duyệt. Mở Kinh doanh › Đối soát suất ăn.";
                    await BusinessNotifier.SafeEnqueueAsync(_notifications, new NotificationRequest
                    {
                        Template = NotificationCatalog.ManualText, UserIds = to, BotCode = MessagingCode.BotDieuHanh, Data = new { text },
                        IdempotencyKey = $"BILLING_DISPUTE:{r.CustomerId:N}:{month}:{_clock.Now:yyyyMMddHHmmss}",
                    });
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "[BillingStatement] báo NV kinh doanh phản hồi lệch");
            }
        }

        /// <summary>Gửi email bảng kê cho kế toán khách – cần hộp thư gửi (IT cấu hình máy chủ, D-87 c); chưa có → báo chưa nâng cấp, không ghi gì.</summary>
        public Task<IResult<int>> SendToCustomers(BillingConfirmRequest request)
            => Task.FromResult<IResult<int>>(Result<int>.Fail(ConstantHelper.Message.BillingSendNotReady));
    }
}
