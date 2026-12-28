using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;
using Stateless;

namespace CoreSuite.Modules.Hr.Outbox;

/// <summary>What an outbox job emails. Stored by name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EmailOutboxKind>))]
public enum EmailOutboxKind
{
    /// <summary>A fresh H&amp;S link for one employee.</summary>
    HsLink,

    /// <summary>The completion email of a candidate's onboarding, with the signed documents attached (Slice 16).</summary>
    OnboardingComplete,
}

/// <summary>Serialized by name in JSON and stored by name in the database.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EmailOutboxStatus>))]
public enum EmailOutboxStatus
{
    Pending,
    Sent,
    Failed,

    /// <summary>The email is no longer wanted: the admin copied a new link, or the candidate was closed. Final.</summary>
    Cancelled,
}

/// <summary>
/// One email waiting to be sent by the background sender. <see cref="Status"/> changes only through the state
/// machine: <c>Pending --Sent--&gt; Sent</c> (final); <c>Pending --AttemptFailed--&gt; Pending</c> with a back-off, or
/// <c>Failed</c> at the <see cref="MaxAttempts"/>th failed attempt; <c>Failed --Retry--&gt; Pending</c>;
/// <c>Pending</c> or <c>Failed</c> <c>--Cancel--&gt; Cancelled</c> (final, like <c>Sent</c>). No address is stored:
/// the recipient is read from the employee (or, for a candidate job, the candidate) when the job is sent. A job is for exactly
/// one of an employee and a candidate.
/// </summary>
public sealed class EmailOutboxItem
{
    public const int MaxAttempts = 5;

    public const int LastErrorMaxLength = 200;

