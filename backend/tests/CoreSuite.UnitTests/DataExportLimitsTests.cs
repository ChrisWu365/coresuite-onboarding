using CoreSuite.Modules.Hr.DataExports;
using CoreSuite.Modules.Hr.Features.DataExport;

namespace CoreSuite.UnitTests;

public class DataExportLimitsTests
{
    private const long Minimum = 3 * 1024 * 1024;
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(60);

    [Theory]
    [Trait("AC", "AC-51.20")]
    [InlineData(1_400_000)]
    [InlineData(2_000_000)]
    [InlineData(300_000)]
    public void A_steady_reader_of_60_kilobytes_a_second_in_bursts_is_never_ended(int burst) =>
        Assert.False(EndedAt(60_000, burst), $"Ended with bursts of {burst}.");

    [Theory]
    [Trait("AC", "AC-51.20")]
    [InlineData(1_400_000)]
    [InlineData(2_000_000)]
    [InlineData(300_000)]
    public void A_reader_of_40_kilobytes_a_second_is_ended(int burst) => Assert.True(EndedAt(40_000, burst));

    [Fact]
    [Trait("AC", "AC-51.20")]
    public void Between_two_writes_nobody_is_judged()
    {
        // After a long wait the rest of the burst has not been counted yet: it goes into the buffers in the writes that follow.
        var rule = new SlowReaderRule(Window, Minimum);
        rule.Waited(Window, 16_000);

        Assert.False(rule.IsTooSlow(TimeSpan.Zero));
        Assert.True(rule.IsTooSlow(TimeSpan.FromSeconds(1)));
    }

    [Fact]
    [Trait("AC", "AC-51.16")]
    public void A_download_stopped_before_the_first_byte_is_stopped()
    {
        var export = DataExport.Create(Guid.NewGuid(), "owner@example.com", DateTimeOffset.UtcNow);

        export.Stop(DateTimeOffset.UtcNow);

        Assert.Equal(DataExportStatus.Stopped, export.Status);
    }

    [Fact]
    [Trait("AC", "AC-51.20")]
    public void A_place_given_back_does_not_revive_an_export_that_was_never_recorded()
    {
        var slots = new ExportSlots(new Clock());
        Guid first = Guid.NewGuid(), second = Guid.NewGuid();
        slots.Reserve("a", first);
        slots.Reserve("a", second);

        slots.Undo("a", second);

        Assert.Equal(SlotOutcome.Taken, slots.Reserve("b", first).Outcome);
        Assert.Equal(SlotOutcome.Taken, slots.Reserve("c", second).Outcome);
    }

    [Fact]
    [Trait("AC", "AC-51.20")]
    public void A_restored_place_keeps_its_original_end()
    {
        var clock = new Clock();
        var slots = new ExportSlots(clock);
        Guid first = Guid.NewGuid(), second = Guid.NewGuid();
        slots.Reserve("a", first);
        slots.Confirm("a", first);
        clock.Advance(TimeSpan.FromMinutes(4));
        slots.Reserve("a", second);
        slots.Undo("a", second);
        Assert.Equal(SlotOutcome.Replaced, slots.Start("a", second));
        clock.Advance(TimeSpan.FromSeconds(61));

        Assert.Equal(SlotOutcome.Taken, slots.Reserve("b", first).Outcome);
        Assert.Equal(SlotOutcome.Taken, slots.Reserve("c", second).Outcome);
    }

    [Fact]
    [Trait("AC", "AC-51.20")]
    public void A_recorded_export_gets_its_place_back_and_an_expired_one_does_not()
    {
        var clock = new Clock();
        var slots = new ExportSlots(clock);
        Guid first = Guid.NewGuid(), second = Guid.NewGuid(), third = Guid.NewGuid();
        slots.Reserve("a", first);
        slots.Confirm("a", first);
        slots.Reserve("a", second);
        slots.Reserve("a", third);
        slots.Undo("a", third);
        // The second one was never recorded, the first one was.
        Assert.Equal(SlotOutcome.Replaced, slots.Start("a", second));
        Assert.Equal(SlotOutcome.Taken, slots.Start("a", first));
        slots.Release("a", first);

        slots.Reserve("a", first);
        slots.Confirm("a", first);
        clock.Advance(TimeSpan.FromMinutes(4));
        slots.Reserve("a", second);
        clock.Advance(TimeSpan.FromSeconds(61));
        slots.Undo("a", second);
        Assert.Equal(SlotOutcome.Taken, slots.Reserve("b", third).Outcome);
        Assert.Equal(SlotOutcome.Taken, slots.Reserve("c", third).Outcome);
    }

    // The server's write ends when the reader took its bytes; the rule is asked every second while it waits.
    private static bool EndedAt(double bytesPerSecond, int burst)
    {
        var rule = new SlowReaderRule(Window, Minimum);
        for (var written = 0; written < 40_000_000; written += burst)
        {
            var wait = TimeSpan.FromSeconds(burst / bytesPerSecond);
            for (var pending = TimeSpan.FromSeconds(1); pending < wait; pending += TimeSpan.FromSeconds(1))
            {
                if (rule.IsTooSlow(pending))
                {
                    return true;
                }
            }

            rule.Waited(wait, burst);
            // A write the buffers take at once.
            rule.Waited(TimeSpan.Zero, 1_000);
        }

        return rule.IsTooSlow(TimeSpan.FromMilliseconds(1));
    }

    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
