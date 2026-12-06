using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public class EmailOutboxItemTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 1, 0, 0, TimeSpan.FromHours(13));

    private static EmailOutboxItem NewJob() => EmailOutboxItem.Create(EmailOutboxKind.HsLink, Guid.NewGuid(), Now);

    private static EmailOutboxItem FailedJob()
    {
        var job = NewJob();
        for (var attempt = 0; attempt < EmailOutboxItem.MaxAttempts; attempt++)
        {
            job.AttemptFailed("TimeoutException", Now);
        }

        return job;
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public void Create_starts_pending_and_due_now_in_utc()
    {
        var employeeId = Guid.NewGuid();

        var job = EmailOutboxItem.Create(EmailOutboxKind.HsLink, employeeId, Now);

        Assert.NotEqual(Guid.Empty, job.Id);
        Assert.Equal((EmailOutboxKind.HsLink, employeeId, EmailOutboxStatus.Pending, 0), (job.Kind, job.EmployeeId, job.Status, job.Attempts));
        Assert.Equal(Now.ToUniversalTime(), job.NextAttemptAt);
        Assert.Equal(Now.ToUniversalTime(), job.CreatedAt);
        Assert.Equal(TimeSpan.Zero, job.NextAttemptAt.Offset);
        Assert.Null(job.LastError);
        Assert.Null(job.SentAt);
        Assert.Throws<ArgumentException>(() => EmailOutboxItem.Create(EmailOutboxKind.HsLink, Guid.Empty, Now));
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public void MarkSent_moves_a_pending_job_to_sent_and_stamps_the_time()
    {
        var job = NewJob();
        job.AttemptFailed("TimeoutException", Now);

        job.MarkSent(Now.AddMinutes(2));

        Assert.Equal(EmailOutboxStatus.Sent, job.Status);
        Assert.Equal(Now.AddMinutes(2).ToUniversalTime(), job.SentAt);
        Assert.Null(job.LastError);
    }

    [Theory]
    [Trait("AC", "AC-05.11")]
    [InlineData(1, 1)]
    [InlineData(2, 5)]
    [InlineData(3, 15)]
    [InlineData(4, 60)]
    public void A_failed_attempt_stays_pending_and_waits_by_the_back_off_table(int failedAttempts, int minutes)
    {
        var job = NewJob();
        var at = Now;
        for (var attempt = 0; attempt < failedAttempts; attempt++)
        {
            job.AttemptFailed("TimeoutException", at);
        }

        Assert.Equal(EmailOutboxStatus.Pending, job.Status);
        Assert.Equal(failedAttempts, job.Attempts);
        Assert.Equal("TimeoutException", job.LastError);
        Assert.Equal(at.ToUniversalTime() + TimeSpan.FromMinutes(minutes), job.NextAttemptAt);
        Assert.Equal(TimeSpan.FromMinutes(minutes), EmailOutboxItem.BackOffAfter(failedAttempts));
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public void The_fifth_failed_attempt_ends_in_failed_and_keeps_the_last_due_time()
    {
        var job = NewJob();
        for (var attempt = 0; attempt < EmailOutboxItem.MaxAttempts - 1; attempt++)
        {
            job.AttemptFailed("TimeoutException", Now);
        }

        var dueBefore = job.NextAttemptAt;
        job.AttemptFailed("ResendException", Now);

        Assert.Equal((EmailOutboxStatus.Failed, 5, "ResendException"), (job.Status, job.Attempts, job.LastError));
        Assert.Equal(dueBefore, job.NextAttemptAt);
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public void The_last_error_is_cut_to_the_column_length()
    {
        var job = NewJob();

        job.AttemptFailed(new string('x', 500), Now);

        Assert.Equal(EmailOutboxItem.LastErrorMaxLength, job.LastError!.Length);
    }

    [Fact]
    [Trait("AC", "AC-05.21")]
    public void Retry_puts_a_failed_job_back_to_pending_with_no_attempts_and_due_now()
    {
        var job = FailedJob();
        var later = Now.AddHours(3);

        job.Retry(later);

        Assert.Equal((EmailOutboxStatus.Pending, 0), (job.Status, job.Attempts));
        Assert.Equal(later.ToUniversalTime(), job.NextAttemptAt);
        job.AttemptFailed("TimeoutException", later);
        Assert.Equal(later.ToUniversalTime() + TimeSpan.FromMinutes(1), job.NextAttemptAt);
    }

    [Fact]
    [Trait("AC", "AC-05.21")]
    public void Retry_is_refused_unless_the_job_is_failed()
    {
        var pending = NewJob();
        var sent = NewJob();
        sent.MarkSent(Now);

        Assert.Equal("email_outbox_transition_refused", Assert.Throws<DomainException>(() => pending.Retry(Now)).Error.Code);
        Assert.Equal(ErrorKind.Conflict, Assert.Throws<DomainException>(() => sent.Retry(Now)).Error.Kind);
        Assert.Equal(EmailOutboxStatus.Pending, pending.Status);
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public void Sent_is_final()
    {
        var job = NewJob();
        job.MarkSent(Now);

        Assert.Throws<DomainException>(() => job.MarkSent(Now));
        Assert.Throws<DomainException>(() => job.AttemptFailed("TimeoutException", Now));
        Assert.Throws<DomainException>(() => job.Retry(Now));
        Assert.Equal(EmailOutboxStatus.Sent, job.Status);
        Assert.Equal(0, job.Attempts);
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public void A_failed_job_accepts_nothing_but_retry()
    {
        var job = FailedJob();

        Assert.Throws<DomainException>(() => job.MarkSent(Now));
        Assert.Throws<DomainException>(() => job.AttemptFailed("TimeoutException", Now));
        Assert.Equal((EmailOutboxStatus.Failed, 5), (job.Status, job.Attempts));
    }

    [Fact]
    [Trait("AC", "AC-05.23")]
    public void Cancel_withdraws_a_pending_job_and_keeps_its_attempts()
    {
        var job = NewJob();
        job.AttemptFailed("TimeoutException", Now);

        job.Cancel(Now);

        Assert.Equal((EmailOutboxStatus.Cancelled, 1, "TimeoutException"), (job.Status, job.Attempts, job.LastError));
        Assert.Null(job.SentAt);
    }

    [Fact]
    [Trait("AC", "AC-05.23")]
    public void Cancel_withdraws_a_failed_job()
    {
        var job = FailedJob();

        job.Cancel(Now);

        Assert.Equal(EmailOutboxStatus.Cancelled, job.Status);
    }

    [Fact]
    [Trait("AC", "AC-05.23")]
    public void Cancel_is_refused_for_a_sent_job()
    {
        var job = NewJob();
        job.MarkSent(Now);

        var error = Assert.Throws<DomainException>(() => job.Cancel(Now)).Error;

        Assert.Equal(("email_outbox_transition_refused", ErrorKind.Conflict), (error.Code, error.Kind));
        Assert.Equal(EmailOutboxStatus.Sent, job.Status);
    }

    [Fact]
    [Trait("AC", "AC-05.23")]
    public void Cancelled_is_final()
    {
        var job = NewJob();
        job.Cancel(Now);

        Assert.Equal("email_outbox_transition_refused", Assert.Throws<DomainException>(() => job.Cancel(Now)).Error.Code);
        Assert.Throws<DomainException>(() => job.Retry(Now));
        Assert.Throws<DomainException>(() => job.MarkSent(Now));
        Assert.Throws<DomainException>(() => job.AttemptFailed("TimeoutException", Now));
        Assert.Equal(EmailOutboxStatus.Cancelled, job.Status);
    }
}