    // Wait after the 1st, 2nd, 3rd and 4th failed attempt; the 5th failure ends in Failed.
    private static readonly TimeSpan[] BackOff = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(60)];

    private StateMachine<EmailOutboxStatus, EmailOutboxTrigger>? _machine;
    private StateMachine<EmailOutboxStatus, EmailOutboxTrigger>.TriggerWithParameters<DateTimeOffset>? _sentTrigger;
    private StateMachine<EmailOutboxStatus, EmailOutboxTrigger>.TriggerWithParameters<string, DateTimeOffset>? _failedTrigger;
    private StateMachine<EmailOutboxStatus, EmailOutboxTrigger>.TriggerWithParameters<DateTimeOffset>? _retryTrigger;
    private StateMachine<EmailOutboxStatus, EmailOutboxTrigger>.TriggerWithParameters<DateTimeOffset>? _cancelTrigger;

    // Used by EF Core when it materializes a row.
    private EmailOutboxItem()
    {
    }

    public Guid Id { get; private set; }

    public EmailOutboxKind Kind { get; private set; }

    /// <summary>The employee the job is for; null for a candidate job.</summary>
    public Guid? EmployeeId { get; private set; }

    /// <summary>The candidate the job is for; null for an employee job.</summary>
    public Guid? CandidateId { get; private set; }

    public EmailOutboxStatus Status { get; private set; } = EmailOutboxStatus.Pending;

    public int Attempts { get; private set; }

    public DateTimeOffset NextAttemptAt { get; private set; }

    /// <summary>An exception type name or a fixed code; never a message, an address or a token.</summary>
    public string? LastError { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    private StateMachine<EmailOutboxStatus, EmailOutboxTrigger> Machine => _machine ??= BuildMachine();

    /// <summary>The wait before the next attempt after the <paramref name="failedAttempts"/>th failed one (1 to 4).</summary>
    public static TimeSpan BackOffAfter(int failedAttempts) => BackOff[failedAttempts - 1];

    /// <summary>A job for a candidate (<see cref="EmailOutboxKind.OnboardingComplete"/>).</summary>
    public static EmailOutboxItem CreateForCandidate(EmailOutboxKind kind, Guid candidateId, DateTimeOffset now)
    {
        if (candidateId == Guid.Empty)
        {
            throw new ArgumentException("A candidate is required.", nameof(candidateId));
        }

        return new EmailOutboxItem
        {
            Id = Guid.CreateVersion7(),
            Kind = kind,
            CandidateId = candidateId,
            NextAttemptAt = now.ToUniversalTime(),
            CreatedAt = now.ToUniversalTime(),
        };
    }

    public static EmailOutboxItem Create(EmailOutboxKind kind, Guid employeeId, DateTimeOffset now)
    {
        if (employeeId == Guid.Empty)
        {
            throw new ArgumentException("An employee is required.", nameof(employeeId));
        }

        return new EmailOutboxItem
        {
            Id = Guid.CreateVersion7(),
            Kind = kind,
            EmployeeId = employeeId,
            NextAttemptAt = now.ToUniversalTime(),
            CreatedAt = now.ToUniversalTime(),
        };
    }

    public void MarkSent(DateTimeOffset now) => Machine.Fire(_sentTrigger!, now);

    /// <summary>Counts a failed attempt: waits per the back-off table, or ends in <c>Failed</c> at the last attempt.</summary>
    public void AttemptFailed(string error, DateTimeOffset now) => Machine.Fire(_failedTrigger!, error, now);

    /// <summary>Puts a <c>Failed</c> job back to <c>Pending</c> with no attempts, due now.</summary>
    public void Retry(DateTimeOffset now) => Machine.Fire(_retryTrigger!, now);

    /// <summary>Withdraws a <c>Pending</c> or <c>Failed</c> job for good; it is never sent or retried.</summary>
    public void Cancel(DateTimeOffset now) => Machine.Fire(_cancelTrigger!, now);

    private StateMachine<EmailOutboxStatus, EmailOutboxTrigger> BuildMachine()
    {
        var machine = new StateMachine<EmailOutboxStatus, EmailOutboxTrigger>(() => Status, status => Status = status);
        machine.OnUnhandledTrigger((status, trigger) => throw new DomainException(new Error(
            ErrorKind.Conflict, "email_outbox_transition_refused", $"'{trigger}' is not allowed while the email job is {status}.")));
        _sentTrigger = machine.SetTriggerParameters<DateTimeOffset>(EmailOutboxTrigger.Sent);
        _failedTrigger = machine.SetTriggerParameters<string, DateTimeOffset>(EmailOutboxTrigger.AttemptFailed);
        _retryTrigger = machine.SetTriggerParameters<DateTimeOffset>(EmailOutboxTrigger.Retry);
        _cancelTrigger = machine.SetTriggerParameters<DateTimeOffset>(EmailOutboxTrigger.Cancel);

        // The destination is chosen from the attempt count the failure is about to make, so the 5th failure ends in Failed.
        machine.Configure(EmailOutboxStatus.Pending)
            .Permit(EmailOutboxTrigger.Sent, EmailOutboxStatus.Sent)
            .Permit(EmailOutboxTrigger.Cancel, EmailOutboxStatus.Cancelled)
            .PermitDynamic(_failedTrigger, (_, _) => Attempts + 1 >= MaxAttempts ? EmailOutboxStatus.Failed : EmailOutboxStatus.Pending)
            .OnEntryFrom(_failedTrigger, RecordFailure)
            .OnEntryFrom(_retryTrigger, now =>
            {
                Attempts = 0;
                NextAttemptAt = now.ToUniversalTime();
            });
        machine.Configure(EmailOutboxStatus.Failed)
            .Permit(EmailOutboxTrigger.Retry, EmailOutboxStatus.Pending)
            .Permit(EmailOutboxTrigger.Cancel, EmailOutboxStatus.Cancelled)
            .OnEntryFrom(_failedTrigger, RecordFailure);
        // Sent and Cancelled are final: no trigger leaves them.
        machine.Configure(EmailOutboxStatus.Sent)
            .OnEntryFrom(_sentTrigger, now =>
            {
                SentAt = now.ToUniversalTime();
                LastError = null;
            });
        return machine;
    }

    private void RecordFailure(string error, DateTimeOffset now)
    {
        Attempts++;
        LastError = error.Length > LastErrorMaxLength ? error[..LastErrorMaxLength] : error;
        if (Status == EmailOutboxStatus.Pending)
        {
            NextAttemptAt = now.ToUniversalTime() + BackOffAfter(Attempts);
        }
    }
}

internal enum EmailOutboxTrigger
{
    Sent,
    AttemptFailed,
    Retry,
    Cancel,
}
