using System.Net;
using System.Net.Http.Headers;
using AppDelicare.Tests.Integration;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Import
{
    /// <summary>
    /// KH-TEST-1.3 (D-199 h – T8): nhập điểm giao / người liên hệ từ trang khách – mẫu điền sẵn mã khách, chỉ nhận dòng của khách đang mở,
    /// xem trước (DryRun) không ghi gì, người liên hệ khớp theo khách + họ tên (nạp lại = cập nhật, không trùng).
    /// </summary>
    public class CustomerScopedImportTests : IClassFixture<InMemoryApiFactory>
    {
        private readonly InMemoryApiFactory _factory;

        public CustomerScopedImportTests(InMemoryApiFactory factory) => _factory = factory;

        private static async Task<LegacyResult> ImportAsync(HttpClient c, string table, Guid customerId, byte[] file, bool dryRun)
        {
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(table), "TableName");
            form.Add(new StringContent(customerId.ToString()), "CustomerId");
            form.Add(new StringContent(dryRun ? "true" : "false"), "DryRun");
            var content = new ByteArrayContent(file);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            form.Add(content, "File", "khach.xlsx");
            return await LegacyResult.ReadAsync(await c.PostAsync("/api/ImportExcel/ImportCustomer", form));
        }

        /// <summary>Tải mẫu theo khách, giữ cột Mã khách hàng đã điền sẵn ở dòng 2, ghi các dòng (cột 2 trở đi; cột 1 null = giữ mã điền sẵn).</summary>
        private static async Task<(byte[] File, string PrefilledCode)> FillAsync(HttpClient c, string table, Guid customerId, params string?[][] rows)
        {
            var response = await c.GetAsync($"/api/ImportExcel/GetCustomerTemplate?tableName={table}&customerId={customerId}");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            using var wb = new XLWorkbook(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
            var ws = wb.Worksheet("DuLieu");
            string code = ws.Cell(2, 1).GetString();
            ws.Row(2).Clear();
            for (int r = 0; r < rows.Length; r++)
            {
                ws.Cell(r + 2, 1).Value = rows[r][0] ?? code;
                for (int col = 1; col < rows[r].Length; col++)
                {
                    ws.Cell(r + 2, col + 1).Value = rows[r][col] ?? string.Empty;
                }
            }
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return (ms.ToArray(), code);
        }

        private async Task<(Guid A, Guid B, string BCode)> CustomersAsync(string tag)
        {
            var a = new Model.Entity.Customer { Id = Guid.NewGuid(), Code = $"[DEMO]-KHS-{tag}A", Name = "[DEMO] Khách nhập A " + tag, DisplayName = "[DEMO] Khách nhập A " + tag, CIF = $"[DEMO]-KHS-{tag}A", CustomerType = "BUSINESS", Status = "Active", CreatedDate = DateTime.Now };
            var b = new Model.Entity.Customer { Id = Guid.NewGuid(), Code = $"[DEMO]-KHS-{tag}B", Name = "[DEMO] Khách nhập B " + tag, DisplayName = "[DEMO] Khách nhập B " + tag, CIF = $"[DEMO]-KHS-{tag}B", CustomerType = "BUSINESS", Status = "Active", CreatedDate = DateTime.Now };
            await _factory.SeedAsync(async db => { db.Customer.AddRange(a, b); await db.SaveChangesAsync(); });
            return (a.Id, b.Id, b.Code!);
        }

        [Fact]
        public async Task Delivery_points_template_prefilled_preview_then_write_and_other_customer_rejected()
        {
            using var c = _factory.CreateAuthorizedClient();
            var (a, _, bCode) = await CustomersAsync("DG");
            // Cột: Mã khách, Mã điểm giao, Tên, Địa chỉ, Người nhận, SĐT, Giờ từ, Giờ đến, Vĩ độ, Kinh độ, Hướng dẫn
            var (file, code) = await FillAsync(c, "CustomerDeliveryLocation", a,
                [null, null, "[DEMO] Cổng chính KHS", "1 Đường A", null, null, "10:30", "11:15"],
                [null, null, "[DEMO] Nhà ăn 2 KHS"],
                [bCode, null, "[DEMO] Điểm của khách khác"]);
            code.Should().Be("[DEMO]-KHS-DGA", "mẫu điền sẵn mã khách đang mở");

            var preview = (await ImportAsync(c, "CustomerDeliveryLocation", a, file, dryRun: true)).Ok();
            preview.GetProperty("inserted").GetInt32().Should().Be(2);
            preview.GetProperty("listError").GetArrayLength().Should().Be(1);
            preview.GetProperty("listError")[0].GetProperty("row").GetInt32().Should().Be(4);
            (await _factory.QueryAsync(db => db.CustomerDeliveryLocation.CountAsync(x => x.CustomerId == a))).Should().Be(0, "xem trước không ghi");

            var write = (await ImportAsync(c, "CustomerDeliveryLocation", a, file, dryRun: false)).Ok();
            write.GetProperty("inserted").GetInt32().Should().Be(2);
            var locs = await _factory.QueryAsync(db => db.CustomerDeliveryLocation.AsNoTracking().Where(x => x.CustomerId == a).ToListAsync());
            locs.Select(x => x.Name).Should().BeEquivalentTo(["[DEMO] Cổng chính KHS", "[DEMO] Nhà ăn 2 KHS"]);
            (await _factory.QueryAsync(db => db.CustomerDeliveryLocation.CountAsync(x => x.Name == "[DEMO] Điểm của khách khác"))).Should().Be(0, "dòng của khách khác bị từ chối");
        }

        [Fact]
        public async Task Contacts_match_by_name_and_update_on_reimport()
        {
            using var c = _factory.CreateAuthorizedClient();
            var (a, _, _) = await CustomersAsync("LH");
            // Cột: Mã khách, Họ tên, Chức vụ, Điện thoại, Email, Liên hệ chính
            var (first, _) = await FillAsync(c, "CustomerContact", a, [null, "[DEMO] Chị Lan KHS", "Bếp trưởng", "0901000001", null, "Có"], [null, null, "Thiếu tên"]);
            var r1 = (await ImportAsync(c, "CustomerContact", a, first, dryRun: false)).Ok();
            r1.GetProperty("inserted").GetInt32().Should().Be(1);
            r1.GetProperty("listError").GetArrayLength().Should().Be(1, "thiếu họ tên");

            var (second, _) = await FillAsync(c, "CustomerContact", a, [null, "[demo] chị lan khs", "Quản lý bếp ăn", "0901000002"]);
            var r2 = (await ImportAsync(c, "CustomerContact", a, second, dryRun: false)).Ok();
            r2.GetProperty("inserted").GetInt32().Should().Be(0);
            r2.GetProperty("updated").GetInt32().Should().Be(1, "trùng họ tên (không phân biệt hoa thường) → cập nhật");
            var list = await _factory.QueryAsync(db => db.CustomerContact.AsNoTracking().Where(x => x.CustomerId == a).ToListAsync());
            list.Should().ContainSingle();
            list[0].Position.Should().Be("Quản lý bếp ăn");
            list[0].Phone.Should().Be("0901000002");
            list[0].IsPrimary.Should().Be(true);
        }

        [Fact]
        public async Task Only_customer_scoped_kinds_and_existing_customer()
        {
            using var c = _factory.CreateAuthorizedClient();
            (await c.GetAsync($"/api/ImportExcel/GetCustomerTemplate?tableName=Supplier&customerId={Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await c.GetAsync($"/api/ImportExcel/GetCustomerTemplate?tableName=CustomerContact&customerId={Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }
    }
}
