using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Outbox;

/// <summary>
/// Sends the due emails of every tenant, one tenant at a time: each turn takes at most one batch of 100 jobs of one tenant in a
/// scope of its own (its templates, its data, its tenant in the log), then the next tenant has its turn. Rounds go on until no
/// tenant has a due job, so a tenant with a long queue never makes the others wait for all of it (AC-29.40). A turn that fails
/// is logged by exception type and that tenant is skipped until the next call, so one tenant cannot stop the others (AC-29.28).
/// Only tenants with access are served, and the list is read again before every round, so a suspension stops a long queue at
/// that tenant's next turn; its jobs stay pending with no attempt counted (AC-29.29).
/// No query crosses tenants: the tenant ids come from <see cref="ITenantDirectory"/> and each turn reads only its own.
/// </summary>
public sealed partial class EmailOutboxTurns(IServiceScopeFactory scopes, ILogger<EmailOutboxTurns> logger)
{
    // The company whose link jobs were served last. In memory: the daily allowance is kept there too.
    private string? _servedLast;

    /// <summary>Runs rounds until nothing is due; returns how many jobs were handled.</summary>
    public async Task<int> RunAsync(DateTimeOffset now, CancellationToken ct)
    {
        var active = StartingAfterServedLast(await TenantsWithAccessAsync(ct));
        var handled = 0;
        while (active.Count > 0)
        {
            var next = new List<string>();
            foreach (var tenantId in active)
            {
                var turn = await TakeTurnAsync(tenantId, now, ct);
                handled += turn.Handled;
                if (turn.LinkJobs > 0)
                {
                    _servedLast = tenantId;
                }

                if (turn is { Failed: false, Handled: > 0 })
                {
                    next.Add(tenantId);
                }
            }

            // A tenant suspended or expired meanwhile does not get another turn.
            active = next.Count == 0 ? next : [.. next.Intersect(await TenantsWithAccessAsync(ct))];
        }

        return handled;
    }

    // The daily allowance does not reach every company, so the same ones must not come first every day.
    private List<string> StartingAfterServedLast(IReadOnlyList<string> tenantIds)
    {
        var ordered = tenantIds.Order(StringComparer.Ordinal).ToList();
        var after = ordered.Where(id => string.CompareOrdinal(id, _servedLast) > 0).ToList();
        return [.. after, .. ordered.Except(after)];
    }

    private async Task<IReadOnlyList<string>> TenantsWithAccessAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ITenantDirectory>().ListIdsWithAccessAsync(ct);
    }

    private async Task<(int Handled, int LinkJobs, bool Failed)> TakeTurnAsync(string tenantId, DateTimeOffset now, CancellationToken ct)
    {
        var handled = 0;
        var linkJobs = 0;
        var failed = false;
        await TenantScope.RunAsync(scopes, tenantId, async provider =>
        {
            try
            {
                var processor = provider.GetRequiredService<EmailOutboxProcessor>();
                handled = await processor.ProcessTurnAsync(now, ct);
                linkJobs = processor.LinkJobsHandled;
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                // Logged inside the tenant's scope, so the entry carries tenant.id.
                failed = true;
                LogTurnFailed(exception.GetType().Name);
            }
        });
        return (handled, linkJobs, failed);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "An email outbox turn failed ({Failure}); the tenant is skipped until the next tick.")]
    private partial void LogTurnFailed(string failure);
}
