using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Encryption;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// A database of its own with two companies, for the slice 63 change: rows as older code wrote them (plain notes, made with raw SQL as
/// the owner), then a start-up of a host on that database.
/// </summary>
internal sealed class NoteDatabase(ApiFactory factory, string name, WebApplicationFactory<Program> host) : IAsyncDisposable
{
    public string CompanyA { get; } = DefaultTenant.Id;

    public string CompanyB { get; private set; } = string.Empty;

    public string Name => name;

    public WebApplicationFactory<Program> Host => host;

    public IFieldProtector Protector => factory.Services.GetRequiredService<IFieldProtector>();

    public static async Task<NoteDatabase> CreateAsync(ApiFactory factory)
    {
        _ = factory.Services;
        var name = $"notes_{Guid.NewGuid():N}";
        await using (var admin = await factory.OpenOwnerAsync())
        {
            await RowSecurityKit.ExecuteAsync(admin, $"CREATE DATABASE {name}");
        }

        var host = factory.WithDatabase(name);
        var database = new NoteDatabase(factory, name, host);
        await using var scope = host.Services.CreateAsyncScope();
        var identity = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        database.CompanyB = Guid.NewGuid().ToString();
        identity.Tenants.Add(Tenant.Create(database.CompanyB, "Second company", TenantStatus.Active));
        await identity.SaveChangesAsync();
        return database;
    }

    public Task<NpgsqlConnection> OwnerAsync() => factory.OpenOwnerAsync(name);

    public Task StartAsync() => host.Services.InitializeHrModuleAsync();

    public Task ConvertAsync(string tenant, IFieldProtector protector) => TenantScope.RunAsync(host.Services, tenant, async provider =>
    {
        var db = provider.GetRequiredService<HrDbContext>();
        db.Database.SetConnectionString(factory.OwnerConnectionStringFor(name));
        await NoteEncryption.RunAsync(db, protector, NullLogger.Instance, CancellationToken.None);
    });

    public async Task CleanUpAsync()
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        db.Database.SetConnectionString(factory.OwnerConnectionStringFor(name));
        await NoteCleanUp.RunAsync(db, NullLogger.Instance, CancellationToken.None);
    }

    /// <summary>Reads as the application does: its own role, one company, decrypted by the interceptor.</summary>
    public async Task<T> ReadAsync<T>(string tenant, Func<HrDbContext, Task<T>> query)
    {
        T result = default!;
        await TenantScope.RunAsync(host.Services, tenant, async provider => result = await query(provider.GetRequiredService<HrDbContext>()));
        return result;
    }

    public async Task<List<string>> StringsAsync(string sql)
    {
        await using var owner = await OwnerAsync();
        return await TenantMigrationKit.StringsAsync(owner, sql);
    }

    public async Task<long> CountAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var owner = await OwnerAsync();
        return await RowSecurityKit.CountAsync(owner, sql, parameters);
    }

    public async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var owner = await OwnerAsync();
        await RowSecurityKit.ExecuteAsync(owner, sql, parameters);
    }

    /// <summary>The stored email and its fingerprint, which rows of before have too: without it the fingerprint backfill would change them.</summary>
    private (string Cipher, string Fingerprint) EmailOf(string table, Guid id)
    {
        var email = $"old-{id:N}@example.com";
        return (Protector.Protect(email, $"hr.{table}.email|{id:D}"), Protector.Fingerprint(email, "email"));
    }

    public async Task<Guid> AddCandidateAsync(string tenant, string? note)
    {
        var id = Guid.CreateVersion7();
        var (email, fingerprint) = EmailOf("candidates", id);
        await ExecuteAsync(
            """
            INSERT INTO hr.candidates (email_fingerprint, id, tenant_id, full_name, position_title, email, status, token_hash, token_expires_at, review_note, created_at, updated_at, updated_by)
            VALUES (@fingerprint, @id, @tenant, 'Old Row', 'Cook', @email, 'Invited', @token, now(), @note, now() - interval '9 days', now() - interval '3 days', 'someone')
            """,
            ("fingerprint", fingerprint), ("id", id), ("tenant", tenant), ("email", email),
            ("token", id.ToString("N") + id.ToString("N")), ("note", (object?)note ?? DBNull.Value));
        return id;
    }

    public async Task AddEmployeeAsync(string tenant, Guid candidateId)
    {
        var id = Guid.CreateVersion7();
        var (email, fingerprint) = EmailOf("employees", id);
        await ExecuteAsync(
            """
            INSERT INTO hr.employees (email_fingerprint, id, tenant_id, candidate_id, full_name, email, position_title, lifecycle_status, created_at, updated_at)
            VALUES (@fingerprint, @id, @tenant, @candidate, 'Old Row', @email, 'Cook', 'Active', now(), now())
            """,
            ("fingerprint", fingerprint), ("id", id), ("tenant", tenant), ("candidate", candidateId), ("email", email));
    }

    public async Task<Guid> AddHistoryAsync(string tenant, Guid entityId, string action, string reason)
    {
        var id = Guid.CreateVersion7();
        await ExecuteAsync(
            """
            INSERT INTO hr.audit_logs (id, tenant_id, entity_type, entity_id, action, from_status, to_status, reason, actor, occurred_at)
            VALUES (@id, @tenant, 'Candidate', @entity, @action, 'Invited', 'Closed', @reason, 'hr-person', now() - interval '2 days')
            """,
            ("id", id), ("tenant", tenant), ("entity", entityId), ("action", action), ("reason", reason));
        return id;
    }

    public async ValueTask DisposeAsync()
    {
        await host.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var admin = await factory.OpenOwnerAsync();
        await RowSecurityKit.ExecuteAsync(admin, $"DROP DATABASE IF EXISTS {name} WITH (FORCE)");
    }
}
