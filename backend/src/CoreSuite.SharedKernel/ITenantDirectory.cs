namespace CoreSuite.SharedKernel;

/// <summary>
/// Lists the ids of all tenants, for the work that is not a request: start-up and the email worker. It does that work one
/// tenant at a time, so it needs the ids and nothing else. The Identity module owns the tenants and implements it.
/// </summary>
public interface ITenantDirectory
{
    Task<IReadOnlyList<string>> ListIdsAsync(CancellationToken cancellationToken);
}
