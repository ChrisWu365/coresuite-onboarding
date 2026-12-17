using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.SharedKernel;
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
    /// afterwards: the API's database is shared by all tests, so an empty state cannot be produced there.
    /// </summary>
    public static async Task<T> InEmptyDatabaseAsync<T>(this ApiFactory factory, Func<HrDbContext, Task<T>> act)
    {
        var connectionString = new NpgsqlConnectionStringBuilder(
            factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default"))
        {
            Database = $"empty_{Guid.NewGuid():N}",
        }.ConnectionString;
        // Copies the API's options (its field encryption and audit interceptors) and only points them at the new database, so the
        // rows a test saves are encrypted and the handler under test reads them back the way the API does.
        await using var scope = factory.Services.CreateAsyncScope();
        var options = new DbContextOptionsBuilder<HrDbContext>(scope.ServiceProvider.GetRequiredService<DbContextOptions<HrDbContext>>())
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", HrDbContext.Schema))
            .Options;
        await using var db = new HrDbContext(
            new StaticMultiTenantContextAccessor<TenantInfo>(new TenantInfo { Id = DefaultTenant.Id, Identifier = DefaultTenant.Id }), options);
        try
        {
            await db.Database.MigrateAsync();
            return await act(db);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
