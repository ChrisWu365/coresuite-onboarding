using CoreSuite.SharedKernel;
using Stateless;

namespace CoreSuite.Modules.Hr.Employees;

internal enum EmployeeTrigger
{
    Activate,
    StartOffboarding,
    CompleteOffboarding,
}

/// <summary>
/// The lifecycle state machine. <see cref="LifecycleStatus"/> changes only through the methods here; an illegal move
/// throws <see cref="DomainException"/>.
/// </summary>
public sealed partial class Employee
{
    public const int OverrideReasonMaxLength = 500;

    public const int OffboardingNotesMaxLength = 2000;

    public static readonly Error OverrideReasonInvalid = new(
        ErrorKind.Validation, "override_reason_invalid",
        $"The override reason must be 1 to {OverrideReasonMaxLength} characters and not blank.", "overrideReason");

    private StateMachine<LifecycleStatus, EmployeeTrigger>? _machine;
    private StateMachine<LifecycleStatus, EmployeeTrigger>.TriggerWithParameters<IReadOnlyList<string>, string?>? _activateTrigger;

    private StateMachine<LifecycleStatus, EmployeeTrigger>.TriggerWithParameters<DateOnly, string?>? _startOffboardingTrigger;

    private StateMachine<LifecycleStatus, EmployeeTrigger> Machine => _machine ??= BuildMachine();

    /// <summary>Whether <paramref name="reason"/> is a usable override reason: 1 to 500 characters, not only whitespace.</summary>
    public static bool IsValidOverrideReason(string? reason) =>
        !string.IsNullOrWhiteSpace(reason) && reason.Trim().Length <= OverrideReasonMaxLength;

    /// <summary>The refusal of an activation whose readiness items are unmet and that carries no override (409 with the items).</summary>
    public static Error ActivationBlocked(IReadOnlyList<string> unmetItems) => new(
        ErrorKind.Conflict, "activation_blocked", "The employee is not ready to be activated.", null,
        new Dictionary<string, object?> { ["missingItems"] = unmetItems.ToArray() });

    /// <summary>
    /// <c>OnboardingInProgress</c> to <c>Active</c>. Allowed when nothing is <paramref name="unmetItems"/> or when a valid
    /// <paramref name="overrideReason"/> (null means none) accepts the gaps: an admin may activate despite them, and the
    /// caller records the reason. A malformed reason is refused even when nothing is unmet, so the rule does not
    /// depend on the employee's data. Nothing changes when this throws.
    /// </summary>
    public void Activate(IReadOnlyList<string> unmetItems, string? overrideReason)
    {
        ArgumentNullException.ThrowIfNull(unmetItems);
        if (overrideReason is not null && !IsValidOverrideReason(overrideReason))
        {
            throw new DomainException(OverrideReasonInvalid);
        }

        // A guard that refuses in OnboardingInProgress is the readiness guard: tell the admin what is missing.
        if (LifecycleStatus == LifecycleStatus.OnboardingInProgress && !Machine.CanFire(_activateTrigger!, unmetItems, overrideReason))
        {
            throw new DomainException(ActivationBlocked(unmetItems));
        }

        Machine.Fire(_activateTrigger!, unmetItems, overrideReason);
    }

    /// <summary>
    /// <c>OnboardingInProgress</c> or <c>Active</c> to <c>OffboardingInProgress</c>, without the activation guards (a hire who
    /// withdraws before starting leaves too). Blank <paramref name="notes"/> are stored as none.
    /// </summary>
    public void StartOffboarding(DateOnly offboardingDate, string? notes) =>
        Machine.Fire(_startOffboardingTrigger!, offboardingDate, notes);

    /// <summary>
    /// <c>OffboardingInProgress</c> to <c>Inactive</c> (final); the offboarding date becomes the employee's end date. Ending the
    /// site assignments is the caller's part of the same transaction.
    /// </summary>
    public void CompleteOffboarding() => Machine.Fire(EmployeeTrigger.CompleteOffboarding);

    private StateMachine<LifecycleStatus, EmployeeTrigger> BuildMachine()
    {
        var machine = new StateMachine<LifecycleStatus, EmployeeTrigger>(() => LifecycleStatus, status => LifecycleStatus = status);
        machine.OnUnhandledTrigger((status, trigger) => throw new DomainException(new Error(
            ErrorKind.Conflict, "employee_transition_refused", $"'{trigger}' is not allowed while the employee is {status}.")));
        _activateTrigger = machine.SetTriggerParameters<IReadOnlyList<string>, string?>(EmployeeTrigger.Activate);

        _startOffboardingTrigger = machine.SetTriggerParameters<DateOnly, string?>(EmployeeTrigger.StartOffboarding);

        machine.Configure(LifecycleStatus.OnboardingInProgress)
            // Ready, or knowingly overridden: the reason itself is validated before the trigger fires.
            .PermitIf(_activateTrigger, LifecycleStatus.Active, (unmet, reason) => unmet.Count == 0 || reason is not null)
            .Permit(EmployeeTrigger.StartOffboarding, LifecycleStatus.OffboardingInProgress);
        machine.Configure(LifecycleStatus.Active)
            .Permit(EmployeeTrigger.StartOffboarding, LifecycleStatus.OffboardingInProgress);
        machine.Configure(LifecycleStatus.OffboardingInProgress)
            .OnEntryFrom(_startOffboardingTrigger, (date, notes) =>
            {
                OffboardingDate = date;
                OffboardingNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
            })
            .Permit(EmployeeTrigger.CompleteOffboarding, LifecycleStatus.Inactive);
        // Inactive is final: no trigger is configured, so every one is refused.
        machine.Configure(LifecycleStatus.Inactive)
            .OnEntryFrom(EmployeeTrigger.CompleteOffboarding, () => EndDate = OffboardingDate);
        return machine;
    }
}
