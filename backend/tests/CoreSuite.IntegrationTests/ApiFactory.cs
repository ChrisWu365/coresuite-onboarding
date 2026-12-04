using System.Collections.Concurrent;
using System.Security.Cryptography;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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

    // Generated per run, like the admin password: no key is hard-coded and nothing depends on a particular one.
    public string DataEncryptionKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public ClientAddressFilter ClientAddress { get; } = new();

    /// <summary>Stands in for SMTP: records every message instead of sending it.</summary>
    public RecordingEmailSender EmailSender { get; } = new();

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
        builder.UseSetting("App:DataEncryptionKey", DataEncryptionKey);
        // Far above anything the suite sends from one address; the rate limit tests build their own host with small limits.
        builder.UseSetting("RateLimiting:LookupsPerMinute", "100000");
        builder.UseSetting("RateLimiting:UploadsPerMinute", "100000");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IStartupFilter>(ClientAddress);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(EmailSender);
        });
    }
}

public sealed record SentEmail(string To, string Subject, string Body);

public sealed class RecordingEmailSender : IEmailSender
{
    /// <summary>A recipient containing this marker makes the send fail, as an unreachable mail server would.</summary>
    public const string FailingRecipientMarker = "undeliverable";

    private readonly ConcurrentQueue<SentEmail> _sent = new();

    public IReadOnlyCollection<SentEmail> Sent => _sent;

    /// <summary>Counts every call, including the ones that fail.</summary>
    public int Attempts => _attempts;

    private int _attempts;

    public Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        Interlocked.Increment(ref _attempts);
        if (to.Contains(FailingRecipientMarker, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The mail server refused the message.");
        }

        _sent.Enqueue(new SentEmail(to, subject, body));
        return Task.CompletedTask;
    }
}

[CollectionDefinition(Name)]
public sealed class SharedApiDefinition : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
