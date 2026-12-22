using AppDelicare.Data.Repositories;
using AppDelicare.Data.Interface;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// GV-1.8 (D-213 k): Sổ giao hàng › Khay hộp theo ĐIỂM GIAO – mỗi dòng (khách, điểm giao, loại): kỳ trước để lại (trước ngày), giao / thu / thất thoát trong ngày, còn ở điểm.
    /// Dòng cũ không suy được điểm giao → "chưa rõ điểm giao" (LocationId null). Chỉ đọc sổ bao bì, không ghi.
    /// </summary>
    public partial class PackagingLedgerService
    {
        public async Task<IResult<List<PackagingLocationRowModel>>> GetLocationBalance(DateTime? date)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime day = (date ?? _clock.Today).Date, next = day.AddDays(1);
                var rows = await PackagingRules.LocationRowsAsync(db, null, next, includePending: false);
                var custIds = rows.Where(r => r.CustomerId != null).Select(r => r.CustomerId!.Value).Distinct().ToList();
                var custs = await db.Customer.AsNoTracking().Where(c => custIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.DisplayName ?? c.Name);
                var locIds = rows.Where(r => r.LocationId != null).Select(r => r.LocationId!.Value).Distinct().ToList();
                var locs = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => locIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, l => l.Name);
                decimal Net(IEnumerable<PackagingRules.LocationRow> x) => x.Sum(r => PackagingRules.Sign(r.TransactionType) * r.Quantity);
                var list = rows.Where(r => r.CustomerId != null).GroupBy(r => (Customer: r.CustomerId!.Value, r.LocationId, Type: r.PackagingType.ToUpperInvariant()))
                    .Select(g =>
                    {
                        var today = g.Where(r => r.TransactionAt >= day).ToList();
                        return new PackagingLocationRowModel
                        {
                            CustomerId = g.Key.Customer, CustomerName = custs.GetValueOrDefault(g.Key.Customer), LocationId = g.Key.LocationId,
                            LocationName = g.Key.LocationId is { } l ? locs.GetValueOrDefault(l) : null, PackagingType = g.First().PackagingType,
                            Before = Math.Max(0m, Net(g.Where(r => r.TransactionAt < day))),
                            OutToday = today.Where(r => r.TransactionType == PackagingTransactionType.Out).Sum(r => r.Quantity),
                            InToday = today.Where(r => r.TransactionType == PackagingTransactionType.In).Sum(r => r.Quantity),
                            LossToday = today.Where(r => r.TransactionType == PackagingTransactionType.Loss).Sum(r => r.Quantity),
                            Remaining = Math.Max(0m, Net(g)),
                        };
                    })
                    .Where(x => x.Remaining != 0 || x.OutToday != 0 || x.InToday != 0 || x.LossToday != 0)
                    .OrderBy(x => x.CustomerName).ThenBy(x => x.LocationName == null).ThenBy(x => x.LocationName).ThenBy(x => x.PackagingType).ToList();
                return Result<List<PackagingLocationRowModel>>.Success(list, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetLocationBalance: ", ex.ToString()));
                throw;
            }
        }
    }
}
