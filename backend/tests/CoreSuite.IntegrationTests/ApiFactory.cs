using System.Collections.Concurrent;
using System.Security.Cryptography;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Encryption;
using CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;
using CoreSuite.Modules.Identity;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Npgsql;
using Testcontainers.PostgreSql;

namespace CoreSuite.IntegrationTests;

/// <summary>Boots the API against a real PostgreSQL 16 container shared by every test in one collection (see ApiCollections.cs).</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SpaOrigin = "http://localhost:5173";

    public const string AdminEmail = "admin@coresuite.test";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();

    // Generated per run so no credential is hard-coded; the fixed prefix satisfies the Identity password policy.
    public string AdminPassword { get; } = $"Aa1!{Guid.NewGuid():N}";

    public string KeysPath { get; } = Path.Combine(Path.GetTempPath(), $"coresuite-keys-{Guid.NewGuid():N}");

    public string StoragePath { get; } = Path.Combine(Path.GetTempPath(), $"coresuite-storage-{Guid.NewGuid():N}");

    /// <summary>The list of deleted companies (slice 60), in a folder of its own that a test may damage.</summary>
    public string DeletionListPath { get; } = Path.Combine(Path.GetTempPath(), $"coresuite-deletions-{Guid.NewGuid():N}", "deleted-companies.jsonl");

    // Generated per run, like the admin password: no key is hard-coded and nothing depends on a particular one.
    public string DataEncryptionKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    /// <summary>The restricted role the application runs as (AC-30.11); start-up creates it with <see cref="AppPassword"/>.</summary>
    public const string AppRole = "coresuite_app";

    // Generated per run, like the admin password: no password is hard-coded.
    public string AppPassword { get; } = $"Ap1{Guid.NewGuid():N}";

    /// <summary>The container's superuser, the owner of every table: for set-up and checks that must see across tenants. The application never uses it.</summary>
    public string OwnerConnectionString => _postgres.GetConnectionString();

    /// <summary>What <c>ConnectionStrings:Default</c> holds: the restricted application role, on <paramref name="database"/> (the API's own when null).</summary>
    public string AppConnectionString(string? database = null) => ConnectionFor(AppRole, AppPassword, database);

    /// <summary>The owner's connection string on <paramref name="database"/> (the API's own when null).</summary>
    public string OwnerConnectionStringFor(string? database) => ConnectionFor(null, null, database);

    private string ConnectionFor(string? user, string? password, string? database)
    {
        var builder = new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString());
        if (user is not null)
        {
            (builder.Username, builder.Password) = (user, password);
        }

        if (database is not null)
        {
            builder.Database = database;
        }

        return builder.ConnectionString;
    }

    /// <summary>Runs a command inside the container (the backup tests use <c>pg_dump</c> as the deploy scripts do).</summary>
    public async Task<(long ExitCode, string Stderr)> ExecAsync(params string[] command)
    {
        var result = await _postgres.ExecAsync(command);
        return (result.ExitCode ?? -1, result.Stderr);
    }

    public Task<byte[]> ReadFileAsync(string path) => _postgres.ReadFileAsync(path);

    /// <summary>A host on another database of the same container: the application role and the owner both point at it.</summary>
    public WebApplicationFactory<Program> WithDatabase(string database) => WithWebHostBuilder(builder =>
    {
        builder.UseSetting("ConnectionStrings:Default", AppConnectionString(database));
        builder.UseSetting("ConnectionStrings:Owner", OwnerConnectionStringFor(database));
    });

    // Shared by every host built from this factory (they all use its key): EF builds one internal service provider per instance
    // of a materialization interceptor, and fails after 20 of them in one process (ManyServiceProvidersCreatedWarning).
    private FieldEncryptionInterceptor? _encryption;

    public ClientAddressFilter ClientAddress { get; } = new();

    /// <summary>Lowers the application's <c>lock_timeout</c> or <c>statement_timeout</c> for the sessions opened while a test has it set (see <see cref="SessionTimeouts"/>). Reset it when done.</summary>
    public SessionTimeouts Timeouts { get; } = new();

    /// <summary>Makes reads of one table fail like a lock timeout while a test has it set (see <see cref="FaultingReads"/>). Reset it when done.</summary>
    public FaultingReads Faults { get; } = new();

    /// <summary>Hooks around the statements and commits of the HR context (slice 62). Reset them when done.</summary>
    public ActivationFaults ActivationFaults { get; } = new();

    /// <summary>The times of a bulk activation; a test replaces them and puts the default back.</summary>
    public BulkActivationLimits ActivationLimits { get; set; } = new();

    /// <summary>The commands the HR context has sent since the host started (slice 52, AC-52.14).</summary>
    public StatementCounter Statements { get; } = new();

    /// <summary>The commands of the Identity context (slice 60, AC-60.24).</summary>
    public StatementCounter IdentityStatements { get; } = new();

    /// <summary>The clock of authenticator codes (slice 32); tests move it instead of waiting for the next 30-second step.</summary>
    public TestClock AuthenticatorClock { get; } = new();

    /// <summary>Records log entries while a test has it switched on (Slice 18 security-entry and privacy tests).</summary>
    public LogCapture Logs { get; } = new();

    /// <summary>Stands in for Resend: records every message instead of sending it.</summary>
    public RecordingEmailSender EmailSender { get; } = new();

    /// <summary>Stands in for Gotenberg: records the file it was given and answers with a fixed PDF.</summary>
    public FakePdfConverter PdfConverter { get; } = new();

    public Task InitializeAsync() => _postgres.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        foreach (var path in new[] { KeysPath, StoragePath, Path.GetDirectoryName(DeletionListPath)! }.Where(Directory.Exists))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default", AppConnectionString());
        builder.UseSetting("ConnectionStrings:Owner", OwnerConnectionString);
        builder.UseSetting("App:PublicUrl", SpaOrigin);
        builder.UseSetting("App:KeysPath", KeysPath);
        builder.UseSetting("App:StoragePath", StoragePath);
        builder.UseSetting("ADMIN_EMAIL", AdminEmail);
        builder.UseSetting("ADMIN_PASSWORD", AdminPassword);
        builder.UseSetting("App:DataEncryptionKey", DataEncryptionKey);
        // The tests call the email outbox processor themselves, so the background sender stays inert.
        builder.UseSetting("EmailOutbox:WorkerEnabled", "false");
        // The tests run the deletion rounds themselves (slice 60).
        builder.UseSetting("TenantDeletion:WorkerEnabled", "false");
        builder.UseSetting("App:DeletionListPath", DeletionListPath);
        // Far above anything the suite sends from one address; the rate limit tests build their own host with small limits.
        builder.UseSetting("RateLimiting:LookupsPerMinute", "100000");
        builder.UseSetting("RateLimiting:UploadsPerMinute", "100000");
        builder.UseSetting("RateLimiting:WritesPerMinute", "100000");
        builder.UseSetting("RateLimiting:IpLookupsPerMinute", "100000");
        builder.UseSetting("RateLimiting:IpUploadsPerMinute", "100000");
        builder.UseSetting("RateLimiting:IpWritesPerMinute", "100000");
        builder.UseSetting("RateLimiting:InvitationPostsPerMinute", "100000");
        builder.UseAccountSecurityTesting(AuthenticatorClock);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IStartupFilter>(ClientAddress).AddRestrictedMemberFilter();
            services.AddSingleton<ILoggerProvider>(Logs);
            services.ConfigureDbContext<HrDbContext>(options => options.AddInterceptors(Timeouts, Faults, Statements, ActivationFaults));
            services.ConfigureDbContext<IdentityDbContext>(options => options.AddInterceptors(Timeouts, Faults, IdentityStatements));
            services.RemoveAll<FieldEncryptionInterceptor>();
            services.AddSingleton(_encryption ??= new(new AesGcmFieldProtector(Convert.FromBase64String(DataEncryptionKey))));
            services.RemoveAll<BulkActivationLimits>();
            services.AddTransient(_ => ActivationLimits);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(EmailSender);
            // The tests send more than the free plan's 100 emails a day; the quota tests build their own host and quota.
            services.RemoveAll<EmailQuota>();
            var quota = new EmailQuota();
            quota.AssumeNoDailyLimit();
            services.AddSingleton(quota);
            services.RemoveAll<IPdfConverter>();
            services.AddSingleton<IPdfConverter>(PdfConverter);
        });
    }
}

