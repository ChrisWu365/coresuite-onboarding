namespace CoreSuite.Modules.Hr.Auditing;

/// <summary>Hands out one microsecond-spaced timestamp after another, so audit rows of one transaction keep their order.</summary>
internal sealed class AuditClock(DateTimeOffset start)
{
    private int _count;

    public DateTimeOffset Next() => start.AddTicks(_count++ * TimeSpan.TicksPerMicrosecond);
}
