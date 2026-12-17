using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using System.Net;
using System.Net.Http.Json;

namespace CoreSuite.IntegrationTests;

/// <summary>Runs the real <c>deploy/restore-admin.sql</c> that restores a locked-out administrator (AC-29.38).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantRestoreAdminTests(ApiFactory factory)
{
    private static string ScriptPath()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "deploy", "restore-admin.sql");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("deploy/restore-admin.sql was not found above the test output.");
    }

    /// <summary>Runs the script as <c>psql -v email=...</c> would: <c>:'email'</c> becomes a quoted literal. Returns the rows of its last query.</summary>
    private async Task<List<string>> RunScriptAsync(string email)
    {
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
                rows.Add($"{reader.GetString(0)}|{reader.GetString(1)}|{reader.GetString(2)}");
            }
        }
        while (await reader.NextResultAsync());

        return rows;
    }

    private async Task<(int Roles, int Members)> CountsAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        return (await db.UserRoles.CountAsync(), await db.TenantMembers.CountAsync());
    }

    [Fact]
    [Trait("AC", "AC-29.38")]
    public async Task The_script_restores_an_account_that_lost_its_role_and_membership_and_repeating_it_is_harmless()
    {
        var locked = await factory.CreateUserAsync();
        using (var client = await factory.SignInAsync(locked, DefaultTenantId))
        {
            using var before = await client.GetAsync("/api/admin/sites");
            Assert.Equal(HttpStatusCode.Forbidden, before.StatusCode);
        }

        var first = await RunScriptAsync(locked.Email);

        Assert.Equal([$"{locked.Email}|A Company|Owner"], first);
        using (var client = await factory.SignInAsync(locked, DefaultTenantId))
        {
            using var after = await client.GetAsync("/api/admin/sites");
            Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        }

        var counts = await CountsAsync();
        var second = await RunScriptAsync(locked.Email.ToUpperInvariant());
        Assert.Equal(first, second);
        Assert.Equal(counts, await CountsAsync());
    }

    [Fact]
    [Trait("AC", "AC-29.38")]
    public async Task The_script_changes_nothing_for_an_unknown_email_and_creates_no_account()
    {
        var counts = await CountsAsync();
        var users = await UserCountAsync();

        var rows = await RunScriptAsync($"nobody-{Guid.NewGuid():N}@coresuite.test");

        Assert.Empty(rows);
        Assert.Equal(counts, await CountsAsync());
        Assert.Equal(users, await UserCountAsync());
    }

    [Fact]
    [Trait("AC", "AC-29.38")]
    [Trait("AC", "AC-31.9")]
    public async Task The_script_makes_an_existing_Member_of_the_default_tenant_an_Owner_again_without_a_second_membership()
    {
        var member = await factory.CreateMemberAsync(DefaultTenantId, SystemRole.Member);
        var site = new { name = $"Restore {Guid.NewGuid():N}", address = "" };
        using (var client = await factory.SignInAsync(member, DefaultTenantId))
        {
            using var before = await client.PostAsJsonAsync("/api/admin/sites", site);
            Assert.Equal(HttpStatusCode.Forbidden, before.StatusCode);
            Assert.Equal("permission_denied", await ProblemTestKit.ReasonOrNullAsync(before));
        }

        var rows = await RunScriptAsync(member.Email);

        Assert.Equal([$"{member.Email}|A Company|Owner"], rows);
        using (var client = await factory.SignInAsync(member, DefaultTenantId))
        {
            using var after = await client.PostAsJsonAsync("/api/admin/sites", site);
            Assert.Equal(HttpStatusCode.Created, after.StatusCode);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        Assert.Equal(1, await db.TenantMembers.CountAsync(row => row.UserId == member.Id));
    }

    private const string DefaultTenantId = CoreSuite.SharedKernel.DefaultTenant.Id;

    private async Task<int> UserCountAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.CountAsync();
    }
}
