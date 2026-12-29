#nullable enable
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// NAP-1.5 (D-222, làn 2): tồn kho đầu kỳ. Mỗi dòng = 1 lô <c>LO-YYMMDD-TDK-NN</c> (hạn, giá vốn, NCC nếu có) + 1 bút toán nhập qua sổ kho.
    /// Cả đợt chung một số chứng từ GD-. Hàng Đã sơ chế ghi vào mã sơ chế. Hàng thô cần sơ chế khi Prep:Mode = FULL đi tiếp ở Kho hôm nay › Chờ giao sơ chế (<see cref="OpeningPrepRules"/>).
    /// </summary>
    public class MasterImportOpeningStockWriter(IInventoryLedgerService ledger, IDocumentNumberService numbers) : IMasterImportWriter
    {
        public string Table => "22";
        public int Order => 310;
        internal const string LockName = "MasterImport:Opening";

        public async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            if (rows.Rows.Count == 0) return null;
            var db = context.Db;
            await DbLocks.AcquireAsync(db, LockName);
            if (await db.InventoryTransaction.AsNoTracking().AnyAsync(t => !t.IsDeleted && t.ReferenceType == InventoryOpeningRules.ReferenceType))
            {
                return "Tồn kho đầu kỳ đã nạp trước đó, không nạp thêm lần nữa. Cần sửa số thì lập phiếu kiểm kê hoặc điều chỉnh tồn.";
            }
            static string Up(string? s) => (s ?? string.Empty).Trim().ToUpperInvariant();
            static Dictionary<string, T> ByCode<T>(IEnumerable<T> list, Func<T, string?> code) => list.Where(x => !string.IsNullOrWhiteSpace(code(x))).GroupBy(x => Up(code(x))).ToDictionary(g => g.Key, g => g.First());
            var warehouses = ByCode(await db.Warehouse.AsNoTracking().Where(x => !x.IsDeleted).ToListAsync(), x => x.Code);
            var suppliers = ByCode(await db.Supplier.AsNoTracking().Where(x => !x.IsDeleted).ToListAsync(), x => x.Code);
            var all = await db.Ingredient.AsNoTracking().Where(x => !x.IsDeleted).ToListAsync();
            var ingredients = ByCode(all, x => x.Code);
            var prepped = all.Where(i => i.ProcessState == IngredientService.ProcessStates.Prepped && i.SourceIngredientId != null).GroupBy(i => i.SourceIngredientId!.Value).ToDictionary(g => g.Key, g => g.First());

            string number = await numbers.NextAsync(DocumentKind.InventoryTransaction, context.Now.Date);
            foreach (var r in rows.Rows)
            {
                string? code = r.Text("Mã nguyên liệu");
                if (!warehouses.TryGetValue(Up(r.Text("Mã kho")), out var wh)) return $"Tồn kho đầu kỳ, dòng {r.Row}: không có kho {r.Text("Mã kho")}.";
                if (!ingredients.TryGetValue(Up(code), out var ing)) return $"Tồn kho đầu kỳ, dòng {r.Row}: không có nguyên liệu {code}.";
                Supplier? sup = null;
                if (r.Text("Mã NCC") is { Length: > 0 } sc && !suppliers.TryGetValue(Up(sc), out sup)) return $"Tồn kho đầu kỳ, dòng {r.Row}: không có nhà cung cấp {sc}.";
                if (Up(r.Text("Dạng hàng")) == IngredientService.ProcessStates.Prepped && ing.ProcessState != IngredientService.ProcessStates.Prepped)
                {
                    if (!prepped.TryGetValue(ing.Id, out var form)) return $"Tồn kho đầu kỳ, dòng {r.Row}: {code} chưa có mã sơ chế.";
                    ing = form;
                }
                if ((ing.BaseUnitId ?? ing.BaseUomId) is not { } unit) return $"Tồn kho đầu kỳ, dòng {r.Row}: {code} chưa có đơn vị kho.";
                if (r.Number("Số lượng") is not > 0m) return $"Tồn kho đầu kỳ, dòng {r.Row}: số lượng phải lớn hơn 0.";

                DateTime received = (r.Date("Ngày nhập") ?? context.Now).Date;
                decimal cost = r.Number("Giá vốn / ĐVT kho (đ)") ?? 0m;
                string lotNo = await numbers.NextAsync(DocumentKind.MaterialLot, received, "TDK");
                var lot = new MaterialLot
                {
                    Id = Guid.NewGuid(), LotNumber = lotNo, LotNo = lotNo, IngredientId = ing.Id, SupplierId = sup?.Id, ReceivedDate = received, ExpiryDate = r.Date("Hạn dùng"),
                    UnitCost = cost, QcStatus = LotQcStatus.Dat, QualityStatus = LotQcStatus.Dat, Status = MaterialLotStatus.Available, Note = "Tồn kho đầu kỳ",
                };
                context.UnitOfWork.MaterialLotRepository.Add(lot);
                await context.UnitOfWork.MaterialLotRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                await ledger.PostAsync(new InventoryPostRequest
                {
                    TransactionType = "RECEIPT", TransactionNumber = number, WarehouseId = wh.Id, IngredientId = ing.Id, MaterialLotId = lot.Id, UnitId = unit,
                    QuantityIn = r.Number("Số lượng")!.Value, UnitCost = cost, ReferenceType = InventoryOpeningRules.ReferenceType, ReferenceId = context.BatchId,
                    TransactionDate = context.Now, Note = "Tồn kho đầu kỳ",
                });
                context.Inserted++;
            }
            return null;
        }
    }

    /// <summary>
    /// NAP-1.5: khay, hộp đầu kỳ. Để trống khách = đang ở bếp (AVAILABLE). Có khách = khách đang giữ (OUT), kèm 1 dòng cân sổ bếp mỗi loại:
    /// số ở bếp = AVAILABLE − OUT nên thiếu dòng này thì số bếp bị trừ mất phần khách giữ.
    /// </summary>
    public class MasterImportOpeningTrayWriter(ICurrentActor currentActor) : IMasterImportWriter
    {
        public string Table => "23";
        public int Order => 320;

        public async Task<string?> WriteAsync(MasterImportContext context, MasterImportTableRows rows)
        {
            if (rows.Rows.Count == 0) return null;
            var db = context.Db;
            await DbLocks.AcquireAsync(db, MasterImportOpeningStockWriter.LockName);
            if (await db.PackagingLedger.AsNoTracking().AnyAsync(l => !l.IsDeleted && l.ReferenceNo != null && l.ReferenceNo.StartsWith(InventoryOpeningRules.TrayPrefix)))
            {
                return "Khay, hộp đầu kỳ đã nạp trước đó, không nạp thêm lần nữa. Cần sửa số thì khai tồn ở sổ khay hộp.";
            }
            var customers = (await db.Customer.AsNoTracking().Where(c => !c.IsDeleted && c.Code != null).Select(c => new { c.Id, c.Code }).ToListAsync())
                .GroupBy(c => c.Code!.Trim().ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First().Id);
            var actor = currentActor.RequireActor();
            string no = InventoryOpeningRules.TrayReference(context.BatchId);
            var held = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var r in rows.Rows)
            {
                if (r.Text("Loại khay / hộp") is not { Length: > 0 } type) return $"Khay, hộp, dòng {r.Row}: thiếu loại khay / hộp.";
                if (r.Number("Số lượng") is not > 0m) return $"Khay, hộp, dòng {r.Row}: số lượng phải lớn hơn 0.";
                decimal qty = r.Number("Số lượng")!.Value;
                Guid? customer = null;
                if (r.Text("Mã khách đang giữ") is { Length: > 0 } code)
                {
                    if (!customers.TryGetValue(code.Trim().ToUpperInvariant(), out var id)) return $"Khay, hộp, dòng {r.Row}: không có khách {code}.";
                    customer = id;
                    held[type] = held.GetValueOrDefault(type) + qty;
                }
                string note = "Tồn đầu kỳ" + (r.Text("Ghi chú") is { Length: > 0 } n ? ": " + n : string.Empty);
                PackagingRules.Add(context.UnitOfWork, actor, context.Now, customer == null ? PackagingTransactionType.Available : PackagingTransactionType.Out, type, qty, null, customer, PackagingCondition.Good, note, no);
                context.Inserted++;
            }
            foreach (var (type, qty) in held)
            {
                PackagingRules.Add(context.UnitOfWork, actor, context.Now, PackagingTransactionType.Available, type, qty, null, null, PackagingCondition.Good,
                    "Tồn đầu kỳ: cân sổ bếp cho số khay khách đang giữ", no + InventoryOpeningRules.TrayOffsetSuffix);
            }
            await context.UnitOfWork.PackagingLedgerRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
            return null;
        }
    }
}
