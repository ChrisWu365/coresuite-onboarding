using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.SensitiveViews;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.SensitiveViews;

/// <summary>The card names the log shows (slice 41). Never a value and never a file name.</summary>
internal static class SensitiveViewItems
{
    public const string Identity = "Identity details";
    public const string RightToWork = "Right to work details";
    public const string TaxAndBank = "Tax and bank details";
    public const string Signature = "Agreement signature details";
    public const string HsInduction = "H&S acknowledgement signature details";
    public const string Health = "Health declarations";
    public const string PayRate = "Pay rate";
    public const string PersonalDetails = "Personal details";
    public const string PersonalLink = "Personal link";
}

/// <summary>
/// Adds the log entry of a view to the caller's unit of work (slice 41). The caller saves it before it returns what the
/// member is allowed to see, so a view that cannot be logged is not shown (AC-41.11): the save throws and nothing is returned.
/// </summary>
internal static class SensitiveViewLog
{
    public static void AddSensitiveView(
        this HrDbContext db, ICurrentUser user, Guid? candidateId, Guid? employeeId, bool personal, bool health, bool pay, string item,
        SensitiveViewPurpose? purpose = null) =>
        db.SensitiveViews.Add(SensitiveView.Create(
            Guid.Parse(user.RequireUserId()), user.RequireEmail(), candidateId, employeeId, personal, health, pay, item, purpose, DateTimeOffset.UtcNow));

    /// <summary>Adds the entry and saves it, before the caller builds its answer: when the save throws, nothing is returned (AC-41.11).</summary>
    public static async Task LogViewAsync(
        this HrDbContext db, ICurrentUser user, Guid? candidateId, Guid? employeeId, bool personal, bool health, bool pay, string item,
        SensitiveViewPurpose? purpose, CancellationToken ct)
    {
        db.AddSensitiveView(user, candidateId, employeeId, personal, health, pay, item, purpose);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// The personal link opens everything the candidate entered, so returning it to a member is a view of all three groups (AC-41.10).
    /// Nothing is added for a member who does not get the link back (it only goes out by email).
    /// </summary>
    public static void AddPersonalLinkView(this HrDbContext db, ICurrentUser user, ICurrentMember member, Guid candidateId)
    {
        if (DetailAccess.Of(member).Full)
        {
            db.AddSensitiveView(user, candidateId, null, true, true, true, SensitiveViewItems.PersonalLink);
        }
    }

    /// <summary>
    /// A download of a file of a candidate or employee (AC-41.9): the kind of file as the item, the groups it holds. An agreement states
    /// the pay rate, so it is <c>Personal</c> and <c>Pay</c>; every other personal file is <c>Personal</c>.
    /// </summary>
    public static async Task AddFileViewAsync(
        this HrDbContext db, ICurrentUser user, short documentTypeId, Guid? candidateId, Guid? employeeId, CancellationToken ct)
    {
        var kind = await db.DocumentTypes.AsNoTracking().Where(type => type.Id == documentTypeId).Select(type => type.Name).SingleAsync(ct);
        var pay = documentTypeId is DocumentTypeIds.EmploymentContracts or DocumentTypeIds.SignedContracts;
        // The employee when the file has one (activation moves a candidate's files to the employee), else the candidate.
        db.AddSensitiveView(user, employeeId is null ? candidateId : null, employeeId, true, false, pay, kind);
    }
}
