using System.Net;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HealthCheckTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-61.5")]
    public async Task Get_health_returns_200()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("AC", "AC-61.5")]
    [Trait("AC", "AC-61.6")]
    [Trait("AC", "AC-61.9")]
    public async Task Get_health_returns_503_without_details_when_the_database_refuses_connections()
    {
        // A host of its own: the shared one may still hold a good result from another test.
        await using var host = factory.WithWebHostBuilder(_ => { });
        using var client = host.CreateClient();
        await using var owner = await factory.OpenOwnerAsync();
        using var capture = factory.Logs.Start();
        await LimitConnectionsAsync(owner, 0);
        try
        {
            for (var call = 0; call < 3; call++)
            {
                using var response = await client.GetAsync("/api/health");

                Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
                Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync());
            }
        }
        finally
        {
            await LimitConnectionsAsync(owner, -1);
        }

        var entry = Assert.Single(factory.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.Contains("database", entry.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(ApiFactory.AppRole, entry.AllText, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-61.6")]
    [Trait("AC", "AC-61.7")]
    public async Task A_signed_in_browser_gets_the_same_answer_without_a_read_of_its_session()
    {
        using var browser = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(browser, ApiFactory.AdminEmail, factory.AdminPassword);
        // Every read of the session or the user would fail now, as it does while the database is down.
        factory.Faults.Table = "identity.";
        try
        {
            using var response = await browser.GetAsync("/api/health");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
        }
        finally
        {
            factory.Faults.Table = null;
        }
    }

    // Refuses new connections of the application role, as a database that is down does; -1 is "no limit".
    private static Task<int> LimitConnectionsAsync(NpgsqlConnection owner, int limit) =>
        RowSecurityKit.ExecuteAsync(owner, $"ALTER ROLE {ApiFactory.AppRole} CONNECTION LIMIT {limit}");
}
