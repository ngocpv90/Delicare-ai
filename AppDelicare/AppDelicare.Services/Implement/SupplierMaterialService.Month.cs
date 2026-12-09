using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// SCB-3.3 (D-161 g): kỳ báo giá tháng trên Bảng giá NCC – không thêm bảng (giá theo ngày hiệu lực + nhật ký <see cref="SupplierPriceMonth"/>).
    /// So giá hiệu lực ngày 1 của tháng với ngày 1 tháng trước (tăng / giảm / mới / thiếu) → <b>Chốt bảng giá tháng</b>; tháng đã chốt không thêm / đổi giá chạm tháng đó
    /// (đơn mua tuần dùng đúng giá đã chốt). Mở chốt phải có lý do.
    /// </summary>
    public partial class SupplierMaterialService
    {
        private DateTime DefaultQuoteMonth()
        {
            DateTime today = _clock.Today;
            int day = _rules.Purchase?.MonthlyQuoteReminderDay ?? 25;
            return SupplierPriceMonth.MonthOf(day > 0 && today.Day >= day ? today.AddMonths(1) : today);
        }

        public async Task<IResult<SupplierQuoteMonthModel>> GetQuoteMonth(SupplierQuoteMonthRequest request)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime month = SupplierPriceMonth.MonthOf(request.Month ?? DefaultQuoteMonth()), prev = month.AddMonths(-1);
                var m = new SupplierQuoteMonthModel { Month = month, Label = SupplierPriceMonth.Label(month), ReminderDay = _rules.Purchase?.MonthlyQuoteReminderDay ?? 25 };
                var states = await SupplierPriceMonth.StatesAsync(db, month, month);
                if (states.TryGetValue(SupplierPriceMonth.Key(month), out var st))
                {
                    m.Locked = st.Locked;
                    m.LockedAt = st.At;
                    m.LockedByName = st.By is { } by ? await db.User.AsNoTracking().Where(u => u.Id == by).Select(u => u.UserName).FirstOrDefaultAsync() : null;
                    try
                    {
                        m.LockNote = string.IsNullOrEmpty(st.Note) ? null : JsonConvert.DeserializeAnonymousType(st.Note, new { note = (string?)null })?.note;
                    }
                    catch (JsonException)
                    {
                        m.LockNote = null;
                    }
                }
                var rows = await db.SupplierMaterial.AsNoTracking().Where(x => !x.IsDeleted && (x.Status == null || x.Status == "Active") && x.UnitPrice != null
                    && (request.SupplierId == null || x.SupplierId == request.SupplierId)
                    && (x.EffectiveFrom == null || x.EffectiveFrom <= month) && (x.EffectiveTo == null || x.EffectiveTo >= prev)).ToListAsync();
                static SupplierMaterial? At(IEnumerable<SupplierMaterial> g, DateTime d)
                    => g.Where(p => (p.EffectiveFrom == null || p.EffectiveFrom.Value.Date <= d) && (p.EffectiveTo == null || p.EffectiveTo.Value.Date >= d))
                        .OrderByDescending(p => p.EffectiveFrom).FirstOrDefault();
                var supIds = rows.Select(r => r.SupplierId).Distinct().ToList();
                var sups = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
                var ingIds = rows.Select(r => r.IngredientId).Distinct().ToList();
                var ings = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
                var unitIds = rows.Where(r => r.PurchaseUomId != null).Select(r => r.PurchaseUomId!.Value).Distinct().ToList();
                var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
                foreach (var g in rows.GroupBy(r => (r.SupplierId, r.IngredientId)))
                {
                    var cur = At(g, month);
                    var old = At(g, prev);
                    if (cur == null && old == null)
                    {
                        continue;
                    }
                    var row = new SupplierQuoteMonthRowModel
                    {
                        SupplierId = g.Key.SupplierId, SupplierName = sups.GetValueOrDefault(g.Key.SupplierId), IngredientId = g.Key.IngredientId,
                        IngredientName = ings.GetValueOrDefault(g.Key.IngredientId), UnitName = (cur ?? old)!.PurchaseUomId is { } u ? units.GetValueOrDefault(u) : null,
                        Price = cur?.UnitPrice, PrevPrice = old?.UnitPrice, EffectiveFrom = cur?.EffectiveFrom,
                    };
                    row.Change = cur == null ? "MISSING" : old == null ? "NEW" : cur.UnitPrice > old.UnitPrice ? "UP" : cur.UnitPrice < old.UnitPrice ? "DOWN" : "SAME";
                    if (row.Price is { } p && row.PrevPrice is { } q && q > 0)
                    {
                        row.ChangePct = Math.Round((p - q) / q * 100m, 1);
                    }
                    m.ListRow.Add(row);
                }
                m.ListRow = [.. m.ListRow.OrderBy(r => r.Change switch { "MISSING" => 0, "UP" => 1, "DOWN" => 2, "NEW" => 3, _ => 4 }).ThenBy(r => r.SupplierName).ThenBy(r => r.IngredientName)];
                m.Total = m.ListRow.Count;
                m.Up = m.ListRow.Count(r => r.Change == "UP");
                m.Down = m.ListRow.Count(r => r.Change == "DOWN");
                m.Same = m.ListRow.Count(r => r.Change == "SAME");
                m.New = m.ListRow.Count(r => r.Change == "NEW");
                m.Missing = m.ListRow.Count(r => r.Change == "MISSING");
                return Result<SupplierQuoteMonthModel>.Success(m, string.Empty);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetQuoteMonth: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Chốt bảng giá tháng (cả bảng giá – mọi NCC). Còn dòng thiếu giá vẫn chốt được (cảnh báo trong thông báo).</summary>
        public Task<IResult<SupplierQuoteMonthModel>> LockQuoteMonth(SupplierQuoteMonthRequest request) => ChangeQuoteMonthAsync(request, true);

        /// <summary>Mở chốt (lý do bắt buộc) – để sửa giá trong tháng; chốt lại sau khi sửa.</summary>
        public Task<IResult<SupplierQuoteMonthModel>> UnlockQuoteMonth(SupplierQuoteMonthRequest request) => ChangeQuoteMonthAsync(request, false);

        private async Task<IResult<SupplierQuoteMonthModel>> ChangeQuoteMonthAsync(SupplierQuoteMonthRequest request, bool lockIt)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                DateTime month = SupplierPriceMonth.MonthOf(request.Month ?? DefaultQuoteMonth());
                bool locked = await SupplierPriceMonth.IsLockedAsync(db, month);
                if (lockIt == locked)
                {
                    return Result<SupplierQuoteMonthModel>.Fail(string.Format(lockIt ? ConstantHelper.Message.SupplierQuoteMonthAlreadyLocked : ConstantHelper.Message.SupplierQuoteMonthNotLocked, SupplierPriceMonth.Label(month)));
                }
                if (!lockIt && string.IsNullOrWhiteSpace(request.Note))
                {
                    return Result<SupplierQuoteMonthModel>.Fail(ConstantHelper.Message.SupplierQuoteMonthUnlockReason);
                }
                var view = (await GetQuoteMonth(new SupplierQuoteMonthRequest { Month = month })).Data!;
                if (lockIt && view.Total == 0)
                {
                    return Result<SupplierQuoteMonthModel>.Fail(string.Format(ConstantHelper.Message.SupplierQuoteMonthEmpty, SupplierPriceMonth.Label(month)));
                }
                DateTime now = _clock.Now;
                Guid? by = _services.GetService<ICurrentActor>()?.Actor?.UserId;
                db.AuditChange.Add(new AuditChange
                {
                    Id = Guid.NewGuid(), IdChange = Guid.NewGuid(), EntityName = SupplierPriceMonth.LogEntity, CreatedDate = now, CreatedBy = by, IsDeleted = false,
                    Action = (lockIt ? SupplierPriceMonth.Lock : SupplierPriceMonth.Unlock) + " " + SupplierPriceMonth.Key(month),
                    Changes = JsonConvert.SerializeObject(new
                    {
                        note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(), total = view.Total, up = view.Up, down = view.Down, missing = view.Missing,
                        prices = lockIt ? view.ListRow.Where(r => r.Price != null).Select(r => new { r.SupplierId, r.IngredientId, r.Price }) : null,
                    }),
                });
                await db.SaveChangesAsync(ConstantHelper.TypeSave.Update);
                var data = (await GetQuoteMonth(new SupplierQuoteMonthRequest { Month = month })).Data!;
                string msg = lockIt
                    ? string.Format(ConstantHelper.Message.SupplierQuoteMonthLocked, SupplierPriceMonth.Label(month), view.Total - view.Missing)
                        + (view.Missing > 0 ? string.Format(ConstantHelper.Message.SupplierQuoteMonthMissing, view.Missing) : string.Empty)
                    : string.Format(ConstantHelper.Message.SupplierQuoteMonthUnlocked, SupplierPriceMonth.Label(month));
                return Result<SupplierQuoteMonthModel>.Success(data, msg);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ChangeQuoteMonth: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Chặn lưu giá chạm tháng đã chốt (gọi trong PriceRulesAsync khi thêm giá mới / đổi giá – ngày hiệu lực).</summary>
        private async Task<string?> QuoteMonthLockErrorAsync(DateTime from, DateTime? to)
            => await SupplierPriceMonth.LockedInRangeAsync(_unitOfWork.DbContext, from, to) is { } lm
                ? string.Format(ConstantHelper.Message.SupplierQuoteMonthBlocks, SupplierPriceMonth.Label(lm), lm.ToString("MM/yyyy", CultureInfo.InvariantCulture))
                : null;
    }
}
