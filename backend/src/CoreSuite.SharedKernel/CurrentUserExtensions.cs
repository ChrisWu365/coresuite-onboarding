namespace CoreSuite.SharedKernel;

public static class CurrentUserExtensions
{
    /// <summary>
    /// The signed-in user's <c>sub</c>, for handlers behind an authorization policy that record who acted.
    /// A request that passed the policy always has one; if it does not, authentication is misconfigured, and
    /// the request fails (500) rather than being recorded under an actor that did not make the decision.
    /// </summary>
    /// <exception cref="InvalidOperationException">The request carries no subject.</exception>
    public static string RequireUserId(this ICurrentUser currentUser)
    {
        ArgumentNullException.ThrowIfNull(currentUser);
        return string.IsNullOrWhiteSpace(currentUser.UserId)
            ? throw new InvalidOperationException(
                "The authenticated request has no subject (sub) claim, so the acting user cannot be recorded.")
            : currentUser.UserId;
    }

    /// <summary>
    /// The signed-in user's email, for handlers that record who acted by address. An admin token always has the
    /// claim; if it does not, authentication is misconfigured and the request fails (500).
    /// </summary>
    /// <exception cref="InvalidOperationException">The request carries no email.</exception>
    public static string RequireEmail(this ICurrentUser currentUser)
    {
        ArgumentNullException.ThrowIfNull(currentUser);
        return string.IsNullOrWhiteSpace(currentUser.Email)
            ? throw new InvalidOperationException(
                "The authenticated request has no email claim, so the editing user's address cannot be recorded.")
            : currentUser.Email;
    }
}
