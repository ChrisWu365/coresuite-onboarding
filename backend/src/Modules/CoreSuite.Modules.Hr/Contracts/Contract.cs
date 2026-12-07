using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using Stateless;

namespace CoreSuite.Modules.Hr.Contracts;

/// <summary>
/// An employment contract: the unsigned PDF sent to an employee and, later, the signed PDF that comes back.
/// <see cref="Status"/> changes only through the methods below, each of which fires the state machine; an illegal
/// move throws <see cref="DomainException"/>. <c>Signed</c>, <c>Cancelled</c> and <c>Expired</c> are final.
/// </summary>
public sealed class Contract : AuditableEntity
{
    public const int TitleMaxLength = 200;

    // Contracts are offered while the employee is being onboarded or working (AC-04.1). Offboarding and inactive
    // employees are refused (AC-04.3, AC-06.10); this is the only place that decides it.
    private static readonly HashSet<LifecycleStatus> StatusesAllowingNewContract =
        [LifecycleStatus.OnboardingInProgress, LifecycleStatus.Active];

    public static readonly Error EmployeeNotEligible = new(
        ErrorKind.Conflict, "employee_not_eligible", "A contract cannot be created for an employee in this status.");

    public static readonly Error TitleRequired = new(ErrorKind.Validation, "title_required", "Title is required.", "title");

    public static readonly Error TitleTooLong = new(
        ErrorKind.Validation, "title_too_long", $"Title must be at most {TitleMaxLength} characters.", "title");

    public static readonly Error ExpiryNotInFuture = new(
        ErrorKind.Validation, "expiry_not_in_future", "The sign-by date must be after today.", "expiresOn");

    private StateMachine<ContractStatus, ContractTrigger>? _machine;
    private StateMachine<ContractStatus, ContractTrigger>.TriggerWithParameters<DateTimeOffset, DateOnly?>? _sendTrigger;
    private StateMachine<ContractStatus, ContractTrigger>.TriggerWithParameters<Guid, DateTimeOffset>? _signTrigger;
    private StateMachine<ContractStatus, ContractTrigger>.TriggerWithParameters<DateOnly>? _expireTrigger;

    // Used by EF Core when it materializes a row.
    private Contract()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>The employee the contract is for. Empty while the contract belongs to a candidate who is not yet an employee.</summary>
    public Guid? EmployeeId { get; private set; }

    /// <summary>The candidate whose onboarding agreement this is; kept when the candidate becomes an employee.</summary>
    public Guid? CandidateId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public ContractStatus Status { get; private set; } = ContractStatus.Draft;

    public Guid UnsignedDocumentId { get; private set; }

    public Guid? SignedDocumentId { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public DateTimeOffset? SignedAt { get; private set; }

    /// <summary>The last day the employee may sign (New Zealand calendar day); empty means the contract never expires.</summary>
    public DateOnly? ExpiresOn { get; private set; }

    private StateMachine<ContractStatus, ContractTrigger> Machine => _machine ??= BuildMachine();

    public static bool IsAllowedFor(LifecycleStatus employeeStatus) => StatusesAllowingNewContract.Contains(employeeStatus);

    /// <summary>Creates a contract for an unsigned PDF that is already stored; it starts in <c>ReadyToSend</c>.</summary>
    public static Contract Create(Guid employeeId, string title, Guid unsignedDocumentId)
    {
        if (employeeId == Guid.Empty || unsignedDocumentId == Guid.Empty)
        {
            throw new ArgumentException("An employee and an unsigned document are required.");
        }

        var contract = new Contract
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            Title = NormalizeTitle(title),
            UnsignedDocumentId = unsignedDocumentId,
        };
        contract.Machine.Fire(ContractTrigger.Ready);
        return contract;
    }

    /// <summary>Creates the agreement of a candidate from its stored PDF; it starts in <c>ReadyToSend</c>.</summary>
    public static Contract CreateForCandidate(Guid candidateId, string title, Guid unsignedDocumentId)
    {
        if (candidateId == Guid.Empty || unsignedDocumentId == Guid.Empty)
        {
            throw new ArgumentException("A candidate and an unsigned document are required.");
        }

        var contract = new Contract
        {
            Id = Guid.CreateVersion7(),
            CandidateId = candidateId,
            Title = NormalizeTitle(title),
            UnsignedDocumentId = unsignedDocumentId,
        };
        contract.Machine.Fire(ContractTrigger.Ready);
        return contract;
    }

    /// <summary>
    /// The status to show and to decide on at <paramref name="today"/>: a <c>Sent</c> contract past its sign-by date is
    /// <c>Expired</c> even though nothing has written that down yet (there is no background job).
    /// </summary>
    public ContractStatus EffectiveStatus(DateOnly today) => IsLapsed(today) ? ContractStatus.Expired : Status;

    /// <summary>
    /// Hands a candidate's agreement to the employee the candidate became, so HR records the signed copy like any
    /// employee contract. The status and <see cref="CandidateId"/> are kept.
    /// </summary>
    public void AssignToEmployee(Guid employeeId)
    {
        if (employeeId == Guid.Empty)
        {
            throw new ArgumentException("An employee is required.", nameof(employeeId));
        }

        if (EmployeeId is not null)
        {
            throw new DomainException(new Error(ErrorKind.Conflict, "contract_already_assigned", "The contract already belongs to an employee."));
        }

        EmployeeId = employeeId;
    }

