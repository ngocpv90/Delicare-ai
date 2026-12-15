using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Interface;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using UglyToad.PdfPig;

namespace AppDelicare.Tests.Inventory
{
    /// <summary>
    /// LOT-TAG-1 (D-152 c–g): tem lô (PDF 50 × 30 mm, QR link /l/&lt;mã lô&gt;), tra lô theo mã / link quét, quét tem trên phiếu xuất Nháp
    /// (xác nhận lô · đổi lô lệch FEFO cần lý do · tách dòng · chặn lô hết hạn / khác nguyên liệu), cảnh báo ghi sổ khi chưa quét, quét khi kiểm kê.
    /// Hôm nay (đồng hồ test) = 08/12/2026.
    /// </summary>
    public class LotTagTests : IClassFixture<InMemoryApiFactory>
    {
        private static readonly DateTime Today = new(2026, 12, 8);
        private readonly InMemoryApiFactory _factory;

        public LotTagTests(InMemoryApiFactory factory)
        {
            _factory = factory;
            _factory.Clock.FixedNow = Today.AddHours(10);
        }

        private sealed record Lot(string Name, int ExpiryInDays, decimal Quantity);

        private sealed record Scenario(Guid Warehouse, Guid Ingredient, Dictionary<string, Guid> Lots);

        private async Task<Scenario> SeedAsync(string code, string storageType, params Lot[] lots)
        {
            Guid warehouse = Guid.NewGuid(), unit = Guid.NewGuid(), ingredient = Guid.NewGuid(), location = Guid.NewGuid();
            var ids = lots.ToDictionary(l => l.Name, _ => Guid.NewGuid());
            await _factory.SeedAsync(async db =>
            {
                db.Warehouse.Add(new Warehouse { Id = warehouse, Code = code, Name = "Kho " + code, Status = "Active" });
                db.StorageLocation.Add(new StorageLocation { Id = location, WarehouseId = warehouse, Code = "K-" + code, Name = "Kệ A1-" + code, Status = "Active" });
                db.UnitMeasure.Add(new UnitMeasure { Id = unit, Code = "KG-" + code, Name = "kg" });
                db.Ingredient.Add(new Ingredient { Id = ingredient, Code = "NL-" + code, Name = "Thịt " + code, BaseUnitId = unit, IsExpiryManaged = true, StorageType = storageType });
                var ledger = new InventoryLedgerService(db);
                foreach (var l in lots)
                {
                    db.MaterialLot.Add(new MaterialLot
                    {
                        Id = ids[l.Name], IngredientId = ingredient, LotNumber = l.Name, LotNo = l.Name, ExpiryDate = Today.AddDays(l.ExpiryInDays),
                        ReceivedDate = Today.AddDays(-1), QcStatus = "DAT", QualityStatus = "DAT", Status = "Available", UnitCost = 1000,
                        Note = l.Name.EndsWith("-UF") ? "Nhận có điều kiện" : null, UseFirst = l.Name.EndsWith("-UF"),
                    });
                    await ledger.PostAsync(new InventoryPostRequest
                    {
                        TransactionType = "RECEIPT", TransactionNumber = "NK-" + l.Name, WarehouseId = warehouse, StorageLocationId = location, IngredientId = ingredient,
                        MaterialLotId = ids[l.Name], UnitId = unit, QuantityIn = l.Quantity, UnitCost = 1000,
                    });
                }
            });
            return new Scenario(warehouse, ingredient, ids);
        }

        private static async Task<LegacyResult> PostJson(HttpClient c, string url, object body) => await LegacyResult.ReadAsync(await c.PostAsJsonAsync(url, body));

        private static Guid IssueId(JsonElement detail) => detail.GetProperty("materialIssue").GetProperty("id").GetGuid();

        private static List<JsonElement> Lines(JsonElement detail) => [.. detail.GetProperty("listLine").EnumerateArray()];

        private static Task<LegacyResult> Scan(HttpClient c, Guid issueId, string code, string? reason = null, string? note = null)
            => c.PostFormAsync("/api/MaterialIssue/ScanLot", ("Id", issueId), ("Code", code), ("Reason", reason), ("ReasonNote", note));

