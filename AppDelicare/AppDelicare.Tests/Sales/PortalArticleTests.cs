using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using AppDelicare.Services.Implement.Retail;
using AppDelicare.Tests.Integration;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using SkiaSharp;

namespace AppDelicare.Tests.Sales
{
    /// <summary>
    /// PORTAL-BV-1 (D-234) – 13 trường hợp bắt buộc (PORTAL_BV_1.md mục 6) + lọc HTML, tệp PDF, chuyên mục. Vai dùng ĐÚNG ma trận quyền chuẩn
    /// (PermissionStandard – cùng nguồn D79_permission_matrix.sql), không dùng admin.
    /// </summary>
    public sealed class PortalArticleTests : IDisposable
    {
        private readonly InMemoryApiFactory _f = new();
        private readonly string _root = Path.Combine(Path.GetTempPath(), "delicare-bv1-" + Guid.NewGuid().ToString("N")[..8]);
        private readonly Dictionary<string, HttpClient> _clients = [];
        private readonly Guid _category = Guid.NewGuid(), _category2 = Guid.NewGuid();
        private static readonly DateTime Now = new(2026, 12, 30, 9, 0, 0);

        public PortalArticleTests()
        {
            _f.Settings["DocumentStorage:RootPath"] = _root;
            _f.Settings["DocumentStorage:MaxPdfPages"] = "4";
            _f.Clock.FixedNow = Now;
        }

        public void Dispose()
        {
            _f.Dispose();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
        }

        // ───────────── dựng dữ liệu

