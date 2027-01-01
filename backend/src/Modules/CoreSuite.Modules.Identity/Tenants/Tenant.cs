using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;
using Stateless;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>Serialized by name in JSON and stored by name in the database.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TenantStatus>))]
public enum TenantStatus
{
    Trial,
    Active,
    PastDue,
    Suspended,

    /// <summary>The company is waiting to be deleted: closed to everybody but its export (slice 60).</summary>
    Leaving,
}

/// <summary>
/// A customer company. Users are global; <see cref="TenantMember"/> says which tenants a user may work in. Deleted only
/// by the database function of slice 60, never through this model.
/// <see cref="Status"/> changes only through the methods below, which fire the state machine; an unlisted move throws
/// <see cref="DomainException"/> (409) and changes nothing. The platform administrator changes it (slice 34).
/// </summary>
public sealed class Tenant : AuditableEntity
{
    public const int IdMaxLength = 64;
    public const int NameMaxLength = 200;
    public const int ReplyToMaxLength = 256;

    private readonly List<TenantRole> _roles = [];
    private StateMachine<TenantStatus, TenantTrigger>? _machine;

    // Used by EF Core when it materializes a row.
    private Tenant()
    {
    }

    /// <summary>A Guid as text (Finbuckle's tenant id is a string).</summary>
    public string Id { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public TenantStatus Status { get; private set; }

    /// <summary>The status a cancelled deletion gives back; set only while <see cref="Status"/> is <see cref="TenantStatus.Leaving"/>.</summary>
    public TenantStatus? StatusBeforeLeaving { get; private set; }

    /// <summary>The address replies to the company's emails go to (slice 42); null for none. Set by the platform administrator only.</summary>
    public string? ReplyTo { get; private set; }

    /// <summary>When access ends; empty means it never does.</summary>
    public DateTimeOffset? ExpiresAt { get; private set; }

    /// <summary>PostgreSQL's <c>xmin</c> row version: the optimistic-concurrency token of the platform edit forms (AC-34.13).</summary>
    public uint Version { get; private set; }

    /// <summary>The three system roles, created with the tenant. Loaded only when asked for (<c>Include</c>); a new tenant always has them.</summary>
    public IReadOnlyList<TenantRole> Roles => _roles;

    private StateMachine<TenantStatus, TenantTrigger> Machine => _machine ??= BuildMachine();

    /// <summary>A new tenant starts as <see cref="TenantStatus.Trial"/> or <see cref="TenantStatus.Active"/>, never in a blocked state, with its three system roles.</summary>
    public static Tenant Create(string id, string name, TenantStatus initialStatus = TenantStatus.Active, DateTimeOffset? expiresAt = null)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > IdMaxLength)
        {
            throw new ArgumentException("A tenant id of 1 to 64 characters is required.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name) || name.Length > NameMaxLength)
        {
            throw new ArgumentException("A tenant name of 1 to 200 characters is required.", nameof(name));
        }

        if (initialStatus is not (TenantStatus.Trial or TenantStatus.Active))
        {
            throw new ArgumentException("A tenant starts as Trial or Active.", nameof(initialStatus));
        }

        var tenant = new Tenant { Id = id, Name = name, Status = initialStatus, ExpiresAt = expiresAt?.ToUniversalTime() };
        tenant._roles.AddRange(Enum.GetValues<SystemRole>().Select(key => TenantRole.CreateSystem(id, key)));
        return tenant;
    }

    /// <summary>
    /// The one access rule: a tenant is open unless it is suspended, leaving or its expiry has passed (the moment of expiry itself
    /// already counts as passed). Used by the access guard, <c>me</c>, the tenant directory and the invitation acceptance, nowhere else; the platform list reads the directory.
    /// </summary>
    public bool IsOpenOn(DateTimeOffset now) =>
        Status is not (TenantStatus.Suspended or TenantStatus.Leaving) && (ExpiresAt is null || ExpiresAt > now);

    /// <summary>A leaving company keeps its export, also when it was suspended or expired before (AC-60.6). For the access guard only.</summary>
    public bool IsOpenForExportOn(DateTimeOffset now) => Status == TenantStatus.Leaving || IsOpenOn(now);

    /// <summary>Changes the company name; the caller has checked that it is not empty and not in use.</summary>
    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > NameMaxLength)
        {
            throw new ArgumentException("A tenant name of 1 to 200 characters is required.", nameof(name));
        }

