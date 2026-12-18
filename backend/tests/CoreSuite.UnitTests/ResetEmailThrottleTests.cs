using CoreSuite.Modules.Identity.Security;

namespace CoreSuite.UnitTests;

/// <summary>At most three reset emails per address and hour (AC-32.11).</summary>
public class ResetEmailThrottleTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    [Trait("AC", "AC-32.11")]
    public void The_fourth_request_in_an_hour_is_refused_and_the_spelling_of_the_address_does_not_matter()
    {
        var throttle = new ResetEmailThrottle(new Clock());

        Assert.True(throttle.TryAcquire("alex@example.com"));
        Assert.True(throttle.TryAcquire(" ALEX@example.com "));
        Assert.True(throttle.TryAcquire("Alex@Example.com"));
        Assert.False(throttle.TryAcquire("alex@example.com"));
        Assert.True(throttle.TryAcquire("sam@example.com"));
    }

    [Fact]
    [Trait("AC", "AC-32.11")]
    public void A_request_counts_for_one_hour_only()
    {
        var clock = new Clock();
        var throttle = new ResetEmailThrottle(clock);
        for (var request = 0; request < ResetEmailThrottle.MaxPerHour; request++)
        {
            Assert.True(throttle.TryAcquire("alex@example.com"));
        }

        clock.Now = clock.Now.AddMinutes(59);
        Assert.False(throttle.TryAcquire("alex@example.com"));
        clock.Now = clock.Now.AddMinutes(2);

        Assert.True(throttle.TryAcquire("alex@example.com"));
    }
}
