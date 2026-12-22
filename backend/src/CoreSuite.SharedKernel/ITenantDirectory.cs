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

    /// <summary>The company's name and reply-to address, for the sender identity of its emails (AC-34.19, AC-34.20); null for an unknown tenant.</summary>
    Task<TenantMailProfile?> GetMailProfileAsync(string tenantId, CancellationToken cancellationToken);
}

/// <summary>What an email to a company's people needs to know about the company.</summary>
/// <param name="Name">The company name, shown as the sender's display name.</param>
/// <param name="ReplyTo">The address replies go to; null when none is set.</param>
public sealed record TenantMailProfile(string Name, string? ReplyTo);
