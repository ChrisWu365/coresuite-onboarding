using System.Data.Common;

namespace CoreSuite.SharedKernel;

/// <summary>
/// What a new tenant needs besides its identity rows, owned by the module that holds the tenant's data (the Hr module seeds the
/// predefined email templates). The tenant creation runs it inside its own transaction, so a failure leaves no tenant behind.
/// </summary>
public interface ITenantSetup
{
    /// <summary>
    /// Seeds the tenant's data on the caller's open transaction and its connection (<c>DbTransaction.Connection</c>), as the application's own role and never the owner:
    /// the tenant is set for that transaction only, so nothing leaks to the next use of the pooled connection.
    /// </summary>
    Task SeedAsync(string tenantId, DbTransaction transaction, CancellationToken cancellationToken);
}
