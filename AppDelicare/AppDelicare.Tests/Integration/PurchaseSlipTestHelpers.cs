using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Tests.Integration
{
    /// <summary>
    /// PM-1 (D-180): đơn mua chỉ sinh từ phiếu mua đã duyệt – dựng dữ liệu cho test thay chuỗi cũ (gửi duyệt đề nghị 2 cấp → chuyển đơn mua / tạo đơn tay).
    /// </summary>
    public static class PurchaseSlipTestHelpers
    {
        /// <summary>
        /// Dựng yêu cầu duyệt <b>đã gửi từ trước PM-1</b> (đề nghị mua 2 cấp PURCHASE_REQUEST / đơn mua PURCHASE_ORDER): sau D-180 endpoint Submit bị chặn,
        /// nhưng yêu cầu đang chờ vẫn duyệt / từ chối / hủy được qua engine → test engine dựng trạng thái Chờ duyệt + ApprovalRequest bằng service, dưới tên <paramref name="user"/>.
        /// </summary>
        public static async Task<ApprovalRequest> LegacySubmitAsync(this InMemoryApiFactory f, string businessType, Guid businessId, Guid? user = null)
        {
            f.CreateAuthorizedClient().Dispose();
            using var scope = f.Services.CreateScope();
            using var actor = scope.ServiceProvider.GetRequiredService<ICurrentActor>().BeginScope(ActorInfo.ForUser(user ?? InMemoryApiFactory.UserId));
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var db = uow.DbContext;
            if (businessType == "PURCHASE_ORDER")
            {
                (await db.PurchaseOrder.SingleAsync(p => p.Id == businessId)).Status = "PendingApproval";
            }
            else
            {
                (await db.PurchaseRequest.SingleAsync(p => p.Id == businessId)).Status = "PendingApproval";
            }
            await db.SaveChangesAsync();
            var (request, error) = await scope.ServiceProvider.GetRequiredService<IApprovalRequestService>().CreateAsync(businessType, businessId);
            if (request == null)
            {
                throw new InvalidOperationException(error);
            }
            return request;
        }

        /// <summary>1 dòng phiếu: nguyên liệu × ngày giao × số × đơn vị × NCC (NCC phải có giá trong Bảng giá NCC).</summary>
        public record SlipLine(Guid IngredientId, DateTime Day, decimal Quantity, Guid UnitId, Guid SupplierId);

        /// <summary>Danh mục tối thiểu để lập phiếu: đơn vị, nguyên liệu, NCC + giá (ưu tiên). Trả Id theo thứ tự.</summary>
        public static async Task<(Guid Unit, Guid[] Ingredients, Guid[] Suppliers)> SeedPricedAsync(
            this InMemoryApiFactory f, string code, int ingredients, int suppliers, decimal price = 10000m)
        {
            Guid unit = Guid.NewGuid();
            var ings = Enumerable.Range(0, ingredients).Select(_ => Guid.NewGuid()).ToArray();
            var sups = Enumerable.Range(0, suppliers).Select(_ => Guid.NewGuid()).ToArray();
            await f.SeedAsync(db =>
            {
                db.UnitMeasure.Add(new UnitMeasure { Id = unit, Code = "KG-" + code, Name = "kg" });
                for (int i = 0; i < ings.Length; i++)
                {
                    db.Ingredient.Add(new Ingredient { Id = ings[i], Code = $"NL{i}-{code}", Name = $"Nguyên liệu {i} {code}", BaseUnitId = unit });
                }
                for (int s = 0; s < sups.Length; s++)
                {
                    db.Supplier.Add(new Supplier { Id = sups[s], Code = $"NCC{s}-{code}", Name = $"NCC {s} {code}", Status = "Active", Phone = "0900000" + s });
                    foreach (var ing in ings)
                    {
                        db.SupplierMaterial.Add(new SupplierMaterial { Id = Guid.NewGuid(), SupplierId = sups[s], IngredientId = ing, IsPreferred = s == 0, UnitPrice = price, PurchaseUomId = unit, Status = "Active" });
                    }
                }
                return Task.CompletedTask;
            });
            return (unit, ings, sups);
        }

        /// <summary>Lập phiếu mua (PurchaseRequest/CreateSlip) – trả data (chi tiết phiếu: slip, listGroup…).</summary>
        public static async Task<JsonElement> CreateSlipAsync(this HttpClient c, params SlipLine[] lines) => (await c.CreateSlipAsyncRaw(lines)).Ok();

        /// <summary>Lập phiếu, trả kết quả chưa kiểm (test câu lỗi: quá giờ chốt, chưa có giá…).</summary>
        /// <remarks>MH-1.5 (D-217 g): NCC × ngày đã có đơn gửi NCC bắt buộc chọn Gộp / Tách – test cũ (D-152 "đơn bổ sung gửi riêng") gửi sẵn TÁCH cho mọi NCC × ngày
        /// (máy chủ bỏ qua khi không có đơn đã gửi); test gộp / tách gọi API trực tiếp.</remarks>
        public static async Task<LegacyResult> CreateSlipAsyncRaw(this HttpClient c, params SlipLine[] lines)
            => await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchaseRequest/CreateSlip", new
            {
                note = "[DEMO] phiếu mua test",
                listLine = lines.Select(l => new { ingredientId = l.IngredientId, requiredDate = l.Day.ToString("yyyy-MM-dd"), quantity = l.Quantity, unitId = l.UnitId, supplierId = l.SupplierId }),
                listMerge = lines.Select(l => (l.SupplierId, l.Day.Date)).Distinct().Select(x => new { supplierId = x.SupplierId, day = x.Date.ToString("yyyy-MM-dd"), choice = "SPLIT" }),
            }));

        /// <summary>Quyết định phiếu (PurchaseRequest/DecideSlip): keys rỗng = mọi phần còn chờ.</summary>
        public static async Task<LegacyResult> DecideSlipAsync(this HttpClient c, Guid slipId, bool approve, string[]? keys = null, string? reason = null)
            => await LegacyResult.ReadAsync(await c.PostAsJsonAsync("/api/PurchaseRequest/DecideSlip", new { id = slipId, approve, listGroupKey = keys ?? [], reason }));

        /// <summary>Lập phiếu rồi duyệt cả phiếu bằng client admin (môi trường test cho admin tự duyệt) – trả chi tiết phiếu sau duyệt.</summary>
        public static async Task<JsonElement> CreateApprovedSlipAsync(this HttpClient admin, params SlipLine[] lines)
        {
            var slip = await admin.CreateSlipAsync(lines);
            return (await admin.DecideSlipAsync(slip.GetProperty("slip").GetProperty("id").GetGuid(), true)).Ok();
        }

        public static Guid SlipId(this JsonElement detail) => detail.GetProperty("slip").GetProperty("id").GetGuid();

        public static List<JsonElement> Groups(this JsonElement detail) => detail.GetProperty("listGroup").EnumerateArray().ToList();
    }
}
