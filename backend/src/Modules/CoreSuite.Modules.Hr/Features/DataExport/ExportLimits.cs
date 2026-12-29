namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>The fixed limits of a download. One instance for the application; only tests replace it, to be fast.</summary>
public sealed record ExportLimits
{
    /// <summary>The reader must take at least <see cref="MinimumBytes"/> in this much time spent waiting for it (AC-51.20).</summary>
    public TimeSpan SlowWindow { get; init; } = TimeSpan.FromSeconds(60);

    public long MinimumBytes { get; init; } = 3 * 1024 * 1024;

    public TimeSpan AccessCheckEvery { get; init; } = TimeSpan.FromSeconds(30);

    public TimeSpan LockRetryDelay { get; init; } = TimeSpan.FromSeconds(2);

    public int LockTries { get; init; } = 15;

    /// <summary>How often the end of an export is saved before it is given up (a short database error).</summary>
    public int EndTries { get; init; } = 5;

    public TimeSpan EndRetryDelay { get; init; } = TimeSpan.FromSeconds(1);
}

/// <summary>What a running download shares with the others: the places, the limits, the tickets and the server's shutdown.</summary>
public sealed record ExportRuntime(ExportSlots Slots, ExportLimits Limits, ExportTickets Tickets, CancellationToken Stopping);
