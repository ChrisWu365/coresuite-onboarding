using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

[Trait("AC", "AC-53.19")]
public class EmailQuotaTests
{
    private static readonly DateTimeOffset Noon = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void An_unknown_plan_allows_one_turn() => Assert.Equal(10, new EmailQuota().LinkEmailsAllowed(Noon));

    [Fact]
    public void A_success_without_the_header_means_no_daily_limit_until_a_header_says_otherwise()
    {
        var quota = new EmailQuota();
        quota.Answered(null, Noon);
        Assert.Equal(100, quota.LinkEmailsAllowed(Noon));
        quota.Answered(3, Noon);
        quota.Answered(null, Noon);
        Assert.Equal(10, quota.LinkEmailsAllowed(Noon));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(75, 5)]
    [InlineData(80, 0)]
    [InlineData(95, 0)]
    public void A_limited_plan_stops_link_emails_at_80(int used, int allowed)
    {
        var quota = new EmailQuota();
        quota.Answered(used, Noon);

        Assert.Equal(allowed, quota.LinkEmailsAllowed(Noon));
    }

    [Fact]
    public void Used_today_is_the_header_plus_what_was_sent_since_and_starts_again_at_midnight_UTC()
    {
        var quota = new EmailQuota();
        quota.Answered(10, Noon);
        quota.Sent(68, Noon);
        Assert.Equal(2, quota.LinkEmailsAllowed(Noon));
        Assert.Equal(10, quota.LinkEmailsAllowed(Noon.AddHours(12)));
    }

    [Theory]
    [InlineData(true, 10)]
    [InlineData(false, 100)]
    [Trait("AC", "AC-53.20")]
    public void A_refusal_uses_the_day_up_until_the_next_midnight_UTC(bool daily, int afterwards)
    {
        var quota = new EmailQuota();
        quota.Answered(null, Noon);
        quota.Refused(daily, Noon);

        Assert.True(quota.IsUsedUp(Noon.AddHours(11)));
        Assert.Equal(0, quota.LinkEmailsAllowed(Noon.AddHours(11)));
        Assert.False(quota.IsUsedUp(Noon.AddHours(12)));
        Assert.Equal(afterwards, quota.LinkEmailsAllowed(Noon.AddHours(12)));
    }

    [Fact]
    public void Without_a_daily_limit_a_batch_of_100_goes_at_once()
    {
        var quota = new EmailQuota();
        quota.AssumeNoDailyLimit();
        quota.Sent(500, Noon);

        Assert.Equal(100, quota.LinkEmailsAllowed(Noon));
    }

    [Fact]
    public void After_a_restart_the_sends_add_to_the_reported_number()
    {
        var quota = new EmailQuota();
        quota.Answered(70, Noon);
        quota.Sent(10, Noon);

        Assert.Equal(0, quota.LinkEmailsAllowed(Noon));
    }

    [Fact]
    public void An_unknown_plan_stops_link_emails_at_80_too()
    {
        var quota = new EmailQuota();
        quota.Sent(75, Noon);

        Assert.Equal(5, quota.LinkEmailsAllowed(Noon));
    }

    [Fact]
    public void A_newer_report_replaces_an_older_one_and_an_older_request_changes_nothing()
    {
        var quota = new EmailQuota();
        quota.Answered(75, Noon);
        quota.Answered(72, Noon.AddSeconds(1));
        Assert.Equal(8, quota.LinkEmailsAllowed(Noon));
        quota.Answered(79, Noon.AddSeconds(-1));
        Assert.Equal(8, quota.LinkEmailsAllowed(Noon));
    }

    [Fact]
    public void An_answer_to_a_request_of_an_earlier_day_changes_no_count()
    {
        var quota = new EmailQuota();
        var tomorrow = Noon.AddDays(1);
        quota.Answered(70, tomorrow);
        quota.Sent(10, Noon);
        quota.Answered(79, Noon);

        Assert.Equal(10, quota.LinkEmailsAllowed(tomorrow));
    }

    [Fact]
    public void In_the_first_minute_of_a_day_a_reported_number_is_ignored_and_a_refusal_holds_for_that_minute_only()
    {
        var quota = new EmailQuota();
        var justAfter = new DateTimeOffset(2027, 3, 2, 0, 0, 30, TimeSpan.Zero);
        quota.Answered(90, justAfter);
        Assert.Equal(10, quota.LinkEmailsAllowed(justAfter));

        quota.Refused(true, justAfter);

        Assert.True(quota.IsUsedUp(justAfter.AddSeconds(29)));
        Assert.False(quota.IsUsedUp(justAfter.AddSeconds(31)));
    }
}
