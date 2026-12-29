#nullable enable
using AppDelicare.Data.Connection;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// XNK-1.6 (làn C – D-218 n): tem lô – số tem điền sẵn = số kiện; chỉ ghi "Đã in" khi người dùng xác nhận tem đã ra đủ
    /// (<c>PrintLabels</c> với <c>MarkPrinted = false</c> → hỏi → <see cref="ConfirmLabelsPrinted"/>).
    /// </summary>
    public partial class MaterialLotService
    {
        /// <summary>Số / kiện ghi vào lô lần in đầu (LOTX-1) – lấy từ nội dung tem đã dựng.</summary>
        private static Dictionary<Guid, decimal> PackSizesOf(IEnumerable<LotLabelModel> labels)
            => labels.Where(l => l.PackQuantity != null).GroupBy(l => l.MaterialLotId).ToDictionary(g => g.Key, g => g.First().PackQuantity!.Value);

        /// <summary>Người dùng xác nhận tem ra đủ → ghi đã in (lần đầu đặt LabelPrintedAt, cộng LabelPrintCount theo số tem đã in, ghi số / kiện).</summary>
        public async Task<IResult<int>> ConfirmLabelsPrinted(LotLabelConfirmRequest request)
        {
            try
            {
                var items = (request.ListItem ?? []).Where(i => i.MaterialLotId != Guid.Empty && i.Copies >= 1).ToList();
                if (items.Count == 0)
                {
                    return Result<int>.Fail(ConstantHelper.Message.XnkLabelConfirmEmpty);
                }
                var labels = await GetLabels(new LotLabelRequest { ListItem = items });
                if (labels.ResponseCode != 200 || labels.Data == null)
                {
                    return Result<int>.Fail(labels.ResponseMessage);
                }
                await MarkPrintedAsync(items, PackSizesOf(labels.Data));
                int total = items.Sum(i => i.OpenPack ? 1 : i.Copies);
                return Result<int>.Success(total, string.Format(ConstantHelper.Message.XnkLabelConfirmed, total, items.Select(i => i.MaterialLotId).Distinct().Count()));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ConfirmLabelsPrinted: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Số tem điền sẵn từng lô = số kiện lúc nhập (<see cref="LotLabelRenderer.PackCount"/>).</summary>
        private async Task<Dictionary<Guid, int>> LabelPackCopiesAsync(DatabaseContext db, IReadOnlyCollection<MaterialLot> lots)
            => await LabelPackRules.CopiesAsync(db, lots, _rules);
    }

    /// <summary>XNK-1.6 (D-218 n): số kiện của lô lúc nhập – dùng chung cho hàng chờ in tem, Kho hôm nay, tem sau khi nhận.</summary>
    public static class LabelPackRules
    {
        public static async Task<Dictionary<Guid, int>> CopiesAsync(DatabaseContext db, IReadOnlyCollection<MaterialLot> lots, AppDelicare.Model.Option.BusinessRulesOptions rules)
        {
            var result = new Dictionary<Guid, int>();
            var glIds = lots.Where(l => l.GoodsReceiptLineId != null).Select(l => l.GoodsReceiptLineId!.Value).Distinct().ToList();
            var gls = glIds.Count == 0 ? [] : await db.GoodsReceiptLine.AsNoTracking().Where(g => glIds.Contains(g.Id))
                .Select(g => new { g.Id, g.AcceptedQuantity, g.ReceivedQuantity, g.UnitId, g.IngredientId }).ToDictionaryAsync(g => g.Id);
            var ingIds = gls.Values.Select(g => g.IngredientId).Distinct().ToList();
            var ings = ingIds.Count == 0 ? [] : await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
            var unitIds = gls.Values.Select(g => g.UnitId).Distinct().ToList();
            var units = unitIds.Count == 0 ? [] : await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Code);
            int max = Math.Max(1, rules.LotLabel.MaxLabels);
            foreach (var lot in lots)
            {
                decimal? pack = LotPackRules.PackSize(lot.Note);
                if (lot.GoodsReceiptLineId is { } gid && gls.TryGetValue(gid, out var g))
                {
                    decimal qty = g.AcceptedQuantity > 0 ? g.AcceptedQuantity : g.ReceivedQuantity;
                    bool weigh = ReceivingEntry.IsWeigh(ings.GetValueOrDefault(g.IngredientId), units.GetValueOrDefault(g.UnitId), rules.Receiving);
                    result[lot.Id] = LotLabelRenderer.PackCount(qty, weigh, pack, max);
                }
                else
                {
                    result[lot.Id] = 1; // lô sau sơ chế / kho bảo quản: hàng cân, chưa biết số kiện
                }
            }
            return result;
        }
    }
}
