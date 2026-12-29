using System.Net;
using System.Text;
using CoreSuite.Modules.Hr.Features.DataExport;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.DataExportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Cases the other export tests do not reach.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DataExportGapTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-51.5")]
    public async Task An_imported_employee_without_a_candidate_is_in_the_export()
    {
        var company = await factory.NewExportCompanyAsync();
        var person = new ImportPerson();
        await EmployeeImportKit.ImportOkAsync(company.Client, EmployeeImportKit.Book(person));

        var export = await factory.ExportAsync(company);

        var employee = Assert.Single(export.Rows("employees"));
        Assert.Equal(person.Email, employee.GetProperty("email").GetString());
        Assert.Null(employee.GetProperty("candidate_id").GetString());
        Assert.Empty(export.Rows("candidates"));
    }

    [Fact]
    [Trait("AC", "AC-51.20")]
    public async Task A_busy_server_does_not_use_up_the_code()
    {
        var company = await factory.NewExportCompanyAsync();
        var slots = factory.Services.GetRequiredService<ExportSlots>();
        var held = new[] { (Tenant: "busy-a", Id: Guid.NewGuid()), (Tenant: "busy-b", Id: Guid.NewGuid()) };
        var code = await TwoFactorKit.NextCodeAsync(factory, company.Owner.Email);
        try
        {
            Assert.All(held, one => Assert.Equal(SlotOutcome.Taken, slots.Reserve(one.Tenant, one.Id).Outcome));

            using var busy = await factory.PrepareAsync(company, code);

            Assert.Equal(HttpStatusCode.ServiceUnavailable, busy.StatusCode);
        }
        finally
        {
            foreach (var (tenant, id) in held)
            {
                slots.Release(tenant, id);
            }
        }

        using var accepted = await factory.PrepareAsync(company, code);
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        slots.Release(company.TenantId, await LatestAsync(company.TenantId));
    }

    [Fact]
    [Trait("AC", "AC-51.3")]
    public async Task A_tampered_ticket_and_a_ticket_at_another_exports_address_are_refused()
    {
        var other = await factory.NewExportCompanyAsync();
        var theirs = await factory.PrepareOkAsync(other);
        var company = await factory.NewExportCompanyAsync();
        var mine = await factory.PrepareOkAsync(company);
        var middle = mine.Cookie.Length / 2;
        var tampered = mine.Cookie[..middle] + (mine.Cookie[middle] == 'A' ? 'B' : 'A') + mine.Cookie[(middle + 1)..];

        foreach (var (id, cookie) in new[] { (mine.Id, tampered), (theirs.Id, mine.Cookie), (mine.Id, theirs.Cookie) })
        {
            using var response = await DownloadAsync(factory, id, cookie);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        Assert.Equal("Prepared", await factory.ExportStatusAsync(mine.Id));
        Assert.Equal("Prepared", await factory.ExportStatusAsync(theirs.Id));
    }

    [Fact]
    [Trait("AC", "AC-51.19")]
    public async Task An_export_leaves_nothing_in_the_temp_folder_or_the_storage()
    {
        var marker = $"MARKER-{Guid.NewGuid():N}";
        var storage = new FaultyStorage();
        var app = factory.ExportKestrel(storage, new ExportLimits());
        var company = await factory.NewExportCompanyAsync();
        var files = app.Services.GetRequiredService<CoreSuite.SharedKernel.IFileStorageService>();
        var bytes = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat(marker, 100_000)));
        var key = await files.UploadAsync(new MemoryStream(bytes), "x.pdf", "application/pdf", default);
        await factory.OwnerExecuteAsync(
            "INSERT INTO hr.documents (id, document_type_id, original_file_name, content_type, size_bytes, storage_key, created_at, "
            + $"created_by, updated_at, updated_by, tenant_id) VALUES (gen_random_uuid(), 7, 'marked.pdf', 'application/pdf', {bytes.Length}, "
            + $"'{key}', now(), 'test', now(), 'test', '{company.TenantId}')");
        var prepared = await factory.PrepareOkAsync(company);
        var stored = Directory.GetFiles(factory.StoragePath, "*", SearchOption.AllDirectories).Order().ToList();
        var written = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
        using var watcher = new FileSystemWatcher(Path.GetTempPath()) { IncludeSubdirectories = false, InternalBufferSize = 64 * 1024 };
        watcher.Created += (_, change) => written[change.FullPath] = true;
        watcher.EnableRaisingEvents = true;
        var kept = new List<string>();
        // While the marked file is being sent, so that a copy that is deleted again afterwards is seen too.
        storage.DuringRead = () => kept.AddRange(written.Keys.Where(path => Holds(path, marker)));

        using var browser = app.CreateClient();
        using var response = await browser.SendAsync(DataExportHosts.FileRequest(prepared));
        var export = Unzip(await response.Content.ReadAsByteArrayAsync());
        await Task.Delay(500);
        kept.AddRange(written.Keys.Where(path => Holds(path, marker)));

        Assert.Contains(export, entry => entry.Value.Length == bytes.Length);
        Assert.Empty(kept);
        Assert.Equal(stored, Directory.GetFiles(factory.StoragePath, "*", SearchOption.AllDirectories).Order());
    }

    [Fact]
    [Trait("AC", "AC-51.6")]
    public async Task Hostile_file_names_stay_inside_the_export_and_stay_apart()
    {
        var company = await factory.NewExportCompanyAsync();
        using var working = TenantScopeKit.Working(company.TenantId);
        var employee = await factory.NewActiveEmployeeAsync(company.Client);
        string[] names = ["../../../evil.pdf", "..\\..\\evil.pdf", "CON.pdf", "a<b>c:d|e?f*.pdf", "x\u202Efdp.pdf", new string('n', 200) + ".pdf", "same.pdf", "SAME.pdf", "..."];
        foreach (var name in names)
        {
            using var upload = await EmployeeUploadKit.PostEmployeeUploadAsync(company.Client, employee.Id, PortalTestKit.Pdf(), 6);
            upload.EnsureSuccessStatusCode();
            await factory.OwnerExecuteAsync(
                $"UPDATE hr.documents SET original_file_name = '{name}' WHERE id = (SELECT id FROM hr.documents "
                + $"WHERE tenant_id = '{company.TenantId}' AND document_type_id = 6 ORDER BY created_at DESC, id DESC LIMIT 1)");
        }

        await factory.OwnerExecuteAsync($"UPDATE hr.employees SET full_name = '../..\\CON' WHERE id = '{employee.Id}'");

        var export = await factory.ExportAsync(company);

        var paths = export.Rows("documents").Select(row => row.GetProperty("path").GetString()!).ToList();
        Assert.Equal(paths.Count, paths.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(export.Keys.Where(entry => entry.StartsWith("files/", StringComparison.Ordinal)).Order(), paths.Order());
        Assert.All(paths, path =>
        {
            var parts = path.Split('/');
            Assert.All(parts, part =>
            {
                Assert.False(part is "" or "." or ".." || part.EndsWith('.') || part.EndsWith(' '), path);
                Assert.True(part.IndexOfAny(['<', '>', ':', '"', '\\', '|', '?', '*', '\u202E']) < 0, path);
                Assert.True(part.Length <= 180, path);
            });
        });
    }

    private async Task<Guid> LatestAsync(string tenantId) => Guid.Parse((await factory.OwnerStringsAsync(
        $"SELECT id::text FROM hr.data_exports WHERE tenant_id = '{tenantId}' ORDER BY requested_at DESC LIMIT 1")).Single());

    private static bool Holds(string path, string marker)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(file, Encoding.ASCII);
            return reader.ReadToEnd().Contains(marker, StringComparison.Ordinal);
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
