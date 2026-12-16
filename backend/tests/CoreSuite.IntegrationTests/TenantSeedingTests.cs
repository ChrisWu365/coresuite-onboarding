using CoreSuite.Modules.Identity;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OpenIddict.Abstractions;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// First set-up gives the <c>ADMIN_EMAIL</c> account its rights once; no later start gives anything back or creates an account.
/// The tests run on a database of their own, because they take the first administrator's rights away.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantSeedingTests(ApiFactory factory)
{
    private async Task<string> NewDatabaseAsync()
    {
        var shared = new NpgsqlConnectionStringBuilder(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default"));
        var name = $"setup_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(shared.ConnectionString))
        {
            await connection.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
            await create.ExecuteNonQueryAsync();
        }

        shared.Database = name;
        return shared.ConnectionString;
    }

    /// <summary>
    /// A restart: the startup seeder runs again on the same database, with <c>ADMIN_EMAIL</c> overridden. One host serves the
    /// whole lifecycle (each <c>WithWebHostBuilder</c> host builds an EF service provider, and more than 20 per process fail).
    /// </summary>
    private static async Task RestartAsync(WebApplicationFactory<Program> host, string adminEmail)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var configuration = new ConfigurationBuilder()
            .AddConfiguration(scope.ServiceProvider.GetRequiredService<IConfiguration>())
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ADMIN_EMAIL"] = adminEmail })
            .Build();
        await ActivatorUtilities.CreateInstance<IdentitySeeder>(scope.ServiceProvider, configuration).RunAsync();
    }

    private sealed record State(int Users, int Tenants, int AdminLinks, int Members);

    private static async Task<State> StateAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        return new State(
            await db.Users.CountAsync(), await db.Tenants.CountAsync(), await db.UserRoles.CountAsync(), await db.TenantMembers.CountAsync());
    }

    /// <summary>The original idempotence checks: the ADMIN_EMAIL account is the only administrator, with one role link, and one SPA client.</summary>
    private static async Task AssertSeededOnceAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        Assert.Equal(1, await db.Roles.CountAsync(role => role.Name == "Admin"));
        Assert.Equal(1, await db.Users.CountAsync(user => user.Email == ApiFactory.AdminEmail));
        var admins = await users.GetUsersInRoleAsync("Admin");
        Assert.Equal(ApiFactory.AdminEmail, Assert.Single(admins).Email);
        Assert.Equal(1, await db.UserRoles.CountAsync(link => link.UserId == admins[0].Id));

        // A restart creates no second default tenant and no second membership.
        Assert.Equal(1, await db.Tenants.CountAsync(tenant => tenant.Id == DefaultTenant.Id));
        Assert.Equal(1, await db.TenantMembers.CountAsync(member => member.TenantId == DefaultTenant.Id && member.UserId == admins[0].Id));

        Assert.Equal(1, await applications.CountAsync());
        var client = await applications.FindByClientIdAsync(IdentitySeeder.SpaClientId);
        Assert.NotNull(client);
        Assert.Equal(OAuthFlow.RedirectUri, Assert.Single(await applications.GetRedirectUrisAsync(client)));
        Assert.Equal(ApiFactory.SpaOrigin + "/", Assert.Single(await applications.GetPostLogoutRedirectUrisAsync(client)));
    }

    [Fact]
    [Trait("AC", "AC-29.5")]
    [Trait("AC", "AC-29.34")]
    [Trait("AC", "AC-29.38")]
    public async Task First_set_up_gives_the_admin_account_its_rights_once_and_no_later_start_changes_anything()
    {
        var database = await NewDatabaseAsync();
        const string Other = "someone-else@coresuite.test";
        try
        {
            // 1. New installation: the ADMIN_EMAIL account, its role and its membership of the default tenant, in one transaction.
            await using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("ConnectionStrings:Default", database));
            using var _ = host.CreateClient();
            var expected = new State(Users: 1, Tenants: 1, AdminLinks: 1, Members: 1);
            Assert.Equal(expected, await StateAsync(host));
            await AssertSeededOnceAsync(host);

            // 2. A plain restart with the rights intact changes nothing (AC-29.5).
            await RestartAsync(host, ApiFactory.AdminEmail);
            Assert.Equal(expected, await StateAsync(host));
            await AssertSeededOnceAsync(host);

            // 3. The account loses its right and its membership; a restart with the same ADMIN_EMAIL gives neither back (AC-29.34).
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
                await db.UserRoles.ExecuteDeleteAsync();
                await db.TenantMembers.ExecuteDeleteAsync();
            }

            await RestartAsync(host, ApiFactory.AdminEmail);
            var stripped = new State(Users: 1, Tenants: 1, AdminLinks: 0, Members: 0);
            Assert.Equal(stripped, await StateAsync(host));

            // 4. A different ADMIN_EMAIL on a set-up installation creates no account and gives no right (AC-29.38).
            await RestartAsync(host, Other);
            Assert.Equal(stripped, await StateAsync(host));
            await using var check = host.Services.CreateAsyncScope();
            Assert.False(await check.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.AnyAsync(user => user.Email == Other));
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await using var connection = new NpgsqlConnection(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default"));
            await connection.OpenAsync();
            var name = new NpgsqlConnectionStringBuilder(database).Database;
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS {name} WITH (FORCE)", connection);
            await drop.ExecuteNonQueryAsync();
        }
    }
}
