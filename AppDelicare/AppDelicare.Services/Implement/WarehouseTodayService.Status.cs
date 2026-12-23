using System.Globalization;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>KHO-3.2 (D-182 i): Tình trạng kho – trả lời 4 câu hỏi từ dữ liệu sẵn có (không lưu thêm).</summary>
    public partial class WarehouseTodayService
    {
        public async Task<IResult<WarehouseStatusModel>> GetStatus()
        {
            try
            {
                var db = unitOfWork.DbContext;
                Guid userId = currentActor.RequireActor().UserId;
                var allowed = await WarehouseScope.AllowedWarehouseIdsAsync(db, userId);
                DateTime now = clock.Now;
                int hours = Math.Max(_rules.KitchenStore.SoonHours, 1) * 3; // PROPOSED – BA/PO CONFIRM: "sắp hết hạn" = trong 3 × KitchenStore:SoonHours giờ tới
                var model = new WarehouseStatusModel { Now = now, ExpiryHours = hours };
                var whs = await db.Warehouse.AsNoTracking().Where(w => !w.IsDeleted).ToDictionaryAsync(w => w.Id, w => w.Name);
                var units = await db.UnitMeasure.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Name);

                // 1. Lô còn tồn hết hạn trong <hours> giờ tới (gồm đã quá hạn).
                DateTime soon = now.AddHours(hours);
                var exp = await (from b in db.InventoryBalance.AsNoTracking()
                                 join l in db.MaterialLot.AsNoTracking() on b.MaterialLotId equals l.Id
                                 join i in db.Ingredient.AsNoTracking() on b.IngredientId equals i.Id
                                 where !b.IsDeleted && !l.IsDeleted && b.OnHandQuantity > 0 && l.ExpiryDate != null && l.ExpiryDate <= soon
                                 select new { b.WarehouseId, l.LotNumber, l.LotNo, i.Name, b.OnHandQuantity, b.UnitId, l.ExpiryDate }).ToListAsync();
                foreach (var g in exp.Where(e => allowed == null || allowed.Contains(e.WarehouseId))
                             .GroupBy(e => new { e.WarehouseId, No = e.LotNumber ?? e.LotNo, e.Name, e.UnitId, e.ExpiryDate }).OrderBy(g => g.Key.ExpiryDate))
                {
                    bool over = g.Key.ExpiryDate <= now;
                    model.ListExpiry.Add(new WarehouseStatusItemModel
                    {
                        Title = $"{g.Key.No} · {g.Key.Name} {Num(g.Sum(x => x.OnHandQuantity))} {units.GetValueOrDefault(g.Key.UnitId)}",
                        Detail = (over ? "đã hết hạn " : "hết ") + g.Key.ExpiryDate!.Value.ToString("HH:mm dd/MM", CultureInfo.InvariantCulture) + " · " + whs.GetValueOrDefault(g.Key.WarehouseId),
                        Tone = over ? "danger" : "warn", At = g.Key.ExpiryDate, Link = "#/scm-inv-balance",
                    });
                }

                // 2. Hàng nhập bị kẹt – lấy từ bảng Kho hôm nay (cột Cần chú ý) + quá hẹn chưa nhận.
                var intake = (await GetIntake(null, null)).Data;
                if (intake != null)
                {
                    foreach (var s in intake.ListSupplier.Where(s => s.OverdueMinutes != null && s.WaitReceiveCount > 0))
                    {
                        model.ListStuck.Add(new WarehouseStatusItemModel { Title = $"Quá giờ hẹn chưa nhận: {s.SupplierName}", Detail = $"{s.WaitReceiveCount} mặt hàng", Tone = "danger", Link = "#/scm-today?tab=rcv" });
                    }
                    foreach (var r in intake.ListRow.Where(r => r.Stage != WarehouseIntakeModel.WaitReceive && r.ListAttention.Count != 0))
                    {
                        model.ListStuck.Add(new WarehouseStatusItemModel
                        {
                            Title = $"{r.ListAttention[0]}: {r.IngredientName}", Detail = $"{Num(r.ReceivedQuantity ?? 0m)} {r.UnitName} · {r.StageName}", Tone = "warn", Link = "#/scm-today?tab=rcv",
                        });
                    }
                    foreach (var r in intake.ListRow.Where(r => r.Stage == WarehouseIntakeModel.WaitPost && r.ListAttention.Count == 0 && !r.QcPending))
                    {
                        model.ListStuck.Add(new WarehouseStatusItemModel { Title = $"Bếp đã cân, chưa nhập kho: {r.IngredientName}", Detail = $"{Num(r.OutputQuantity ?? 0m)} {r.UnitName}", Tone = "warn", Link = "#/scm-today?tab=post" });
                    }
                }

                // 3. Dưới ngưỡng an toàn (quy về mã gốc như MinStockRules) + hẹn giao (đơn mua còn mở) + đang nhập – sơ chế.
                var below = await MinStockRules.LoadAsync(db, allowed, true, _rules, clock.Today);
                if (below.Count != 0)
                {
                    var ids = below.Select(b => b.IngredientId).ToList();
                    var receivable = PurchaseOrderStatus.Receivable.ToList();
                    var poIds = await db.PurchaseOrder.AsNoTracking().Where(p => !p.IsDeleted && p.Status != null && receivable.Contains(p.Status)).Select(p => p.Id).ToListAsync();
                    var incoming = (await ReceivingService.OpenLinesAsync(db, poIds, _rules.Receiving)).Where(l => ids.Contains(l.IngredientId))
                        .GroupBy(l => l.IngredientId).ToDictionary(g => g.Key, g => g.Sum(l => l.Remaining));
                    var inIntake = intake?.ListRow.Where(r => r.Stage is WarehouseIntakeModel.WaitGive or WarehouseIntakeModel.InPrep or WarehouseIntakeModel.WaitPost)
                        .GroupBy(r => r.IngredientId).ToDictionary(g => g.Key, g => g.Sum(r => r.ReceivedQuantity ?? 0m)) ?? [];
                    foreach (var b in below.OrderBy(b => b.MinimumStock <= 0 ? 1m : b.Quantity / b.MinimumStock))
                    {
                        decimal inc = incoming.GetValueOrDefault(b.IngredientId), itk = inIntake.GetValueOrDefault(b.IngredientId);
                        string extra = itk > 0 ? $"đang nhập {Num(itk)}" : inc > 0 ? $"hẹn giao {Num(inc)}" : "chưa có đơn mua";
                        model.ListMinStock.Add(new WarehouseStatusItemModel
                        {
                            Title = b.IngredientName, Detail = $"{Num(b.Quantity)} / {Num(b.MinimumStock)} {b.UnitName} · {extra}",
                            Tone = b.Quantity + inc + itk >= b.MinimumStock ? "warn" : "danger", Link = "#/scm-inv-balance",
                        });
                    }
                }

                // 4. Phiếu sơ chế 7 ngày lệch TB hao hụt + sự cố NCC mở trong 7 ngày.
                DateTime from7 = now.Date.AddDays(-7), avgFrom = now.Date.AddDays(-Math.Max(_rules.Waste.AvgDays, 1));
                var recent = await db.PrepOrder.AsNoTracking().Where(p => !p.IsDeleted && p.Status == PrepOrderStatus.Posted && p.PrepDate >= from7 && p.WastePercent != null).ToListAsync();
                if (recent.Count != 0)
                {
                    var ingIds = recent.Select(p => p.IngredientId).Distinct().ToList();
                    var hist = await db.PrepOrder.AsNoTracking().Where(p => !p.IsDeleted && p.Status == PrepOrderStatus.Posted && ingIds.Contains(p.IngredientId) && p.PrepDate >= avgFrom
                            && p.InputQuantity > 0 && p.OutputQuantity != null)
                        .GroupBy(p => p.IngredientId).Select(g => new { g.Key, In = g.Sum(p => p.InputQuantity!.Value), Out = g.Sum(p => p.OutputQuantity!.Value) }).ToDictionaryAsync(x => x.Key);
                    var names = await db.Ingredient.AsNoTracking().Where(i => ingIds.Contains(i.Id) || recent.Select(p => p.PreppedIngredientId).Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name);
                    foreach (var p in recent)
                    {
                        if (!hist.TryGetValue(p.IngredientId, out var h) || h.In <= 0) continue;
                        decimal avg = Math.Round((h.In - h.Out) / h.In * 100m, 1);
                        if (Math.Abs(p.WastePercent!.Value - avg) <= _rules.Waste.AlertDeltaPct) continue;
                        model.ListWaste.Add(new WarehouseStatusItemModel
                        {
                            Title = $"{p.PrepOrderNumber} · {names.GetValueOrDefault(p.PreppedIngredientId ?? p.IngredientId)}",
                            Detail = $"{Num(Math.Round(p.WastePercent.Value, 1))} % (TB {Num(avg)} %)", Tone = "warn", Link = "#/scm-today?tab=prep", At = p.PostedAt,
                        });
                    }
                }
                model.SupplierIssueCount7 = await db.SupplierIssue.AsNoTracking().CountAsync(i => !i.IsDeleted && i.CreatedDate >= from7);

                // 5. KHO-3.7 (D-186 d): người nhận có cân thật không – nhật ký cách nhập 7 ngày (phiếu nhập không hủy), chỉ dòng hàng cân.
                var logs = await (from a in db.AuditChange.AsNoTracking()
                                  join l in db.GoodsReceiptLine.AsNoTracking() on a.IdChange equals l.Id
                                  join r in db.GoodsReceipt.AsNoTracking() on l.GoodsReceiptId equals r.Id
                                  where !a.IsDeleted && a.EntityName == ReceivingEntry.Entity && a.Action == ReceivingEntry.Action && a.CreatedDate >= from7
                                        && !r.IsDeleted && r.Status != GoodsReceiptStatus.Cancelled && (allowed == null || allowed.Contains(r.WarehouseId))
                                  select new { l.Id, a.CreatedBy, a.Changes }).ToListAsync();
                var entries = logs.Select(x => ReceivingEntry.Parse(x.Id, x.CreatedBy, x.Changes)).Where(e => e is { Weigh: true }).Select(e => e!).ToList();
                if (entries.Count != 0)
                {
                    var rcv = _rules.Receiving;
                    var who = entries.Where(e => e.UserId != null).Select(e => e.UserId!.Value).Distinct().ToList();
                    var names = await (from u in db.User.AsNoTracking()
                                       join p in db.Person.AsNoTracking() on u.PersonId equals p.Id into pp
                                       from p in pp.DefaultIfEmpty()
                                       where who.Contains(u.Id)
                                       select new { u.Id, Name = p != null && p.FullName != null ? p.FullName : u.UserName }).ToDictionaryAsync(x => x.Id, x => x.Name);
                    foreach (var g in entries.GroupBy(e => e.UserId))
                    {
                        int total = g.Count(), confirmed = g.Count(e => e.Method == ReceivingEntry.Confirmed);
                        var spots = g.Where(e => e.Method == ReceivingEntry.Spot && e.Expected > 0).ToList();
                        decimal confirmPct = Math.Round(confirmed * 100m / total, 0);
                        decimal? spotDiff = spots.Count == 0 ? null : Math.Round(spots.Average(e => Math.Abs(e.Received - e.Expected) / e.Expected * 100m), 1);
                        bool suspect = spots.Count >= rcv.SuspectMinSpot && spotDiff >= rcv.SuspectSpotDiffPct && confirmPct >= rcv.SuspectConfirmPct;
                        model.ListWeighing.Add(new WarehouseStatusItemModel
                        {
                            Title = (g.Key is { } uid ? names.GetValueOrDefault(uid) : null) ?? "Không rõ người nhận",
                            Detail = $"{total} dòng hàng cân · {Num(confirmPct)} % xác nhận theo đặt · "
                                     + (spotDiff is { } sd ? $"Cân thật lệch TB {Num(sd)} % ({spots.Count} dòng)" : "chưa có dòng Cân thật"),
                            Tone = suspect ? "danger" : "ok", Link = "#/scm-docs",
                        });
                    }
                    model.ListWeighing = [.. model.ListWeighing.OrderBy(i => i.Tone == "danger" ? 0 : 1).ThenBy(i => i.Title)];
                }
                return Result<WarehouseStatusModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetStatus: ", ex.ToString()));
                throw;
            }
        }
    }
}
