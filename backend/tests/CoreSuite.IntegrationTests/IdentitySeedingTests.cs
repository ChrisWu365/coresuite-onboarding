using Microsoft.AspNetCore.Hosting;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class IdentitySeedingTests(ApiFactory factory)
{
    // Seeding_is_idempotent_across_restarts moved to TenantSeedingTests: it asserts the ADMIN_EMAIL account is the ONLY
    // administrator, which needs a database no other test adds administrators to.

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
