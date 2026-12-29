using System.Net.Http.Json;
using CoreSuite.Modules.Identity.Platform.Deletion;
using CoreSuite.Modules.Identity.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoreSuite.IntegrationTests;

/// <summary>Running the deletion rounds and looking at what they leave (slice 60).</summary>
internal static class DeletionRoundKit
{
    public static Task RunRoundAsync(this ApiFactory factory) =>
        factory.Services.GetRequiredService<TenantDeletionRounds>().RunAsync(CancellationToken.None);

    public static Task<HttpResponseMessage> CancelDeletionAsync(this HttpClient administrator, string tenantId, uint version) =>
        administrator.PostAsJsonAsync($"{PlatformKit.Url}/{tenantId}/deletion/cancel", new { version });

    public static DeletedCompanyList List(this ApiFactory factory) => factory.Services.GetRequiredService<DeletedCompanyList>();

    /// <summary>No list, no folder damage, no marker: how every test of the rounds starts and ends.</summary>
    public static async Task ResetDeletionAsync(this ApiFactory factory)
    {
        var folder = Path.GetDirectoryName(factory.DeletionListPath)!;
        if (File.Exists(folder))
        {
            File.Delete(folder);
        }

        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        await factory.OwnerExecuteAsync("DROP SCHEMA IF EXISTS restore CASCADE");
    }

    public static async Task<IReadOnlyList<DeletionProof>> LinesOfAsync(this ApiFactory factory, string tenantId) =>
        [.. (await factory.List().ReadAsync(CancellationToken.None)).Where(line => line.TenantId == tenantId)];

    public static async Task<string> StatusOfAsync(this ApiFactory factory, string tenantId) => string.Join(",", await factory.OwnerStringsAsync(
        $"SELECT status FROM identity.tenant_deletions WHERE tenant_id = '{tenantId}' ORDER BY requested_at, status"));

    public static Task<long> CompanyCountAsync(this ApiFactory factory, string tenantId) =>
        factory.CountAsync("identity.tenants", $"id = '{tenantId}'");

    public static async Task<Guid> DeletionIdAsync(this ApiFactory factory, string tenantId) => Guid.Parse(
        (await factory.OwnerStringsAsync($"SELECT id::text FROM identity.tenant_deletions WHERE tenant_id = '{tenantId}' AND status <> 'Cancelled'")).Single());

    /// <summary>Waits until everything queued before now was sent: the account email queue has one reader.</summary>
    public static async Task<List<SentEmail>> EmailsAsync(this ApiFactory factory)
    {
        var sentinel = $"sentinel-{Guid.NewGuid():N}@coresuite.test";
        factory.Services.GetRequiredService<AccountEmailChannel>().Enqueue(new AccountEmail(AccountEmailKinds.TwoFactorReset, sentinel, "s", "b"));
        for (var i = 0; i < 200 && factory.EmailSender.Sent.All(mail => mail.To != sentinel); i++)
        {
            await Task.Delay(50);
        }

        return [.. factory.EmailSender.Sent];
    }

    public static List<string> Errors(this ApiFactory factory) =>
        [.. factory.Logs.Entries.Where(entry => entry.Level >= LogLevel.Error).Select(entry => entry.Message)];
}

/// <summary>A test of the rounds: a clean list and no marker before and after.</summary>
public abstract class DeletionRoundTest(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => factory.ResetDeletionAsync();

    public Task DisposeAsync() => factory.ResetDeletionAsync();
}

internal static class RefusedDeletion
{
    /// <summary>A trigger that lets the last statement of this company's deletion fail, so the transaction rolls back.</summary>
    public static async Task<IDisposable> RefusingDeleteOfAsync(this ApiFactory factory, string tenantId)
    {
        await factory.OwnerExecuteAsync(
            "CREATE FUNCTION public.refuse_delete() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'refused by the test'; END $$;"
            + $"CREATE TRIGGER test_refuse BEFORE DELETE ON identity.tenants FOR EACH ROW WHEN (OLD.id = '{tenantId}') EXECUTE FUNCTION public.refuse_delete()");
        return new Removal(factory);
    }

    private sealed class Removal(ApiFactory factory) : IDisposable
    {
        public void Dispose() => factory.OwnerExecuteAsync("DROP TRIGGER test_refuse ON identity.tenants; DROP FUNCTION public.refuse_delete()")
            .GetAwaiter().GetResult();
    }
}