        [Fact]
        public void Lot_code_parses_qr_links_and_plain_codes()
        {
            LotCodeRules.Parse("https://app.delicare.vn/l/LO-261208-NL01-01").Should().Be("LO-261208-NL01-01");
            LotCodeRules.Parse("http://192.168.1.5:4200/l/LO-1%2F2?src=qr").Should().Be("LO-1/2");
            LotCodeRules.Parse("http://x/#/quan-tri/l/LO-9").Should().Be("LO-9");
            LotCodeRules.Parse("  lo-261208-a  ").Should().Be("lo-261208-a");
            LotCodeRules.Parse("   ").Should().BeNull();
            LotCodeRules.CleanBaseUrl("javascript:alert(1)").Should().BeNull();
            LotCodeRules.CleanBaseUrl("https://app.delicare.vn/?a=1").Should().Be("https://app.delicare.vn");
            // GAP-COL-1: xác nhận lô / lệch FEFO ở cột, ghi chú chỉ còn chữ người dùng (thẻ cũ được gỡ).
            var l1 = new MaterialIssueLine();
            LotScanTags.Mark(l1, "[LO_OK] Ghi chú cũ", "broken", "Bao rách");
            (l1.LotConfirmed, l1.FefoDeviationReason, l1.Note).Should().Be((true, "BROKEN", "Ghi chú cũ · Lệch FEFO: Bao rách"));
            var l2 = new MaterialIssueLine();
            LotScanTags.Mark(l2, null, "NOT_FOUND", null);
            LotScanTags.Deviation(l2).Should().Be("Không tìm thấy lô gợi ý");
            LotScanTags.IsConfirmed(new MaterialIssueLine { Note = "[LO_OK]" }).Should().BeFalse("chỉ đọc cột, không đọc thẻ");
        }

        [Fact]
        public async Task Labels_pdf_has_one_page_per_copy_with_qr_lot_code_expiry_zone_and_use_first()
        {
            var s = await SeedAsync("TEM", "CHILLED", new Lot("LT-TEM-A", 5, 30), new Lot("LT-TEM-UF", 9, 12));
            using var c = _factory.CreateAuthorizedClient();

            var preview = (await PostJson(c, "/api/MaterialLot/GetLabels", new
            {
                baseUrl = "https://app.test/",
                listItem = new object[] { new { materialLotId = s.Lots["LT-TEM-A"], copies = 3 }, new { materialLotId = s.Lots["LT-TEM-UF"], copies = 1 } },
            })).Ok();
            var labels = preview.EnumerateArray().ToList();
            labels.Should().HaveCount(4);
            labels[0].GetProperty("link").GetString().Should().Be("https://app.test/l/LT-TEM-A");
            labels[0].GetProperty("quantityText").GetString().Should().Be("~10 kg / kiện (lúc nhập)", "30 kg ÷ 3 kiện (không có phiếu nhận → theo tồn)");
            labels[0].GetProperty("locationName").GetString().Should().Be("Kệ A1-TEM");
            labels[0].GetProperty("storageName").GetString().Should().Be("MÁT");
            labels[3].GetProperty("useFirst").GetBoolean().Should().BeTrue();

            var response = await c.PostAsJsonAsync("/api/MaterialLot/PrintLabels", new
            {
                baseUrl = "https://app.test",
                listItem = new object[] { new { materialLotId = s.Lots["LT-TEM-A"], copies = 3 }, new { materialLotId = s.Lots["LT-TEM-UF"], copies = 1 } },
            });
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
            using var pdf = PdfDocument.Open(await response.Content.ReadAsByteArrayAsync());
            pdf.NumberOfPages.Should().Be(4, "mỗi kiện 1 tem = 1 trang");
            var page = pdf.GetPage(1);
            page.Width.Should().BeApproximately(50 / 25.4 * 72, 1, "tem 50 mm");
            page.Height.Should().BeApproximately(30 / 25.4 * 72, 1, "tem 30 mm");
            string text = string.Join(" ", page.GetWords().Select(w => w.Text));
            text.Should().Contain("LT-TEM-A").And.Contain("Thịt").And.Contain("HSD").And.Contain("13/12/2026").And.Contain("MÁT").And.Contain("1/3");
            page.GetImages().Should().NotBeEmpty("có ảnh QR");
            string last = string.Join(" ", pdf.GetPage(4).GetWords().Select(w => w.Text));
            last.Should().Contain("ƯU").And.Contain("TRƯỚC");

            (await PostJson(c, "/api/MaterialLot/GetLabels", new { listItem = new object[] { new { materialLotId = s.Lots["LT-TEM-A"], copies = 501 } } })).Fail("Số tem");
            (await PostJson(c, "/api/MaterialLot/GetLabels", new { listItem = Array.Empty<object>() })).Fail("ít nhất 1 lô");
        }

