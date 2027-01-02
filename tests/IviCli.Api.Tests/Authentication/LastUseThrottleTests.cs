using IviCli.Api.Authentication;
using Shouldly;

namespace IviCli.Api.Tests.Authentication;

public sealed class LastUseThrottleTests
{
    private static readonly DateTimeOffset Start = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(59, false)]
    [InlineData(60, true)]
    public void A_token_is_due_again_a_minute_after_it_was_last_due(int seconds, bool due)
    {
        var throttle = new LastUseThrottle();
        throttle.TakeIfDue("abc", Start).ShouldBeTrue();

        throttle.TakeIfDue("abc", Start.AddSeconds(seconds)).ShouldBe(due);
    }

    [Fact]
    public void Each_token_is_due_on_its_own()
    {
        var throttle = new LastUseThrottle();
        throttle.TakeIfDue("abc", Start).ShouldBeTrue();

        throttle.TakeIfDue("def", Start).ShouldBeTrue();
    }

    [Fact]
    public void Of_many_requests_at_once_one_is_due()
    {
        var throttle = new LastUseThrottle();
        var due = 0;

        Parallel.For(0, 1000, new ParallelOptions { MaxDegreeOfParallelism = 4 }, _ =>
        {
            if (throttle.TakeIfDue("abc", Start))
            {
                Interlocked.Increment(ref due);
            }
        });

        due.ShouldBe(1);
    }
}
