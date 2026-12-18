using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// ACC-UI-1 (D-204 g – i, bảng A ⑨ → ⑫): Bảng kê thanh toán một trục trạng thái <c>Stage</c> (model trả về, không cột DB) = trạng thái đối soát + BillingConfirmation:
    /// pending (còn đơn chờ đối soát – người làm NV kinh doanh) · ready (sẵn sàng gửi) · sent (chờ khách xác nhận – "đã chờ n ngày", nhắc sau
    /// <c>BusinessRules:BillingRemindAfterDays</c>) · disputed (khách phản hồi lệch) · confirmed (đã xác nhận / đã lập phiếu bán) · none (không phát sinh – chỉ ở Tất cả).
    /// "Tôi đã gửi tay" = <see cref="MarkSent"/> ghi SENT (người, giờ, kênh) vào cùng chỗ lưu AuditChange của BillingConfirmation – job nhắc đọc được.
    /// </summary>
    public partial class BillingStatementService
    {
        public const string StagePending = "pending", StageReady = "ready", StageSent = "sent", StageDisputed = "disputed", StageConfirmed = "confirmed", StageNone = "none";
        public static readonly string[] Stages = [StagePending, StageReady, StageSent, StageDisputed, StageConfirmed];

        public static string StageName(string stage) => stage switch
        {
            StagePending => "Chờ đối soát", StageReady => "Sẵn sàng gửi", StageSent => "Chờ khách xác nhận", StageDisputed => "Khách phản hồi lệch",
            StageConfirmed => "Đã xác nhận", _ => "Không phát sinh",
        };

        public static string StageOf(BillingMonthCustomerModel r) => r.Status switch
        {
            StatusNone => StageNone,
            StatusPending => StagePending, // còn đơn chờ đối soát – số tạm tính, kể cả khi đã gửi trước đó (mở lại đối soát)
            _ => r.ConfirmState switch
            {
                BillingConfirmation.StateSent => StageSent,
                BillingConfirmation.StateDisputed => StageDisputed,
                BillingConfirmation.StateConfirmed or BillingConfirmation.StateInvoiced => StageConfirmed,
                _ => StageReady,
            },
        };

        private async Task StageAsync(BillingMonthModel model, DateTime from)
        {
            var db = _unitOfWork.DbContext;
            var ids = model.ListCustomer.Select(c => c.CustomerId).ToList();
            var cus = await db.Customer.AsNoTracking().Where(c => ids.Contains(c.Id)).Select(c => new { c.Id, c.UserAssignId, c.Email }).ToDictionaryAsync(c => c.Id);
            // Email kế toán khách: chưa có trường riêng (GAP-BK-EMAIL – PROPOSED) → người liên hệ có chức vụ chứa "kế toán", không có thì email chung của khách.
            var contacts = await db.CustomerContact.AsNoTracking().Where(c => !c.IsDeleted && ids.Contains(c.CustomerId) && c.Email != null && c.Email != "")
                .Select(c => new { c.CustomerId, c.Position, c.Email, c.IsPrimary }).ToListAsync();
            var acc = contacts.Where(c => MenuService.NormName(c.Position).Contains("ke toan", StringComparison.Ordinal)).GroupBy(c => c.CustomerId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.IsPrimary == true).First().Email);
            var sales = await CommonAccess.UserNamesAsync(db, cus.Values.Select(c => c.UserAssignId).Distinct());
            int days = Math.Max(0, _rules.BillingRemindAfterDays);
            DateTime today = _clock.Today;
            foreach (var r in model.ListCustomer)
            {
                r.Stage = StageOf(r);
                r.StageName = StageName(r.Stage);
                if (cus.TryGetValue(r.CustomerId, out var c))
                {
                    r.SalesUserId = c.UserAssignId;
                    r.SalesName = c.UserAssignId is { } u ? sales.GetValueOrDefault(u) : null;
                    r.AccountingEmail = acc.GetValueOrDefault(r.CustomerId) ?? (string.IsNullOrWhiteSpace(c.Email) ? null : c.Email);
                }
                if (r.Stage == StageSent && r.SentAt is { } s)
                {
                    r.DaysWaiting = Math.Max(0, (today - s.Date).Days);
                    if (days > 0 && r.DaysWaiting >= days)
                    {
                        model.OverdueCount++;
                    }
                }
            }
            foreach (string st in Stages)
            {
                model.StageCount[st] = model.ListCustomer.Count(r => r.Stage == st);
            }
            model.StageCount["all"] = model.ListCustomer.Count;
            model.ConfirmedCount = model.StageCount[StageConfirmed];
            model.RemindAfterDays = days;
            model.CanEmail = false; // D-87 c: hộp thư gửi chưa cấu hình – SendToCustomers báo chưa nâng cấp; giao diện chỉ hiện "Tôi đã gửi tay"
            model.DueDate = from.AddMonths(1).AddDays(9); // hạn chốt sổ mặc định ngày 10 tháng sau (Integration:Misa:CloseDueDay – màn đọc lại từ Chốt sổ tháng)
        }

        /// <summary>
        /// "Tôi đã gửi tay – chỉ đánh dấu Đã gửi" (D-204 h): khách Sẵn sàng gửi / Chờ khách / Phản hồi lệch (gửi lại) → SENT có giờ + kênh (HAND mặc định).
        /// Khách còn chờ đối soát / đã xác nhận / không phát sinh bị bỏ qua (thông báo số bỏ qua).
        /// </summary>
        public async Task<IResult<int>> MarkSent(BillingConfirmRequest request)
        {
            try
            {
                var actor = _currentActor.RequireActor();
                var (m, key) = await MonthModelAsync(request.Month);
                if (m == null)
                {
                    return Result<int>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                string ch = BillingConfirmation.Channels.Contains((request.Channel ?? string.Empty).ToUpperInvariant()) ? request.Channel!.ToUpperInvariant() : "HAND";
                var ids = request.ListCustomerId.ToHashSet();
                var ok = m.ListCustomer.Where(c => ids.Contains(c.CustomerId) && c.Stage is StageReady or StageSent or StageDisputed).ToList();
                if (ok.Count == 0)
                {
                    return Result<int>.Fail(ConstantHelper.Message.BillingSentNothing);
                }
                var db = _unitOfWork.DbContext;
                foreach (var c in ok)
                {
                    db.AuditChange.Add(BillingConfirmation.Log(c.CustomerId, BillingConfirmation.Sent, key, string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(), actor.UserId, _clock.Now, ch));
                }
                await db.SaveChangesAsync();
                AccountingVoucherService.InvalidateCache();
                int skipped = ids.Count - ok.Count;
                return Result<int>.Success(ok.Count, string.Format(ConstantHelper.Message.BillingMarkedSent, ok.Count, Math.Max(0, _rules.BillingRemindAfterDays))
                    + (skipped > 0 ? string.Format(ConstantHelper.Message.BillingConfirmSkipped, skipped) : string.Empty));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " MarkSent: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Tên hành động lịch sử bảng kê (xuất / in / gửi / nhắc / xác nhận / phản hồi).</summary>
        public static string HistoryAction(string? action) => action switch
        {
            "Print" => "In PDF", BillingConfirmation.Sent => "Đã gửi khách", BillingConfirmation.Reminded => "Nhắc khách xác nhận", BillingConfirmation.Confirmed => "Khách đã xác nhận",
            BillingConfirmation.Disputed => "Khách phản hồi lệch", _ => "Xuất Excel",
        };

        /// <summary>Nội dung dễ đọc của dòng lịch sử xác nhận (JSON { m, note, ch }).</summary>
        public static string? HistoryDetail(string? action, string? changes)
        {
            if (action is not (BillingConfirmation.Sent or BillingConfirmation.Reminded or BillingConfirmation.Confirmed or BillingConfirmation.Disputed) || changes == null)
            {
                return changes;
            }
            try
            {
                var j = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, System.Text.Json.JsonElement>>(changes)!;
                string? S(string k) => j.TryGetValue(k, out var e) && e.ValueKind == System.Text.Json.JsonValueKind.String ? e.GetString() : null;
                var parts = new List<string>();
                if (S("m") is { } mo && DateTime.TryParseExact(mo, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                {
                    parts.Add($"Tháng {d:MM/yyyy}");
                }
                if (S("ch") is { } ch)
                {
                    parts.Add("Kênh: " + BillingConfirmation.ChannelName(ch));
                }
                if (S("note") is { } n && !string.IsNullOrWhiteSpace(n))
                {
                    parts.Add(n);
                }
                return string.Join(" · ", parts);
            }
            catch (System.Text.Json.JsonException)
            {
                return changes;
            }
        }
    }
}
