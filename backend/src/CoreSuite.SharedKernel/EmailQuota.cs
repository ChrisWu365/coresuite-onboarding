namespace CoreSuite.SharedKernel;

/// <summary>The provider refused an email because the daily or monthly limit is used up; nothing of the request was sent.</summary>
public sealed class EmailQuotaExceededException : Exception
{
    /// <summary>The limit of the day, which is free again after midnight UTC; otherwise the limit of the month.</summary>
    public bool Daily { get; init; } = true;

    public EmailQuotaExceededException()
    {
    }

    public EmailQuotaExceededException(string message)
        : base(message)
    {
    }

    public EmailQuotaExceededException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// What is known about the email provider's daily limit, shared by the sender and the outbox. All of it lives in memory: it is learned
/// again from the provider's answers. After a restart the emails sent earlier that day are unknown until the next answer with a
/// number, so link emails can use up part or all of the reserve. After moving to a paid plan, restart: the
/// batch endpoint may send no header, so a limit once seen is kept. The count is an estimate: requests that overlap can put it off by one
/// turn until the next number, which the reserve covers. Used today = the last reported number + what was sent since
/// without a report of its own. A moment passed in for an answer is the one taken before its request.
/// </summary>
public sealed class EmailQuota
{
    public const int FreeDailyLimit = 100;

    /// <summary>Emails of the day that link emails leave free for sign-in, invitation and candidate emails.</summary>
    public const int Reserved = 20;

    /// <summary>The most link emails of one company's turn while there is, or may be, a daily limit.</summary>
    public const int TurnSize = 10;

    // Around midnight the provider's clock may still be on the day before.
    private static readonly TimeSpan ClockMargin = TimeSpan.FromMinutes(1);

    private enum Plan
    {
        Unknown,
        Unlimited,
        Limited,
    }

    private readonly Lock _gate = new();
    private Plan _plan;
    private DateOnly _day;
    private int _reported;
    private DateTimeOffset _reportedFor;
    private int _sent;
    private int _reports;
    private DateTimeOffset _usedUpUntil;

    /// <summary>How many reports were taken; a sender reads it before a request and hands it to <see cref="Sent"/>.</summary>
    public int Reports
    {
        get
        {
            lock (_gate)
            {
                return _reports;
            }
        }
    }

    public void AssumeNoDailyLimit()
    {
        lock (_gate)
        {
            _plan = Plan.Unlimited;
        }
    }

    /// <summary>
    /// A successful answer of the provider, with the number of emails used today when it sends one. Only an answer of the single
    /// send endpoint without that number proves there is no daily limit; the batch endpoint is not documented to send it.
    /// </summary>
    public void Answered(int? usedToday, DateTimeOffset requestedAt, bool singleSend = true)
    {
        lock (_gate)
        {
            if (!IsOfToday(requestedAt))
            {
                return;
            }

            if (usedToday is { } used)
            {
                _plan = Plan.Limited;
                Report(used, requestedAt);
            }
            else if (singleSend && _plan == Plan.Unknown)
            {
                _plan = Plan.Unlimited;
            }
        }
    }

    /// <summary>
    /// Emails this process handed to the provider. <paramref name="reportsBefore"/> is given when the answer to this request carried
    /// a number: nothing is added when a report was taken since, because the reported number holds these emails already. Without
    /// it they are always added.
    /// </summary>
    public void Sent(int count, DateTimeOffset requestedAt, int? reportsBefore = null)
    {
        lock (_gate)
        {
            if (IsOfToday(requestedAt) && (reportsBefore ?? _reports) == _reports)
            {
                _sent += count;
            }
        }
    }

    /// <summary>The provider refused an email: nothing more goes until the next midnight UTC.</summary>
    public void Refused(bool daily, DateTimeOffset requestedAt)
    {
        lock (_gate)
        {
            var midnight = new DateTimeOffset(requestedAt.UtcDateTime.Date, TimeSpan.Zero);
            // In the first minute of a day the refusal may still be about the provider's old day.
            var until = requestedAt - midnight < ClockMargin ? midnight + ClockMargin : midnight.AddDays(1);
            _usedUpUntil = until > _usedUpUntil ? until : _usedUpUntil;
            if (daily)
            {
                _plan = Plan.Limited;
            }
        }
    }

    public bool IsUsedUp(DateTimeOffset now)
    {
        lock (_gate)
        {
            return now < _usedUpUntil;
        }
    }

    /// <summary>How many link emails one turn may send now.</summary>
    public int LinkEmailsAllowed(DateTimeOffset now)
    {
        lock (_gate)
        {
            if (now < _usedUpUntil)
            {
                return 0;
            }

            IsOfToday(now);
            return _plan == Plan.Unlimited
                ? IEmailSender.MaxBatchSize
                : Math.Clamp(FreeDailyLimit - Reserved - _reported - _sent, 0, TurnSize);
        }
    }

    private void Report(int used, DateTimeOffset requestedAt)
    {
        if (requestedAt.UtcDateTime.TimeOfDay >= ClockMargin && requestedAt >= _reportedFor)
        {
            (_reported, _reportedFor, _sent) = (used, requestedAt, 0);
            _reports++;
        }
    }

    // The provider's day starts at midnight UTC. A later day than any seen starts the counts again; an earlier one counts nothing.
    private bool IsOfToday(DateTimeOffset moment)
    {
        var day = DateOnly.FromDateTime(moment.UtcDateTime);
        if (day > _day)
        {
            (_day, _reported, _sent) = (day, 0, 0);
        }

        return day == _day;
    }
}
