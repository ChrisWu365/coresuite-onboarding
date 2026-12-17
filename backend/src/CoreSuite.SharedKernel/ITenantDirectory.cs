namespace CoreSuite.SharedKernel;

/// <summary>
/// Lists tenant ids, for the work that is not a request: start-up (all tenants) and the email worker (tenants with access). It does that work one
/// tenant at a time, so it needs the ids and nothing else. The Identity module owns the tenants and implements it.
/// </summary>
public interface ITenantDirectory
{
    /// <summary>Every tenant, blocked or not: start-up work keeps their data complete (AC-37.8).</summary>
    Task<IReadOnlyList<string>> ListIdsAsync(CancellationToken cancellationToken);

    /// <summary>Only the tenants that have access now; a suspended or expired tenant's queued work waits (AC-29.29).</summary>
    Task<IReadOnlyList<string>> ListIdsWithAccessAsync(CancellationToken cancellationToken);
}
