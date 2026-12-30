namespace CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;

/// <summary>The times of a bulk activation.</summary>
public sealed record BulkActivationLimits
{
    /// <summary>After this long no further person is started.</summary>
    public TimeSpan Budget { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>The longest wait for each lock of one person.</summary>
    public TimeSpan LockTimeout { get; init; } = TimeSpan.FromSeconds(3);
}
