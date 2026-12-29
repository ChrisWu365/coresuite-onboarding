using System.Collections.Concurrent;
using System.Net;
using System.IO.Compression;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CoreSuite.Modules.Hr.Features.DataExport;
using CoreSuite.Modules.Identity;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

internal sealed record ExportCompany(string TenantId, KitUser Owner, HttpClient Client);

internal sealed record PreparedExport(Guid Id, string Cookie);

/// <summary>Set-up and requests of the data export tests: a company of its own, the code, the cookie and the file.</summary>
internal static class DataExportKit
{
    public const string Url = "/api/admin/data-exports";

    public static string FileUrl(Guid id) => $"/api/data-exports/{id}/file";

    public static async Task OwnerExecuteAsync(this ApiFactory factory, string sql)
    {
        await using var owner = await factory.OpenOwnerAsync();
        await RowSecurityKit.ExecuteAsync(owner, sql);
    }

    public static async Task<List<string>> OwnerStringsAsync(this ApiFactory factory, string sql)
    {
        await using var owner = await factory.OpenOwnerAsync();
        return await TenantMigrationKit.StringsAsync(owner, sql);
    }

    // A confirmed export holds a place for 5 minutes, and the tests of one collection share the application: each new company
    // gives the places of the earlier ones back. Only waiting ones: a running place that is never freed has to show.
    private static readonly ConcurrentBag<(ApiFactory Factory, string TenantId, Guid Id)> Confirmed = [];

    public static void FreeExportPlaces(this ApiFactory factory)
    {
        var slots = factory.Services.GetRequiredService<ExportSlots>();
        foreach (var (_, tenantId, id) in Confirmed.Where(one => one.Factory == factory))
        {
            // Undo leaves a running place alone.
            slots.Undo(tenantId, id);
        }
    }

    public static async Task<ExportCompany> NewExportCompanyAsync(this ApiFactory factory, string? name = null)
    {
        factory.FreeExportPlaces();
        var tenantId = await factory.CreateTenantAsync(name ?? $"Export {Guid.NewGuid():N}"[..20]);
        await factory.SeedTenantAsync(tenantId);
        var owner = await factory.CreateAdminAsync(tenantId);
        return new ExportCompany(tenantId, owner, await factory.SignInAsync(owner, tenantId));
    }

    // The new company's email templates, as the platform's "create company" adds them. Not the start-up work: that runs for
    // every company in the database and takes most of a minute once the tests of a collection have made hundreds.
    private static async Task SeedTenantAsync(this ApiFactory factory, string tenantId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var identity = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        await using var transaction = await identity.Database.BeginTransactionAsync();
        await scope.ServiceProvider.GetRequiredService<ITenantSetup>().SeedAsync(tenantId, transaction.GetDbTransaction(), default);
        await transaction.CommitAsync();
    }

    public static async Task<HttpResponseMessage> PrepareAsync(this ApiFactory factory, ExportCompany company, string? code = null) =>
        await company.Client.PostAsJsonAsync(Url, new { code = code ?? await TwoFactorKit.NextCodeAsync(factory, company.Owner.Email) });

    public static async Task<PreparedExport> PrepareOkAsync(this ApiFactory factory, ExportCompany company)
    {
        using var response = await factory.PrepareAsync(company);
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), value => value.StartsWith("coresuite-export=", StringComparison.Ordinal));
        var id = body.RootElement.GetProperty("id").GetGuid();
        Confirmed.Add((factory, company.TenantId, id));
        return new PreparedExport(id, cookie.Split(';')[0]);
    }

    /// <summary>The plain browser download: the cookie and nothing else.</summary>
    public static async Task<HttpResponseMessage> DownloadAsync(
        WebApplicationFactory<Program> factory, Guid id, string? cookie, CancellationToken ct = default)
    {
        using var browser = factory.CreateDefaultClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, FileUrl(id));
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        return await browser.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct);
    }

    public static async Task<Dictionary<string, byte[]>> ExportAsync(this ApiFactory factory, ExportCompany company)
    {
        var prepared = await factory.PrepareOkAsync(company);
        using var response = await DownloadAsync(factory, prepared.Id, prepared.Cookie);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return Unzip(await response.Content.ReadAsByteArrayAsync());
    }

    public static Dictionary<string, byte[]> Unzip(byte[] zip)
    {
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        var entries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var entry in archive.Entries)
        {
            using var content = entry.Open();
            var copy = new MemoryStream();
            content.CopyTo(copy);
            entries.Add(entry.FullName, copy.ToArray());
        }

        return entries;
    }

    public static List<JsonElement> Rows(this Dictionary<string, byte[]> export, string table) =>
        [.. JsonDocument.Parse(export[$"data/json/{table}.json"]).RootElement.EnumerateArray()];

    /// <summary>The CSV file as records, header first; the byte order mark is asserted and removed.</summary>
    public static List<List<string>> Csv(this Dictionary<string, byte[]> export, string table)
    {
        var bytes = export[$"data/csv/{table}.csv"];
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        return Parse(Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
    }

    private static List<List<string>> Parse(string text)
    {
        var records = new List<List<string>>();
        var record = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted && c == '"' && i + 1 < text.Length && text[i + 1] == '"')
            {
                cell.Append('"');
                i++;
            }
            else if (c == '"')
            {
                quoted = !quoted;
            }
            else if (!quoted && c == ',')
            {
                record.Add(cell.ToString());
                cell.Clear();
            }
            else if (!quoted && c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                record.Add(cell.ToString());
                cell.Clear();
                records.Add(record);
                record = [];
                i++;
            }
            else
            {
                cell.Append(c);
            }
        }

        return records;
    }
}
