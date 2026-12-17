using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Tenancy;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>A pooled connection used for one tenant shows nothing of it to the next user (AC-30.5).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class RowSecurityPoolTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-30.5")]
    public async Task Many_parallel_requests_of_two_tenants_and_of_none_each_see_only_their_own_rows()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var (ownA, ownB) = await CountsOfSitesAsync(a.TenantId, b.TenantId);
        Assert.True(ownA > 0 && ownB > 0);

        // Raw SQL with no tenant condition, through the application's own contexts and pool: only the database can limit it.
        // 24 at a time: far more than the sequence of one pool, and under the server's connection limit.
        using var gate = new SemaphoreSlim(24);
        var turns = Enumerable.Range(0, 400).Select(async turn =>
        {
            await gate.WaitAsync();
            try
            {
                return await OneTurnAsync(turn);
            }
            finally
            {
                gate.Release();
            }
        });
        Assert.Empty((await Task.WhenAll(turns)).OfType<string>());

        async Task<string?> OneTurnAsync(int turn)
        {
            var tenant = (turn % 3) switch { 0 => a.TenantId, 1 => b.TenantId, _ => null };
            await using var scope = factory.Services.CreateAsyncScope();
            var db = tenant is null ? NoTenantDb(scope) : scope.TenantDb(tenant);
            var seen = await db.Database.SqlQueryRaw<long>("SELECT count(*) AS \"Value\" FROM hr.sites").SingleAsync();
            var foreign = await db.Database.SqlQueryRaw<long>("SELECT count(*) AS \"Value\" FROM hr.sites WHERE tenant_id <> {0}", tenant ?? "none").SingleAsync();
            var expected = tenant == a.TenantId ? ownA : tenant == b.TenantId ? ownB : 0;
            return seen == expected && (tenant is null || foreign == 0) ? null : $"turn {turn} of {tenant ?? "none"} saw {seen} sites (expected {expected}) and {foreign} of another tenant";
        }

        // The same through HTTP, from the two tenants at once.
        var requests = Enumerable.Range(0, 120).Select(async turn =>
        {
            await gate.WaitAsync();
            try
            {
                var (mine, other) = turn % 2 == 0 ? (a, b) : (b, a);
                var list = (await mine.Admin.GetFromJsonAsync<List<EmployeeSummary>>("/api/admin/employees"))!;
                return list.Any(employee => employee.Id == mine.EmployeeId) && list.All(employee => employee.Id != other.EmployeeId);
            }
            finally
            {
                gate.Release();
            }
        });
        Assert.All(await Task.WhenAll(requests), ok => Assert.True(ok));
    }

    [Fact]
    [Trait("AC", "AC-30.5")]
    public async Task A_connection_reused_without_a_reset_is_set_for_each_new_user_and_never_keeps_the_last_tenant()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var (ownA, ownB) = await CountsOfSitesAsync(a.TenantId, b.TenantId);
        // One physical connection and no reset on return to the pool: only the value set on open can keep tenants apart.
        var connectionString = new NpgsqlConnectionStringBuilder(factory.AppConnectionString())
        {
            Pooling = true,
            MaxPoolSize = 1,
            NoResetOnClose = true,
            ApplicationName = $"rls-pool-{Guid.NewGuid():N}",
        }.ConnectionString;
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        var options = new DbContextOptionsBuilder<HrDbContext>().UseNpgsql(dataSource).AddInterceptors(new TenantConnectionInterceptor()).Options;
        var pids = new HashSet<int>();

        foreach (var (tenant, expected) in new (string? Tenant, long Expected)[]
                 { (a.TenantId, ownA), (b.TenantId, ownB), (null, 0), (a.TenantId, ownA), (null, 0), (b.TenantId, ownB) })
        {
            await using var db = new HrDbContext(Accessor(tenant), options);
            pids.Add(await db.Database.SqlQueryRaw<int>("SELECT pg_backend_pid() AS \"Value\"").SingleAsync());
            Assert.Equal(expected, await db.Database.SqlQueryRaw<long>("SELECT count(*) AS \"Value\" FROM hr.sites").SingleAsync());
        }

        Assert.Single(pids);
    }

    // Sync open too: EF opens a connection synchronously for a synchronous query.
    [Fact]
    [Trait("AC", "AC-30.5")]
    public async Task A_synchronous_open_sets_the_tenant_too()
    {
        var (a, _) = await factory.TwoTenantsAsync();
        var (ownA, _) = await CountsOfSitesAsync(a.TenantId, a.TenantId);
        var options = new DbContextOptionsBuilder<HrDbContext>().UseNpgsql(factory.AppConnectionString()).AddInterceptors(new TenantConnectionInterceptor()).Options;

        using var db = new HrDbContext(Accessor(a.TenantId), options);
        var seen = db.Database.SqlQueryRaw<long>("SELECT count(*) AS \"Value\" FROM hr.sites").AsEnumerable().Single();
        Assert.Equal(ownA, seen);
    }

    private static IMultiTenantContextAccessor Accessor(string? tenant) => tenant is null
        ? new AsyncLocalMultiTenantContextAccessor<TenantInfo>()
        : new StaticMultiTenantContextAccessor<TenantInfo>(new TenantInfo { Id = tenant, Identifier = tenant });

    // A context of the application with no tenant at all, as a portal link's lookup uses.
    private static HrDbContext NoTenantDb(AsyncServiceScope scope) => scope.ServiceProvider.GetRequiredService<HrDbContext>();

    private async Task<(long A, long B)> CountsOfSitesAsync(string a, string b)
    {
        await using var owner = await factory.OpenOwnerAsync();
        return (await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM hr.sites WHERE tenant_id = @t", ("t", a)),
            await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM hr.sites WHERE tenant_id = @t", ("t", b)));
    }
}
