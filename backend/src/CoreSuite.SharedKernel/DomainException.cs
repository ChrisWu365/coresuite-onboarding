namespace CoreSuite.SharedKernel;

/// <summary>
/// A business rule refused the operation (for example an invalid state transition). The message is safe to
/// show to the caller; admin endpoints answer it with <c>409 Conflict</c>.
/// </summary>
public sealed class DomainException(string message) : Exception(message);
