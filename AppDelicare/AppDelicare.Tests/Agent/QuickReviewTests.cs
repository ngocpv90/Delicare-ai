using System.Text.Json;
using System.Text.Json.Nodes;
using AppDelicare.Services.Implement.Agent;
using FluentAssertions;

namespace AppDelicare.Tests.Agent
{
    /// <summary>
    /// Rà nội dung Hỏi nhanh (anh 2026-11-29): ô nhập phải là tham số thật của công cụ (Truy xuất lô / mẻ từng gửi «tu_khoa» → «Thiếu số lô»),
    /// đếm / tổng không dừng ở Agent:MaxRows (50), số hiển thị kiểu Việt Nam, ô trống xuống cuối khi sắp xếp, đoạn trích không còn ký hiệu markdown.
    /// </summary>
    public class QuickReviewTests
    {
        [Fact]
        public void Every_input_box_is_a_real_tool_parameter()
        {
            var (qs, _) = QuickCatalog.Load(QuickCatalog.Root());
            var errs = new List<string>();
            foreach (var q in qs)
            {
                var tool = AgentToolRegistry.Find(q.Tool);
                if (tool == null) continue;
                var props = JsonDocument.Parse(tool.InputSchemaJson).RootElement.TryGetProperty("properties", out var p) ? p.EnumerateObject().Select(x => x.Name).ToHashSet() : [];
                errs.AddRange(q.Nhap.Keys.Concat(q.Args.Keys).Where(k => !props.Contains(k)).Select(k => $"{q.Id}: «{k}» không phải tham số của {q.Tool}"));
            }
            errs.Should().BeEmpty(string.Join(" ¦ ", errs));
        }

        private static QuickQuestion Q(string id, string tool, QuickView view) => new() { Id = id, Agent = "VIVI", Hoi = id, Tool = tool, View = view };

        [Fact]
        public void Summary_counts_every_row_and_shows_at_most_ShowRows()
        {
            var items = new JsonArray([.. Enumerable.Range(1, 131).Select(i => (JsonNode)new JsonObject { ["complaint"] = new JsonObject { ["complaintNo"] = $"PA-{i:000}" }, ["isOverdue"] = true, ["hoursToDue"] = -5 })]);
            var res = QuickEngine.Render(Q("x-pa", "phan_anh_khach", new QuickView { TieuDe = "Phản ánh", TomTat = "{so_dong} phản ánh · {dem.qua_han=true} quá hạn", Cot = ["Số", "Hạn"] }),
                new JsonObject { ["listItem"] = items }, JsonDocument.Parse("{}").RootElement, new DateTime(2026, 11, 29));
            res.TomTat.Should().Be("131 phản ánh · 131 quá hạn");
            res.TongDong.Should().Be(131);
            res.Dong.Should().HaveCount(QuickEngine.ShowRows);
            res.Dong[0].Should().Equal("PA-001", "quá 5 giờ");
        }

        [Fact]
        public void Numbers_meals_and_empty_cells_read_naturally()
        {
            var plan = new JsonObject { ["viecCanLam"] = new JsonArray(new JsonObject { ["ingredientName"] = "Bánh bao", ["quantity"] = "3322.00", ["unitName"] = "Cái" }) };
            QuickEngine.Render(Q("x-mua", "ke_hoach_mua", new QuickView { TieuDe = "t", Cot = ["Số lượng"] }), plan, JsonDocument.Parse("{}").RootElement, DateTime.Today)
                .Dong[0][0].Should().Be("3.322 Cái");

            var day = new JsonObject { ["listCustomer"] = new JsonArray(new JsonObject { ["customerName"] = "A", ["listRow"] = new JsonArray(new JsonObject { ["listMeal"] = new JsonArray(
                new JsonObject { ["mealType"] = "TRUA", ["quantity"] = 3.000000m }, new JsonObject { ["mealType"] = "TOI", ["quantity"] = 22m }, new JsonObject { ["mealType"] = "DEM", ["quantity"] = 0m }) }) }) };
            QuickEngine.Render(Q("x-don", "don_hang_ngay", new QuickView { TieuDe = "t", Cot = ["Loại suất"] }), day, JsonDocument.Parse("{}").RootElement, DateTime.Today)
                .Dong[0][0].Should().Be("Trưa 3, Tối 22");

            var lack = new JsonObject { ["listItem"] = new JsonArray(
                new JsonObject { ["ingredientName"] = "Sữa", ["orderByDate"] = null }, new JsonObject { ["ingredientName"] = "Bánh", ["orderByDate"] = "2026-11-29" }, new JsonObject { ["ingredientName"] = "Bí", ["orderByDate"] = "2026-11-30" }) };
            QuickEngine.Render(Q("x-thieu", "du_bao_thieu_hut", new QuickView { TieuDe = "t", Cot = ["Nguyên liệu", "Phải đặt trước"], SapXep = "Phải đặt trước tăng dần" }), lack, JsonDocument.Parse("{}").RootElement, DateTime.Today)
                .Dong.Select(r => r[0]).Should().Equal("Bánh", "Bí", "Sữa");
        }

        [Fact]
        public void Expired_lots_are_labelled_and_counted()
        {
            var lots = new JsonArray(
                new JsonObject { ["ingredientName"] = "Thịt", ["daysToExpiry"] = -14, ["isBlocked"] = true, ["lot"] = new JsonObject { ["lotNumber"] = "L1" } },
                new JsonObject { ["ingredientName"] = "Rau", ["daysToExpiry"] = 2, ["lot"] = new JsonObject { ["lotNumber"] = "L2", ["qcStatus"] = "Đạt" } });
            var res = QuickEngine.Render(Q("x-lo", "get_lo_can_date", new QuickView { TieuDe = "t", TomTat = "{so_dong} lô · {dem.het_han=true} đã quá hạn", Cot = ["Số lô", "Trạng thái QC"] }),
                lots, JsonDocument.Parse("{}").RootElement, DateTime.Today);
            res.TomTat.Should().Be("2 lô · 1 đã quá hạn");
            res.Dong[0].Should().Equal("L1", "Đã hết hạn · tạm giữ");
            res.Dong[1].Should().Equal("L2", "Đạt");
        }

        [Fact]
        public void Knowledge_snippet_drops_markdown_and_repeated_title()
        {
            QuickSpecs.Snip("# 05 – Kho\n\n## 1. Bạn là ai\n> **BIZ-2.5 – Phiếu xuất** theo ca\n- Nhóm quyền: `OPS-WH`", "05 – Kho")
                .Should().Be("Bạn là ai · BIZ-2.5 – Phiếu xuất theo ca · Nhóm quyền: OPS-WH");
            QuickSpecs.Snip(new string('a', 300), null)!.Length.Should().Be(158);
        }
    }
}
