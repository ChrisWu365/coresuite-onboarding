namespace CoreSuite.SharedKernel;

/// <summary>
/// A business rule refused the operation (for example an invalid state transition). The message is safe to
/// show to the caller. A handler that knows the field turns <see cref="Error"/> into a failed
/// <see cref="Result"/>; one that does not lets it reach <c>DomainExceptionHandler</c>, which answers 409.
/// </summary>
public sealed class DomainException : Exception
{
    /// <summary>The code of a refusal that was given as a message only.</summary>
    public const string RuleCode = "domain_rule";

    public DomainException(Error error)
        : base(Require(error).Message)
    {
        Error = error;
    }

    public DomainException(string message)
        : this(new Error(ErrorKind.Conflict, RuleCode, message))
    {
    }

    public Error Error { get; }

    // Runs before the base constructor, so a null error fails here instead of later in the exception handler.
    private static Error Require(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error;
    }
}
