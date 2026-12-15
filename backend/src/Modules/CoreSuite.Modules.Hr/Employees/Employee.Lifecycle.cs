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
    public const int OffboardingNotesMaxLength = 2000;

    public static readonly Error OffboardingBeforeStart = new(
        ErrorKind.Validation, "offboarding_before_start", "The offboarding date cannot be before the employee's start date.", "offboardingDate");

    private StateMachine<LifecycleStatus, EmployeeTrigger>? _machine;

    private StateMachine<LifecycleStatus, EmployeeTrigger>.TriggerWithParameters<DateOnly, string?>? _startOffboardingTrigger;

    private StateMachine<LifecycleStatus, EmployeeTrigger> Machine => _machine ??= BuildMachine();

    /// <summary>
    /// <c>OnboardingInProgress</c> to <c>Active</c>. Only the candidate activation fires it, on the employee it has just
    /// created, so a worker is stored as <c>Active</c>. An employee in any other status refuses it.
    /// </summary>
    public void Activate() => Machine.Fire(EmployeeTrigger.Activate);

    /// <summary>
    /// <c>OnboardingInProgress</c> or <c>Active</c> to <c>OffboardingInProgress</c> (a hire who
    /// withdraws before starting leaves too). Blank <paramref name="notes"/> are stored as none.
    /// </summary>
    public void StartOffboarding(DateOnly offboardingDate, string? notes, DateOnly today)
    {
        // Checked only for a transition the machine would allow, so an employee in the wrong status keeps the 409
        // "transition refused" instead of a date error. A start date still ahead (a hire who withdraws) or none at all
        // accepts any date: the date is then the day the person stopped being expected, not a day worked.
        if (Machine.CanFire(EmployeeTrigger.StartOffboarding)
            && StartDate is { } start && start <= today && offboardingDate < start)
        {
            throw new DomainException(OffboardingBeforeStart);
        }

        Machine.Fire(_startOffboardingTrigger!, offboardingDate, notes);
    }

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

        _startOffboardingTrigger = machine.SetTriggerParameters<DateOnly, string?>(EmployeeTrigger.StartOffboarding);

        machine.Configure(LifecycleStatus.OnboardingInProgress)
            .Permit(EmployeeTrigger.Activate, LifecycleStatus.Active)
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