    public void MarkReady() => Machine.Fire(ContractTrigger.Ready);

    /// <summary>Marks the contract as emailed. <paramref name="expiresOn"/> must lie after today when given.</summary>
    public void Send(DateTimeOffset now, DateOnly? expiresOn)
    {
        EnsureExpiryAfterToday(now, expiresOn);
        Machine.Fire(_sendTrigger!, now, expiresOn);
    }

    /// <summary>
    /// Throws what <see cref="Send"/> would throw, without changing anything. The send handler calls it before the
    /// email goes out, so a contract that cannot be sent never gets an email.
    /// </summary>
    public void EnsureCanSend(DateTimeOffset now, DateOnly? expiresOn)
    {
        if (!Machine.CanFire(_sendTrigger!, now, expiresOn))
        {
            throw InvalidTransition(Status, ContractTrigger.Send);
        }

        EnsureExpiryAfterToday(now, expiresOn);
    }

    /// <summary>True when the contract is <c>Sent</c> and its sign-by date has passed at <paramref name="today"/> but nothing has recorded it yet.</summary>
    public bool NeedsExpiry(DateOnly today) => IsLapsed(today);

    /// <summary>
    /// Throws what <see cref="Sign"/> would throw for a non-<c>Sent</c> contract, without changing anything. The sign
    /// handler calls it before the signed PDF is stored, so a refused upload leaves no file behind.
    /// </summary>
    public void EnsureCanSign()
    {
        if (Status != ContractStatus.Sent)
        {
            throw InvalidTransition(Status, ContractTrigger.Sign);
        }
    }

    public void Sign(Guid signedDocumentId, DateTimeOffset now) => Machine.Fire(_signTrigger!, signedDocumentId, now);

    public void Cancel() => Machine.Fire(ContractTrigger.Cancel);

    /// <summary>Persists the lapse of a <c>Sent</c> contract whose sign-by date has passed at <paramref name="today"/>.</summary>
    public void Expire(DateOnly today) => Machine.Fire(_expireTrigger!, today);

    private static void EnsureExpiryAfterToday(DateTimeOffset now, DateOnly? expiresOn)
    {
        if (expiresOn is { } date && date <= WorkCalendar.Today(now))
        {
            throw new DomainException(ExpiryNotInFuture);
        }
    }

    private bool IsLapsed(DateOnly today) => Status == ContractStatus.Sent && ExpiresOn is { } expiresOn && today > expiresOn;

    private StateMachine<ContractStatus, ContractTrigger> BuildMachine()
    {
        var machine = new StateMachine<ContractStatus, ContractTrigger>(() => Status, status => Status = status);
        machine.OnUnhandledTrigger((status, trigger) => throw InvalidTransition(status, trigger));
        _sendTrigger = machine.SetTriggerParameters<DateTimeOffset, DateOnly?>(ContractTrigger.Send);
        _signTrigger = machine.SetTriggerParameters<Guid, DateTimeOffset>(ContractTrigger.Sign);
        _expireTrigger = machine.SetTriggerParameters<DateOnly>(ContractTrigger.Expire);

        machine.Configure(ContractStatus.Draft)
            .Permit(ContractTrigger.Ready, ContractStatus.ReadyToSend);
        machine.Configure(ContractStatus.ReadyToSend)
            // Nothing to email without the unsigned PDF.
            .PermitIf(_sendTrigger, ContractStatus.Sent, (_, _) => UnsignedDocumentId != Guid.Empty)
            .Permit(ContractTrigger.Cancel, ContractStatus.Cancelled);
        machine.Configure(ContractStatus.Sent)
            // A signed contract needs its signed PDF.
            .PermitIf(_signTrigger, ContractStatus.Signed, (signedDocumentId, _) => signedDocumentId != Guid.Empty)
            .Permit(ContractTrigger.Cancel, ContractStatus.Cancelled)
            .PermitIf(_expireTrigger, ContractStatus.Expired, IsLapsed);
        // Signed, Cancelled and Expired are final: no trigger leaves them.

        machine.Configure(ContractStatus.Sent)
            .OnEntryFrom(_sendTrigger, (now, expiresOn) =>
            {
                SentAt = now.ToUniversalTime();
                ExpiresOn = expiresOn;
            });
        machine.Configure(ContractStatus.Signed)
            .OnEntryFrom(_signTrigger, (signedDocumentId, now) =>
            {
                SignedDocumentId = signedDocumentId;
                SignedAt = now.ToUniversalTime();
            });

        return machine;
    }

    private static DomainException InvalidTransition(ContractStatus status, ContractTrigger trigger) =>
        new(new Error(ErrorKind.Conflict, "contract_transition_refused", $"'{trigger}' is not allowed while the contract is {status}."));

    private static string NormalizeTitle(string? title)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        return trimmed.Length switch
        {
            0 => throw new DomainException(TitleRequired),
            > TitleMaxLength => throw new DomainException(TitleTooLong),
            _ => trimmed,
        };
    }
}
