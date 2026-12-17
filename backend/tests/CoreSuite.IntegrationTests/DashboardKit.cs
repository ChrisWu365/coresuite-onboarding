using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using CoreSuite.SharedKernel.Database;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the dashboard tests.</summary>
internal static class DashboardKit
{
    public const string OverviewUrl = "/api/admin/dashboard/overview";

    public const string AttentionCountsUrl = "/api/admin/dashboard/attention-counts";

    public const string ActivityUrl = "/api/admin/dashboard/activity";

    public static string[] AllUrls => [OverviewUrl, AttentionCountsUrl, ActivityUrl];

    public static async Task<T> GetOkAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public static Task<DashboardOverviewResponse> OverviewAsync(HttpClient client) => GetOkAsync<DashboardOverviewResponse>(client, OverviewUrl);

    public static Task<AttentionCountsResponse> AttentionCountsAsync(HttpClient client) => GetOkAsync<AttentionCountsResponse>(client, AttentionCountsUrl);

    public static Task<List<ActivityItem>> ActivityAsync(HttpClient client) => GetOkAsync<List<ActivityItem>>(client, ActivityUrl);

    /// <summary>
    /// Runs <paramref name="act"/> against a new, migrated and empty database in the same PostgreSQL container, dropped
    /// afterwards: the API's database is shared by all tests, so an empty state cannot be produced there. The owner migrates and
    /// grants (as start-up does); <paramref name="act"/> runs as the restricted application role with those grants, as the handlers do.
    /// </summary>
    public static Task<T> InEmptyDatabaseAsync<T>(this ApiFactory factory, Func<HrDbContext, Task<T>> act) =>
        factory.InEmptyDatabaseAsync(null, act);

    /// <summary>
    /// As above; <paramref name="spy"/>, when given, sees every command the application-role context runs (a test of which
    /// tables a handler touches). One shared instance, not one per call: each distinct interceptor makes EF build another service provider.
    /// </summary>
    public static async Task<T> InEmptyDatabaseAsync<T>(this ApiFactory factory, Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor? spy, Func<HrDbContext, Task<T>> act)
    {
        var database = $"empty_{Guid.NewGuid():N}";
        // Copies the API's options (its field encryption and audit interceptors) and only points them at the new database, so the
        // rows a test saves are encrypted and the handler under test reads them back the way the API does.
        await using var scope = factory.Services.CreateAsyncScope();
        var template = scope.ServiceProvider.GetRequiredService<DbContextOptions<HrDbContext>>();
        HrDbContext NewContext(string connectionString, bool spied = false) => new(
            new StaticMultiTenantContextAccessor<TenantInfo>(new TenantInfo { Id = DefaultTenant.Id, Identifier = DefaultTenant.Id }),
            Spied(new DbContextOptionsBuilder<HrDbContext>(template), spied ? spy : null)
                .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", HrDbContext.Schema)).Options);

        await using var owner = NewContext(factory.OwnerConnectionStringFor(database));
        try
        {
            await owner.Database.MigrateAsync();
            await DatabaseRoleSetup.GrantAsync(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = factory.AppConnectionString(database),
                ["ConnectionStrings:Owner"] = factory.OwnerConnectionStringFor(database),
            }).Build(), HrDbContext.Schema, [PortalLinkTenants.Function]);
            await using var app = NewContext(factory.AppConnectionString(database), spied: true);
            var result = await act(app);
            NpgsqlConnection.ClearAllPools();
            return result;
        }
        finally
        {
            await owner.Database.EnsureDeletedAsync();
        }
    }

    private static DbContextOptionsBuilder<HrDbContext> Spied(DbContextOptionsBuilder<HrDbContext> builder, Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor? spy) =>
        spy is null ? builder : builder.AddInterceptors(spy);
}
