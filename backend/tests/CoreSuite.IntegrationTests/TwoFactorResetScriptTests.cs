using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static CoreSuite.IntegrationTests.AccountKit;
using static CoreSuite.IntegrationTests.TwoFactorKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Runs the real <c>deploy/reset-two-factor.sql</c> for a member who lost phone and recovery codes (slice 32, until slice 42).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TwoFactorResetScriptTests(ApiFactory factory)
{
    private static string ScriptPath()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "deploy", "reset-two-factor.sql");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("deploy/reset-two-factor.sql was not found above the test output.");
    }

    /// <summary>Runs the script as <c>psql -v email=...</c> would. Returns the rows of its last query.</summary>
    private async Task<List<string>> RunScriptAsync(string email)
    {
        // The database exists once the host has started; run alone, this class would otherwise reach a database without tables.
        _ = factory.Services;
        var literal = "'" + email.Replace("'", "''", StringComparison.Ordinal) + "'";
        var script = (await File.ReadAllTextAsync(ScriptPath())).Replace(":'email'", literal, StringComparison.Ordinal);
        Assert.DoesNotContain(":'email'", script, StringComparison.Ordinal);

        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(script, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        do
        {
            rows.Clear();
            while (await reader.ReadAsync())
            {
                rows.Add($"{reader.GetString(0)}|{reader.GetBoolean(1)}");
            }
        }
        while (await reader.NextResultAsync());

        return rows;
    }

    private async Task<int> RowsAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return Convert.ToInt32(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    [Trait("AC", "AC-38.2")]
    [Trait("AC", "AC-38.7")]
    [Trait("AC", "AC-38.11")]
    public async Task The_script_switches_two_factor_off_for_one_account_clears_its_secrets_and_the_next_sign_in_forces_set_up()
    {
        var (email, id, _) = await CreateMemberAsync(factory);
        var (_, otherId, _) = await CreateMemberAsync(factory);
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, email, AccountSecurityTests.Password);
        using var trusted = factory.CreateBrowser();
        using var trustedLogin = await OAuthFlow.PostLoginAsync(trusted, LoginUrl, email, AccountSecurityTests.Password);
        using var trustedCode = await PostCodeAsync(trusted, trustedLogin.Headers.Location!, await NextCodeAsync(factory, email), trust: true);

        var rows = await RunScriptAsync(email);

        Assert.Equal([$"{email}|False"], rows);
        Assert.Equal(0, await RowsAsync("""SELECT count(*) FROM identity."AspNetUserTokens" WHERE "UserId" = @id""", id));
        Assert.Equal(0, await RowsAsync("SELECT count(*) FROM identity.authenticator_steps WHERE user_id = @id", id));
        Assert.Equal([AuditAction.TwoFactorReset], await AuditActionsAsync(factory, id));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            Assert.False(await db.Users.Where(user => user.Id == id).Select(user => user.TwoFactorEnabled).SingleAsync());
        }

        using var refresh = await SignOutKit.RefreshAsync(browser, tokens);
        await SignOutKit.AssertInvalidGrantAsync(refresh);
        Assert.Equal("/account/login", (await AuthorizeLocationAsync(browser)).PathOf());
        // Not even a trusted browser gets past the set-up: the new stamp ended the trust.
        using var again = await OAuthFlow.PostLoginAsync(trusted, LoginUrl, email, AccountSecurityTests.Password);
        Assert.Equal(TwoFactorPath, again.Headers.Location.PathOf());
        using var toSetup = await trusted.GetAsync(again.Headers.Location);
        Assert.Equal(SetupPath, toSetup.Headers.Location.PathOf());
        // Another account is untouched, and repeating the script is harmless (one more history row per run, as the script says).
        Assert.Equal(1, await RowsAsync("""SELECT count(*) FROM identity."AspNetUserTokens" WHERE "UserId" = @id AND "Name" = 'AuthenticatorKey'""", otherId));
        Assert.Empty(await AuditActionsAsync(factory, otherId));
        Assert.Equal([$"{email}|False"], await RunScriptAsync(email.ToUpperInvariant()));
        Assert.Equal(2, (await AuditActionsAsync(factory, id)).Count);
    }

    [Fact]
    [Trait("AC", "AC-38.2")]
    public async Task The_script_changes_nothing_for_an_unknown_email()
    {
        var rows = await RunScriptAsync($"nobody-{Guid.NewGuid():N}@coresuite.test");

        Assert.Empty(rows);
    }
}
