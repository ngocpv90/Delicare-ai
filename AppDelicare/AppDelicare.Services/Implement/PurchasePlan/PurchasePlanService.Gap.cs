using AppDelicare.Data.Repositories;
using AppDelicare.Data.Interface;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement.PurchasePlan
{
    /// <summary>
    /// MH-1.2 (D-217 a, b): tab <b>Nguyên liệu</b> ở Đăng ký suất tuần (chi tiết tuần) và Đơn hàng theo ngày – thiếu nguyên liệu tính ngay tại màn số suất.
    /// <list type="bullet">
    /// <item><b>Một nguồn số</b> với bảng Mua hàng: gọi <c>WeekAsync</c> luôn từ <b>ngày mai</b> tới ngày cuối kỳ xem rồi lọc ngày – thiếu lũy kế không phụ thuộc
    ///   màn mở, nên số thiếu nguyên liệu × ngày ở màn tuần = ở màn ngày.</item>
    /// <item>Vẫn tính cả suất nháp / dự báo; <b>phần chưa chắc</b> = thiếu (mọi nguồn) − thiếu khi chỉ tính đơn Đã chốt / Đã xác nhận (chạy lần hai).</item>
    /// <item>Đơn quá hẹn không tính đang về (MH-1.1 – <see cref="PurchasingRules.CountsAsIncoming"/>). Chỉ đọc, không lưu.</item>
    /// </list>
    /// </summary>
    public sealed partial class PurchasePlanService
    {
        private const int GapMaxDays = 31;

        public async Task<IResult<MaterialGapModel>> GetMaterialShortage(MaterialGapRequest request)
        {
            try
            {
                request ??= new MaterialGapRequest();
                DateTime today = clock.Today, tomorrow = today.AddDays(1);
                DateTime from = (request.FromDate ?? tomorrow).Date, to = (request.ToDate ?? from).Date;
                if (to < from || (to - from).Days + 1 > GapMaxDays)
                {
                    return Result<MaterialGapModel>.Fail(ConstantHelper.Message.MrpHorizonDaysRange);
                }
                var m = new MaterialGapModel { Today = today, FromDate = from, ToDate = to, CutoffTime = _plan.SupplierCutoffTime };
                for (DateTime d = from; d <= to && d <= today; d = d.AddDays(1))
                {
                    m.ListPastDay.Add(d);
                }
                if (currentActor.Actor?.UserId is { } uid && uid != Guid.Empty)
                {
                    m.CanCreateSlip = permissions.IsAllowed(await permissions.GetAsync(uid), PurchaseSlipRules.ScreenId, PermissionAction.Add);
                }
                if (to < tomorrow)
                {
                    return Result<MaterialGapModel>.Success(m, ConstantHelper.Message.GetAllSuccessfully);
                }
                var basis = new PurchaseWeekPlanRequest { FromDate = tomorrow, Days = (to - tomorrow).Days + 1, OrganizationUnitId = request.OrganizationUnitId };
                var (all, error) = await WeekAsync(new PurchaseWeekPlanRequest { FromDate = basis.FromDate, Days = basis.Days, OrganizationUnitId = basis.OrganizationUnitId, IncludeDishUse = true });
                if (all == null)
                {
                    return Result<MaterialGapModel>.Fail(error ?? ConstantHelper.Message.InternalServer);
                }
                var (sure, _) = await WeekAsync(new PurchaseWeekPlanRequest { FromDate = basis.FromDate, Days = basis.Days, OrganizationUnitId = basis.OrganizationUnitId, ConfirmedOnly = true });
                var sureShort = sure?.Model.ListRow.SelectMany(r => r.ListCell.Select(c => (r.IngredientId, c.Date, c.Short))).ToDictionary(x => (x.IngredientId, x.Date.Date), x => x.Short) ?? [];
                var horizonItems = all.Horizon.ListItem.ToDictionary(i => i.IngredientId);
                var uses = all.Horizon.ListDishUse.ToLookup(u => (u.IngredientId, u.Date.Date));
                DateTime first = from > today ? from : tomorrow;
                // OW-PM-1: ngày đã quá giờ chốt đặt NCC – vẫn hiện số thiếu nhưng không tính vào nút Lập phiếu mua (trang Lập phiếu cũng bỏ ngày này).
                var lateDays = all.Model.ListDay.Where(d => d.IsLate).Select(d => d.Date.Date).ToHashSet();
                m.ListWarning = all.Model.ListWarning;
                foreach (var row in all.Model.ListRow)
                {
                    var cells = row.ListCell.Where(c => c.Date.Date >= first && c.Date.Date <= to).ToList();
                    if (!cells.Any(c => c.Need > 0 || c.Approved > 0 || c.Short > 0 || c.Surplus > 0))
                    {
                        continue;
                    }
                    var item = new MaterialGapItemModel
                    {
                        IngredientId = row.IngredientId, IngredientCode = row.IngredientCode, IngredientName = row.IngredientName, UnitId = row.UnitId, UnitName = row.UnitName,
                        SupplierName = row.SupplierName, UnitPrice = row.UnitPrice,
                        Need = Round4(cells.Sum(c => c.Need)), Incoming = Round4(cells.Sum(c => c.Approved)), Pending = Round4(cells.Sum(c => c.Pending)),
                        Short = Round4(cells.Sum(c => c.Short)), Surplus = Round4(cells.Sum(c => c.Surplus)),
                    };
                    // MUA-01.1: nêu món có định lượng / suất khác thường ngay ở bảng thiếu (các ngày còn phải mua).
                    var portions = cells.Where(c => c.Need > 0 && c.PortionWarning != null).SelectMany(c => c.PortionWarning!.Split("; ")).Distinct().ToList();
                    item.PortionWarning = portions.Count == 0 ? null : string.Join("; ", portions);
                    item.Uncertain = Round4(Math.Max(0m, item.Short - cells.Sum(c => sureShort.GetValueOrDefault((row.IngredientId, c.Date.Date)))));
                    // Tồn dùng được đầu kỳ xem = tồn xuất được + hàng về tới ngày đầu − hàng về đúng ngày đầu − tồn an toàn − nhu cầu các ngày trước (từ mai).
                    if (horizonItems.GetValueOrDefault(row.IngredientId)?.ListDay.FirstOrDefault(c => c.Date.Date == first) is { } hc)
                    {
                        decimal firstIncoming = cells.FirstOrDefault(c => c.Date.Date == first)?.Approved ?? 0m;
                        item.Available = Round4(Math.Max(0m, hc.Available + hc.Incoming - firstIncoming - hc.SafetyStock - (hc.CumRequired - hc.Required)));
                    }
                    foreach (var c in cells)
                    {
                        var day = new MaterialGapDayModel { Date = c.Date.Date, IsLate = lateDays.Contains(c.Date.Date), Need = c.Need, Incoming = c.Approved, Pending = c.Pending, Short = c.Short, Surplus = c.Surplus };
                        foreach (var u in uses[(row.IngredientId, c.Date.Date)].OrderByDescending(u => u.Gross))
                        {
                            day.ListUse.Add(new MaterialGapUseModel { DishName = u.DishName, Portions = u.Portions, Quantity = u.Gross, PerPortion = u.Portions > 0 ? Round4(u.Gross / u.Portions) : 0m });
                        }
                        item.ListDay.Add(day);
                    }
                    m.ListItem.Add(item);
                }
                m.ListItem = [.. m.ListItem.OrderByDescending(i => i.Short > 0).ThenByDescending(i => i.Surplus > 0).ThenBy(i => i.IngredientName)];
                // OW-PM-1: "thiếu" ở dải báo / nhãn tab = phần còn lập phiếu được; phần quá giờ chốt và phần đã lên phiếu chờ duyệt nêu riêng.
                m.ShortCount = m.ListItem.Count(i => i.ListDay.Any(c => c.Short > 0 && !c.IsLate));
                m.LateShortCount = m.ListItem.Count(i => i.Short > 0 && !i.ListDay.Any(c => c.Short > 0 && !c.IsLate));
                m.PendingCount = m.ListItem.Count(i => i.Pending > 0);
                if (m.PendingCount > 0)
                {
                    var ingIds = m.ListItem.Where(i => i.Pending > 0).Select(i => i.IngredientId).ToList();
                    var db = unitOfWork.DbContext;
                    m.ListPendingSlip = await (from p in db.PurchaseRequest.AsNoTracking()
                                               where !p.IsDeleted && p.Status == PurchaseRequestStatus.PendingApproval && p.RequestKind == PurchaseRequestKind.Slip
                                                   && db.PurchaseRequestLine.Any(l => l.PurchaseRequestId == p.Id && !l.IsDeleted && ingIds.Contains(l.IngredientId)
                                                       && l.RequiredDate >= first && l.RequiredDate <= to && (l.DecisionStatus == null || l.DecisionStatus == PurchaseSlipRules.Pending))
                                               orderby p.CreatedDate
                                               select new MaterialGapSlipModel { Id = p.Id, Number = p.RequestNumber ?? p.RequestNo }).ToListAsync();
                }
                m.SurplusCount = m.ListItem.Count(i => i.Surplus > 0);
                m.ShortAmount = Math.Round(m.ListItem.Sum(i => i.Short * (i.UnitPrice ?? 0m)), 0);
                m.UncertainAmount = Math.Round(m.ListItem.Sum(i => i.Uncertain * (i.UnitPrice ?? 0m)), 0);
                return Result<MaterialGapModel>.Success(m, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetMaterialShortage: ", ex.ToString()));
                throw;
            }
        }
    }
}
