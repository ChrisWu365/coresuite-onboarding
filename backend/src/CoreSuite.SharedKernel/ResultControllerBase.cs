using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.SharedKernel;

/// <summary>
/// The one place a failed <see cref="Result"/> becomes an HTTP response, shared by the admin and the public
/// controllers so every endpoint answers the same failure the same way.
/// </summary>
public abstract class ResultControllerBase : ControllerBase
{
    /// <summary>Name of the <c>ProblemDetails</c> extension that carries <see cref="Error.Code"/> of a 403 or a 404.</summary>
    public const string ReasonExtension = "reason";

    /// <summary>The key a 409 is reported under when the error names no field.</summary>
    public const string DefaultConflictField = "status";

    protected ActionResult<T> ToActionResult<T>(Result<T> result) =>
        result.IsSuccess ? result.Value : ToProblem(result.Error);

    /// <summary>201 with the value on success, the mapped failure otherwise.</summary>
    protected ActionResult<T> ToCreatedResult<T>(Result<T> result) =>
        result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);

    /// <summary>202 with the value on success (the work continues in the background), the mapped failure otherwise.</summary>
    protected ActionResult<T> ToAcceptedResult<T>(Result<T> result) =>
        result.IsSuccess ? StatusCode(StatusCodes.Status202Accepted, result.Value) : ToProblem(result.Error);

    protected ActionResult ToProblem(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        switch (error.Kind)
        {
            case ErrorKind.NotFound:
                // The code lets a filter (the portal rejection log) recognise the failure without comparing message text.
                return Problem(
                    detail: error.Message,
                    statusCode: StatusCodes.Status404NotFound,
                    extensions: new Dictionary<string, object?> { [ReasonExtension] = error.Code });
            case ErrorKind.Forbidden:
                // Machine-readable, so a client can show the right message without parsing the text.
                return Problem(
                    detail: error.Message,
                    statusCode: StatusCodes.Status403Forbidden,
                    extensions: new Dictionary<string, object?> { [ReasonExtension] = error.Code });
            case ErrorKind.Validation:
                ModelState.AddModelError(
                    error.Field ?? throw new InvalidOperationException("A validation error must name its field."), error.Message);
                return WithExtensions(ValidationProblem(statusCode: StatusCodes.Status400BadRequest), error);
            case ErrorKind.Conflict:
                // Reported like a validation error so a form can show it next to the field.
                ModelState.AddModelError(error.Field ?? DefaultConflictField, error.Message);
                return WithExtensions(ValidationProblem(statusCode: StatusCodes.Status409Conflict), error);
            case ErrorKind.BadGateway:
                return Problem(detail: error.Message, statusCode: StatusCodes.Status502BadGateway);
            case ErrorKind.ServiceUnavailable:
                return Problem(detail: error.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
            default:
                throw new ArgumentOutOfRangeException(nameof(error), error.Kind, "Unmapped error kind.");
        }
    }

    private static ActionResult WithExtensions(ActionResult problem, Error error)
    {
        if (error.Extensions is not null && problem is ObjectResult { Value: ProblemDetails details })
        {
            foreach (var (key, value) in error.Extensions)
            {
                details.Extensions[key] = value;
            }
        }

        return problem;
    }
}
