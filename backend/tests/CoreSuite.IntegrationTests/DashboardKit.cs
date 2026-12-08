using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Features.Dashboard;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the dashboard tests.</summary>
internal static class DashboardKit
{
    public const string ReviewQueueUrl = "/api/admin/dashboard/review-queue";

    public const string ActivationQueueUrl = "/api/admin/dashboard/activation-queue";

    public const string SiteHeadcountUrl = "/api/admin/dashboard/site-headcount";

    public const string ActivityUrl = "/api/admin/dashboard/activity";

    public static string[] AllUrls => [ReviewQueueUrl, ActivationQueueUrl, SiteHeadcountUrl, ActivityUrl];

    public static async Task<T> GetOkAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public static Task<ReviewQueueResponse> ReviewQueueAsync(HttpClient client) => GetOkAsync<ReviewQueueResponse>(client, ReviewQueueUrl);

    public static Task<ActivationQueueResponse> ActivationQueueAsync(HttpClient client) => GetOkAsync<ActivationQueueResponse>(client, ActivationQueueUrl);

    public static Task<List<SiteHeadcountItem>> HeadcountAsync(HttpClient client) => GetOkAsync<List<SiteHeadcountItem>>(client, SiteHeadcountUrl);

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
        var options = new DbContextOptionsBuilder<HrDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", HrDbContext.Schema))
            .Options;
        await using var db = new HrDbContext(options);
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