        [Fact]
        public async Task Get_by_code_accepts_scanned_link_and_reports_locations()
        {
            var s = await SeedAsync("CODE", "FROZEN", new Lot("LT-CODE-A", 5, 30), new Lot("LT-CODE-X", -2, 5));
            using var c = _factory.CreateAuthorizedClient();
            var found = (await c.GetResultAsync("/api/MaterialLot/GetByCode?code=" + Uri.EscapeDataString("https://app.test/l/lt-code-a?src=qr"))).Ok();
            found.GetProperty("id").GetGuid().Should().Be(s.Lots["LT-CODE-A"]);
            found.GetProperty("listBalance").EnumerateArray().Single().GetProperty("storageLocationName").GetString().Should().Be("Kệ A1-CODE");
            found.GetProperty("blockReason").ValueKind.Should().Be(JsonValueKind.Null);
            (await c.GetResultAsync("/api/MaterialLot/GetByCode?code=LT-CODE-X")).Ok().GetProperty("blockReason").GetString().Should().Contain("hết hạn");
            (await c.GetResultAsync("/api/MaterialLot/GetByCode?code=KHONG-CO")).Fail("Không tìm thấy lô");
        }

        [Fact]
        public async Task Scanning_on_draft_issue_confirms_swaps_with_reason_splits_and_blocks()
        {
            var s = await SeedAsync("SCAN", "CHILLED", new Lot("LT-S-A", 3, 30), new Lot("LT-S-B", 10, 50), new Lot("LT-S-C", 20, 50), new Lot("LT-S-X", -1, 10));
            var other = await SeedAsync("SCAN2", "DRY", new Lot("LT-S-O", 30, 10));
            using var c = _factory.CreateAuthorizedClient();
            var created = (await PostJson(c, "/api/MaterialIssue/Create", new { warehouseId = s.Warehouse, listLine = new[] { new { ingredientId = s.Ingredient, quantity = 40m } } })).Ok();
            Guid id = IssueId(created);
            Lines(created).Select(l => l.GetProperty("lotNumber").GetString()).Should().Equal("LT-S-A", "LT-S-B");

            // Đúng lô gợi ý (quét cả link) → xác nhận dòng.
            var ok = (await Scan(c, id, "https://app.test/l/LT-S-B")).Ok();
            ok.GetProperty("status").GetString().Should().Be("OK");
            Lines(ok.GetProperty("detail")).Single(l => l.GetProperty("lotNumber").GetString() == "LT-S-B").GetProperty("lotConfirmed").GetBoolean().Should().BeTrue();
            (await Scan(c, id, "LT-S-B")).Ok().GetProperty("message").GetString().Should().Contain("đã xác nhận trước đó", "kiện khác cùng lô");

            // Lô C (hạn muộn) trong khi lô A hạn sớm còn → cần lý do, báo vị trí lô A.
            var need = (await Scan(c, id, "LT-S-C")).Ok();
            need.GetProperty("status").GetString().Should().Be("NEED_REASON");
            need.GetProperty("earlierLotNumber").GetString().Should().Be("LT-S-A");
            need.GetProperty("message").GetString().Should().Contain("Lô LT-S-A hạn 11/12").And.Contain("Kệ A1-SCAN");
            (await Scan(c, id, "LT-S-C", "OTHER", "x")).Fail("ít nhất 3");
            var swapped = (await Scan(c, id, "LT-S-C", "NOT_FOUND")).Ok();
            swapped.GetProperty("status").GetString().Should().Be("OK");
            var lineC = Lines(swapped.GetProperty("detail")).Single(l => l.GetProperty("lotNumber").GetString() == "LT-S-C");
            lineC.GetProperty("quantity").GetDecimal().Should().Be(30);
            lineC.GetProperty("lotConfirmed").GetBoolean().Should().BeTrue();
            lineC.GetProperty("lotDeviation").GetString().Should().Be("Không tìm thấy lô gợi ý");
            lineC.GetProperty("note").GetString().Should().Contain("Đổi lô LT-S-A → LT-S-C").And.NotContain("[LO_OK]");

            (await Scan(c, id, "LT-S-X")).Fail("hết hạn");
            (await Scan(c, id, "LT-S-O")).Fail("không thuộc nguyên liệu");
            (await Scan(c, id, "KHONG-CO")).Fail("Không tìm thấy lô");

            var posted = (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", id))).Ok();
            posted.GetProperty("listWarning").EnumerateArray().Should().BeEmpty("mọi dòng đã quét");
            (await Scan(c, id, "LT-S-B")).Fail("trạng thái");

            // Lô quét không đủ → tách dòng; ghi sổ khi còn dòng hàng tươi chưa quét → LOTX-1: dòng đó tách sang phiếu Nháp mới, phần đã quét vẫn ghi sổ.
            var second = (await PostJson(c, "/api/MaterialIssue/Create", new { warehouseId = s.Warehouse, listLine = new[] { new { ingredientId = s.Ingredient, quantity = 30m } } })).Ok();
            Guid id2 = IssueId(second);
            Lines(second).Select(l => l.GetProperty("lotNumber").GetString()).Should().Equal("LT-S-A"); // lô A chưa xuất (phiếu trước đổi sang C) → vẫn gợi ý A
            await _factory.SeedAsync(async db =>
            {
                var ledger = new InventoryLedgerService(db);
                await ledger.PostAsync(new InventoryPostRequest
                {
                    TransactionType = "ISSUE", TransactionNumber = "XK-TEST", WarehouseId = s.Warehouse, IngredientId = s.Ingredient,
                    MaterialLotId = s.Lots["LT-S-C"], UnitId = (await db.Ingredient.FindAsync(s.Ingredient))!.BaseUnitId!.Value,
                    StorageLocationId = db.InventoryBalance.First(b => b.MaterialLotId == s.Lots["LT-S-C"]).StorageLocationId, QuantityOut = 12,
                });
            });
            var split = (await Scan(c, id2, "LT-S-C", "BROKEN")).Ok();
            split.GetProperty("message").GetString().Should().Contain("tách dòng");
            var lines2 = Lines(split.GetProperty("detail"));
            lines2.Single(l => l.GetProperty("lotNumber").GetString() == "LT-S-C").GetProperty("quantity").GetDecimal().Should().Be(8, "C còn 50 − 30 − 12");
            lines2.Single(l => l.GetProperty("lotNumber").GetString() == "LT-S-A").GetProperty("quantity").GetDecimal().Should().Be(22);
            var posted2 = (await c.PostFormAsync("/api/MaterialIssue/Post", ("Id", id2))).Ok();
            posted2.GetProperty("listWarning").EnumerateArray().Single().GetString().Should().Contain("1 dòng hàng tươi / sơ chế chưa quét tem").And.Contain("phiếu Nháp");

            var stats = (await c.GetResultAsync("/api/MaterialIssue/GetLotScanStats?days=7")).Ok();
            stats.GetProperty("deviationLines").GetInt32().Should().BeGreaterThanOrEqualTo(2);
        }

        [Fact]
        public async Task Stock_count_scan_returns_line_of_lot_or_reports_extra()
        {
            var s = await SeedAsync("KKQ", "DRY", new Lot("LT-K-A", 30, 10), new Lot("LT-K-B", 30, 20));
            var other = await SeedAsync("KKQ2", "DRY", new Lot("LT-K-O", 30, 5));
            using var c = _factory.CreateAuthorizedClient();
            var created = (await c.PostFormAsync("/api/StockCount/Create", ("WarehouseId", s.Warehouse), ("CountType", "DAILY"))).Ok();
            Guid id = created.GetProperty("stockCount").GetProperty("id").GetGuid();
            Guid lineB = created.GetProperty("listLine").EnumerateArray().Single(l => l.GetProperty("lotNumber").GetString() == "LT-K-B").GetProperty("id").GetGuid();
            var scan = (await c.GetResultAsync($"/api/StockCount/ScanLot?id={id}&code=" + Uri.EscapeDataString("https://app.test/l/LT-K-B"))).Ok();
            scan.GetProperty("lineId").GetGuid().Should().Be(lineB);
            scan.GetProperty("systemQuantity").GetDecimal().Should().Be(20);
            (await c.GetResultAsync($"/api/StockCount/ScanLot?id={id}&code=LT-K-O")).Fail("không có trong phiếu kiểm");
        }
    }
}
