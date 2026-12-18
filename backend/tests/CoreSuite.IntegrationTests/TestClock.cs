namespace CoreSuite.IntegrationTests;

/// <summary>
/// Real time plus an offset a test can move forward. It is the clock of authenticator codes only (<c>AuthenticatorCodes.ClockKey</c>), so
/// giving every sign-in a fresh 30-second step never ages a token or a cookie. A code is accepted once per step: a user who signs in
/// twice within 30 seconds needs the clock to move on, and waiting would make the suite slow.
/// </summary>
public sealed class TestClock : TimeProvider
{
    private long _offsetTicks;

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow().AddTicks(Interlocked.Read(ref _offsetTicks));

    public void Advance(TimeSpan by) => Interlocked.Add(ref _offsetTicks, by.Ticks);
}
