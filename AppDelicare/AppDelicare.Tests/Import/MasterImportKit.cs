using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AppDelicare.Model.Entity;
using AppDelicare.Tests.Integration;
using FluentAssertions;

namespace AppDelicare.Tests.Import
{
    /// <summary>NAP-1: ứng dụng thử với kho tệp riêng + các lệnh của màn Nhập dữ liệu gốc.</summary>
    internal sealed class MasterImportKit : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "dc-nap-" + Guid.NewGuid().ToString("N"));
        public InMemoryApiFactory Factory { get; } = new();

        public MasterImportKit(bool initial = true, params (string Key, string Value)[] settings)
        {
            Factory.Settings["DocumentStorage:RootPath"] = Root;
            Factory.Settings["MasterImport:InitialLoadEnabled"] = initial ? "true" : "false";
            // KHT-FINAL (D-231): bộ tệp mẫu của test ghi định lượng món ở sheet 15 (luồng khi Định lượng 1 suất TẮT) – đặt rõ; test bật ghi đè qua settings.
            Factory.Settings["BusinessRules:DishPortion:Enabled"] = "false";
            foreach (var (k, v) in settings) Factory.Settings[k] = v;
            Factory.Clock.FixedNow = new DateTime(2026, 12, 27, 9, 0, 0);
        }

        public HttpClient Admin() => Factory.CreateAuthorizedClient();

        /// <summary>Người dùng thường: màn có quyền Xem + Nhập (<paramref name="screens"/>), loại duyệt có Xem + Duyệt (<paramref name="approves"/>).</summary>
        public async Task<HttpClient> UserAsync(string name, string[] screens, params string[] approves)
        {
            Admin().Dispose();
            var userId = Guid.NewGuid();
            await Factory.SeedAsync(db =>
            {
                var group = Guid.NewGuid();
                db.User.Add(new User { Id = userId, UserName = name, IsActive = true, IsAdmin = false });
                db.UserGroup.Add(new UserGroup { Id = group, Name = "[TEST] " + name });
                db.UserClaim.Add(new UserClaim { Id = Guid.NewGuid(), UserId = userId, UserGroupId = group });
                foreach (string link in screens.Select(s => "#/" + s).Concat(approves.Select(a => "#/wf-inbox?type=" + a)))
                {
                    var menu = Guid.NewGuid();
                    bool approve = link.Contains("type=", StringComparison.Ordinal);
                    db.ObjectMenu.Add(new ObjectMenu { Id = menu, Name = link, MetaLink = link, IsActive = true });
                    db.UserRole.Add(new UserRole { Id = Guid.NewGuid(), UserGroupId = group, ObjectMenuId = menu, AllowAccess = true, AllowEdit = approve, AllowAdd = false, AllowDelete = false, AllowPrint = false, AllowExport = false, AllowImport = !approve });
                }
                return Task.CompletedTask;
            });
            return Factory.CreateAuthorizedClient(userId);
        }

        public static async Task<HttpResponseMessage> UploadAsync(HttpClient c, byte[] file, string name = "nap.xlsx")
        {
            using var form = new MultipartFormDataContent();
            var content = new ByteArrayContent(file);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            form.Add(content, "File", name);
            return await c.PostAsync("/api/MasterImport/Check", form);
        }

        public static async Task<JsonElement> CheckAsync(HttpClient c, MasterImportBook book) => (await LegacyResult.ReadAsync(await UploadAsync(c, book.Bytes()))).Ok();

        public static Guid Id(JsonElement batch) => batch.GetProperty("batchId").GetGuid();
        public static int Int(JsonElement e, string name) => e.GetProperty(name).GetInt32();

        public static async Task<List<JsonElement>> RowsAsync(HttpClient c, Guid batchId, string group, string? table = null)
        {
            var r = await c.GetResultAsync($"/api/MasterImport/GetRows?batchId={batchId}&group={group}&table={table}&pageSize=200");
            r.Code.Should().Be(200, r.Message);
            return [.. r.ListData.EnumerateArray()];
        }

        public static void Forbidden(HttpResponseMessage r) => r.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        public void Dispose()
        {
            Factory.Dispose();
            if (Directory.Exists(Root)) Directory.Delete(Root, true);
        }
    }
}
