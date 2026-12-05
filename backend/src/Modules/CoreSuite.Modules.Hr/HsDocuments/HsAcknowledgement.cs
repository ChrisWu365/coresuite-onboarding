using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.SharedKernel;
using Stateless;

namespace CoreSuite.Modules.Hr.HsDocuments;

/// <summary>Serialized by name in JSON and stored by name in the database.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HsAcknowledgementStatus>))]
public enum HsAcknowledgementStatus
{
    Pending,
    Acknowledged,
}

/// <summary>
/// One employee's duty to acknowledge one version of an H&amp;S document. <see cref="Status"/> changes only through
/// <see cref="Acknowledge"/>, which fires the state machine; <c>Acknowledged</c> is final, so a second acknowledgement
/// is refused here (a later endpoint decides how to answer it). Publishing a version never fires it (AC-05.5): a new
/// version gets a new <c>Pending</c> row and leaves the older rows as they are.
/// </summary>
public sealed class HsAcknowledgement
{
    // Employees who are assigned H&S documents: being onboarded or working (AC-05.8). This is the only place that decides it.
    private static readonly HashSet<LifecycleStatus> EligibleStatuses = [LifecycleStatus.OnboardingInProgress, LifecycleStatus.Active];

    private StateMachine<HsAcknowledgementStatus, HsAcknowledgementTrigger>? _machine;
    private StateMachine<HsAcknowledgementStatus, HsAcknowledgementTrigger>.TriggerWithParameters<DateTimeOffset, Guid?>? _acknowledgeTrigger;

    // Used by EF Core when it materializes a row.
    private HsAcknowledgement()
    {
    }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public Guid HsDocumentId { get; private set; }

    public int DocumentVersion { get; private set; }

    public HsAcknowledgementStatus Status { get; private set; } = HsAcknowledgementStatus.Pending;

    public DateTimeOffset AssignedAt { get; private set; }

    public DateTimeOffset? AcknowledgedAt { get; private set; }

    /// <summary>Empty when the employee acknowledged through the emailed link (there are no employee accounts).</summary>
    public Guid? AcknowledgedByUserId { get; private set; }

    private StateMachine<HsAcknowledgementStatus, HsAcknowledgementTrigger> Machine => _machine ??= BuildMachine();

    public static bool IsEligible(LifecycleStatus employeeStatus) => EligibleStatuses.Contains(employeeStatus);

    /// <summary>The statuses an employee must have to be assigned, for queries that pick "every eligible employee".</summary>
    public static LifecycleStatus[] AllowedStatuses() => [.. EligibleStatuses];

    public static HsAcknowledgement Create(Guid employeeId, Guid hsDocumentId, int documentVersion, DateTimeOffset now)
    {
        if (employeeId == Guid.Empty || hsDocumentId == Guid.Empty || documentVersion < 1)
        {
            throw new ArgumentException("An employee, a document and a version of at least 1 are required.");
        }

        return new HsAcknowledgement
        {
            Id = Guid.CreateVersion7(),
            EmployeeId = employeeId,
            HsDocumentId = hsDocumentId,
            DocumentVersion = documentVersion,
            AssignedAt = now.ToUniversalTime(),
        };
    }

    public void Acknowledge(DateTimeOffset now, Guid? userId = null) => Machine.Fire(_acknowledgeTrigger!, now, userId);

    private StateMachine<HsAcknowledgementStatus, HsAcknowledgementTrigger> BuildMachine()
    {
        var machine = new StateMachine<HsAcknowledgementStatus, HsAcknowledgementTrigger>(() => Status, status => Status = status);
        machine.OnUnhandledTrigger((status, trigger) => throw new DomainException(new Error(
            ErrorKind.Conflict, "hs_acknowledgement_transition_refused", $"'{trigger}' is not allowed while the acknowledgement is {status}.")));
        _acknowledgeTrigger = machine.SetTriggerParameters<DateTimeOffset, Guid?>(HsAcknowledgementTrigger.Acknowledge);

        machine.Configure(HsAcknowledgementStatus.Pending)
            .Permit(HsAcknowledgementTrigger.Acknowledge, HsAcknowledgementStatus.Acknowledged);
        // Acknowledged is final: no trigger leaves it.
        machine.Configure(HsAcknowledgementStatus.Acknowledged)
            .OnEntryFrom(_acknowledgeTrigger, (now, userId) =>
            {
                AcknowledgedAt = now.ToUniversalTime();
                AcknowledgedByUserId = userId;
            });
        return machine;
    }
}

internal enum HsAcknowledgementTrigger
{
    Acknowledge,
}
