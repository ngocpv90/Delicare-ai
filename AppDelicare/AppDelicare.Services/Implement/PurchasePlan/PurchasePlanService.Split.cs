using AppDelicare.Data.Repositories;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using AppDelicare.Model.Request.Custom;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;

namespace AppDelicare.Services.Implement.PurchasePlan
{
    /// <summary>
    /// UI-6.54 (D-149 g, h): đổi / chia nhà cung cấp ngay trên màn Kế hoạch mua.
    /// <list type="bullet">
    /// <item><b>Chỉ lần này</b> (<c>scope = once</c>): lưu phần chia cho (ngày cần, nguyên liệu) – AuditChange <c>PurchasePlanSplit</c>, nhận cả NCC có giá hiệu lực nhưng chưa có tỷ lệ cố định;
    ///   đề nghị có phần chia sửa tay không tự duyệt → Trưởng mua hàng (D-137 c). Đơn mua của kế hoạch <b>chưa gửi NCC</b> (Nháp / Đã duyệt) → hủy và lập lại ngay;
    ///   <b>đã gửi</b> (hoặc đang chờ duyệt) → chặn, báo hủy / từ chối ở màn Đơn mua. Ô đã đến hạn đặt → lập đề nghị ngay ("Lưu và gửi duyệt").</item>
    /// <item><b>Từ nay về sau</b> (<c>scope = always</c>): ghi <c>SupplierMaterial.AllocationPct</c> (dòng giá đang hiệu lực của từng NCC; NCC không chọn → bỏ tỷ lệ) qua
    ///   <see cref="Interface.ISupplierMaterialService.SaveAllocation"/> – cần quyền Sửa Bảng giá NCC (403), ghi AuditChange kèm lý do; đơn đã lập không đổi.</item>
    /// </list>
    /// Kiểm chung: tổng 100 %, lý do bắt buộc, NCC phải có giá còn hiệu lực; dưới mức mua tối thiểu vẫn cho lưu (ghi chú ở phần chia).
    /// </summary>
    public sealed partial class PurchasePlanService
    {
        public const string ScopeOnce = "once";
        public const string ScopeAlways = "always";
        private const string PriceScreen = "scm-supplier-material";

        public async Task<IResult<bool>> OverrideSplit(PurchasePlanOverrideSplitRequest request)
        {
            var db = unitOfWork.DbContext;
            DateTime date = request.NeedDate.Date, today = clock.Today;
            string scope = string.IsNullOrWhiteSpace(request.Scope) ? ScopeOnce : request.Scope.Trim().ToLowerInvariant();
            if (scope is not (ScopeOnce or ScopeAlways))
            {
                return Result<bool>.Fail("Phạm vi chỉ nhận once (chỉ lần này) hoặc always (từ nay về sau)", false);
            }
            if (request.IngredientId == Guid.Empty)
            {
                return Result<bool>.Fail("Chọn nguyên liệu", false);
            }
            if ((request.Pct ?? []).Values.Any(v => v is < 0 or > 100))
            {
                return Result<bool>.Fail("Tỷ lệ mỗi NCC phải từ 0 đến 100%", false);
            }
            var pct = (request.Pct ?? []).Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value);
            if (pct.Count > 0 && Math.Abs(pct.Values.Sum() - 100m) > 0.01m)
            {
                return Result<bool>.Fail($"Tổng tỷ lệ chia phải bằng 100% (đang {pct.Values.Sum():0.##}%)", false);
            }
            if (pct.Count > 0 && string.IsNullOrWhiteSpace(request.Reason))
            {
                return Result<bool>.Fail("Nhập lý do đổi / chia nhà cung cấp", false);
            }
            if (scope == ScopeAlways && pct.Count == 0)
            {
                return Result<bool>.Fail("Chọn tỷ lệ cho ít nhất một NCC (tổng 100%)", false);
            }
            // NCC phải có giá còn hiệu lực trong Bảng giá NCC (ngày cần với "Chỉ lần này", hôm nay với "Từ nay về sau").
            DateTime on = scope == ScopeOnce ? date : today;
            var prices = await db.SupplierMaterial.Where(m => m.IngredientId == request.IngredientId && !m.IsDeleted).ToListAsync();
            var current = CurrentPrices(prices, on);
            var missing = pct.Keys.Where(id => !current.ContainsKey(id)).ToList();
            if (missing.Count > 0)
            {
                var names = await db.Supplier.AsNoTracking().Where(s => missing.Contains(s.Id)).Select(s => s.Name ?? s.Code).ToListAsync();
                return Result<bool>.Fail($"NCC chưa có giá còn hiệu lực cho nguyên liệu này: {string.Join(", ", names.Count > 0 ? names : missing.Select(m => m.ToString()))}", false);
            }
            return scope == ScopeAlways ? await SaveAlwaysAsync(request, pct, prices, current) : await SaveOnceAsync(request, pct, date, today);
        }

