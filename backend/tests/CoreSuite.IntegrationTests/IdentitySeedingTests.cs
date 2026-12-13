using CoreSuite.Modules.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class IdentitySeedingTests(ApiFactory factory)
{
    [Fact]
    public async Task Seeding_is_idempotent_across_restarts()
    {
        using var firstBoot = factory.CreateClient();

        // A second host on the same database runs the whole startup (migrate + seed) again.
        await using var restarted = factory.WithWebHostBuilder(_ => { });
        using var secondBoot = restarted.CreateClient();

        await using var scope = restarted.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        Assert.Equal(1, await db.Roles.CountAsync(role => role.Name == "Admin"));
        Assert.Equal(1, await db.Users.CountAsync(user => user.Email == ApiFactory.AdminEmail));
        var admins = await users.GetUsersInRoleAsync("Admin");
        Assert.Equal(ApiFactory.AdminEmail, Assert.Single(admins).Email);
        Assert.Equal(1, await db.UserRoles.CountAsync(link => link.UserId == admins[0].Id));

        Assert.Equal(1, await applications.CountAsync());
        var client = await applications.FindByClientIdAsync(IdentitySeeder.SpaClientId);
        Assert.NotNull(client);
        Assert.Equal(OAuthFlow.RedirectUri, Assert.Single(await applications.GetRedirectUrisAsync(client)));
        Assert.Equal(ApiFactory.SpaOrigin + "/", Assert.Single(await applications.GetPostLogoutRedirectUrisAsync(client)));
    }

    [Fact]
    public async Task Production_refuses_to_start_without_admin_credentials()
    {
        await using var production = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ADMIN_PASSWORD", "");
        });

        var exception = Assert.ThrowsAny<Exception>(() => production.CreateClient());

        Assert.Contains("ADMIN_EMAIL and ADMIN_PASSWORD must be set", exception.ToString());
    }

    [Fact]
    public async Task Production_refuses_to_start_without_a_public_url()
    {
        await using var production = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("App:PublicUrl", "");
        });

        var exception = Assert.ThrowsAny<Exception>(() => production.CreateClient());

        Assert.Contains("App:PublicUrl (env App__PublicUrl) must be set", exception.ToString());
    }

    [Fact]
    public async Task Production_persists_its_certificates_in_the_keys_directory()
    {
        await using var production = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));

        using var client = production.CreateClient();
        // The discovery document is only served once the signing key is loaded.
        using var discovery = await client.GetAsync("/.well-known/openid-configuration");

        Assert.True(File.Exists(Path.Combine(factory.KeysPath, "signing.pfx")));
        Assert.True(File.Exists(Path.Combine(factory.KeysPath, "encryption.pfx")));
    }
}
