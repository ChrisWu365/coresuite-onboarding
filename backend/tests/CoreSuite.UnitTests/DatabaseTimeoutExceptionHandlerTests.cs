using System.Text.Json;
using CoreSuite.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace CoreSuite.UnitTests;

/// <summary>A lock wait or a query that PostgreSQL gave up on is a busy system (503), not a server fault; nothing else is taken.</summary>
public class DatabaseTimeoutExceptionHandlerTests
{
    private static PostgresException Postgres(string sqlState) =>
        new("canceling statement", "ERROR", "ERROR", sqlState);

    private static async Task<(bool Handled, DefaultHttpContext Context, JsonElement Body)> HandleAsync(Exception exception, bool clientGone = false)
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        using var aborted = new CancellationTokenSource();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();
        if (clientGone)
        {
            await aborted.CancelAsync();
            context.RequestAborted = aborted.Token;
        }

        var handler = new DatabaseTimeoutExceptionHandler(services.GetRequiredService<IProblemDetailsService>(), NullLogger<DatabaseTimeoutExceptionHandler>.Instance);
        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        context.Response.Body.Position = 0;
        var body = context.Response.Body.Length == 0 ? default : await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body);
        return (handled, context, body);
    }

    public static TheoryData<Exception> Timeouts => new()
    {
        Postgres(PostgresErrorCodes.LockNotAvailable),
        Postgres(PostgresErrorCodes.QueryCanceled),
        Postgres(PostgresErrorCodes.DeadlockDetected),
        new DbUpdateException("save", Postgres(PostgresErrorCodes.LockNotAvailable)),
        new InvalidOperationException("outer", new InvalidOperationException("mid", Postgres(PostgresErrorCodes.QueryCanceled))),
        new InvalidOperationException("outer", new DbUpdateException("save", Postgres(PostgresErrorCodes.LockNotAvailable))),
    };

    [Theory]
    [MemberData(nameof(Timeouts))]
    public async Task A_lock_timeout_or_a_cancelled_query_is_503_database_busy_with_retry_after(Exception exception)
    {
        var (handled, context, body) = await HandleAsync(exception);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.Equal("5", context.Response.Headers.RetryAfter.ToString());
        Assert.Equal(503, body.GetProperty("status").GetInt32());
        Assert.Equal("database_busy", body.GetProperty("reason").GetString());
        Assert.Equal("The system is busy. Please try again.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Another_database_error_is_left_to_the_next_handler()
    {
        var (handled, context, _) = await HandleAsync(new DbUpdateException("save", Postgres(PostgresErrorCodes.UniqueViolation)));

        Assert.False(handled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.False(context.Response.Headers.ContainsKey("Retry-After"));
    }

    [Fact]
    public async Task A_query_cancelled_by_the_server_is_answered_even_when_the_client_has_gone()
    {
        // Npgsql turns the client's own cancellation into an OperationCanceledException, so a 57014 here is the statement_timeout.
        var (handled, context, _) = await HandleAsync(Postgres(PostgresErrorCodes.QueryCanceled), clientGone: true);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
    }

    [Fact]
    public async Task A_cancellation_of_the_client_is_left_to_the_next_handler()
    {
        var (handled, _, _) = await HandleAsync(new OperationCanceledException(), clientGone: true);

        Assert.False(handled);
    }

    [Fact]
    public async Task A_lock_timeout_is_answered_even_when_the_client_has_gone()
    {
        var (handled, _, _) = await HandleAsync(Postgres(PostgresErrorCodes.LockNotAvailable), clientGone: true);

        Assert.True(handled);
    }

    [Fact]
    public async Task An_exception_that_is_not_a_database_error_is_left_to_the_next_handler()
    {
        var (handled, _, _) = await HandleAsync(new InvalidOperationException("boom"));

        Assert.False(handled);
    }
}
