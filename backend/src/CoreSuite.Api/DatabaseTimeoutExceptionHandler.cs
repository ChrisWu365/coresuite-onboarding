using Microsoft.AspNetCore.Diagnostics;
using CoreSuite.SharedKernel;
using Npgsql;

namespace CoreSuite.Api;

/// <summary>
/// A lock wait that hit <c>lock_timeout</c> (55P03), a query that hit <c>statement_timeout</c> (57014) or a deadlock PostgreSQL ended (40P01) means the database is busy, not
/// that the request is wrong: it is answered 503 so the client can retry. A client that closed the request does not reach this: Npgsql
/// turns that cancellation into an <see cref="OperationCanceledException"/>, so a <see cref="PostgresException"/> 57014 is always the
/// server's own <c>statement_timeout</c>. The exception is searched through its inner exceptions because EF
/// wraps it (<c>DbUpdateException</c>, <c>InvalidOperationException</c> from a retrying execution).
/// A <see cref="ServerBusyException"/> (a shared resource of the process stayed taken) is answered the same way, with its own reason.
/// </summary>
public sealed partial class DatabaseTimeoutExceptionHandler(IProblemDetailsService problemDetails, ILogger<DatabaseTimeoutExceptionHandler> logger) : IExceptionHandler
{
    public const string Reason = "database_busy";

    public const string ServerReason = "server_busy";

    public const string Message = "The system is busy. Please try again.";

    private const int RetryAfterSeconds = 5;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var timeout = TimeoutIn(exception);
        if (timeout is null && exception is not ServerBusyException)
        {
            return false;
        }

        // The endpoint and the SQLSTATE only: the exception text carries the statement and its parameters, and the request path the token
        // of a portal link (AC-61.3). The endpoint comes from the feature: the context's own is cleared before an exception handler runs.
        var endpoint = httpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint?.DisplayName ?? "unknown";
        if (timeout is null)
        {
            LogServerBusy(logger, endpoint);
        }
        else
        {
            LogBusy(logger, endpoint, timeout.SqlState);
        }

        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        httpContext.Response.Headers.RetryAfter = RetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails =
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Detail = Message,
                Extensions = { [ResultControllerBase.ReasonExtension] = timeout is null ? ServerReason : Reason },
            },
        });
    }

    private static readonly string[] BusyStates =
        [PostgresErrorCodes.LockNotAvailable, PostgresErrorCodes.QueryCanceled, PostgresErrorCodes.DeadlockDetected];

    private static PostgresException? TimeoutIn(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            // 40P01: a deadlock that PostgreSQL ended; nothing was saved and trying again is right.
            if (exception is PostgresException timeout && BusyStates.Contains(timeout.SqlState))
            {
                return timeout;
            }
        }

        return null;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The database was busy for {Endpoint} (SQLSTATE {SqlState}): answered 503.")]
    private static partial void LogBusy(ILogger logger, string endpoint, string sqlState);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The server was busy for {Endpoint}: answered 503.")]
    private static partial void LogServerBusy(ILogger logger, string endpoint);
}
