using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace CoreSuite.SharedKernel;

/// <summary>
/// Answers an undecryptable stored file with a plain 500 ProblemDetails (nothing about the file, the key or the
/// exception reaches the client). .NET does not log an exception an <see cref="IExceptionHandler"/> has handled,
/// and this one needs an operator's attention, so it is logged here explicitly.
/// </summary>
public sealed partial class StoredFileExceptionHandler(
    IProblemDetailsService problemDetails, ILogger<StoredFileExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not StoredFileUnreadableException)
        {
            return false;
        }

        LogUnreadable(logger, exception);
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = { Status = StatusCodes.Status500InternalServerError },
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A stored file failed decryption (altered, swapped or wrong data key).")]
    private static partial void LogUnreadable(ILogger logger, Exception exception);
}