        private async Task SeedAsync()
        {
            await _f.SeedAsync(async db =>
            {
                db.PortalArticleCategory.AddRange(
                    new PortalArticleCategory { Id = _category, Name = "Công bố sản phẩm", Slug = "cong-bo-san-pham", SortOrder = 1, Status = "Active" },
                    new PortalArticleCategory { Id = _category2, Name = "Tin tức", Slug = "tin-tuc", SortOrder = 2, Status = "Active" });
                var menus = PermissionStandard.Links.Select((l, i) => new ObjectMenu { Id = Guid.NewGuid(), Name = l, MetaLink = l, LevelShow = 2, OrderShow = i, IsActive = true }).ToDictionary(m => m.MetaLink!, StringComparer.OrdinalIgnoreCase);
                db.ObjectMenu.AddRange(menus.Values);
                foreach (string role in new[] { "SAL-SALES", "SAL-HEAD", "COO", "CEO", "OPS-WH" })
                {
                    Guid group = Guid.NewGuid(), user = Guid.NewGuid(), person = Guid.NewGuid();
                    db.Person.Add(new Person { Id = person, FullName = "Người " + role });
                    db.UserGroup.Add(new UserGroup { Id = group, Name = role, Code = role });
                    db.User.Add(new User { Id = user, UserName = "uat." + role.ToLowerInvariant(), IsActive = true, AccountType = "INTERNAL", PrimaryGroupId = group, PersonId = person });
                    db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = user, UserGroupId = group });
                    foreach (var (link, r) in PermissionStandard.Matrix[role])
                    {
                        if (menus.TryGetValue(link, out var menu))
                        {
                            db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu.Id, AllowAccess = r[0] == '1', AllowAdd = r[1] == '1', AllowEdit = r[2] == '1', AllowDelete = r[3] == '1', AllowPrint = r[4] == '1', AllowExport = r[5] == '1', AllowImport = r[6] == '1' });
                        }
                    }
                    _clients[role] = _f.CreateAuthorizedClient(user);
                }
                await Task.CompletedTask;
            });
        }

        private HttpClient Sales => _clients["SAL-SALES"];
        private HttpClient Head => _clients["SAL-HEAD"];
        private HttpClient Coo => _clients["COO"];
        private HttpClient Guest => _f.CreateClient();

        private static byte[] Pdf(int pages, string text = "Phiếu kết quả thử nghiệm", string? password = null)
        {
            PdfFontResolver.EnsureRegistered();
            using var doc = new PdfDocument();
            for (int i = 0; i < pages; i++)
            {
                var page = doc.AddPage();
                using var g = XGraphics.FromPdfPage(page);
                g.DrawString($"{text} {i + 1}", new XFont(PdfFontResolver.FamilyName, 18), XBrushes.Black, new XPoint(60, 90));
            }
            if (password != null)
            {
                doc.SecuritySettings.UserPassword = password;
                doc.SecuritySettings.OwnerPassword = password + "x";
            }
            using var ms = new MemoryStream();
            doc.Save(ms);
            return ms.ToArray();
        }

        private static byte[] Png(byte red = 40)
        {
            using var b = new SKBitmap(600, 400);
            b.Erase(new SKColor(red, 120, 60));
            using var d = b.Encode(SKEncodedImageFormat.Png, 90);
            return d.ToArray();
        }

        private static async Task<Guid> UploadAsync(HttpClient c, Guid article, byte[] content, string name, string category = "other")
        {
            var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "File", name);
            form.Add(new StringContent("PortalArticle"), "Resource");
            form.Add(new StringContent(article.ToString()), "RecordId");
            form.Add(new StringContent(category), "Category");
            var r = await (await c.PostAsync("/api/DocumentFile/Upload", form)).Content.ReadFromJsonAsync<JsonElement>();
            r.GetProperty("responseCode").GetInt32().Should().Be(200, r.ToString());
            return r.GetProperty("data").GetProperty("id").GetGuid();
        }

        private static string Files(params (Guid Id, string Name, string Mode)[] files) => JsonSerializer.Serialize(files.Select(f => new { fileId = f.Id, displayName = f.Name, mode = f.Mode }));

        private async Task<JsonElement> NewAsync(HttpClient c, string title = "Bài thử", string body = "<p>Nội dung</p>")
            => (await c.PostFormAsync("/api/PortalArticle/Insert", ("Title", title), ("BodyHtml", body), ("CategoryId", _category), ("PublishDate", "2026-12-30"))).Ok();

        private static Guid Id(JsonElement d) => d.GetProperty("id").GetGuid();
        private static string Stamp(JsonElement d) => d.GetProperty("stamp").GetString()!;

        private Task<HttpResponseMessage> PutRaw(HttpClient c, string stamp, Guid id, string title, string body, string? files = null, Guid? cover = null)
        {
            var form = new Dictionary<string, string> { ["Id"] = id.ToString(), ["Stamp"] = stamp, ["Title"] = title, ["BodyHtml"] = body, ["CategoryId"] = _category.ToString(), ["PublishDate"] = "2026-12-30" };
            if (files != null)
            {
                form["FilesJson"] = files;
            }
            if (cover != null)
            {
                form["CoverFileId"] = cover.ToString()!;
            }
            return c.PutAsync("/api/PortalArticle/Update", new FormUrlEncodedContent(form));
        }

        private async Task<JsonElement> SaveAsync(HttpClient c, JsonElement d, string title, string body, string? files = null, Guid? cover = null)
        {
            var r = await (await PutRaw(c, Stamp(d), Id(d), title, body, files, cover)).Content.ReadFromJsonAsync<JsonElement>();
            r.GetProperty("responseCode").GetInt32().Should().Be(200, r.ToString());
            return r.GetProperty("data");
        }

        private static async Task<JsonElement> SubmitAsync(HttpClient c, JsonElement d)
            => (await c.PostFormAsync("/api/PortalArticle/Submit", ("Id", Id(d)), ("Stamp", Stamp(d)))).Ok();

        private static async Task<JsonElement> DetailAsync(HttpClient c, Guid id) => (await c.GetResultAsync($"/api/PortalArticle/GetDetail?id={id}")).Ok();

        private static async Task ApproveAsync(HttpClient c, JsonElement d)
            => (await c.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", d.GetProperty("approvalRequestId").GetGuid()), ("Approve", true))).Ok();

        private async Task<(HttpStatusCode Status, JsonElement Data)> PublicAsync(string slug)
        {
            var r = await Guest.GetAsync($"/api/RetailPortal/GetArticle?slug={slug}");
            var body = await r.Content.ReadFromJsonAsync<JsonElement>();
            return (r.StatusCode, body.TryGetProperty("data", out var d) ? d : default);
        }

        private async Task<HttpStatusCode> Status(string url) => (await Guest.GetAsync(url)).StatusCode;

        // ───────────── 13 trường hợp

        [Fact]
        public async Task C01_C02_Head_or_Coo_approves_and_article_is_live_at_once_the_other_sees_it_handled()
        {
            await SeedAsync();
            foreach (var (who, other, title) in new[] { (Head, Coo, "Bài một"), (Coo, Head, "Bài hai") })
            {
                var d = await SubmitAsync(Sales, await NewAsync(Sales, title));
                d.GetProperty("current").GetProperty("status").GetString().Should().Be("PENDING");
                foreach (var c in new[] { Head, Coo })
                {
                    (await c.GetResultAsync("/api/ApprovalRequest/GetMyPending?type=sal-portal-article")).ListData.EnumerateArray().Should().ContainSingle("cả hai người duyệt đều nhận yêu cầu")
                        .Subject.GetProperty("title").GetString().Should().Contain(title);
                }
                (await PublicAsync(PortalContentRules.Slug(null, title)!)).Status.Should().Be(HttpStatusCode.NotFound, "chưa duyệt");
                await ApproveAsync(who, d);
                (await PublicAsync(PortalContentRules.Slug(null, title)!)).Data.GetProperty("title").GetString().Should().Be(title);
                (await other.GetResultAsync("/api/ApprovalRequest/GetMyPending?type=sal-portal-article")).ListData.GetArrayLength().Should().Be(0, "một người duyệt là xong");
                var again = await other.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", d.GetProperty("approvalRequestId").GetGuid()), ("Approve", true));
                again.Code.Should().NotBe(200, "đã xử lý rồi");
            }
            var list = (await Guest.GetFromJsonAsync<JsonElement>("/api/RetailPortal/GetArticles")).GetProperty("data");
            list.GetProperty("totalRecords").GetInt32().Should().Be(2);
            list.GetProperty("listCategory").EnumerateArray().Should().ContainSingle("chuyên mục trống không hiện").Subject.GetProperty("slug").GetString().Should().Be("cong-bo-san-pham");
        }

        [Fact]
        public async Task C03_Head_cannot_approve_own_article_but_Coo_can()
        {
            await SeedAsync();
            var d = await SubmitAsync(Head, await NewAsync(Head, "Trưởng phòng viết"));
            d.GetProperty("canDecide").GetBoolean().Should().BeFalse();
            (await Head.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", d.GetProperty("approvalRequestId").GetGuid()), ("Approve", true))).Code.Should().NotBe(200, "không tự duyệt");
            (await PublicAsync("truong-phong-viet")).Status.Should().Be(HttpStatusCode.NotFound);
            await ApproveAsync(Coo, d);
            (await PublicAsync("truong-phong-viet")).Status.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task C04_C05_Editing_a_live_article_keeps_old_version_and_files_until_approved_and_after_return()
        {
            await SeedAsync();
            var d = await NewAsync(Sales, "Màng cuộn", "<p>Bản cũ</p>");
            Guid id = Id(d), oldFile = await UploadAsync(Sales, id, Pdf(1, "cũ"), "cu.pdf");
            d = await SaveAsync(Sales, d, "Màng cuộn", "<p>Bản cũ</p>", Files((oldFile, "Tệp cũ", "DOWNLOAD")));
            await ApproveAsync(Coo, await SubmitAsync(Sales, d));

            d = await DetailAsync(Sales, id);
            Guid newFile = await UploadAsync(Sales, id, Pdf(2, "mới"), "moi.pdf");
            d = await SaveAsync(Sales, d, "Màng cuộn đổi tên", "<p>Bản mới</p>", Files((newFile, "Tệp mới", "VIEW")));
            d.GetProperty("liveStatus").GetString().Should().Be("PUBLISHED");
            d.GetProperty("current").GetProperty("status").GetString().Should().Be("DRAFT");
            var changes = d.GetProperty("listChange").EnumerateArray().Select(x => x.GetString()!).ToList();
            changes.Should().Contain(x => x.StartsWith("Tiêu đề")).And.Contain("Nội dung bài").And.Contain(x => x.Contains("Thêm tệp \"Tệp mới\"")).And.Contain("Bỏ tệp \"Tệp cũ\"");

            async Task StillOld()
            {
                var (_, p) = await PublicAsync("mang-cuon");
                p.GetProperty("bodyHtml").GetString().Should().Be("<p>Bản cũ</p>");
                p.GetProperty("title").GetString().Should().Be("Màng cuộn");
                p.GetProperty("listFile").EnumerateArray().Should().ContainSingle().Subject.GetProperty("name").GetString().Should().Be("Tệp cũ");
                (await Status($"/api/RetailPortal/ArticleFile?id={oldFile}")).Should().Be(HttpStatusCode.OK);
                (await Status($"/api/RetailPortal/ArticleFilePage?id={newFile}&page=1")).Should().Be(HttpStatusCode.NotFound);
            }
            await StillOld();
            d = await SubmitAsync(Sales, d);
            await StillOld();
            // Trả lại bắt buộc có lý do; bản cũ vẫn hiện, người soạn thấy lý do.
            Guid req = d.GetProperty("approvalRequestId").GetGuid();
            (await Head.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", req), ("Approve", false))).Code.Should().NotBe(200);
            (await Head.PostFormAsync("/api/ApprovalRequest/Decide", ("Id", req), ("Approve", false), ("Note", "Sửa lại địa chỉ"))).Ok();
            await StillOld();
            d = await DetailAsync(Sales, id);
            d.GetProperty("current").GetProperty("status").GetString().Should().Be("RETURNED");
            d.GetProperty("current").GetProperty("returnNote").GetString().Should().Be("Sửa lại địa chỉ");

            _f.Clock.FixedNow = Now.AddMinutes(5);
            d = await SaveAsync(Sales, d, "Màng cuộn đổi tên", "<p>Bản mới 2</p>", Files((newFile, "Tệp mới", "VIEW")));
            await ApproveAsync(Head, await SubmitAsync(Sales, d));
            var (status, now) = await PublicAsync("mang-cuon");
            status.Should().Be(HttpStatusCode.OK, "đường dẫn không đổi sau lần đăng đầu");
            now.GetProperty("title").GetString().Should().Be("Màng cuộn đổi tên");
            (await Status($"/api/RetailPortal/ArticleFile?id={oldFile}")).Should().Be(HttpStatusCode.NotFound, "tệp của bản cũ");
            (await _f.QueryAsync(db => db.PortalArticleVersion.Where(v => v.ArticleId == id).OrderBy(v => v.VersionNo).Select(v => v.Status).ToListAsync())).Should().Equal("SUPERSEDED", "PUBLISHED");
        }

        [Fact]
        public async Task C06_C07_View_only_file_is_403_watermarked_and_switching_mode_closes_the_old_download_link()
        {
            await SeedAsync();
            var d = await NewAsync(Sales, "Có tệp");
            Guid id = Id(d), file = await UploadAsync(Sales, id, Pdf(2), "Phieu_thu_nghiem_GOC.pdf");
            d = await SaveAsync(Sales, d, "Có tệp", "<p>x</p>", Files((file, "Phiếu kết quả", "DOWNLOAD")));
            await ApproveAsync(Coo, await SubmitAsync(Sales, d));

            var download = await Guest.GetAsync($"/api/RetailPortal/ArticleFile?id={file}");
            download.StatusCode.Should().Be(HttpStatusCode.OK);
            download.Headers.CacheControl!.NoStore.Should().BeTrue("không để bộ đệm công khai giữ bản tải về");
            download.Content.Headers.ContentDisposition!.FileNameStar.Should().Be("Phiếu kết quả.pdf");
            byte[] clear = await Guest.GetByteArrayAsync($"/api/RetailPortal/ArticleFilePage?id={file}&page=1");

            d = await SaveAsync(Sales, await DetailAsync(Sales, id), "Có tệp", "<p>x</p>", Files((file, "Phiếu kết quả", "VIEW")));
            d.GetProperty("listChange").EnumerateArray().Select(x => x.GetString()).Should().ContainSingle(x => x!.StartsWith("Quyền tệp"));
            (await Status($"/api/RetailPortal/ArticleFile?id={file}")).Should().Be(HttpStatusCode.OK, "chưa duyệt thì quyền cũ");
            await ApproveAsync(Head, await SubmitAsync(Sales, d));

            var denied = await Guest.GetAsync($"/api/RetailPortal/ArticleFile?id={file}");
            denied.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            var page = await Guest.GetAsync($"/api/RetailPortal/ArticleFilePage?id={file}&page=1");
            page.Headers.CacheControl!.Private.Should().BeTrue();
            page.Headers.CacheControl.NoCache.Should().BeTrue();
            byte[] marked = await page.Content.ReadAsByteArrayAsync();
            marked.Should().NotEqual(clear, "bản chỉ xem có chữ mờ trong ảnh");
            Dark(marked).Should().BeGreaterThan(Dark(clear) + 2000, "chữ mờ phủ khắp trang");
            (await Status($"/api/RetailPortal/ArticleFilePage?id={file}&page=2")).Should().Be(HttpStatusCode.OK);
            (await Status($"/api/RetailPortal/ArticleFilePage?id={file}&page=3")).Should().Be(HttpStatusCode.NotFound);

            string raw = await Guest.GetStringAsync("/api/RetailPortal/GetArticle?slug=co-tep");
            raw.Should().NotContain("GOC").And.NotContain("PortalArticle/").And.NotContain("fileNameHas", "không lộ tên gốc / nơi lưu");
            var f = (await PublicAsync("co-tep")).Data.GetProperty("listFile")[0];
            f.GetProperty("canDownload").GetBoolean().Should().BeFalse();
            f.GetProperty("pageCount").GetInt32().Should().Be(2);
        }

        /// <summary>Số điểm ảnh không trắng.</summary>
        private static int Dark(byte[] jpeg)
        {
            using var b = SKBitmap.Decode(jpeg);
            return b.Pixels.Count(p => p.Red < 235);
        }

        [Fact]
        public async Task C08_Drafts_hidden_articles_and_superseded_files_are_404_even_with_known_ids()
        {
            await SeedAsync();
            var d = await NewAsync(Sales, "Bài ẩn");
            Guid id = Id(d), file = await UploadAsync(Sales, id, Pdf(1), "a.pdf"), photo = await UploadAsync(Sales, id, Png(), "a.png", "photo");
            string body = $"<p>x</p><img src=\"/api/RetailPortal/ArticleImage?id={photo}\">";
            d = await SaveAsync(Sales, d, "Bài ẩn", body, Files((file, "A", "DOWNLOAD")), photo);
            string[] urls = [$"/api/RetailPortal/ArticleFile?id={file}", $"/api/RetailPortal/ArticleFilePage?id={file}&page=1", $"/api/RetailPortal/ArticleImage?id={photo}", "/api/RetailPortal/GetArticle?slug=bai-an"];
            async Task All(HttpStatusCode code, string why)
            {
                foreach (string u in urls)
                {
                    (await Status(u)).Should().Be(code, why + " " + u);
                }
            }
            await All(HttpStatusCode.NotFound, "nháp");
            d = await SubmitAsync(Sales, d);
            await All(HttpStatusCode.NotFound, "chờ duyệt");
            await ApproveAsync(Coo, d);
            await All(HttpStatusCode.OK, "đang hiện");

            (await Sales.PostAsync("/api/PortalArticle/SetHidden", new FormUrlEncodedContent(new Dictionary<string, string> { ["Id"] = id.ToString(), ["Hidden"] = "true" }))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await Coo.PostFormAsync("/api/PortalArticle/SetHidden", ("Id", id), ("Hidden", true))).Ok();
            await All(HttpStatusCode.NotFound, "đã ẩn");
            (await Guest.GetFromJsonAsync<JsonElement>("/api/RetailPortal/GetArticles")).GetProperty("data").GetProperty("totalRecords").GetInt32().Should().Be(0);
            (await Head.PostFormAsync("/api/PortalArticle/SetHidden", ("Id", id), ("Hidden", false))).Ok();
            await All(HttpStatusCode.OK, "hiện lại");
            // Ảnh có trong hệ thống nhưng không nằm trong bài đang hiện.
            Guid other = await UploadAsync(Sales, id, Png(200), "b.png", "photo");
            (await Status($"/api/RetailPortal/ArticleImage?id={other}")).Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task C09_Dangerous_html_is_removed_before_saving()
        {
            await SeedAsync();
            var d = await NewAsync(Sales, "Lọc", """
                <h2 onclick="x()" style="color:red">Tiêu đề</h2><script>alert(1)</script><p class="al-center MsoNormal">Chữ <strong>đậm</strong> <span style="font-family:Arial">thường</span></p>
                <img src=x onerror=alert(1)><img src="https://ngoai.vn/a.png"><a href="javascript:alert(1)">xấu</a><a href="JaVaScRiPt:alert(1)">xấu 2</a><a href="data:text/html;base64,AAAA">xấu 3</a>
                <a href="https://delicare.vn" target="_blank" onmouseover="x()">tốt</a><iframe src="https://x.vn"></iframe><svg onload="x()"><text>svg</text></svg><form><input value="a"></form>
                <table><tbody><tr><td colspan="2" onclick="x()">Ô</td></tr></tbody></table><math><mi>m</mi></math>
                """);
            string html = d.GetProperty("current").GetProperty("bodyHtml").GetString()!;
            html.Should().NotContainAny("script", "onclick", "onerror", "onmouseover", "onload", "javascript", "JaVa", "data:", "style=", "iframe", "svg", "<form", "<input", "ngoai.vn", "MsoNormal", "alert", "<span", "<math", "target=");
            html.Should().Contain("<h2>Tiêu đề</h2>").And.Contain("<p class=\"al-center\">Chữ <strong>đậm</strong> thường</p>").And.Contain("<a href=\"https://delicare.vn\" rel=\"noopener\">tốt</a>")
                .And.Contain("<td colspan=\"2\">Ô</td>");
            (await _f.QueryAsync(db => db.PortalArticleVersion.Select(v => v.BodyHtml).SingleAsync())).Should().Be(html, "lọc trước khi lưu, không phải lúc hiện");
        }

        [Fact]
        public async Task C10_Sales_cannot_touch_policies_and_other_roles_are_limited_by_the_article_right()
        {
            await SeedAsync();
            async Task<HttpStatusCode> Post(HttpClient c, string url) => (await c.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string> { ["Title"] = "x", ["Name"] = "x", ["SectionKey"] = "POLICY", ["ContentJson"] = "{}" }))).StatusCode;
            (await Post(Sales, "/api/PortalContent/Insert")).Should().Be(HttpStatusCode.Forbidden);
            (await Sales.PutAsync("/api/PortalContent/Update", new FormUrlEncodedContent(new Dictionary<string, string> { ["Id"] = Guid.NewGuid().ToString() }))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await Sales.GetAsync("/api/PortalContent/GetAll")).StatusCode.Should().Be(HttpStatusCode.Forbidden, "NV Kinh doanh không thấy 5 tab cũ");
            (await Head.GetAsync("/api/PortalContent/GetAll")).StatusCode.Should().Be(HttpStatusCode.OK, "Trưởng phòng giữ quyền cũ");
            (await Coo.GetAsync("/api/PortalContent/GetAll")).StatusCode.Should().Be(HttpStatusCode.OK);

            (await Post(Sales, "/api/PortalArticle/SaveCategory")).Should().Be(HttpStatusCode.Forbidden);
            (await Post(Coo, "/api/PortalArticle/SaveCategory")).Should().Be(HttpStatusCode.Forbidden);
            foreach (string role in new[] { "COO", "CEO" })
            {
                (await _clients[role].GetAsync("/api/PortalArticle/GetAll")).StatusCode.Should().Be(HttpStatusCode.OK);
                (await Post(_clients[role], "/api/PortalArticle/Insert")).Should().Be(HttpStatusCode.Forbidden, role);
            }
            (await Post(_clients["CEO"], "/api/PortalArticle/SetHidden")).Should().Be(HttpStatusCode.Forbidden);
            (await _clients["OPS-WH"].GetAsync("/api/PortalArticle/GetAll")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

            // Vai không có quyền Duyệt gọi thẳng Decide.
            var d = await SubmitAsync(Sales, await NewAsync(Sales, "Chờ"));
            foreach (string role in new[] { "CEO", "SAL-SALES", "OPS-WH" })
            {
                var r = await _clients[role].PostAsync("/api/ApprovalRequest/Decide", new FormUrlEncodedContent(new Dictionary<string, string> { ["Id"] = d.GetProperty("approvalRequestId").GetString()!, ["Approve"] = "true" }));
                (r.StatusCode == HttpStatusCode.Forbidden || (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("responseCode").GetInt32() != 200).Should().BeTrue(role);
            }
            (await PublicAsync("cho")).Status.Should().Be(HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task C11_Articles_stay_open_while_retail_is_paused_and_ordering_is_still_blocked()
        {
            _f.Settings["BusinessRules:Retail:Enabled"] = "false";
            await SeedAsync();
            await ApproveAsync(Coo, await SubmitAsync(Sales, await NewAsync(Sales, "Vẫn mở")));
            (await PublicAsync("van-mo")).Status.Should().Be(HttpStatusCode.OK);
            (await Guest.GetFromJsonAsync<JsonElement>("/api/RetailPortal/GetArticles")).GetProperty("data").GetProperty("totalRecords").GetInt32().Should().Be(1);
            var order = await (await Guest.PostAsJsonAsync("/api/RetailPortal/SubmitOrder", new { customerName = "A", phoneNumber = "0900000001", lines = Array.Empty<object>() })).Content.ReadFromJsonAsync<JsonElement>();
            order.GetProperty("responseCode").GetInt32().Should().NotBe(200);
        }

        [Fact]
        public async Task C12_Same_file_content_in_two_articles_survives_removal_from_one()
        {
            await SeedAsync();
            byte[] pdf = Pdf(1, "dùng chung");
            var a = await NewAsync(Sales, "Bài A");
            var b = await NewAsync(Sales, "Bài B");
            Guid fa = await UploadAsync(Sales, Id(a), pdf, "chung.pdf"), fb = await UploadAsync(Sales, Id(b), pdf, "chung.pdf");
            (await UploadAsync(Sales, Id(a), pdf, "chung.pdf")).Should().Be(fa, "trùng trong cùng bài → tệp đã có");
            await ApproveAsync(Coo, await SubmitAsync(Sales, await SaveAsync(Sales, a, "Bài A", "<p>a</p>", Files((fa, "Chung", "DOWNLOAD")))));
            await ApproveAsync(Coo, await SubmitAsync(Sales, await SaveAsync(Sales, b, "Bài B", "<p>b</p>", Files((fb, "Chung", "DOWNLOAD")))));
            // Không mượn được tệp của bài khác.
            (await (await PutRaw(Sales, Stamp(await DetailAsync(Sales, Id(b))), Id(b), "Bài B", "<p>b</p>", Files((fa, "Mượn", "DOWNLOAD")))).Content.ReadAsStringAsync()).Should().Contain("kh").And.Contain("\"responseCode\":400");
            // Admin xóa tệp đang dùng → bị chặn.
            using var admin = _f.CreateAuthorizedClient();
            (await admin.DeleteResultAsync($"/api/DocumentFile/Delete?id={fa}")).Fail("đang dùng trong bài viết");
            // Gỡ khỏi bài A.
            await ApproveAsync(Coo, await SubmitAsync(Sales, await SaveAsync(Sales, await DetailAsync(Sales, Id(a)), "Bài A", "<p>a2</p>", "[]")));
            (await Status($"/api/RetailPortal/ArticleFile?id={fa}")).Should().Be(HttpStatusCode.NotFound);
            (await Status($"/api/RetailPortal/ArticleFile?id={fb}")).Should().Be(HttpStatusCode.OK);
            (await Status($"/api/RetailPortal/ArticleFilePage?id={fb}&page=1")).Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task C13_Text_only_article_article_with_image_and_table_and_article_with_ten_files_all_show()
        {
            await SeedAsync();
            await ApproveAsync(Coo, await SubmitAsync(Sales, await NewAsync(Sales, "Chỉ chữ", "<p>Chỉ có chữ</p>")));
            (await PublicAsync("chi-chu")).Data.GetProperty("listFile").GetArrayLength().Should().Be(0);

            var d = await NewAsync(Sales, "Ảnh và bảng");
            Guid photo = await UploadAsync(Sales, Id(d), Png(), "bep.png", "photo");
            string body = $"<figure><img src=\"https://admin.delicare.vn/api/RetailPortal/ArticleImage?id={photo}\"><figcaption>Bếp trung tâm</figcaption></figure><table><tbody><tr><th>Khâu</th><td>Nấu</td></tr></tbody></table>";
            await ApproveAsync(Coo, await SubmitAsync(Sales, await SaveAsync(Sales, d, "Ảnh và bảng", body, null, photo)));
            var p = (await PublicAsync("anh-va-bang")).Data;
            p.GetProperty("bodyHtml").GetString().Should().Contain($"src=\"/api/RetailPortal/ArticleImage?id={photo}\"").And.Contain("alt=\"Bếp trung tâm\"").And.Contain("<th>Khâu</th>");
            p.GetProperty("coverUrl").GetString().Should().Be($"/api/RetailPortal/ArticleImage?id={photo}");
            (await Status($"/api/RetailPortal/ArticleImage?id={photo}")).Should().Be(HttpStatusCode.OK);

            d = await NewAsync(Sales, "Mười tệp");
            var files = new List<(Guid, string, string)>();
            for (int i = 1; i <= 10; i++)
            {
                files.Add((await UploadAsync(Sales, Id(d), i % 2 == 0 ? Png((byte)(i * 20)) : Pdf(1, "tệp " + i), $"t{i}{(i % 2 == 0 ? ".png" : ".pdf")}"), "Tệp " + i, i % 3 == 0 ? "DOWNLOAD" : "VIEW"));
            }
            await ApproveAsync(Coo, await SubmitAsync(Sales, await SaveAsync(Sales, d, "Mười tệp", "<p>x</p>", Files([.. files]))));
            var list = (await PublicAsync("muoi-tep")).Data.GetProperty("listFile").EnumerateArray().ToList();
            list.Select(x => x.GetProperty("name").GetString()).Should().Equal(Enumerable.Range(1, 10).Select(i => "Tệp " + i), "giữ thứ tự");
            foreach (var (fid, _, _) in files)
            {
                (await Status($"/api/RetailPortal/ArticleFilePage?id={fid}&page=1")).Should().Be(HttpStatusCode.OK);
            }
        }

        // ───────────── quy tắc khác

        [Fact]
        public async Task Bad_files_block_submission_with_the_file_name_and_office_files_are_download_only()
        {
            await SeedAsync();
            var d = await NewAsync(Sales, "Tệp lỗi");
            Guid id = Id(d);
            byte[] broken = [.. "%PDF-1.7 hỏng"u8.ToArray(), .. new byte[200]];
            byte[] docx = Office("word/document.xml");
            foreach (var (content, name, mode, expected) in new[]
            {
                (broken, "hong.pdf", "VIEW", "bị hỏng"), (Pdf(1, "khóa", "123"), "khoa.pdf", "VIEW", "có mật khẩu"), (Pdf(5), "dai.pdf", "DOWNLOAD", "tối đa 4 trang"),
                (docx, "bai.docx", "VIEW", PortalArticleFileService.OfficeViewError),
            })
            {
                Guid file = await UploadAsync(Sales, id, content, name);
                (await Sales.GetResultAsync($"/api/PortalArticle/GetFileInfo?id={id}&fileId={file}&mode={mode}")).Ok().GetProperty("error").GetString().Should().Contain(expected, "báo ngay khi tải lên");
                d = await SaveAsync(Sales, d, "Tệp lỗi", "<p>x</p>", Files((file, "Tài liệu " + name, mode)));
                var r = await Sales.PostFormAsync("/api/PortalArticle/Submit", ("Id", id), ("Stamp", Stamp(d)));
                r.Fail(expected);
                r.Message.Should().Contain("Tài liệu " + name);
            }
            Guid ok = await UploadAsync(Sales, id, docx, "bai.docx");
            d = await SaveAsync(Sales, d, "Tệp lỗi", "<p>x</p>", Files((ok, "Bản Word", "DOWNLOAD")));
            await ApproveAsync(Coo, await SubmitAsync(Sales, d));
            var f = (await PublicAsync("tep-loi")).Data.GetProperty("listFile")[0];
            f.GetProperty("kind").GetString().Should().Be("Word");
            f.GetProperty("pageCount").GetInt32().Should().Be(0, "chỉ hiện nút Tải về");
        }

        private static byte[] Office(string part)
        {
            using var ms = new MemoryStream();
            using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, true))
            {
                foreach (string n in new[] { "[Content_Types].xml", part })
                {
                    using var w = new StreamWriter(zip.CreateEntry(n).Open());
                    w.Write("<x/>");
                }
            }
            return ms.ToArray();
        }

        [Fact]
        public async Task Two_editors_pending_lock_recall_and_required_fields()
        {
            await SeedAsync();
            var d = await NewAsync(Sales, "Hai người");
            Guid id = Id(d);
            var mine = await SaveAsync(Sales, d, "Hai người", "<p>người 1</p>");
            var late = await (await PutRaw(Head, Stamp(d), id, "Hai người", "<p>người 2</p>")).Content.ReadFromJsonAsync<JsonElement>();
            late.GetProperty("responseCode").GetInt32().Should().Be(409);
            late.GetProperty("responseMessage").GetString().Should().StartWith("Bài vừa được người khác sửa");
            (await DetailAsync(Sales, id)).GetProperty("current").GetProperty("bodyHtml").GetString().Should().Be("<p>người 1</p>", "không ghi đè");

            d = await SubmitAsync(Sales, mine);
            (await (await PutRaw(Sales, Stamp(d), id, "Sửa lúc chờ", "<p>x</p>")).Content.ReadAsStringAsync()).Should().Contain("\"responseCode\":400");
            (await Sales.DeleteResultAsync($"/api/PortalArticle/DeleteDraft?id={id}")).Fail("chờ duyệt");
            d = (await Sales.PostFormAsync("/api/PortalArticle/Recall", ("Id", id))).Ok();
            d.GetProperty("current").GetProperty("status").GetString().Should().Be("DRAFT");
            (await Coo.GetResultAsync("/api/ApprovalRequest/GetMyPending?type=sal-portal-article")).ListData.GetArrayLength().Should().Be(0);
            (await Sales.DeleteResultAsync($"/api/PortalArticle/DeleteDraft?id={id}")).Ok();
            (await Sales.GetResultAsync($"/api/PortalArticle/GetDetail?id={id}")).Fail("Không tìm thấy");

            var empty = (await Sales.PostFormAsync("/api/PortalArticle/Insert", ("BodyHtml", "<p> </p>"))).Ok();
            (await Sales.PostFormAsync("/api/PortalArticle/Submit", ("Id", Id(empty)))).Fail("thiếu tiêu đề, chuyên mục, nội dung");
            (await Sales.PostFormAsync("/api/PortalArticle/Insert", ("Title", "Mai kia"), ("PublishDate", "2027-01-01"))).Fail("Ngày đăng không được sau ngày 31/12/2026");
            (await Sales.PostFormAsync("/api/PortalArticle/Insert", ("Title", "Mai"), ("PublishDate", "2026-12-31"))).Ok();
        }

        [Fact]
        public async Task Categories_are_managed_by_the_head_and_hiding_one_keeps_its_articles()
        {
            await SeedAsync();
            await ApproveAsync(Coo, await SubmitAsync(Sales, await NewAsync(Sales, "Bài chuyên mục")));
            (await Head.PostFormAsync("/api/PortalArticle/SaveCategory", ("Name", "Tuyển dụng"))).Ok();
            (await Head.PostFormAsync("/api/PortalArticle/SaveCategory", ("Name", "tuyển dụng"))).Fail("Đã có");
            (await Head.PostFormAsync("/api/PortalArticle/SaveCategory", ("Id", _category), ("Name", "Công bố"), ("SortOrder", 1), ("Status", "Inactive"))).Ok();
            var list = (await Guest.GetFromJsonAsync<JsonElement>("/api/RetailPortal/GetArticles")).GetProperty("data");
            list.GetProperty("listCategory").GetArrayLength().Should().Be(0);
            var row = list.GetProperty("listArticle").EnumerateArray().Should().ContainSingle("ẩn chuyên mục không ẩn bài").Subject;
            row.GetProperty("categoryName").GetString().Should().Be("Công bố");
            row.GetProperty("categorySlug").GetString().Should().Be("cong-bo-san-pham", "đổi tên giữ đường dẫn");
        }

        [Fact]
        public async Task Same_title_gets_its_own_path_and_list_filters_work()
        {
            await SeedAsync();
            var a = await NewAsync(Sales, "Trùng tên");
            var b = await NewAsync(Sales, "Trùng tên");
            await ApproveAsync(Coo, await SubmitAsync(Sales, a));
            await ApproveAsync(Coo, await SubmitAsync(Sales, b));
            (await PublicAsync("trung-ten")).Status.Should().Be(HttpStatusCode.OK);
            (await PublicAsync("trung-ten-2")).Status.Should().Be(HttpStatusCode.OK);
            await SaveAsync(Sales, await DetailAsync(Sales, Id(a)), "Trùng tên sửa", "<p>mới</p>");
            async Task<int> Count(string q) => (await Sales.GetResultAsync("/api/PortalArticle/GetAll?" + q)).ListData.GetArrayLength();
            (await Count("status=PUBLISHED")).Should().Be(2);
            (await Count("status=DRAFT")).Should().Be(1, "bài đang hiện có bản sửa mang cả hai nhãn");
            (await Count("searchText=trung ten sua")).Should().Be(1, "tìm không dấu");
            (await Count($"categoryId={_category2}")).Should().Be(0);
            (await Sales.DeleteResultAsync($"/api/PortalArticle/DeleteDraft?id={Id(a)}")).Ok();
            (await Count("status=DRAFT")).Should().Be(0);
            (await PublicAsync("trung-ten")).Data.GetProperty("title").GetString().Should().Be("Trùng tên", "bỏ bản sửa không đụng bản đang hiện");
        }
    }
}
