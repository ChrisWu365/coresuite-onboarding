using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.HsDocuments;

/// <summary>
/// The employee's current H&amp;S link: one row per employee, only the SHA-256 of the token is stored, and issuing a
/// new link overwrites the row so the old one stops working. Rows are written by <c>HsLinkService</c> with an upsert.
/// </summary>
public sealed class HsLink
{
    // Used by EF Core when it materializes a row.
    private HsLink()
    {
    }

    public Guid EmployeeId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Same lifetime as a candidate link: one constant, <see cref="Candidate.TokenLifetime"/>.</summary>
    public static HsLink Issue(Guid employeeId, string token, DateTimeOffset now) => new()
    {
        EmployeeId = employeeId,
        TokenHash = LinkToken.Hash(token),
        ExpiresAt = now.ToUniversalTime() + Candidate.TokenLifetime,
        CreatedAt = now.ToUniversalTime(),
    };
}
