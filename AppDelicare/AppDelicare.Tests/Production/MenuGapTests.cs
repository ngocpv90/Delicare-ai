using System.Security.Claims;
using AppDelicare.Data.Connection;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Services.Implement;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace AppDelicare.Tests.Production
{
    /// <summary>PLAN-E07-4 (UAT 13/12): lý do "Chưa có kế hoạch" nêu đúng thực đơn chưa có / còn Nháp / chưa công bố – kế hoạch chỉ dùng thực đơn Đã công bố.</summary>
    public class MenuGapTests
    {
        private static readonly DateTime Day = new(2026, 12, 14);

        private static DatabaseContext Db()
        {
            var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
            http.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(CurrentActor.UserIdClaim, Guid.NewGuid().ToString())], "Test"));
            var options = new DbContextOptionsBuilder<DatabaseContext>().UseInMemoryDatabase("menugap-" + Guid.NewGuid()).Options;
            return new DatabaseContext(options, new CurrentActor(http));
        }

        private static async Task AddMenu(DatabaseContext db, string code, string status, DateTime from)
        {
            db.Menu.Add(new AppDelicare.Model.Entity.Menu
            {
                Id = Guid.NewGuid(), Code = code, Name = "[DEMO] " + code, MenuType = MenuScope.Common, Status = status, VersionNo = 1,
                EffectiveFrom = from, EffectiveTo = from.AddDays(6), CreatedDate = DateTime.Now,
            });
            await db.SaveChangesAsync(ConstantHelper.TypeSave.Insert);
        }

        [Fact]
        public async Task No_menu_says_no_common_menu()
        {
            using var db = Db();
            var gap = await ProductionRules.MenuGapAsync(db, Day);
            gap.Should().NotBeNull();
            gap!.Value.Reason.Should().Be("Chưa có thực đơn tuần cho ngày 14/12");
        }

        [Fact]
        public async Task Draft_menu_is_named_with_its_code()
        {
            using var db = Db();
            await AddMenu(db, "NU-261214-002", MenuStatus.Draft, Day);
            var gap = await ProductionRules.MenuGapAsync(db, Day);
            gap!.Value.Reason.Should().Be("Thực đơn tuần 14/12 – 20/12 còn nháp – kế hoạch chỉ dùng thực đơn đã công bố");
            gap.Value.Action.Should().Contain("Kế hoạch kinh doanh › Thực đơn tuần (tuần 14/12 – 20/12) → Gửi duyệt → COO Duyệt và Công bố");
        }

        [Fact]
        public async Task Approved_not_published_and_published_menu()
        {
            using var db = Db();
            await AddMenu(db, "NU-A", MenuStatus.Approved, Day);
            (await ProductionRules.MenuGapAsync(db, Day))!.Value.Reason.Should().Contain("tuần 14/12 – 20/12 đã duyệt nhưng chưa công bố");
            await AddMenu(db, "NU-B", MenuStatus.Published, Day.AddDays(-1));
            (await ProductionRules.MenuGapAsync(db, Day)).Should().BeNull("đã có thực đơn công bố – lý do khác, bấm Lập lại");
        }
    }
}
