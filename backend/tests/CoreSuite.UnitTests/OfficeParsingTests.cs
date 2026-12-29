using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>At most two uploaded Office files are parsed at a time: more would use up the memory of the one API process.</summary>
public class OfficeParsingTests
{
    private static readonly CancellationToken None = CancellationToken.None;

    private static OfficeParsing Patient() => new(TimeSpan.FromMinutes(5));

    [Fact]
    public async Task A_third_file_waits_until_one_of_two_is_released()
    {
        var parsing = Patient();
        var first = await parsing.EnterAsync(None);
        using var second = await parsing.EnterAsync(None);

        var third = parsing.RunAsync(() => 3, None);

        Assert.False(third.IsCompleted);
        first.Dispose();
        Assert.Equal(3, await third);
    }

    [Fact]
    public async Task A_cancelled_waiter_leaves_and_takes_no_slot()
    {
        var parsing = Patient();
        var first = await parsing.EnterAsync(None);
        using var second = await parsing.EnterAsync(None);
        using var source = new CancellationTokenSource();
        var cancelled = parsing.RunAsync(() => 0, source.Token);

        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        first.Dispose();
        var next = parsing.EnterAsync(None);
        Assert.True(next.IsCompletedSuccessfully);
        Assert.False(parsing.EnterAsync(None).IsCompleted);
    }

    [Fact]
    public async Task An_exception_while_parsing_releases_the_slot()
    {
        var parsing = Patient();
        await Assert.ThrowsAsync<InvalidDataException>(() => parsing.RunAsync<int>(() => throw new InvalidDataException(), None));
        await Assert.ThrowsAsync<InvalidDataException>(() => parsing.RunAsync<int>(() => throw new InvalidDataException(), None));

        Assert.True(parsing.EnterAsync(None).IsCompletedSuccessfully);
        Assert.True(parsing.EnterAsync(None).IsCompletedSuccessfully);
        Assert.False(parsing.EnterAsync(None).IsCompleted);
    }

    [Fact]
    public async Task A_wait_that_is_too_long_is_server_busy_and_parses_nothing()
    {
        var parsing = new OfficeParsing(TimeSpan.Zero);
        using var first = await parsing.EnterAsync(None);
        using var second = await parsing.EnterAsync(None);
        var parsed = false;

        await Assert.ThrowsAsync<ServerBusyException>(() => parsing.RunAsync(() => parsed = true, None));

        Assert.False(parsed);
    }
}
