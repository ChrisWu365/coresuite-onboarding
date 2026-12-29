using System.Data.Common;
using System.Security.Cryptography;
using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Platform.Deletion;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

internal sealed record DoomedCompany(ExportCompany Company, TenantData Data)
{
    public string Id => Company.TenantId;
}

/// <summary>
/// Companies for the deletion tests (slice 60): each has rows in every table and files. Only the owner connection here may move a
/// request back in time.
/// </summary>
internal static class DeletionKit
{
    public static async Task<DoomedCompany> NewFullCompanyAsync(this ApiFactory factory)
    {
        var company = await factory.NewExportCompanyAsync();
        using var working = TenantScopeKit.Working(company.TenantId);
        await ContractTemplateKit.EnsureActiveTemplateAsync(company.Client);
        var data = await TenantScenario.FillAsync(factory, company.TenantId, company.Client);
        // A record of an export, the one table the routes above leave empty.
        await factory.PrepareOkAsync(company);
        return new DoomedCompany(company, data);
    }


    /// <summary>A waiting request, made by the owner of the database: the application may not write the time.</summary>
    public static Task RequestAsync(
        this ApiFactory factory, string tenantId, string requestedAt = "now() - interval '91 days'", Guid? requestedBy = null) =>
        factory.OwnerExecuteAsync(
            "UPDATE identity.tenants SET status_before_leaving = status, status = 'Leaving' WHERE id = '" + tenantId + "' AND status <> 'Leaving';"
            + "INSERT INTO identity.tenant_deletions (id, tenant_id, reason, requested_by, requested_at) VALUES (gen_random_uuid(), '"
            + tenantId + "', 'ContractEnded', '" + (requestedBy ?? Guid.NewGuid()) + "', " + requestedAt + ")");

    /// <summary>The whole deletion of the rows, as the application role in one transaction, the way the worker does it.</summary>
    public static async Task<TenantErasure> EraseAsync(this ApiFactory factory, string tenantId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var identity = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        await using var transaction = await identity.Database.BeginTransactionAsync();
        var erasure = await ErasePairAsync(scope, identity, transaction.GetDbTransaction(), tenantId);
        await transaction.CommitAsync();
        return erasure;
    }

    public static async Task<TenantErasure> ErasePairAsync(AsyncServiceScope scope, IdentityDbContext identity, DbTransaction transaction, string tenantId)
    {
        var hr = await scope.ServiceProvider.GetRequiredService<ITenantDataEraser>().EraseAsync(tenantId, transaction, default);
        var rows = new Dictionary<string, long>(hr.RowCounts);
        var connection = (NpgsqlConnection)transaction.Connection!;
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = (NpgsqlTransaction)transaction;
            command.CommandText = "SELECT table_name, row_count FROM identity.delete_due_tenant(@id)";
            command.Parameters.AddWithValue("id", tenantId);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                rows.Add(reader.GetString(0), reader.GetInt64(1));
            }
        }

        var deletion = await identity.TenantDeletions.SingleAsync(row => row.TenantId == tenantId && row.Status == TenantDeletionStatus.Scheduled);
        deletion.DeleteRows(rows, hr.FileCount, DateTimeOffset.UtcNow);
        await identity.SaveChangesAsync();
        return new TenantErasure(rows, hr.FileCount);
    }

    /// <summary>Every table with a <c>tenant_id</c> column, as the database says.</summary>
    public static Task<List<string>> TenantTablesAsync(this ApiFactory factory) => factory.OwnerStringsAsync(
        "SELECT table_schema || '.' || table_name FROM information_schema.columns WHERE column_name = 'tenant_id' "
        + "AND table_schema IN ('hr', 'identity') ORDER BY 1");

    public static async Task<long> CountAsync(this ApiFactory factory, string table, string where) =>
        long.Parse((await factory.OwnerStringsAsync($"SELECT count(*)::text FROM {table} WHERE {where}")).Single(), System.Globalization.CultureInfo.InvariantCulture);

    public static Task<List<string>> StorageKeysAsync(this ApiFactory factory, string tenantId) =>
        factory.OwnerStringsAsync($"SELECT storage_key FROM hr.documents WHERE tenant_id = '{tenantId}' ORDER BY 1");

    public static async Task<string?> FileHashAsync(this ApiFactory factory, string key)
    {
        try
        {
            await using var stream = await factory.Services.GetRequiredService<IFileStorageService>().GetStreamAsync(key, default);
            return Convert.ToHexString(await SHA256.HashDataAsync(stream));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Every row of the company, its members' accounts and every file.</summary>
    public static async Task<List<string>> SnapshotAsync(this ApiFactory factory, string tenantId)
    {
        var snapshot = new List<string>();
        foreach (var table in await factory.TenantTablesAsync())
        {
            snapshot.AddRange((await factory.OwnerStringsAsync($"SELECT row_to_json(t)::text FROM {table} t WHERE tenant_id = '{tenantId}' ORDER BY 1"))
                .Select(row => table + row));
        }

        snapshot.AddRange(await factory.OwnerStringsAsync($"SELECT row_to_json(t)::text FROM identity.tenants t WHERE id = '{tenantId}'"));
        snapshot.AddRange(await factory.OwnerStringsAsync(
            "SELECT row_to_json(u)::text FROM identity.\"AspNetUsers\" u WHERE \"Id\" IN (SELECT user_id FROM identity.tenant_members "
            + $"WHERE tenant_id = '{tenantId}') ORDER BY 1"));
        foreach (var key in await factory.StorageKeysAsync(tenantId))
        {
            snapshot.Add(key + await factory.FileHashAsync(key));
        }

        return snapshot;
    }

    public static async Task<KitUser> MemberOfAsync(this ApiFactory factory, params string[] tenantIds)
    {
        var user = await factory.CreateUserAsync();
        foreach (var tenantId in tenantIds)
        {
            await factory.AddMemberAsync(tenantId, user.Id, SystemRole.Member);
        }

        return user;
    }
}
