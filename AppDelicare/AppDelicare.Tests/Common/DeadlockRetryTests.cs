using AppDelicare.Services.Implement;
using FluentAssertions;

namespace AppDelicare.Tests.Common
{
    /// <summary>KHT-FINAL: đọc lại khi khóa chéo – tối đa 3 lần, lỗi khác không thử lại.</summary>
    public class DeadlockRetryTests
    {
        [Theory]
        [InlineData(0, 1)]
        [InlineData(2, 3)]
        public async Task Reads_again_until_success(int failures, int expectedReads)
        {
            int reads = 0, resets = 0;
            int value = await DeadlockRetry.ReadAsync("test", () => ++reads <= failures ? throw new TimeoutException() : Task.FromResult(7), () => resets++, ex => ex is TimeoutException);
            value.Should().Be(7);
            reads.Should().Be(expectedReads);
            resets.Should().Be(failures);
        }

        [Fact]
        public async Task Gives_up_after_three_reads_and_never_retries_other_errors()
        {
            int reads = 0;
            await FluentActions.Awaiting(() => DeadlockRetry.ReadAsync<int>("test", () => { reads++; throw new TimeoutException(); }, () => { }, _ => true)).Should().ThrowAsync<TimeoutException>();
            reads.Should().Be(DeadlockRetry.MaxAttempts);
            reads = 0;
            await FluentActions.Awaiting(() => DeadlockRetry.ReadAsync<int>("test", () => { reads++; throw new InvalidOperationException(); }, () => { })).Should().ThrowAsync<InvalidOperationException>();
            reads.Should().Be(1);
        }
    }
}
