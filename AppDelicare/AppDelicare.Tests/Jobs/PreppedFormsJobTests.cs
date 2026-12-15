using System.Reflection;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Option;
using AppDelicare.Services.Interface;
using AppDelicare.Services.Jobs;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace AppDelicare.Tests.Jobs
{
    /// <summary>GAP-PREP-1 (anh chốt 11/12/2026 "tự sinh mã khi bật cờ"): job PreppedForms gọi CreatePreppedForms khi bật sơ chế; tắt (R11) → bỏ qua, không gọi.</summary>
    public class PreppedFormsJobTests
    {
        public class IngredientSpy : DispatchProxy
        {
            public int Calls;
            protected override object? Invoke(MethodInfo? m, object?[]? args)
            {
                if (m?.Name != nameof(IIngredientService.CreatePreppedForms)) throw new NotSupportedException(m?.Name);
                Calls++;
                return Task.FromResult<AppDelicare.Data.Interface.IResult<int>>(Result<int>.Success(7, "7"));
            }
        }

        private static (PreppedFormsJob Job, IngredientSpy Spy) Make(string mode)
        {
            var svc = DispatchProxy.Create<IIngredientService, IngredientSpy>();
            var rules = new BusinessRulesOptions();
            rules.Prep.Mode = mode;
            return (new PreppedFormsJob(svc, Options.Create(rules)), (IngredientSpy)(object)svc);
        }

        [Theory]
        [InlineData("MEASURE")]
        [InlineData("FULL")]
        public async Task Prep_on_creates_missing_prepped_codes(string mode)
        {
            var (job, spy) = Make(mode);
            var r = await job.RunAsync(new DateTime(2026, 12, 11, 5, 0, 0), CancellationToken.None);
            spy.Calls.Should().Be(1);
            r.Status.Should().Be(JobRunStatus.Succeeded);
            r.RowsProcessed.Should().Be(7);
        }

        [Fact]
        public async Task Prep_off_skips_without_creating()
        {
            var (job, spy) = Make("OFF");
            var r = await job.RunAsync(new DateTime(2026, 12, 11, 5, 0, 0), CancellationToken.None);
            spy.Calls.Should().Be(0);
            r.Status.Should().Be(JobRunStatus.Skipped);
        }
    }
}
