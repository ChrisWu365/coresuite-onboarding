namespace CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;

/// <summary>The times of a bulk activation; settable so a test need not wait for them.</summary>
public sealed class BulkActivationLimits
{
    /// <summary>After this long no further person is started.</summary>
    public TimeSpan Budget { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>The longest wait for each lock of one person.</summary>
    public TimeSpan LockTimeout { get; set; } = TimeSpan.FromSeconds(3);
}