public sealed class FakePdfConverter : IPdfConverter
{
    /// <summary>A real one-page PDF (offsets exact), so the sealer can read what the converter "produced".</summary>
    public const string Output = "%PDF-1.4\n1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>\nendobj\n4 0 obj\n<< /Length 45 >>\nstream\nBT /F1 12 Tf 72 700 Td (Fake agreement) Tj ET\nendstream\nendobj\n5 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>\nendobj\nxref\n0 6\n0000000000 65535 f \n0000000009 00000 n \n0000000058 00000 n \n0000000115 00000 n \n0000000241 00000 n \n0000000336 00000 n \ntrailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n406\n%%EOF\n";

    private readonly ConcurrentQueue<byte[]> _received = new();

    /// <summary>When set, the next conversions return these bytes instead of <see cref="Output"/> (a PDF that cannot be read). Reset it when done.</summary>
    public byte[]? OutputOverride { get; set; }

    /// <summary>The Word files converted so far, in order.</summary>
    public IReadOnlyCollection<byte[]> Received => _received;

    /// <summary>Runs before the conversion succeeds; a test makes it throw <see cref="PdfConversionException"/>. Reset it when done.
    /// Shared by every test of the collection, so it is safe only because the tests of one collection run serially.</summary>
    public Func<Task>? BeforeConvert { get; set; }

    public async Task<byte[]> ConvertDocxToPdfAsync(byte[] docx, CancellationToken ct)
    {
        _received.Enqueue(docx);
        if (BeforeConvert is { } hook)
        {
            await hook();
        }

        return OutputOverride ?? System.Text.Encoding.ASCII.GetBytes(Output);
    }
}
