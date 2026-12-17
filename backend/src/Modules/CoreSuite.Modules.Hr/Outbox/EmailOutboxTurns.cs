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
/// No query crosses tenants: the tenant ids come from <see cref="ITenantDirectory"/> and each turn reads only its own.
/// </summary>
public sealed partial class EmailOutboxTurns(IServiceScopeFactory scopes, ILogger<EmailOutboxTurns> logger)
{
    /// <summary>Runs rounds until nothing is due; returns how many jobs were handled.</summary>
    public async Task<int> RunAsync(DateTimeOffset now, CancellationToken ct)
    {
        IReadOnlyList<string> tenantIds;
        await using (var scope = scopes.CreateAsyncScope())
        {
            tenantIds = await scope.ServiceProvider.GetRequiredService<ITenantDirectory>().ListIdsAsync(ct);
        }

        var active = tenantIds.ToList();
        var handled = 0;
        while (active.Count > 0)
        {
            var next = new List<string>();
            foreach (var tenantId in active)
            {
                var turn = await TakeTurnAsync(tenantId, now, ct);
                handled += turn.Handled;
                if (turn is { Failed: false, Handled: > 0 })
                {
                    next.Add(tenantId);
                }
            }

            active = next;
        }

        return handled;
    }

    private async Task<(int Handled, bool Failed)> TakeTurnAsync(string tenantId, DateTimeOffset now, CancellationToken ct)
    {
        var handled = 0;
        var failed = false;
        await TenantScope.RunAsync(scopes, tenantId, async provider =>
        {
            try
            {
                handled = await provider.GetRequiredService<EmailOutboxProcessor>().ProcessTurnAsync(now, ct);
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                // Logged inside the tenant's scope, so the entry carries tenant.id.
                failed = true;
                LogTurnFailed(exception.GetType().Name);
            }
        });
        return (handled, failed);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "An email outbox turn failed ({Failure}); the tenant is skipped until the next tick.")]
    private partial void LogTurnFailed(string failure);
}