        Name = name;
    }

    /// <summary>Sets or clears (<c>null</c>) the reply-to address; the caller has checked that it is one valid email address.</summary>
    public void SetReplyTo(string? replyTo)
    {
        if (replyTo is { Length: > ReplyToMaxLength })
        {
            throw new ArgumentException($"A reply-to address of at most {ReplyToMaxLength} characters is required.", nameof(replyTo));
        }

        ReplyTo = replyTo;
    }

    /// <summary>The statuses the tenant may move to from where it is now, read from the state machine.</summary>
    public IReadOnlyList<TenantStatus> AllowedStatuses() =>
        // The deletion has its own endpoints: neither of its triggers is a status change.
        [.. Machine.GetPermittedTriggers()
            .Where(trigger => trigger is not (TenantTrigger.ScheduleDeletion or TenantTrigger.CancelDeletion))
            .Select(TargetOf).Order()];

    /// <summary>Moves to <paramref name="target"/> through the machine; any other move throws <see cref="DomainException"/> (409).</summary>
    public void MoveTo(TenantStatus target) =>
        Machine.Fire(TriggerFor(target) ?? throw new DomainException(Refused(Status, target)));

    public void Activate() => Machine.Fire(TenantTrigger.Activate);

    public void MarkPastDue() => Machine.Fire(TenantTrigger.MarkPastDue);

    public void Suspend() => Machine.Fire(TenantTrigger.Suspend);

    /// <summary>Moves to <see cref="TenantStatus.Leaving"/> and remembers the status before.</summary>
    public void ScheduleDeletion()
    {
        var before = Status;
        Machine.Fire(TenantTrigger.ScheduleDeletion);
        StatusBeforeLeaving = before;
    }

    /// <summary>Gives a leaving company exactly the status it had.</summary>
    public void CancelDeletion()
    {
        Machine.Fire(TenantTrigger.CancelDeletion);
        StatusBeforeLeaving = null;
    }

    /// <summary>Sets the end of access, or clears it with <c>null</c>. Status is not touched.</summary>
    public void SetExpiry(DateTimeOffset? expiresAt) => ExpiresAt = expiresAt?.ToUniversalTime();

    // The machine's own table decides what is allowed; these two only translate between a target status and its trigger.
    // Trial is a starting status, never a target: no trigger leads back to it.
    private static TenantTrigger? TriggerFor(TenantStatus target) => target switch
    {
        TenantStatus.Active => TenantTrigger.Activate,
        TenantStatus.PastDue => TenantTrigger.MarkPastDue,
        TenantStatus.Suspended => TenantTrigger.Suspend,
        _ => null,
    };

    private static TenantStatus TargetOf(TenantTrigger trigger) => trigger switch
    {
        TenantTrigger.Activate => TenantStatus.Active,
        TenantTrigger.MarkPastDue => TenantStatus.PastDue,
        _ => TenantStatus.Suspended,
    };

    private static Error Refused(TenantStatus status, TenantStatus target) =>
        new(ErrorKind.Conflict, "tenant_transition_refused", $"A company that is {TransitionRefusal.InWords(status)} cannot become {TransitionRefusal.InWords(target)}. Reload the page to see what has changed.");

    private StateMachine<TenantStatus, TenantTrigger> BuildMachine()
    {
        var machine = new StateMachine<TenantStatus, TenantTrigger>(() => Status, status => Status = status);
        machine.OnUnhandledTrigger((status, _) => throw new DomainException(new Error(
            ErrorKind.Conflict, "tenant_transition_refused", TransitionRefusal.Message("company", status))));

        machine.Configure(TenantStatus.Trial)
            .Permit(TenantTrigger.ScheduleDeletion, TenantStatus.Leaving)
            .Permit(TenantTrigger.Activate, TenantStatus.Active)
            .Permit(TenantTrigger.Suspend, TenantStatus.Suspended);
        machine.Configure(TenantStatus.Active)
            .Permit(TenantTrigger.ScheduleDeletion, TenantStatus.Leaving)
            .Permit(TenantTrigger.MarkPastDue, TenantStatus.PastDue)
            .Permit(TenantTrigger.Suspend, TenantStatus.Suspended);
        machine.Configure(TenantStatus.PastDue)
            .Permit(TenantTrigger.ScheduleDeletion, TenantStatus.Leaving)
            .Permit(TenantTrigger.Activate, TenantStatus.Active)
            .Permit(TenantTrigger.Suspend, TenantStatus.Suspended);
        machine.Configure(TenantStatus.Suspended)
            .Permit(TenantTrigger.ScheduleDeletion, TenantStatus.Leaving)
            .Permit(TenantTrigger.Activate, TenantStatus.Active);
        machine.Configure(TenantStatus.Leaving)
            .PermitDynamic(TenantTrigger.CancelDeletion, () => StatusBeforeLeaving
                ?? throw new InvalidOperationException("A leaving company has no status to go back to."));
        return machine;
    }
}

internal enum TenantTrigger
{
    Activate,
    MarkPastDue,
    Suspend,
    ScheduleDeletion,
    CancelDeletion,
}
