using CoreSuite.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>
/// Watches a running download from beside the copy: a reader that is gone or too slow, and access that ended (checked every
/// 30 seconds, AC-51.4, with the security stamp of the ticket, AC-51.3; a check that fails ends it too). Either cancels
/// <see cref="Token"/>, also in the middle of a write.
/// </summary>
internal sealed class ExportWatch : IAsyncDisposable
{
    private readonly CancellationTokenSource _ended;
    private readonly CancellationTokenSource _done = new();
    private readonly Task _watching;

    public ExportWatch(
        IServiceScopeFactory scopes, ExportLimits limits, ClientStream client, ExportTicket ticket, CancellationToken requestAborted)
    {
        _ended = CancellationTokenSource.CreateLinkedTokenSource(requestAborted);
        // An array, not the span overload: that one makes the compiler emit a type the architecture tests cannot read.
        Task[] watches = [SpeedAsync(limits, client, _done.Token), AccessAsync(scopes, limits, ticket, _done.Token)];
        _watching = Task.WhenAll(watches);
    }

    public CancellationToken Token => _ended.Token;

    /// <summary>The download was ended because of the reader or its access, not by a failure of the server.</summary>
    public bool Stopped { get; private set; }

    /// <summary>
    /// Whether the ticket's account may still export its company: the same sign-in data, membership, the company's access and
    /// the permission. No answer is a no.
    /// </summary>
    public static async Task<bool> MayStillAsync(IServiceScopeFactory scopes, ExportTicket ticket, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var members = scope.ServiceProvider.GetRequiredService<IDataExportMembers>();
            return await members.SecurityStampAsync(ticket.UserId, ct) == ticket.SecurityStamp
                && await members.MayExportAsync(ticket.UserId, ticket.TenantId, ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Fail closed: without an answer no data leaves.
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _done.CancelAsync();
        await _watching;
        _done.Dispose();
        _ended.Dispose();
    }

    private async Task SpeedAsync(ExportLimits limits, ClientStream client, CancellationToken done)
    {
        using var timer = new PeriodicTimer(limits.SlowWindow / 60);
        while (await TickAsync(timer, done))
        {
            if (client.IsTooSlow())
            {
                await StopAsync();
                return;
            }
        }
    }

    private async Task AccessAsync(IServiceScopeFactory scopes, ExportLimits limits, ExportTicket ticket, CancellationToken done)
    {
        using var timer = new PeriodicTimer(limits.AccessCheckEvery);
        while (await TickAsync(timer, done))
        {
            try
            {
                if (await MayStillAsync(scopes, ticket, done))
                {
                    continue;
                }
            }
            catch (Exception) when (done.IsCancellationRequested)
            {
                return;
            }

            await StopAsync();
            return;
        }
    }

    private async Task StopAsync()
    {
        Stopped = true;
        await _ended.CancelAsync();
    }

    private static async Task<bool> TickAsync(PeriodicTimer timer, CancellationToken done)
    {
        try
        {
            return await timer.WaitForNextTickAsync(done);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
