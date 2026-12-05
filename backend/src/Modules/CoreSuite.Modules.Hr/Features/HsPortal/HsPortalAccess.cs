using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.CandidatePortal;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.HsPortal;

/// <summary>The employee a link belongs to, as the public H&amp;S endpoints see them.</summary>
internal sealed record HsPortalSubject(Guid EmployeeId, string FullName, LifecycleStatus Status, DateTimeOffset ExpiresAt);

internal static class HsPortalErrors
{
    // One answer for another employee's row and for a row the link no longer shows, so neither can be told apart.
    public static readonly Error ItemNotFound = new(ErrorKind.NotFound, "item_not_found", "This item is not available.");

    public static readonly Error Superseded = new(
        ErrorKind.Conflict, "superseded", "A newer version of this document has been published. Open your link again.");
}

/// <summary>
/// The one way the public H&amp;S endpoints reach an employee: by the hash of the secret in the URL, never by id.
/// Whoever holds a link can see and change that employee's H&amp;S rows only.
/// </summary>
internal static class HsPortalAccess
{
    public static async Task<HsPortalSubject?> FindSubjectByTokenAsync(this HrDbContext db, string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var tokenHash = CandidateToken.Hash(token);
        return await db.HsLinks.AsNoTracking()
            .Where(link => link.TokenHash == tokenHash)
            .Join(db.Employees, link => link.EmployeeId, employee => employee.Id, (link, employee) =>
                new HsPortalSubject(employee.Id, employee.FullName, employee.LifecycleStatus, link.ExpiresAt))
            .SingleOrDefaultAsync(ct);
    }

    /// <summary>
    /// The reason the link may not be used right now, or null. Unknown (or replaced) link first, then locked (the
    /// employee is no longer eligible), then expired; a denial says nothing about documents or the employee.
    /// </summary>
    public static Error? Denial(HsPortalSubject? subject, DateTimeOffset now)
    {
        if (subject is null)
        {
            return PortalErrors.NotFound;
        }

        if (!HsAcknowledgement.IsEligible(subject.Status))
        {
            return PortalErrors.Locked;
        }

        return now >= subject.ExpiresAt ? PortalErrors.Expired : null;
    }
}
