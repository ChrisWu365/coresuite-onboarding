namespace CoreSuite.SharedKernel;

/// <summary>How an expected failure is answered over HTTP; <see cref="ResultControllerBase"/> holds the one mapping.</summary>
public enum ErrorKind
{
    /// <summary>The thing asked for does not exist: 404.</summary>
    NotFound,

    /// <summary>The current state refuses the action: 409 under <c>errors.&lt;Field ?? "status"&gt;</c>.</summary>
    Conflict,

    /// <summary>A value the request validator cannot see is invalid: 400 under <c>errors.&lt;Field&gt;</c>.</summary>
    Validation,

    /// <summary>The caller may not use the resource now: 403 with the machine-readable <c>reason</c> = <see cref="Error.Code"/>.</summary>
    Forbidden,

    /// <summary>A system the request depends on (the mail server) failed and nothing changed: 502 with a readable message.</summary>
    BadGateway,

    /// <summary>A system the request needs is unavailable and nothing changed; the caller may try again later: 503.</summary>
    ServiceUnavailable,
}

/// <summary>
/// An expected failure. <paramref name="Code"/> is stable and machine-readable, <paramref name="Message"/> is safe to
/// show, and <paramref name="Field"/> names the request member a 400 / 409 is reported under (required for
/// <see cref="ErrorKind.Validation"/>). <paramref name="Extensions"/> are extra machine-readable members added to the
/// <c>ProblemDetails</c> of a 400 / 409 (for example a count the client needs to ask for confirmation).
/// </summary>
public sealed record Error(
    ErrorKind Kind, string Code, string Message, string? Field = null, IReadOnlyDictionary<string, object?>? Extensions = null);
