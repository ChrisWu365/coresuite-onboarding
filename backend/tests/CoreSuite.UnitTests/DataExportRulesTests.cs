using CoreSuite.Modules.Hr.Features.DataExport;

namespace CoreSuite.UnitTests;

public class DataExportRulesTests
{
    [Theory]
    [Trait("AC", "AC-51.10")]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("+64 21", "'+64 21")]
    [InlineData("-x", "'-x")]
    [InlineData("@x", "'@x")]
    [InlineData("  =x", "'  =x")]
    [InlineData("＝x", "'＝x")]
    [InlineData("＋x", "'＋x")]
    [InlineData("－x", "'－x")]
    [InlineData("＠x", "'＠x")]
    [InlineData("\tx", "'\tx")]
    [InlineData("\r\nx", "\"'\r\nx\"")]
    [InlineData("Māori, \"Te\"", "\"Māori, \"\"Te\"\"\"")]
    [InlineData("plain = text", "plain = text")]
    public void A_text_cell_is_quoted_and_a_formula_gets_an_apostrophe(string text, string cell) => Assert.Equal(cell, CsvCells.Cell(text));

    [Fact]
    [Trait("AC", "AC-51.5")]
    public void Other_values_are_written_exactly_and_never_get_an_apostrophe()
    {
        Assert.Equal("-12.50", CsvCells.Cell(-12.50m));
        Assert.Equal("true", CsvCells.Cell(true));
        Assert.Equal("2026-03-04", CsvCells.Cell(new DateOnly(2026, 3, 4)));
        Assert.Equal("2026-03-03T11:00:00.0000000+00:00", CsvCells.Cell(new DateTimeOffset(2026, 3, 4, 0, 0, 0, TimeSpan.FromHours(13))));
        Assert.Equal(string.Empty, CsvCells.Cell(null));
    }

    [Theory]
    [Trait("AC", "AC-51.6")]
    [InlineData("../../etc/passwd", "_.._etc_passwd")]
    [InlineData("a<>:\"/\\|?*b", "a_________b")]
    [InlineData(" .hidden. ", "hidden")]
    [InlineData("CON", "_CON")]
    [InlineData("com1.pdf", "_com1.pdf")]
    [InlineData("a\u202Eb\u0001c", "a_b_c")]
    [InlineData("...", "unnamed")]
    public void A_name_cannot_leave_its_folder_or_be_refused_by_Windows(string name, string safe) => Assert.Equal(safe, ExportPaths.Segment(name, 60));

    [Fact]
    [Trait("AC", "AC-51.6")]
    public void A_long_name_is_cut_without_splitting_a_character()
    {
        Assert.Equal(new string('x', 59), ExportPaths.Segment(new string('x', 59) + "\U0001F600tail", 60));
    }

    [Fact]
    [Trait("AC", "AC-51.20")]
    public void A_reader_that_takes_too_little_in_a_minute_of_waiting_is_too_slow()
    {
        var rule = new SlowReaderRule(TimeSpan.FromSeconds(60), 3_000_000);
        for (var i = 0; i < 59; i++)
        {
            rule.Waited(TimeSpan.FromSeconds(1), 10_000);
        }

        Assert.False(rule.IsTooSlow(TimeSpan.FromMilliseconds(1)));
        Assert.True(rule.IsTooSlow(TimeSpan.FromSeconds(1)), "A write that never ends counts.");
        rule.Waited(TimeSpan.FromSeconds(1), 3_000_000);
        Assert.False(rule.IsTooSlow(TimeSpan.FromMilliseconds(1)));
    }

    [Fact]
    [Trait("AC", "AC-51.16")]
    public void A_paused_reader_is_too_slow_also_after_buffers_took_much_at_once()
    {
        var rule = new SlowReaderRule(TimeSpan.FromSeconds(60), 3_000_000);
        rule.Waited(TimeSpan.Zero, 10_000_000);

        Assert.False(rule.IsTooSlow(TimeSpan.FromSeconds(59)));
        Assert.True(rule.IsTooSlow(TimeSpan.FromSeconds(60)));
    }

    [Fact]
    [Trait("AC", "AC-51.20")]
    public void Time_without_waiting_for_the_reader_does_not_count_and_old_waits_are_forgotten()
    {
        var rule = new SlowReaderRule(TimeSpan.FromSeconds(60), 3_000_000);
        rule.Waited(TimeSpan.Zero, 0);
        Assert.False(rule.IsTooSlow(TimeSpan.FromMilliseconds(1)));
        rule.Waited(TimeSpan.FromSeconds(1), 5_000_000);
        for (var i = 0; i < 200; i++)
        {
            rule.Waited(TimeSpan.FromSeconds(1), 1_000);
        }

        Assert.True(rule.IsTooSlow(TimeSpan.FromMilliseconds(1)), "The fast start has left the window.");
    }

    [Fact]
    [Trait("AC", "AC-51.20")]
    public void Two_exports_run_at_once_one_per_company_and_a_new_request_replaces_a_waiting_one()
    {
        var time = new SteppedTime();
        var slots = new ExportSlots(time);
        Guid first = Guid.NewGuid(), second = Guid.NewGuid(), third = Guid.NewGuid();

        Assert.Equal(SlotOutcome.Taken, slots.Reserve("a", first).Outcome);
        var replaced = slots.Reserve("a", second);
        Assert.Equal((SlotOutcome.Taken, (Guid?)first), (replaced.Outcome, replaced.Replaced));
        Assert.Equal(SlotOutcome.Replaced, slots.Start("a", first));
        Assert.Equal(SlotOutcome.Taken, slots.Start("a", second));
        Assert.Equal(SlotOutcome.CompanyRunning, slots.Reserve("a", third).Outcome);
        Assert.Equal(SlotOutcome.Replaced, slots.Start("a", second));
        Assert.Equal(SlotOutcome.Taken, slots.Reserve("b", third).Outcome);
        Assert.Equal(SlotOutcome.Full, slots.Reserve("c", first).Outcome);
        Assert.Equal(SlotOutcome.Full, slots.Start("c", first));
        slots.Release("a", second);
        Assert.Equal(SlotOutcome.Taken, slots.Reserve("c", first).Outcome);
    }

    [Fact]
    [Trait("AC", "AC-51.2")]
    public void A_wrong_code_gives_the_place_back_and_an_unused_one_expires()
    {
        var time = new SteppedTime();
        var slots = new ExportSlots(time);
        Guid first = Guid.NewGuid(), second = Guid.NewGuid();
        slots.Reserve("a", first);
        slots.Confirm("a", first);
        slots.Reserve("a", second);
        slots.Undo("a", second);
        Assert.Equal(SlotOutcome.Taken, slots.Start("a", first));
        slots.Release("a", first);

        slots.Reserve("a", first);
        slots.Reserve("b", second);
        time.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));
        Assert.Equal(SlotOutcome.Taken, slots.Reserve("c", Guid.NewGuid()).Outcome);
    }

    private sealed class SteppedTime : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
