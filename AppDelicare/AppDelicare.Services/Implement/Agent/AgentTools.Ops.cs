using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Implement.Agent
{
    /// <summary>AI-10 (D-133): công cụ đọc cho SALES, PROC, LOG, HR (bật ở đợt 2) – mỗi công cụ gọi đúng method Service của màn web tương ứng, quyền Xem màn đó.</summary>
    public static partial class AgentToolRegistry
    {
        private static IEnumerable<AgentToolDef> OpsReadTools() =>
        [
            new AgentToolDef
            {
                Name = "don_hang_ngay", ScreenId = "crm-order", Agents = ["VIVI", "SALES"],
                Description = "Đơn suất ăn của 1 ngày ăn (mặc định ngày mai): theo khách / điểm giao / loại suất, trạng thái (chưa chốt / đã chốt), tổng suất – như màn Đơn hàng theo ngày.",
                InputSchemaJson = Schema(("ngay", "string", "Ngày ăn yyyy-MM-dd (trống = ngày mai)")),
                RunAsync = async (ctx, a) => Data(await Svc<IOrderService>(ctx).GetDay(new OrderDayRequest { MealDate = Date(ctx, a, "ngay", 1) })),
            },
            new AgentToolDef
            {
                Name = "ke_hoach_mua", ScreenId = "scm-requirement", Agents = ["VIVI", "PROC"],
                Description = "Kế hoạch mua 7 ngày theo nhà cung cấp (KHM-1): tiêu đề việc + 3 số (cần gửi NCC / chờ duyệt / NCC chưa xác nhận) + khối NCC × ngày giao (trạng thái, tổng tiền, số mặt hàng, liên hệ, báo giảm, quá giờ chốt, link mở khối) + nguyên liệu phải đặt hôm nay / quá hạn – như màn Kế hoạch mua. Hỏi \"còn NCC nào chưa gửi\" → các khối Chờ gửi NCC.",
                InputSchemaJson = Schema(("tu_ngay", "string", "Từ ngày (trống = hôm nay)")),
                RunAsync = async (ctx, a) =>
                {
                    var b = Data(await Svc<IPurchasePlanService>(ctx).GetBoard(new PurchasePlanBoardRequest { From = Date(ctx, a, "tu_ngay") })) as PurchasePlanBoardModel;
                    return b == null ? null : new
                    {
                        b.Head.Title, b.Head.ToSend, b.Head.ToSendAmount, b.Head.Decrease, b.Head.Pending, b.Head.Unconfirmed, b.Head.MilestoneText,
                        KhoiNcc = b.ListSupplierBlock.Where(k => k.Status != "CONFIRMED").Take(MaxRows(ctx)).Select(k => new
                        {
                            k.SupplierName, k.Date, k.StatusName, k.Total, k.ItemCount, k.Phone, k.IsOverdue, k.IsSupplement, k.Note, k.Link,
                            BaoGiam = k.ListDecrease.Select(x => $"{x.IngredientName} giảm {x.DecreaseQuantity:0.##} {x.UnitName}").ToList(),
                            DonMua = k.ListPurchaseOrderNumber,
                        }).ToList(),
                        b.Kpi, b.DueCount, b.LastRunAt, b.LastRunSummary,
                        ViecCanLam = b.ListRow.SelectMany(r => r.ListCell.Where(c => c.Status is "DUE_TODAY" or "LATE" or "PENDING" or "DRAFT" or "NEED_PICK" or "APPROVED")
                            .Select(c => new { r.IngredientCode, r.IngredientName, r.UnitName, c.Date, c.Quantity, c.StatusName, c.Sub })).Take(MaxRows(ctx)).ToList(),
                    };
                },
            },
            new AgentToolDef
            {
                // SCB-1.5 (D-161 i): chỉ đọc – cùng số với màn Điều hành › Hao hụt & nhà cung cấp.
                Name = "hao_hut_so_che", ScreenId = "dash-waste", Agents = ["VIVI", "PROC", "KITCHEN", "WH"],
                Description = "Hao hụt sơ chế & nhà cung cấp 1 tháng (mặc định tháng này): hao hụt TB (so tháng trước), tiền hao hụt, giao thiếu so phiếu giao NCC, so NCC theo giá thực sau sơ chế (giá mua ÷ (1 − hao hụt)), cảnh báo lệch TB 30 ngày – như màn Hao hụt & nhà cung cấp.",
                InputSchemaJson = Schema(("thang", "string", "Ngày bất kỳ trong tháng yyyy-MM-dd (trống = tháng này)")),
                RunAsync = async (ctx, a) =>
                {
                    var d = Data(await Svc<IWasteReportService>(ctx).GetDashboard(Date(ctx, a, "thang"), null)) as WasteDashboardModel;
                    return d == null ? null : new
                    {
                        Thang = d.Month.ToString("MM/yyyy"), DenNgay = d.ToDate, d.PrepWastePercent, d.PrevPrepWastePercent, d.PrepWasteAmount, d.DeliveryShortAmount, d.DeliveryShortPercent,
                        d.PrepOrderCount, d.MissingWeighCount, SoNcc = d.ListSupplier.Take(MaxRows(ctx)).ToList(), CanhBao = d.ListAlert.Take(MaxRows(ctx)).ToList(),
                    };
                },
            },
            new AgentToolDef
            {
                Name = "chuyen_giao_ngay", ScreenId = "log-route", Agents = ["VIVI", "LOG"],
                Description = "Bảng điều phối giao hàng 1 ngày (mặc định hôm nay): chuyến, xe, tài xế, điểm giao, đơn chưa xếp chuyến – như màn Điều phối giao vận.",
                InputSchemaJson = Schema(("ngay", "string", "Ngày giao yyyy-MM-dd (trống = hôm nay)")),
                RunAsync = async (ctx, a) => Data(await Svc<IDeliveryRouteService>(ctx).GetDispatchBoard(Date(ctx, a, "ngay"))),
            },
            new AgentToolDef
            {
                Name = "cham_cong_ngay", ScreenId = "hr-attendance", Agents = ["VIVI", "HR"],
                Description = "Chấm công 1 ngày (mặc định hôm nay): theo ca – đã vào, chưa vào ca, đi muộn, về sớm, vắng – như màn Chấm công ngày.",
                InputSchemaJson = Schema(("ngay", "string", "Ngày yyyy-MM-dd (trống = hôm nay)")),
                RunAsync = async (ctx, a) => Data(await Svc<IAttendanceEventService>(ctx).GetDayBoard(Date(ctx, a, "ngay"), null, null)),
            },
        ];
    }
}
