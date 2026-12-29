using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

/// <summary>
/// One round of the deletion of companies (slice 60): finish what a stop left unfinished, delete what is due, remind. Each company
/// gets a scope of its own (its own database connections), and the failure of one does not stop the others.
/// </summary>
public sealed partial class TenantDeletionRounds(
    IServiceScopeFactory scopes, DeletedCompanyList list, TimeProvider time, ILogger<TenantDeletionRounds> logger)
{
    /// <summary>The reminder goes out when this many days or fewer are left.</summary>
    private const int ReminderDays = 14;

    public async Task RunAsync(CancellationToken ct)
    {
        // A lost volume or the first start: the list is made again from the proofs.
        if (!list.Exists)
        {
            await TryAsync("-", () => InScopeAsync<CompanyDeletion>(deletion => deletion.PrepareListAsync(ct)), ct);
        }

        foreach (var (id, tenantId) in await FindAsync(deletion => deletion.Status == TenantDeletionStatus.DeletingFiles, ct))
        {
            await TryAsync(tenantId, () => FinishAsync(id, ct), ct);
        }

        var now = time.GetUtcNow();
        var due = now.AddDays(-TenantDeletion.WaitingDays);
        foreach (var (_, tenantId) in await FindAsync(
            deletion => deletion.Status == TenantDeletionStatus.Scheduled && deletion.HeldAt == null && deletion.RequestedAt <= due, ct))
        {
            await TryAsync(tenantId, () => DeleteAsync(tenantId, ct), ct);
        }

        var remind = due.AddDays(ReminderDays);
        foreach (var (id, tenantId) in await FindAsync(
            deletion => deletion.Status == TenantDeletionStatus.Scheduled && deletion.HeldAt == null && deletion.RemindedAt == null
                && deletion.RequestedAt > due && deletion.RequestedAt <= remind, ct))
        {
            await TryAsync(tenantId, () => InScopeAsync<DeletionReminder>(reminder => reminder.SendAsync(id, ct)), ct);
        }
    }

    private async Task DeleteAsync(string tenantId, CancellationToken ct)
    {
        Guid? deleted = null;
        await InScopeAsync<CompanyDeletion>(async deletion => deleted = await deletion.DeleteAsync(tenantId, ct));
        if (deleted is { } id)
        {
            await FinishAsync(id, ct);
        }
    }

    private Task FinishAsync(Guid id, CancellationToken ct) => InScopeAsync<DeletionCompletion>(completion => completion.FinishAsync(id, ct));

    private async Task<List<(Guid Id, string TenantId)>> FindAsync(
        System.Linq.Expressions.Expression<Func<TenantDeletion, bool>> which, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var found = await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().TenantDeletions.AsNoTracking()
            .Where(which).OrderBy(deletion => deletion.RequestedAt)
            .Select(deletion => new { deletion.Id, deletion.TenantId }).ToListAsync(ct);
        return [.. found.Select(deletion => (deletion.Id, deletion.TenantId))];
    }

    private async Task InScopeAsync<T>(Func<T, Task> work)
        where T : notnull
    {
        await using var scope = scopes.CreateAsyncScope();
        await work(scope.ServiceProvider.GetRequiredService<T>());
    }

    private async Task TryAsync(string tenantId, Func<Task> work, CancellationToken ct)
    {
        try
        {
            await work();
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            LogFailed(tenantId, exception.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The deletion step of the company {TenantId} failed ({Failure}).")]
    private partial void LogFailed(string tenantId, string failure);
}
