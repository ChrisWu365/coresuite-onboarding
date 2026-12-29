using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

/// <summary>The rules of the start-up after a restore. The newest line of a company acts; everything else is kept as a proof.</summary>
internal static partial class RestoredDeletions
{
    private const string Runbook = " See deploy/README.md, Restoring.";

    /// <summary>The lines, or a refusal to start: a list that is missing, unreadable or wrong must not delete or forget anything.</summary>
    public static async Task<IReadOnlyList<DeletionProof>> ReadTrustedAsync(DeletedCompanyList list)
    {
        if (!list.Exists)
        {
            throw Refusal("The database was restored, but the list of deleted companies is missing.");
        }

        IReadOnlyList<DeletionProof> lines;
        try
        {
            // One line per id before anything else, the newest: a line repaired by hand, or a list rebuilt from the database, may
            // hold an id twice with different text.
            lines = [.. (await list.ReadAsync(CancellationToken.None))
                .GroupBy(line => line.Id).Select(group => group.MaxBy(line => line.DeletedAt)!)];
        }
        catch (DeletedCompanyListException exception)
        {
            throw Refusal("The database was restored, but the list of deleted companies cannot be read.", exception);
        }

        if (lines.Any(line => line.DeletedAt - line.RequestedAt < TimeSpan.FromDays(TenantDeletion.WaitingDays)))
        {
            throw Refusal("The list of deleted companies has an entry with less than 90 days between request and deletion.");
        }

        return lines.Any(line => line.TenantId == DefaultTenant.Id)
            ? throw Refusal("The list of deleted companies names the first company of the installation, which is never deleted.")
            : lines;
    }

    public static async Task ReportAsync(IdentityDbContext db, DeletedCompanyList list, ILogger logger)
    {
        try
        {
            var listed = (await list.ReadAsync(CancellationToken.None)).Select(line => line.TenantId).Distinct().ToList();
            var existing = await db.Tenants.Where(tenant => listed.Contains(tenant.Id)).Select(tenant => tenant.Id).ToListAsync();
            foreach (var tenantId in existing)
            {
                LogListedButExists(logger, tenantId);
            }
        }
        catch (DeletedCompanyListException exception)
        {
            LogUnreadable(logger, exception.InnerException!.GetType().Name);
        }
    }

    public static async Task ApplyAsync(
        IdentityDbContext db, IReadOnlyList<DeletionProof> lines, DateTimeOffset now, ILogger logger)
    {
        var listed = lines.Select(line => line.TenantId).Distinct().ToList();
        var companies = await db.Tenants.Where(tenant => listed.Contains(tenant.Id)).ToDictionaryAsync(tenant => tenant.Id);
        var requests = await db.TenantDeletions.ToListAsync();
        var acting = lines.Where(line => companies.ContainsKey(line.TenantId))
            .GroupBy(line => line.TenantId).Select(group => group.MaxBy(line => line.DeletedAt)!).ToList();

        CloseOtherRequests(requests, acting, now);
        // Saved first: a company has at most one waiting request.
        await db.SaveChangesAsync();

        foreach (var line in acting)
        {
            var request = requests.SingleOrDefault(row => row.Id == line.Id);
            if (request is null)
            {
                db.TenantDeletions.Add(TenantDeletion.FromProof(line));
            }
            else if (request.Status == TenantDeletionStatus.Scheduled)
            {
                request.Release();
            }
            else
            {
                // A request that ran never leaves its company behind: somebody edited the list or the database.
                LogListedButExists(logger, line.TenantId);
                continue;
            }

            if (companies[line.TenantId].Status != TenantStatus.Leaving)
            {
                companies[line.TenantId].ScheduleDeletion();
            }
        }

        AddMissingProofs(db, requests, lines.Except(acting));
        await db.SaveChangesAsync();
    }

    // Another open request of a listed company is cancelled; every other open request may have been cancelled after the backup.
    private static void CloseOtherRequests(List<TenantDeletion> requests, List<DeletionProof> acting, DateTimeOffset now)
    {
        foreach (var request in requests.Where(row => row.Status == TenantDeletionStatus.Scheduled))
        {
            var line = acting.SingleOrDefault(one => one.TenantId == request.TenantId);
            if (line is null)
            {
                request.Hold(now);
            }
            else if (line.Id != request.Id)
            {
                request.Cancel(line.RequestedBy, now);
            }
        }
    }

    private static void AddMissingProofs(IdentityDbContext db, List<TenantDeletion> requests, IEnumerable<DeletionProof> lines)
    {
        var known = requests.Select(row => row.Id).ToHashSet();
        foreach (var line in lines.Where(line => known.Add(line.Id)))
        {
            var proof = TenantDeletion.FromProof(line);
            proof.DeleteRows(line.RowCounts, line.FileCount, line.DeletedAt);
            proof.Complete(line.DeletedAt);
            db.TenantDeletions.Add(proof);
        }
    }

    private static InvalidOperationException Refusal(string problem, Exception? inner = null) => new(problem + Runbook, inner);

    [LoggerMessage(Level = LogLevel.Error, Message = "The company {TenantId} is on the list of deleted companies and exists. It is not touched.")]
    private static partial void LogListedButExists(ILogger logger, string tenantId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The list of deleted companies cannot be read ({Failure}). No company is deleted until it can.")]
    private static partial void LogUnreadable(ILogger logger, string failure);
}
