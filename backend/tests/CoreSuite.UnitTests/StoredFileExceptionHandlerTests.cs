using System.Security.Cryptography;
using System.Text;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoreSuite.UnitTests;

[Trait("AC", "AC-01.37")]
public class StoredFileExceptionHandlerTests
{
    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, exception));
    }

    [Fact]
    public async Task An_unreadable_stored_file_is_logged_as_an_error_and_answered_500_without_details()
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();
        var logger = new CapturingLogger<StoredFileExceptionHandler>();
        var handler = new StoredFileExceptionHandler(services.GetRequiredService<IProblemDetailsService>(), logger);
        var exception = new StoredFileUnreadableException("document 123", new CryptographicException("tag mismatch"));

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(500, context.Response.StatusCode);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(exception, entry.Exception);
        var body = Encoding.UTF8.GetString(((MemoryStream)context.Response.Body).ToArray());
        Assert.DoesNotContain("document 123", body, StringComparison.Ordinal);
        Assert.DoesNotContain("tag mismatch", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Cryptographic", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Other_exceptions_are_not_handled()
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var handler = new StoredFileExceptionHandler(
            services.GetRequiredService<IProblemDetailsService>(), new CapturingLogger<StoredFileExceptionHandler>());

        var handled = await handler.TryHandleAsync(new DefaultHttpContext(), new InvalidOperationException(), CancellationToken.None);

        Assert.False(handled);
    }
}
