using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement.Retail;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Sales
{
    /// <summary>
    /// PORTAL-CONTENT-1 (2026-12-08): nội dung trang khách lẻ soạn trên #/sal-portal-content. Máy chủ kiểm + chuẩn hóa từng phần,
    /// phần 1 dòng không trùng, đường dẫn chính sách không trùng, chính sách ẩn không lên trang khách; trang khách đọc không cần đăng nhập;
    /// màn quản trị cần quyền màn.
    /// </summary>
    public class PortalContentTests
    {
        private const string Company = """{"brand":"DELI-CARE","legalName":"  CÔNG TY   DELICARE  ","phone":"0934 660 640","zalo":"https://zalo.me/0934660640","email":"","workingHours":"7:00 – 20:00"}""";

        private static string Policy(string heading = "Thời gian nhận đơn")
            => JsonSerializer.Serialize(new { icon = "shopping_bag", sections = new[] { new { heading, items = new[] { "Nhận đơn 7:00 – 20:00.", " " } } } });

        private static async Task<JsonElement> PublicAsync(InMemoryApiFactory f)
        {
            var body = await f.CreateClient().GetFromJsonAsync<JsonElement>("/api/RetailPortal/GetContent");
            body.GetProperty("responseCode").GetInt32().Should().Be(200);
            return body.GetProperty("data");
        }

        [Fact]
        public async Task Saved_sections_and_visible_policies_reach_the_public_page_without_login()
        {
            using var f = new InMemoryApiFactory();
            (await PublicAsync(f)).EnumerateObject().Should().BeEmpty("chưa soạn gì → trang khách dùng file mặc định");

            using var admin = f.CreateAuthorizedClient();
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "COMPANY"), ("ContentJson", Company))).Ok();
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "POLICY"), ("Title", "Chính sách giao hàng"), ("ContentJson", Policy()), ("SortOrder", 2))).Ok();
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "POLICY"), ("Title", "Chính sách nháp"), ("ContentJson", Policy()), ("Status", "Inactive"))).Ok();
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "MENU_NOTE"), ("ContentJson", """{"note":"Món đổi theo mùa."}"""))).Ok();

            var data = await PublicAsync(f);
            var company = data.GetProperty("company");
            company.GetProperty("legalName").GetString().Should().Be("CÔNG TY DELICARE", "máy chủ bỏ khoảng trắng thừa");
            company.GetProperty("phoneHref").GetString().Should().Be("0934660640", "máy chủ tự tính số gọi từ số điện thoại");
            data.GetProperty("menuNote").GetString().Should().Be("Món đổi theo mùa.");
            var policy = data.GetProperty("policies").EnumerateArray().Should().ContainSingle("chính sách đang ẩn không lên trang khách").Subject;
            policy.GetProperty("slug").GetString().Should().Be("chinh-sach-giao-hang", "đường dẫn tạo từ tên, bỏ dấu");
            policy.GetProperty("sections")[0].GetProperty("items").GetArrayLength().Should().Be(1, "dòng trống bị bỏ");
            data.TryGetProperty("hero", out _).Should().BeFalse("phần chưa soạn không có khóa → trang khách dùng file");

            // Chữ trên các trang: ô trống / khóa lạ bị bỏ → trang khách dùng chữ mặc định cho ô đó.
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "TEXTS"),
                ("ContentJson", """{"productsTitle":"Thực đơn món lẻ","ctaText":"  ","hack":"x"}"""))).Ok();
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "TEXTS"), ("ContentJson", "{}"))).Fail("đã có nội dung");
            var texts = (await PublicAsync(f)).GetProperty("texts");
            texts.GetProperty("productsTitle").GetString().Should().Be("Thực đơn món lẻ");
            texts.EnumerateObject().Select(p => p.Name).Should().Equal("productsTitle");

            // Xóa phần Thông tin công ty = quay về nội dung mặc định.
            var rows = await admin.GetResultAsync("/api/PortalContent/GetAll");
            Guid companyId = rows.ListData.EnumerateArray().Single(r => r.GetProperty("sectionKey").GetString() == "COMPANY").GetProperty("id").GetGuid();
            (await admin.DeleteResultAsync($"/api/PortalContent/Delete?id={companyId}")).Ok();
            (await PublicAsync(f)).TryGetProperty("company", out _).Should().BeFalse();
        }

        [Fact]
        public async Task Server_rejects_invalid_content_duplicate_sections_and_taken_policy_paths()
        {
            using var f = new InMemoryApiFactory();
            using var admin = f.CreateAuthorizedClient();
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "COMPANY"), ("ContentJson", """{"brand":"DELI-CARE","legalName":"X"}""")))
                .Fail("Điện thoại");
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "COMPANY"), ("ContentJson", Company.Replace("https://zalo.me/0934660640", "trang zalo"))))
                .Fail("Zalo");
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "HERO"), ("ContentJson", "không phải JSON"))).Fail("định dạng");
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "HERO"), ("ContentJson", "[1,2]"))).Fail("định dạng");
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "FOOTER"), ("ContentJson", "{}"))).Fail("Phần nội dung");
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "STEPS"), ("ContentJson", """[{"title":"","text":""}]"""))).Fail("ít nhất 1");

            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "COMPANY"), ("ContentJson", Company))).Ok();
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "COMPANY"), ("ContentJson", Company))).Fail("đã có nội dung");

            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "POLICY"), ("Title", "Đổi trả"), ("Slug", "doi-tra"), ("ContentJson", Policy()))).Ok();
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "POLICY"), ("Title", "Đổi trả 2"), ("Slug", "Đổi trả"), ("ContentJson", Policy())))
                .Fail("đã dùng");
            (await admin.PostFormAsync("/api/PortalContent/Insert", ("SectionKey", "POLICY"), ("Title", ""), ("ContentJson", Policy()))).Fail("tên chính sách");

            // Sửa không đổi được loại phần.
            var rows = await admin.GetResultAsync("/api/PortalContent/GetAll");
            Guid policyId = rows.ListData.EnumerateArray().Single(r => r.GetProperty("sectionKey").GetString() == "POLICY").GetProperty("id").GetGuid();
            (await admin.PutFormAsync("/api/PortalContent/Update", ("Id", policyId), ("SectionKey", "HERO"), ("ContentJson", """{"title":"A"}"""))).Fail("loại phần");
            (await admin.PutFormAsync("/api/PortalContent/Update", ("Id", policyId), ("SectionKey", "POLICY"), ("Title", "Đổi trả hàng"), ("Slug", "doi-tra"),
                ("ContentJson", Policy("Điều kiện đổi")))).Ok();
            var saved = await f.QueryAsync(db => Task.FromResult(db.PortalContent.Single(x => x.Id == policyId)));
            saved.Title.Should().Be("Đổi trả hàng");
            saved.ContentJson.Should().Contain("Điều kiện đổi");
        }

        [Fact]
        public async Task Admin_screen_needs_login_and_screen_permission_public_read_does_not()
        {
            using var f = new InMemoryApiFactory();
            (await f.CreateClient().GetAsync("/api/PortalContent/GetAll")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await f.CreateClient().GetAsync("/api/RetailPortal/GetContent")).StatusCode.Should().Be(HttpStatusCode.OK);
            var plain = Guid.NewGuid();
            await f.SeedAsync(db =>
            {
                db.User.Add(new User { Id = plain, UserName = "portal-no-right", IsAdmin = false, IsActive = true });
                return Task.CompletedTask;
            });
            using var client = f.CreateAuthorizedClient(plain);
            (await client.GetAsync("/api/PortalContent/GetAll")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await client.PostAsync("/api/PortalContent/Insert", LegacyHttp.Form(("SectionKey", "HERO"), ("ContentJson", """{"title":"Hack"}"""))))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        [Theory]
        [InlineData("Chính sách giao hàng", null, "chinh-sach-giao-hang")]
        [InlineData("Bảo mật", "Đường dẫn RIÊNG  ", "duong-dan-rieng")]
        [InlineData("!!!", null, null)]
        public void Policy_path_is_lowercase_without_diacritics(string title, string? slug, string? expected)
            => PortalContentRules.Slug(slug, title).Should().Be(expected);

        [Theory]
        [InlineData("0934 660 640", "https://zalo.me/0934660640")]
        [InlineData("0934.660.640", "https://zalo.me/0934660640")]
        [InlineData("zalo.me/0934660640", "https://zalo.me/0934660640")]
        [InlineData("https://zalo.me/g/abcxyz", "https://zalo.me/g/abcxyz")]
        [InlineData("", "")]
        [InlineData("trang zalo", null)]
        [InlineData("http://zalo.me/1", null)]
        public void Zalo_accepts_phone_number_or_link(string input, string? expected)
            => PortalContentRules.ZaloLink(input).Should().Be(expected);

        [Fact]
        public void Only_known_fields_are_kept_and_icons_are_sanitised()
        {
            var (error, json) = PortalContentRules.Normalize(PortalSections.Highlights,
                """[{"icon":"verified","title":"An toàn","text":"Lưu mẫu","extra":"x"},{"icon":"<script>","title":"Nguồn gốc","text":""}]""");
            error.Should().BeNull();
            json.Should().NotContain("extra").And.NotContain("script");
            json.Should().Contain("\"icon\":\"verified\"");
        }
    }
}
