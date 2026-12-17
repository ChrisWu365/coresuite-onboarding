namespace CoreSuite.SharedKernel;

/// <summary>
/// The refusal for a member whose role lacks a permission. The tenant middleware answers it before an endpoint runs; a handler
/// that decides by the caller's permissions (<see cref="ICurrentMember"/>) returns the same error, so both give the same 403 body.
/// </summary>
public static class PermissionErrors
{
    /// <summary>The member's role does not hold a permission the request needs; nothing ran and nothing changed.</summary>
    public static readonly Error PermissionDenied = new(
        ErrorKind.Forbidden, "permission_denied", "You do not have permission to do this.");
}
