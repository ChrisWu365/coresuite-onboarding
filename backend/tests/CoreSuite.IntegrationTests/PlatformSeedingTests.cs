using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The platform right is given once (AC-34.1): with the first account, or at the first start after slice 34 on an installation that
/// already has accounts. A restart never gives it back. Runs on a database of its own, because the tests take rights away.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PlatformSeedingTests(ApiFactory factory)
{
    private static async Task RestartAsync(WebApplicationFactory<Program> host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Database.SetConnectionString(host.Services.GetRequiredService<IConfiguration>()["ConnectionStrings:Owner"]);
        await ActivatorUtilities.CreateInstance<IdentitySeeder>(scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<IConfiguration>()).RunAsync();
    }

    private static async Task<T> InDbAsync<T>(WebApplicationFactory<Program> host, Func<IdentityDbContext, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        // The owner's connection: the application role may not delete history rows, and this test must.
        db.Database.SetConnectionString(host.Services.GetRequiredService<IConfiguration>()["ConnectionStrings:Owner"]);
        return await work(db);
    }

    private static Task<(int Rights, int Audits, int Memberships)> StateAsync(WebApplicationFactory<Program> host) => InDbAsync(host, async db =>
        (await db.PlatformAdmins.CountAsync(), await db.AuditLogs.CountAsync(log => log.Action == AuditAction.PlatformAdminGranted), await db.TenantMembers.CountAsync()));

    [Fact]
    [Trait("AC", "AC-34.1")]
    public async Task The_platform_right_is_given_once_and_is_independent_of_the_owner_membership()
    {
        var database = $"platform_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(factory.OwnerConnectionString))
        {
            await connection.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {database}", connection);
            await create.ExecuteNonQueryAsync();
        }

        try
        {
            await using var host = factory.WithDatabase(database);
            using var _ = host.CreateClient();

            // 1. First set-up: the account is Owner of the first tenant and platform administrator, with one history row.
            Assert.Equal((1, 1, 1), await StateAsync(host));
            var admin = await InDbAsync(host, db => db.Users.Where(user => user.Email == ApiFactory.AdminEmail).Select(user => user.Id).SingleAsync());
            Assert.True(await InDbAsync(host, db => db.PlatformAdmins.AnyAsync(row => row.UserId == admin)));
            var granted = await InDbAsync(host, db => db.AuditLogs.SingleAsync(log => log.Action == AuditAction.PlatformAdminGranted));
            Assert.Equal(admin, granted.UserId);
            await RestartAsync(host);
            Assert.Equal((1, 1, 1), await StateAsync(host));

            // 2. Two separate rights: losing the membership keeps the platform right, and a restart gives the membership back to nobody.
            await InDbAsync(host, async db => await db.TenantMembers.ExecuteDeleteAsync());
            await RestartAsync(host);
            Assert.Equal((1, 1, 0), await StateAsync(host));

            // 3. Losing the platform right is not undone by a restart: the history row says it was given.
            await InDbAsync(host, async db => await db.PlatformAdmins.ExecuteDeleteAsync());
            await RestartAsync(host);
            Assert.Equal((0, 1, 0), await StateAsync(host));

            // 4. An installation from before slice 34 (accounts, no history of the right): the first start gives it once.
            await InDbAsync(host, async db => await db.AuditLogs.Where(log => log.Action == AuditAction.PlatformAdminGranted).ExecuteDeleteAsync());
            await RestartAsync(host);
            Assert.Equal((1, 1, 0), await StateAsync(host));
            await InDbAsync(host, async db => await db.PlatformAdmins.ExecuteDeleteAsync());
            await RestartAsync(host);
            Assert.Equal((0, 1, 0), await StateAsync(host));
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
            await connection.OpenAsync();
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS {database} WITH (FORCE)", connection);
            await drop.ExecuteNonQueryAsync();
        }
    }
}
