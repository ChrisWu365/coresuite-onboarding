using System.Data.Common;
using Finbuckle.MultiTenant.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CoreSuite.Modules.Hr.Tenancy;

/// <summary>
/// Tells PostgreSQL which tenant a connection works for (Slice 30): every time a connection is opened it sets <c>app.tenant_id</c>
/// to the tenant of the context, or to an empty value when the context has none, which the row-level security policies read as "no
/// tenant, no rows". The value is always written, never left to the pool's reset, so a connection that was last used for another
/// tenant cannot keep showing that tenant's rows. Covers the synchronous open and the asynchronous one.
/// </summary>
public sealed class TenantConnectionInterceptor : DbConnectionInterceptor
{
    /// <summary>The session setting the policies of the <c>hr</c> tables compare <c>tenant_id</c> with.</summary>
    public const string Setting = "app.tenant_id";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = SetTenant(connection, eventData.Context);
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await using var command = SetTenant(connection, eventData.Context);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    // set_config(..., false) lasts for the session, not one transaction, so it covers every statement until the connection is closed.
    private static DbCommand SetTenant(DbConnection connection, DbContext? context)
    {
        var command = connection.CreateCommand();
        command.CommandText = $"SELECT set_config('{Setting}', @tenant, false)";
        var tenant = command.CreateParameter();
        tenant.ParameterName = "tenant";
        tenant.Value = (context as IMultiTenantDbContext)?.TenantInfo?.Id ?? string.Empty;
        command.Parameters.Add(tenant);
        return command;
    }
}
