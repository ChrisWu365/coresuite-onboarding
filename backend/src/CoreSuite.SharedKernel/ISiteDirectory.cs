namespace CoreSuite.SharedKernel;

/// <summary>A site of the current tenant, for the module that limits members to sites.</summary>
public sealed record SiteEntry(Guid Id, string Name, bool IsActive);

/// <summary>The sites of the request's tenant. Implemented by the module that owns them (Hr).</summary>
public interface ISiteDirectory
{
    /// <summary>Every site the caller's database connection shows, ordered by name.</summary>
    Task<IReadOnlyList<SiteEntry>> ListAsync(CancellationToken cancellationToken);
}
