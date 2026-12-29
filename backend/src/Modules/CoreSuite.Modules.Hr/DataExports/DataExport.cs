using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;
using Stateless;

namespace CoreSuite.Modules.Hr.DataExports;

/// <summary>Serialized by name in JSON and stored by name in the database.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DataExportStatus>))]
public enum DataExportStatus
{
    /// <summary>The code was confirmed; the download has not started.</summary>
    Prepared,

    /// <summary>The download never started: its 5 minutes passed or a new export replaced it.</summary>
    NotStarted,

    Running,

    /// <summary>The server sent the whole file.</summary>
    Completed,

    /// <summary>The download ended early: the client went away or was too slow, or the access ended.</summary>
    Stopped,

    /// <summary>The server failed.</summary>
    Failed,
}

/// <summary>
/// One export of a company's data (slice 51). The entry is the record of who took what: it is never deleted, and
/// <see cref="Status"/> changes only through the state machine: <c>Prepared --Start--&gt; Running</c>, then
/// <c>--Complete--&gt; Completed</c>, <c>--Stop--&gt; Stopped</c> or <c>--Fail--&gt; Failed</c>; <c>Prepared</c> can also
/// <c>--Fail--&gt; Failed</c> (the view log could not be saved), <c>--Stop--&gt; Stopped</c> (cancelled while it started) or
/// <c>--Expire--&gt; NotStarted</c> (replaced).
/// </summary>
public sealed class DataExport
{
    public const int RequestedByEmailMaxLength = 320;

    /// <summary>How long after the request the download may still start.</summary>
    public static readonly TimeSpan StartWindow = TimeSpan.FromMinutes(5);

    public static readonly Error NotStartable = new(
        ErrorKind.Conflict, "export_not_startable", "This download was already used or is too late. Ask for a new export.");

    private StateMachine<DataExportStatus, Trigger>? _machine;
    private StateMachine<DataExportStatus, Trigger>.TriggerWithParameters<DateTimeOffset>? _startTrigger;

    // Used by EF Core when it materializes a row.
    private DataExport()
    {
    }

    private enum Trigger
    {
        Start,
        Complete,
        Stop,
        Fail,
        Expire,
    }

    public Guid Id { get; private set; }

    /// <summary>The member's account id.</summary>
    public Guid RequestedBy { get; private set; }

    /// <summary>The member's email at the time: the account may change it later.</summary>
    public string RequestedByEmail { get; private set; } = string.Empty;

    public DateTimeOffset RequestedAt { get; private set; }

    public DataExportStatus Status { get; private set; } = DataExportStatus.Prepared;

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public int? FileCount { get; private set; }

    public int? MissingFileCount { get; private set; }

    public long? SizeBytes { get; private set; }

    private StateMachine<DataExportStatus, Trigger> Machine => _machine ??= BuildMachine();

    public static DataExport Create(Guid requestedBy, string requestedByEmail, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        RequestedBy = requestedBy,
        RequestedByEmail = requestedByEmail,
        RequestedAt = now.ToUniversalTime(),
    };

    /// <summary>A confirmed export whose start window passed reads as not started, although nothing wrote that yet.</summary>
    public DataExportStatus EffectiveStatus(DateTimeOffset now) =>
        Status == DataExportStatus.Prepared && now - RequestedAt > StartWindow ? DataExportStatus.NotStarted : Status;

    public void Start(DateTimeOffset now)
    {
        var machine = Machine;
        machine.Fire(_startTrigger!, now);
        StartedAt = now.ToUniversalTime();
    }

    public void Complete(int fileCount, int missingFileCount, long sizeBytes, DateTimeOffset now)
    {
        End(Trigger.Complete, now);
        FileCount = fileCount;
        MissingFileCount = missingFileCount;
        SizeBytes = sizeBytes;
    }

    public void Stop(DateTimeOffset now) => End(Trigger.Stop, now);

    public void Fail(DateTimeOffset now) => End(Trigger.Fail, now);

    public void Expire(DateTimeOffset now) => End(Trigger.Expire, now);

    private void End(Trigger trigger, DateTimeOffset now)
    {
        Machine.Fire(trigger);
        EndedAt = now.ToUniversalTime();
    }

    private StateMachine<DataExportStatus, Trigger> BuildMachine()
    {
        var machine = new StateMachine<DataExportStatus, Trigger>(() => Status, status => Status = status);
        machine.OnUnhandledTrigger((_, _) => throw new DomainException(NotStartable));
        _startTrigger = machine.SetTriggerParameters<DateTimeOffset>(Trigger.Start);

        machine.Configure(DataExportStatus.Prepared)
            .PermitIf(_startTrigger, DataExportStatus.Running, now => now - RequestedAt <= StartWindow)
            .Permit(Trigger.Stop, DataExportStatus.Stopped)
            .Permit(Trigger.Fail, DataExportStatus.Failed)
            .Permit(Trigger.Expire, DataExportStatus.NotStarted);
        machine.Configure(DataExportStatus.Running)
            .Permit(Trigger.Complete, DataExportStatus.Completed)
            .Permit(Trigger.Stop, DataExportStatus.Stopped)
            .Permit(Trigger.Fail, DataExportStatus.Failed);
        // NotStarted, Completed, Stopped and Failed are final: no trigger leaves them.
        return machine;
    }
}
