using System.Data.Common;

namespace CoreSuite.SharedKernel;

public enum ExportCodeResult
{
    Confirmed,

    /// <summary>Not the current code, or one already used.</summary>
    WrongCode,

    Locked,
}

/// <param name="Result">What the code was.</param>
/// <param name="SecurityStamp">The account's stamp when confirmed; the download ticket carries it.</param>
public sealed record ExportConfirmation(ExportCodeResult Result, string SecurityStamp);

/// <summary>What the data export needs from the accounts and memberships, implemented by the Identity module (slice 51).</summary>
public interface IDataExportMembers
{
    /// <summary>Checks a code of the authenticator app like the sign-in does: once per code, wrong ones count towards the lock.</summary>
    Task<ExportConfirmation> ConfirmAsync(Guid userId, string code, CancellationToken ct);

    /// <summary>The account's stamp now; null for an unknown account.</summary>
    Task<string?> SecurityStampAsync(Guid userId, CancellationToken ct);

    /// <summary>Whether the member may export this company now: membership, the company's access and the permission.</summary>
    Task<bool> MayExportAsync(Guid userId, string tenantId, CancellationToken ct);

    /// <summary>
    /// Locks the company row (<c>FOR KEY SHARE</c>) on the caller's transaction, before it writes anything of the company: the deletion
    /// of a company waits for it, or has finished and then this is false and nothing may be written (slice 60).
    /// </summary>
    Task<bool> LockCompanyAsync(string tenantId, DbTransaction transaction, CancellationToken ct);

    /// <summary>Queues the email that tells every Owner an export started.</summary>
    Task NotifyOwnersAsync(string tenantId, string requestedByEmail, DateTimeOffset at, CancellationToken ct);
}
