using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.Extensions.Caching.Memory;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// ACC-UI-1 (D-204 b – f, bảng A ① → ③): Chứng từ kế toán theo một khuôn – tab theo bước việc (Cần xử lý · Sẵn sàng gửi · Chờ lập trên AMIS · Đã lập · Tất cả),
    /// Cần xử lý gộp theo nguyên nhân (<see cref="VoucherCause"/> – trường model trả về, không cột DB), phân trang 20 dòng / lọc loại / tìm không dấu / khoảng ngày,
    /// lượt tải Excel (AuditChange "Exported" cùng giờ + người) để đánh dấu cả lượt đã lập. Chứng từ của kỳ đệm <c>Integration:Misa:VoucherCacheSeconds</c> (60 s)
    /// theo tháng – xóa khi tải / đánh dấu / ghi nhận bảng kê / nhập danh mục AMIS. Tab cũ (need · sale · purchase · stock · timesheet · all) vẫn nhận ở GetMonth(month, tab).
    /// </summary>
    public partial class AccountingVoucherService
    {
        private static long _cacheVersion;
        private static readonly string[] StepTabs = ["need", "ready", "waiting", "created", "all"];

        /// <summary>Xóa đệm chứng từ mọi kỳ (gọi sau thao tác làm đổi trạng thái chứng từ).</summary>
        public static void InvalidateCache() => Interlocked.Increment(ref _cacheVersion);

        private async Task<(List<VoucherModel> List, bool HasCatalog, DateTime From, DateTime To, string Month)> ComputeCachedAsync(string? month)
        {
            int ttl = Math.Max(0, _misa.VoucherCacheSeconds);
            if (ttl == 0)
            {
                return await ComputeAsync(month);
            }
            var (_, _, m) = Period(month, _clock.Today);
            string key = $"acc-voucher:{m}:{Interlocked.Read(ref _cacheVersion)}";
            if (_cache.TryGetValue(key, out (List<VoucherModel>, bool, DateTime, DateTime, string) hit))
            {
                return hit;
            }
            var data = await ComputeAsync(m);
            _cache.Set(key, data, TimeSpan.FromSeconds(ttl));
            return data;
        }

        private static void Describe(VoucherModel v)
        {
            if (v.Cause == null)
            {
                (v.CauseName, v.Owner) = (null, null);
                return;
            }
            var info = VoucherCause.Of(v.Cause);
            (v.CauseName, v.Owner) = (info.Name, info.Owner);
        }

        private static string Step(VoucherModel v) => v.Status switch
        {
            VoucherStatus.Ready => "ready",
            VoucherStatus.Waiting => "waiting",
            VoucherStatus.Created => "created",
            _ => "need",
        };

        /// <summary>Tóm tắt kỳ: đếm 5 tab theo bước, nhóm nguyên nhân (Cần xử lý), hạn chốt sổ, kỳ đã khóa.</summary>
        private async Task FillSummaryAsync(VoucherMonthModel model, List<VoucherModel> list, DateTime from)
        {
            var docs = list.Where(v => v.Type != VoucherType.Timesheet).ToList();
            foreach (string t in StepTabs)
            {
                model.StepCount[t] = t == "all" ? docs.Count : docs.Count(v => Step(v) == t);
            }
            model.WaitingCount = model.StepCount["waiting"];
            model.PendingCount = docs.Count(v => v.Status == VoucherStatus.Pending);
            model.ReadyAmount = docs.Where(v => v.Status == VoucherStatus.Ready).Sum(v => v.Amount ?? 0m);
            model.ListCause = Causes(docs.Where(v => Step(v) == "need"));
            model.DueDate = from.AddMonths(1).AddDays(Math.Clamp(_misa.CloseDueDay, 1, 28) - 1);
            model.PeriodLocked = await AccountingPeriodRules.IsLockedAsync(_unitOfWork.DbContext, from);
        }

        private static List<VoucherCauseModel> Causes(IEnumerable<VoucherModel> need)
        {
            var vi = CultureInfo.GetCultureInfo("vi-VN");
            var outList = new List<VoucherCauseModel>();
            foreach (var g in need.GroupBy(v => v.Cause ?? VoucherCause.Other))
            {
                var info = VoucherCause.Of(g.Key);
                var c = new VoucherCauseModel
                {
                    Code = g.Key, Name = info.Name, Owner = info.Owner, Self = info.Self, AssignRole = info.AssignRole, Link = info.Link, LinkLabel = info.LinkLabel,
                    Count = g.Count(), Amount = g.Sum(v => Math.Abs(v.Amount ?? 0m)),
                };
                static string Top(IEnumerable<string?> xs, int n)
                {
                    var l = xs.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
                    return string.Join(", ", l.Take(n)) + (l.Count > n ? $" … (+{l.Count - n})" : string.Empty);
                }
                switch (g.Key)
                {
                    case VoucherCause.AmisCodeMissing:
                        var codes = g.SelectMany(v => v.ListMissingCode).GroupBy(x => x).OrderByDescending(x => x.Count()).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
                        c.ListCode = [.. codes.Select(x => x.Key)];
                        c.Detail = $"{codes.Count} mã: " + string.Join(" · ", codes.Take(6).Select(x => $"{x.Key} ({x.Count().ToString("#,##0", vi)})")) + (codes.Count > 6 ? " …" : string.Empty);
                        break;
                    case VoucherCause.NoCatalog:
                        c.Detail = "Nhập tệp danh mục xuất từ AMIS (vật tư, thành phẩm, khách, NCC) – mọi chứng từ tự kiểm lại";
                        break;
                    case VoucherCause.ReconPending:
                    case VoucherCause.BillingUnconfirmed:
                        c.Detail = "Khách: " + Top(g.Select(v => v.ObjectName ?? v.ObjectCode), 3);
                        break;
                    default:
                        c.Detail = "Số: " + Top(g.Select(v => v.Number), 3);
                        break;
                }
                outList.Add(c);
            }
            return [.. outList.OrderBy(c => c.Self ? 0 : 1).ThenBy(c => VoucherCause.Of(c.Code).Order).ThenByDescending(c => c.Count)];
        }

        public async Task<IResult<VoucherMonthModel>> GetMonth(VoucherMonthRequest request)
        {
            try
            {
                if (request.Page <= 0)
                {
                    return await GetMonth(request.Month, request.Tab);
                }
                var (list, hasCatalog, from, to, m) = await ComputeCachedAsync(request.Month);
                var docs = list.Where(v => v.Type != VoucherType.Timesheet).ToList();
                var model = new VoucherMonthModel
                {
                    Month = m, From = from, To = to, HasAmisCatalog = hasCatalog, Total = docs.Count,
                    SaleAmount = docs.Where(v => v.Type == VoucherType.Sale && v.Status != VoucherStatus.Changed).Sum(v => v.Amount ?? 0m),
                    SaleCount = docs.Count(v => v.Type == VoucherType.Sale),
                    IssueAmount = docs.Where(v => v.Type == VoucherType.Issue && v.Status != VoucherStatus.Changed).Sum(v => v.Amount ?? 0m),
                    IssueCount = docs.Count(v => v.Type == VoucherType.Issue),
                    CreatedCount = docs.Count(v => v.Status == VoucherStatus.Created),
                    NeedsAction = docs.Count(v => Step(v) == "need"), ErrorCount = docs.Count(v => v.Status == VoucherStatus.Error),
                    ChangedCount = docs.Count(v => v.Status == VoucherStatus.Changed), ReadyCount = docs.Count(v => v.Status == VoucherStatus.Ready),
                };
                await FillSummaryAsync(model, list, from);
                string tab = StepTabs.Contains((request.Tab ?? string.Empty).Trim().ToLowerInvariant()) ? request.Tab!.Trim().ToLowerInvariant() : "need";
                IEnumerable<VoucherModel> rows = tab == "all" ? docs : docs.Where(v => Step(v) == tab);
                if (request.From is { } f)
                {
                    rows = rows.Where(v => v.Date.Date >= f.Date);
                }
                if (request.To is { } t)
                {
                    rows = rows.Where(v => v.Date.Date <= t.Date);
                }
                if (!string.IsNullOrWhiteSpace(request.Q))
                {
                    string q = MenuService.NormName(request.Q);
                    rows = rows.Where(v => MenuService.NormName(string.Join(" ", v.Number, v.ObjectCode, v.ObjectName, v.TypeName, v.Note, v.Source)).Contains(q, StringComparison.Ordinal));
                }
                if (tab == "need" && !string.IsNullOrWhiteSpace(request.Cause))
                {
                    rows = rows.Where(v => (v.Cause ?? VoucherCause.Other) == request.Cause);
                }
                var inTab = rows.ToList();
                foreach (var g in inTab.GroupBy(v => v.Type))
                {
                    model.TypeCount[g.Key] = g.Count();
                }
                var types = request.Types.Where(x => !string.IsNullOrWhiteSpace(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (types.Count > 0)
                {
                    inTab = [.. inTab.Where(v => types.Contains(v.Type))];
                }
                if (tab == "ready")
                {
                    model.ListReadyKey = [.. inTab.Select(v => v.Key)];
                }
                int size = Math.Clamp(request.Size <= 0 ? 20 : request.Size, 1, 200);
                int pages = Math.Max(1, (int)Math.Ceiling(inTab.Count / (double)size));
                int page = Math.Clamp(request.Page, 1, pages);
                (model.Page, model.Size, model.TotalRows) = (page, size, inTab.Count);
                model.ListVoucher = [.. inTab.Skip((page - 1) * size).Take(size)];
                model.TabCount = new Dictionary<string, int>(model.StepCount);
                return Result<VoucherMonthModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetMonth: ", ex.ToString()));
                throw;
            }
        }

        private static string BatchStamp(DateTime at) => at.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

        /// <summary>Khóa chứng từ của một lượt tải Excel (cùng giây).</summary>
        private async Task<HashSet<string>> BatchKeysAsync(string month, DateTime at)
        {
            string stamp = BatchStamp(at);
            return (await LogAsync(month)).Where(l => l.Action == ActionExported && BatchStamp(l.At) == stamp).Select(l => l.Key).ToHashSet();
        }

        public async Task<IResults<VoucherBatchModel>> GetBatches(string? month)
        {
            try
            {
                var (list, _, _, _, m) = await ComputeCachedAsync(month);
                var status = list.GroupBy(v => v.Key).ToDictionary(g => g.Key, g => g.First().Status);
                var log = (await LogAsync(m)).Where(l => l.Action is ActionExported or ActionCreated).ToList();
                var names = await CommonAccess.UserNamesAsync(_unitOfWork.DbContext, log.Select(l => l.By).Distinct());
                var outList = log.GroupBy(l => (l.Action, Stamp: BatchStamp(l.At), l.By)).Select(g => new VoucherBatchModel
                {
                    At = g.First().At, Action = g.Key.Action, ActionName = g.Key.Action == ActionExported ? "Tải Excel" : "Đánh dấu đã lập",
                    ByName = g.Key.By is { } b ? names.GetValueOrDefault(b) : null, Count = g.Select(l => l.Key).Distinct().Count(), Amount = g.Sum(l => l.Amount ?? 0m),
                    WaitingCount = g.Key.Action == ActionExported ? g.Select(l => l.Key).Distinct().Count(k => status.GetValueOrDefault(k) == VoucherStatus.Waiting) : 0,
                    TypeSummary = string.Join(" · ", g.GroupBy(l => l.Type).OrderByDescending(x => x.Count()).Select(x => $"{VoucherType.Label(x.Key)} {x.Count()}")),
                }).OrderByDescending(b => b.At).ToList();
                return Results<VoucherBatchModel>.Success(outList, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetBatches: ", ex.ToString()));
                throw;
            }
        }
    }
}
