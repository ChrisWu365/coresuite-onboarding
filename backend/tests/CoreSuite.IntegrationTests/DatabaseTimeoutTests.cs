using System.Net;
using CoreSuite.Modules.Identity.Tenants;
using Npgsql;
using static CoreSuite.IntegrationTests.MembersKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A stuck lock wait or a runaway query fails fast and the user sees a busy system, not a hang or a server fault (fix/42-lock-timeout).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DatabaseTimeoutTests(ApiFactory factory)
{
    [Fact]
    public async Task The_application_role_carries_the_three_timeouts_and_the_owner_none()
    {
        await using var owner = await factory.OpenOwnerAsync();
        Assert.Equal(["idle_in_transaction_session_timeout=60s", "lock_timeout=15s", "statement_timeout=30s"], await RoleSettingsAsync(owner, ApiFactory.AppRole));
        Assert.Empty(await RoleSettingsAsync(owner, new NpgsqlConnectionStringBuilder(factory.OwnerConnectionString).Username!));
    }

    [Theory]
    [InlineData("lock")]
    [InlineData("statement")]
    public async Task A_request_that_waits_longer_than_the_timeout_is_503_database_busy_and_changes_nothing(string timeout)
    {
        var tenant = await factory.NewTenantAsync();
        var second = await factory.CreateMemberAsync(tenant.Id, SystemRole.Owner);
        var admin = await RoleIdAsync(tenant.Client, SystemRole.Admin);
        await using var held = await HeldLocks.TakeSqlAsync(factory.OwnerConnectionString, $"SELECT 1 FROM identity.tenants WHERE id = '{tenant.Id}' FOR NO KEY UPDATE");

        // A lock wait ends at lock_timeout (55P03) or, with no lock_timeout in the way, at statement_timeout (57014).
        factory.Timeouts.LockTimeout = timeout == "lock" ? "1s" : null;
        factory.Timeouts.StatementTimeout = timeout == "lock" ? null : "1s";
        HttpResponseMessage response;
        try
        {
            response = await ChangeRoleAsync(tenant.Client, second.Id, admin);
        }
        finally
        {
            factory.Timeouts.LockTimeout = factory.Timeouts.StatementTimeout = null;
        }

        using (response)
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal("5", response.Headers.RetryAfter?.Delta?.TotalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("\"reason\":\"database_busy\"", body, StringComparison.Ordinal);
            Assert.Contains("The system is busy. Please try again.", body, StringComparison.Ordinal);
        }

        await held.ReleaseAsync();
        Assert.Equal(2, await factory.OwnerCountAsync(tenant.Id));
    }

    private static async Task<string[]> RoleSettingsAsync(NpgsqlConnection connection, string role)
    {
        await using var command = new NpgsqlCommand("SELECT coalesce(rolconfig, ARRAY[]::text[]) FROM pg_roles WHERE rolname = @role", connection);
        command.Parameters.AddWithValue("role", role);
        return ((string[])(await command.ExecuteScalarAsync())!).Where(setting => !setting.StartsWith("search_path", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToArray();
    }
}
