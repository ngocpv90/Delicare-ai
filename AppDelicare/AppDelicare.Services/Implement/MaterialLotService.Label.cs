#nullable enable
using AppDelicare.Data.Interface;
using System.Globalization;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// LOT-TAG-1 (D-152 c, d, e): mã lô trên tem = MaterialLot.LotNumber (LO-yymmdd-&lt;NL&gt;-NN, sẵn có – không thêm cột).
    /// QR chứa link &lt;BaseUrl&gt;/l/&lt;mã lô&gt;; máy quét cầm tay "gõ" nguyên link vào ô đang chọn → <see cref="Parse"/> tách lấy mã.
    /// </summary>
    public static class LotCodeRules
    {
        /// <summary>Mã lô từ chữ quét: link ".../l/&lt;mã&gt;" (có / không query), "#/quan-tri/l/&lt;mã&gt;" hoặc chính mã. Rỗng → null.</summary>
        public static string? Parse(string? scanned)
        {
            string text = (scanned ?? string.Empty).Trim();
            if (text.Length == 0 || text.Length > 600)
            {
                return null;
            }
            int at = text.LastIndexOf("/l/", StringComparison.OrdinalIgnoreCase);
            if (at >= 0)
            {
                text = text[(at + 3)..];
                int cut = text.IndexOfAny(['?', '#', '/']);
                if (cut >= 0)
                {
                    text = text[..cut];
                }
                try { text = Uri.UnescapeDataString(text); } catch (UriFormatException) { /* giữ nguyên */ }
            }
            text = text.Trim();
            return text.Length is 0 or > 100 ? null : text;
        }

        /// <summary>
        /// Tìm lô theo mã (không phân biệt hoa thường) hoặc Id. Mã trùng (dữ liệu cũ / DEMO) → ưu tiên lô còn tồn, rồi lô mới nhất.
        /// </summary>
        public static async Task<MaterialLot?> FindAsync(DatabaseContext db, string? scanned)
        {
            string? code = Parse(scanned);
            if (code == null)
            {
                return null;
            }
            if (Guid.TryParse(code, out var id))
            {
                return await db.MaterialLot.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id && !l.IsDeleted);
            }
            string upper = code.ToUpperInvariant();
            var lots = await db.MaterialLot.AsNoTracking()
                .Where(l => !l.IsDeleted && ((l.LotNumber != null && l.LotNumber.ToUpper() == upper) || (l.LotNumber == null && l.LotNo != null && l.LotNo.ToUpper() == upper)))
                .OrderByDescending(l => l.CreatedDate).Take(20).ToListAsync();
            if (lots.Count <= 1)
            {
                return lots.FirstOrDefault();
            }
            var ids = lots.Select(l => l.Id).ToList();
            var stocked = await db.InventoryBalance.AsNoTracking()
                .Where(b => !b.IsDeleted && b.MaterialLotId != null && ids.Contains(b.MaterialLotId.Value) && b.OnHandQuantity > 0)
                .Select(b => b.MaterialLotId!.Value).Distinct().ToListAsync();
            return lots.FirstOrDefault(l => stocked.Contains(l.Id)) ?? lots[0];
        }

        public static string LotNumberOf(MaterialLot lot) => lot.LotNumber ?? lot.LotNo ?? lot.Id.ToString("N")[..8];

        /// <summary>Link trong QR. <paramref name="baseUrl"/> rỗng → link tương đối "/l/&lt;mã&gt;" (máy quét vẫn đọc được mã).</summary>
        public static string Link(string? baseUrl, string lotNumber)
            => (baseUrl ?? string.Empty).Trim().TrimEnd('/') + "/l/" + Uri.EscapeDataString(lotNumber);

        /// <summary>Chỉ nhận http(s)://host[:port][/đường dẫn] – không nhận chuỗi lạ từ trình duyệt.</summary>
        public static string? CleanBaseUrl(string? url)
        {
            string t = (url ?? string.Empty).Trim();
            if (t.Length == 0 || t.Length > 200 || !Uri.TryCreate(t, UriKind.Absolute, out var u) || (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps))
            {
                return null;
            }
            return (u.GetLeftPart(UriPartial.Path)).TrimEnd('/');
        }
    }

    public partial class MaterialLotService
    {
        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

        /// <summary>LOT-TAG-1: tra lô theo mã / link QR – mở trang chi tiết lô (/l/&lt;mã&gt;) và ô quét (xuất / chuyển kho).</summary>
        public async Task<IResult<LotCodeModel>> GetByCode(string? code)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var lot = await LotCodeRules.FindAsync(db, code);
                if (lot == null)
                {
                    return Result<LotCodeModel>.Fail($"Không tìm thấy lô \"{LotCodeRules.Parse(code) ?? code?.Trim()}\"");
                }
                var ing = await db.Ingredient.AsNoTracking().Where(i => i.Id == lot.IngredientId)
                    .Select(i => new { i.Code, i.Name, UnitId = i.BaseUnitId ?? i.BaseUomId }).FirstOrDefaultAsync();
                string? unitName = ing?.UnitId == null ? null
                    : await db.UnitMeasure.AsNoTracking().Where(u => u.Id == ing.UnitId).Select(u => u.Name).FirstOrDefaultAsync();
                var rows = await InventoryLotRules.LoadAsync(db, _clock.Today, _rules.ExpiringLotDays, materialLotId: lot.Id, prepFull: _rules.Prep.IsFull, fullSince: _rules.Prep.FullSince, issueRules: _rules.Issue);
                return Result<LotCodeModel>.Success(new LotCodeModel
                {
                    Id = lot.Id, LotNumber = LotCodeRules.LotNumberOf(lot), IngredientId = lot.IngredientId,
                    IngredientCode = ing?.Code, IngredientName = ing?.Name, UnitName = unitName,
                    ExpiryDate = lot.ExpiryDate, Status = lot.Status, BlockReason = InventoryLotRules.BlockReason(lot, _clock.Today),
                    ListBalance = [.. rows.Where(r => r.OnHandQuantity != 0).Select(r => new LotCodeBalanceModel
                    {
                        WarehouseId = r.WarehouseId, WarehouseName = r.WarehouseName, StorageLocationId = r.StorageLocationId, StorageLocationName = r.StorageLocationName,
                        AvailableQuantity = r.AvailableQuantity, OnHandQuantity = r.OnHandQuantity,
                    })],
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetByCode: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>LOT-TAG-1 (D-152 c, d): dựng nội dung tem (không ghi DB).</summary>
        public async Task<IResult<List<LotLabelModel>>> GetLabels(LotLabelRequest request)
        {
            var items = (request?.ListItem ?? []).Where(i => i.MaterialLotId != Guid.Empty).ToList();
            int max = Math.Max(1, _rules.LotLabel.MaxLabels);
            if (items.Count == 0)
            {
                return Result<List<LotLabelModel>>.Fail("Chọn ít nhất 1 lô để in tem");
            }
            if (items.Any(i => i.Copies < 1 || i.Copies > max) || items.Sum(i => (long)i.Copies) > max)
            {
                return Result<List<LotLabelModel>>.Fail($"Số tem mỗi lần in từ 1 đến {max}");
            }
            var db = _unitOfWork.DbContext;
            var ids = items.Select(i => i.MaterialLotId).Distinct().ToList();
            var lots = await db.MaterialLot.AsNoTracking().Where(l => ids.Contains(l.Id) && !l.IsDeleted).ToDictionaryAsync(l => l.Id);
            if (lots.Count != ids.Count)
            {
                return Result<List<LotLabelModel>>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
            }
            var ingIds = lots.Values.Select(l => l.IngredientId).Distinct().ToList();
            var ingredients = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id))
                .Select(i => new { i.Id, i.Code, i.Name, i.StorageType, UnitId = i.BaseUnitId ?? i.BaseUomId }).ToDictionaryAsync(i => i.Id);
            var grLineIds = lots.Values.Where(l => l.GoodsReceiptLineId != null).Select(l => l.GoodsReceiptLineId!.Value).Distinct().ToList();
            var grLines = await db.GoodsReceiptLine.AsNoTracking().Where(g => grLineIds.Contains(g.Id))
                .Select(g => new { g.Id, g.GoodsReceiptId, g.AcceptedQuantity, g.ReceivedQuantity, g.UnitId }).ToDictionaryAsync(g => g.Id);
            var receiptIds = grLines.Values.Select(g => g.GoodsReceiptId).Distinct().ToList();
            var receiptSuppliers = await db.GoodsReceipt.AsNoTracking().Where(r => receiptIds.Contains(r.Id))
                .Select(r => new { r.Id, r.SupplierId }).ToDictionaryAsync(r => r.Id, r => r.SupplierId);
            var supplierOf = lots.Values.ToDictionary(l => l.Id, l => l.SupplierId
                ?? (l.GoodsReceiptLineId is { } gl && grLines.TryGetValue(gl, out var g) ? receiptSuppliers.GetValueOrDefault(g.GoodsReceiptId) : null));
            var supIds = supplierOf.Values.Where(s => s != null).Select(s => s!.Value).Distinct().ToList();
            var suppliers = await db.Supplier.AsNoTracking().Where(s => supIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
            // KHO-3 (D-182 h): lô sau sơ chế gộp nhiều NCC → tem "NCC chính +n NCC" (truy xuất đủ theo dòng phiếu sơ chế).
            var prepSupplierCount = await (from po in db.PrepOrder.AsNoTracking()
                                           join pl in db.PrepOrderLine.AsNoTracking() on po.Id equals pl.PrepOrderId
                                           where !po.IsDeleted && !pl.IsDeleted && po.OutputLotId != null && ids.Contains(po.OutputLotId.Value) && pl.SupplierId != null
                                           group pl.SupplierId by po.OutputLotId!.Value into g
                                           select new { LotId = g.Key, N = g.Distinct().Count() }).ToDictionaryAsync(x => x.LotId, x => x.N);
            var balances = await db.InventoryBalance.AsNoTracking()
                .Where(b => !b.IsDeleted && b.MaterialLotId != null && ids.Contains(b.MaterialLotId.Value))
                .Select(b => new { LotId = b.MaterialLotId!.Value, b.StorageLocationId, b.OnHandQuantity, b.UnitId }).ToListAsync();
            var locIds = balances.Where(b => b.StorageLocationId != null).Select(b => b.StorageLocationId!.Value).Distinct().ToList();
            var locations = await db.StorageLocation.AsNoTracking().Where(s => locIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name ?? s.Code);
            var unitIds = grLines.Values.Select(g => g.UnitId).Concat(ingredients.Values.Where(i => i.UnitId != null).Select(i => i.UnitId!.Value))
                .Concat(balances.Select(b => b.UnitId)).Distinct().ToList();
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
            string? baseUrl = LotCodeRules.CleanBaseUrl(_rules.LotLabel.BaseUrl) ?? LotCodeRules.CleanBaseUrl(request?.BaseUrl);
            // LOTX-1 (D-197 f): ngày mở bao = lần xuất gần nhất của lô (sổ kho); chưa xuất → hôm nay.
            var openIds = items.Where(i => i.OpenPack).Select(i => i.MaterialLotId).Distinct().ToList();
            var openedAt = openIds.Count == 0 ? [] : (await db.InventoryTransaction.AsNoTracking()
                    .Where(t => !t.IsDeleted && t.MaterialLotId != null && openIds.Contains(t.MaterialLotId.Value) && t.QuantityOut > 0)
                    .GroupBy(t => t.MaterialLotId!.Value).Select(g => new { Lot = g.Key, At = g.Max(t => t.TransactionDate) }).ToListAsync())
                .ToDictionary(x => x.Lot, x => x.At);

            var labels = new List<LotLabelModel>();
            foreach (var item in items)
            {
                var lot = lots[item.MaterialLotId];
                var ing = ingredients.GetValueOrDefault(lot.IngredientId);
                var gr = lot.GoodsReceiptLineId is { } glId ? grLines.GetValueOrDefault(glId) : null;
                var stock = balances.Where(b => b.LotId == lot.Id).ToList();
                decimal qty = gr != null ? (gr.AcceptedQuantity > 0 ? gr.AcceptedQuantity : gr.ReceivedQuantity) : stock.Sum(b => b.OnHandQuantity);
                Guid? unitId = gr?.UnitId ?? stock.FirstOrDefault()?.UnitId ?? ing?.UnitId;
                string unit = unitId is { } u ? units.GetValueOrDefault(u) ?? string.Empty : string.Empty;
                // LOTX-1 (D-197 f): "~x / kiện (lúc nhập)" – không hiểu nhầm là số còn lại; số / kiện: thẻ đã ghi ở lô, hoặc số nhận ÷ số tem lần in này.
                decimal? known = LotPackRules.PackSize(lot.Note);
                decimal? pack = known ?? (item.Copies > 1 && qty > 0 ? Math.Round(qty / item.Copies, 3) : null);
                string? qtyText = item.OpenPack ? null
                    : pack is { } p && (known != null || item.Copies > 1) ? $"~{Qty(p)} {unit} / kiện (lúc nhập)".Trim()
                    : qty <= 0 ? null : $"{Qty(qty)} {unit}".Trim();
                string? openText = item.OpenPack ? $"BAO DỞ – mở ngày {(openedAt.TryGetValue(lot.Id, out var oa) ? oa : _clock.Now):dd/MM}" : null;
                var place = stock.Where(b => b.OnHandQuantity > 0 && b.StorageLocationId != null).OrderByDescending(b => b.OnHandQuantity).FirstOrDefault();
                string number = LotCodeRules.LotNumberOf(lot);
                for (int c = 1; c <= (item.OpenPack ? 1 : item.Copies); c++) // LOTX-1: tem bao dở – 1 tem
                {
                    labels.Add(new LotLabelModel
                    {
                        MaterialLotId = lot.Id, LotNumber = number, Link = LotCodeRules.Link(baseUrl, number),
                        IngredientCode = ing?.Code, IngredientName = ing?.Name,
                        SupplierName = (supplierOf.GetValueOrDefault(lot.Id) is { } sid ? suppliers.GetValueOrDefault(sid) : null) is { } sn && prepSupplierCount.GetValueOrDefault(lot.Id) > 1 ? $"{sn} +{prepSupplierCount[lot.Id] - 1} NCC" : (supplierOf.GetValueOrDefault(lot.Id) is { } sid2 ? suppliers.GetValueOrDefault(sid2) : null),
                        ReceivedDate = lot.ReceivedDate ?? lot.CreatedDate, ExpiryDate = lot.ExpiryDate, QuantityText = qtyText,
                        StorageType = ing?.StorageType, StorageName = LotLabelRenderer.ZoneName(ing?.StorageType),
                        LocationName = place?.StorageLocationId is { } lid ? locations.GetValueOrDefault(lid) : null,
                        UseFirst = lot.UseFirst,
                        CopyNo = c, Copies = item.OpenPack ? 1 : item.Copies,
                        OpenPackText = openText,
                        PackQuantity = item.OpenPack || known != null ? null : pack,
                    });
                }
            }
            return Result<List<LotLabelModel>>.Success(labels, ConstantHelper.Message.GetAllSuccessfully);
        }

        /// <summary>LOT-TAG-1 (D-152 c, d): PDF tem lô (mỗi tem 1 trang 50 × 30 mm) cho máy in nhiệt.</summary>
        public async Task<IResult<FileContentModel>> PrintLabels(LotLabelRequest request)
        {
            try
            {
                var labels = await GetLabels(request);
                if (labels.ResponseCode != 200 || labels.Data == null)
                {
                    return Result<FileContentModel>.Fail(labels.ResponseMessage);
                }
                // KHO-2.3 (D-164 k): in xong ghi đã in (lần đầu) + cộng số tem – lô rời khỏi "Chờ in tem".
                // XNK-1.6 (D-218 n): MarkPrinted = false → chỉ tạo PDF; ghi "Đã in" khi người dùng xác nhận tem ra đủ (ConfirmLabelsPrinted).
                if (request.MarkPrinted != false)
                {
                    await MarkPrintedAsync(request.ListItem.Where(i => i.MaterialLotId != Guid.Empty), PackSizesOf(labels.Data));
                }
                string name = labels.Data.Select(l => l.LotNumber).Distinct().Count() == 1 ? labels.Data[0].LotNumber : "nhieu-lo";
                return Result<FileContentModel>.Success(new FileContentModel
                {
                    Content = LotLabelRenderer.ToPdf(labels.Data, _rules.LotLabel),
                    ContentType = "application/pdf",
                    FileName = $"tem-lo-{name}-{_clock.Now:yyyyMMddHHmm}.pdf",
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " PrintLabels: ", ex.ToString()));
                throw;
            }
        }

        private static string Qty(decimal value) => value.ToString("#,##0.###", Vi);
    }
}