        /// <summary>Dòng giá đang hiệu lực của từng NCC tại ngày <paramref name="on"/> (Active, phủ ngày, mới nhất) – cùng quy tắc <see cref="SupplierPick"/>.</summary>
        private static Dictionary<Guid, SupplierMaterial> CurrentPrices(IEnumerable<SupplierMaterial> prices, DateTime on)
            => prices.Where(p => p.Status is null or "Active" && p.UnitPrice > 0 && (p.EffectiveFrom == null || p.EffectiveFrom.Value.Date <= on) && (p.EffectiveTo == null || p.EffectiveTo.Value.Date >= on))
                .GroupBy(p => p.SupplierId).ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.EffectiveFrom).First());

        private async Task<IResult<bool>> SaveAlwaysAsync(PurchasePlanOverrideSplitRequest request, Dictionary<Guid, decimal> pct, List<SupplierMaterial> prices, Dictionary<Guid, SupplierMaterial> current)
        {
            var actor = currentActor.RequireActor();
            if (!permissions.IsAllowed(await permissions.GetAsync(actor.UserId), PriceScreen, PermissionAction.Edit))
            {
                return new Result<bool> { ResponseCode = CommonAccess.Forbidden, ResponseMessage = "Lưu tỷ lệ cố định cần quyền Sửa Bảng giá nhà cung cấp – chọn \"Chỉ lần này\" hoặc nhờ người có quyền", Data = false };
            }
            // NCC được chọn: dòng giá hiện hành nhận %, mọi dòng giá khác của nguyên liệu đang có tỷ lệ → bỏ (tổng các dòng hiệu lực = 100).
            var map = new Dictionary<Guid, decimal?>();
            foreach (var (supplierId, v) in pct)
            {
                map[current[supplierId].Id] = v;
            }
            foreach (var p in prices.Where(p => p.AllocationPct != null && !map.ContainsKey(p.Id)))
            {
                map[p.Id] = null;
            }
            var saved = await supplierMaterialService.SaveAllocation(new SupplierMaterialAllocationRequest { IngredientId = request.IngredientId, Pct = map });
            if (saved.ResponseCode != 200)
            {
                return Result<bool>.Fail(saved.ResponseMessage, false);
            }
            var db = unitOfWork.DbContext;
            db.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = request.IngredientId, EntityName = "SupplierMaterialAllocation", Action = "PurchasePlanAlways", CreatedDate = clock.Now, CreatedBy = actor.UserId, IsDeleted = false,
                Changes = JsonConvert.SerializeObject(new { from = "Kế hoạch mua", needDate = request.NeedDate.Date, pct, reason = request.Reason?.Trim() }),
            });
            await db.SaveChangesAsync(AppDelicare.Model.Helper.ConstantHelper.TypeSave.Update);
            return Result<bool>.Success(true, "Đã lưu tỷ lệ cố định vào Bảng giá NCC – áp dụng cho các lần tính sau, đơn đã lập không đổi");
        }

        private async Task<IResult<bool>> SaveOnceAsync(PurchasePlanOverrideSplitRequest request, Dictionary<Guid, decimal> pct, DateTime date, DateTime today)
        {
            var db = unitOfWork.DbContext;
            // Đơn mua của kế hoạch cho (ngày cần, nguyên liệu): đã gửi / đang chờ duyệt → chặn; chưa gửi → hủy và lập lại.
            var (pos, _) = await OrdersAsync(date, date);
            var systemPr = await SystemRequestIdsAsync(pos.Where(p => p.IngredientId == request.IngredientId && p.PrId != null).Select(p => p.PrId!.Value));
            var mine = pos.Where(p => p.IngredientId == request.IngredientId && p.PrId is { } pr && systemPr.Contains(pr)).GroupBy(p => p.PoId).Select(g => g.First()).ToList();
            var sent = mine.Where(p => p.Status is not (PurchaseOrderStatus.Draft or PurchaseOrderStatus.Approved or PurchaseOrderStatus.PendingApproval)).ToList();
            if (sent.Count > 0)
            {
                return Result<bool>.Fail($"Đơn mua {string.Join(", ", sent.Select(p => p.Number))} đã gửi NCC – muốn đổi nhà cung cấp phải hủy đơn ở màn Đơn mua trước", false);
            }
            var waiting = mine.Where(p => p.Status == PurchaseOrderStatus.PendingApproval).ToList();
            if (waiting.Count > 0)
            {
                return Result<bool>.Fail($"Đơn mua {string.Join(", ", waiting.Select(p => p.Number))} đang chờ duyệt – từ chối ở Phê duyệt / màn Đơn mua trước khi đổi nhà cung cấp", false);
            }
            db.AuditChange.Add(new AuditChange
            {
                Id = Guid.NewGuid(), IdChange = SupplierSplit.KeyOf(date, request.IngredientId), EntityName = SupplierSplit.EntityName, Action = pct.Count > 0 ? "Override" : "Reset",
                Changes = JsonConvert.SerializeObject(new SupplierSplit.ManualSplit { Date = date, IngredientId = request.IngredientId, Pct = pct, Reason = request.Reason?.Trim() }),
                CreatedDate = clock.Now, CreatedBy = currentActor.Actor?.UserId, IsDeleted = false,
            });
            await db.SaveChangesAsync(AppDelicare.Model.Helper.ConstantHelper.TypeSave.Update);

            // Hủy đơn chưa gửi (mọi nguyên liệu của đơn đó được lập lại cùng lúc).
            var redo = new HashSet<Guid>();
            var cancelled = new List<string>();
            foreach (var po in mine)
            {
                var c = await purchaseOrderService.Cancel(new PurchaseCancelRequest { Id = po.PoId, Reason = "Đổi / chia NCC trên Kế hoạch mua – " + (request.Reason?.Trim() ?? "về tỷ lệ tính") });
                if (c.ResponseCode != 200)
                {
                    return Result<bool>.Fail($"Đã lưu phần chia nhưng chưa hủy được đơn mua {po.Number}: {c.ResponseMessage}", false);
                }
                cancelled.Add(po.Number ?? string.Empty);
                redo.UnionWith(pos.Where(p => p.PoId == po.PoId).Select(p => p.IngredientId));
            }
            // Lập lại: nguyên liệu của đơn vừa hủy + ô đang sửa nếu đã đến hạn đặt (đề nghị có phần chia sửa tay → Trưởng mua hàng duyệt).
            var (run, error) = await RunCoreAsync(new PurchasePlanRunRequest { OnlyDue = false, NeedDate = date, Note = "Đổi / chia NCC" }, "Đổi NCC",
                (id, cell) => cell.Date.Date == date && (redo.Contains(id) || (id == request.IngredientId && (cell.OrderByDate ?? cell.Date).Date <= today)));
            string tail = error != null ? " – chưa lập lại được đề nghị: " + error
                : run!.Created + run.Updated == 0 ? (pct.Count > 0 ? " – khi đến hạn đặt, đề nghị cần Trưởng mua hàng duyệt" : string.Empty)
                : $" – đã lập {string.Join(", ", run.ListRequestNumber)}" + (run.Submitted > 0 ? " chờ Trưởng mua hàng duyệt" : string.Empty);
            string head = pct.Count > 0 ? $"Đã lưu phần chia NCC ngày {date:dd/MM}" : $"Đã bỏ phần chia sửa tay ngày {date:dd/MM} – về tỷ lệ tính";
            return Result<bool>.Success(true, head + (cancelled.Count > 0 ? $" · đã hủy đơn chưa gửi {string.Join(", ", cancelled)}" : string.Empty) + tail);
        }
    }
}
