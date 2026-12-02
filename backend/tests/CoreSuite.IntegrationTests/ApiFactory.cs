using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace CoreSuite.IntegrationTests;

/// <summary>Boots the API against a real PostgreSQL 16 container shared by every test in the collection.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SpaOrigin = "http://localhost:5173";

    public const string AdminEmail = "admin@coresuite.test";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();

    // Generated per run so no credential is hard-coded; the fixed prefix satisfies the Identity password policy.
    public string AdminPassword { get; } = $"Aa1!{Guid.NewGuid():N}";

    public string KeysPath { get; } = Path.Combine(Path.GetTempPath(), $"coresuite-keys-{Guid.NewGuid():N}");

    public string StoragePath { get; } = Path.Combine(Path.GetTempPath(), $"coresuite-storage-{Guid.NewGuid():N}");

    public Task InitializeAsync() => _postgres.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        foreach (var path in new[] { KeysPath, StoragePath }.Where(Directory.Exists))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default", _postgres.GetConnectionString());
        builder.UseSetting("App:PublicUrl", SpaOrigin);
        builder.UseSetting("App:KeysPath", KeysPath);
        builder.UseSetting("App:StoragePath", StoragePath);
        builder.UseSetting("ADMIN_EMAIL", AdminEmail);
        builder.UseSetting("ADMIN_PASSWORD", AdminPassword);
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
