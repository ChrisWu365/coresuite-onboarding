using Npgsql;

namespace CoreSuite.SharedKernel.Database;

/// <summary>What means that the database was busy, not that the work is wrong: nothing was saved and it can be tried again.</summary>
public static class DatabaseBusy
{
    // lock_timeout, a deadlock PostgreSQL ended, statement_timeout.
    private static readonly string[] States =
        [PostgresErrorCodes.LockNotAvailable, PostgresErrorCodes.DeadlockDetected, PostgresErrorCodes.QueryCanceled];

    /// <summary>The busy error in the exception or an inner one (EF Core wraps it), or null.</summary>
    public static PostgresException? BusyCause(this Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (exception is PostgresException postgres && States.Contains(postgres.SqlState))
            {
                return postgres;
            }
        }

        return null;
    }
}
