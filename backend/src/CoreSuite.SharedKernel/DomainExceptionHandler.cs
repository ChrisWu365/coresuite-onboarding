using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.SharedKernel;

/// <summary>
/// A <see cref="DomainException"/> that no handler turned into a <see cref="Result"/> is still a business refusal,
/// not a server fault: it is answered 409 under <c>errors.status</c> like every other lifecycle conflict.
/// </summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DomainException domain)
        {
            return false;
        }

        var details = new ValidationProblemDetails(new Dictionary<string, string[]>
        {
            [domain.Error.Field ?? ResultControllerBase.DefaultConflictField] = [domain.Error.Message],
        })
        {
            Status = StatusCodes.Status409Conflict,
        };
        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = details,
            Exception = exception,
        });
    }
}
