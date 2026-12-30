using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Features.DataExport;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CutOff;
using static CoreSuite.IntegrationTests.DataExportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A download that goes wrong, over real Kestrel: the reader, the access, the files and the server.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DataExportTransferTests(ApiFactory factory)
{
    // Far more than the socket buffers of both sides hold, so the server really waits for the reader.
    private const int Files = 6;
    private const int FileBytes = 8 * 1024 * 1024;

    [Theory]
    [Trait("AC", "AC-51.16")]
    [Trait("AC", "AC-51.20")]
    [InlineData("cancelled")]
    [InlineData("paused")]
    [InlineData("trickling")]
    public async Task A_reader_that_leaves_pauses_or_trickles_stops_the_export_and_frees_the_place(string reader)
    {
        var app = Kestrel(new FaultyStorage(), new ExportLimits { SlowWindow = TimeSpan.FromSeconds(3), MinimumBytes = 1024 * 1024 });
        var (company, prepared) = await LargeExportAsync(app);
        using var browser = app.SlowReader();
        using var request = Request(prepared);
        using var response = await browser.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStreamAsync();
        await body.ReadExactlyAsync(new byte[1024]);

        if (reader == "cancelled")
        {
            response.Dispose();
        }
        else if (reader == "trickling")
        {
            var piece = new byte[1024];
            var until = DateTime.UtcNow.AddSeconds(20);
            while (DateTime.UtcNow < until && await StatusAsync(prepared.Id) == "Running")
            {
                _ = await body.ReadAsync(piece);
                await Task.Delay(100);
            }
        }

        await WaitForStatusAsync(prepared.Id, "Stopped");
        Assert.Equal(SlotOutcome.Taken, await PlaceAsync(app, company.TenantId));
        if (reader != "cancelled")
        {
            await AssertNotAZipAsync(body);
        }
    }

    [Theory]
    [Trait("AC", "AC-51.4")]
    [InlineData("UPDATE identity.tenants SET status = 'Suspended' WHERE id = '{0}'")]
    [InlineData("DELETE FROM identity.tenant_members WHERE tenant_id = '{0}'")]
    [InlineData("UPDATE identity.tenant_members SET site_limited = true WHERE tenant_id = '{0}'")]
    [InlineData("UPDATE identity.\"AspNetUsers\" SET \"SecurityStamp\" = 'other' WHERE \"Id\" IN (SELECT user_id FROM identity.tenant_members WHERE tenant_id = '{0}')")]
    public async Task Access_that_ends_during_the_download_stops_it(string end)
    {
        var storage = new FaultyStorage();
        var app = Kestrel(storage, new ExportLimits { AccessCheckEvery = TimeSpan.FromMilliseconds(200) });
        var (company, prepared) = await LargeExportAsync(app);
        storage.BeforeRead = async () =>
        {
            await factory.OwnerExecuteAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, end, company.TenantId));
            await Task.Delay(TimeSpan.FromSeconds(10));
        };

        await AssertCutOffAsync(app, prepared);

        await WaitForStatusAsync(prepared.Id, "Stopped");
        Assert.Equal(SlotOutcome.Taken, await PlaceAsync(app, company.TenantId));
    }

    [Fact]
    [Trait("AC", "AC-51.17")]
    public async Task A_failure_in_the_middle_cuts_the_connection_and_records_failed()
    {
        var storage = new FaultyStorage { BeforeRead = () => throw new InvalidOperationException("The disk broke.") };
        var app = Kestrel(storage, new ExportLimits());
        var (company, prepared) = await LargeExportAsync(app);

        await AssertCutOffAsync(app, prepared);

        await WaitForStatusAsync(prepared.Id, "Failed");
        Assert.Equal(SlotOutcome.Taken, await PlaceAsync(app, company.TenantId));
    }

    [Fact]
    [Trait("AC", "AC-51.12")]
    public async Task A_missing_and_a_replaced_file_are_named_and_the_export_goes_on()
    {
        var storage = new FaultyStorage();
        var app = Kestrel(storage, new ExportLimits());
        var (company, prepared) = await LargeExportAsync(app);
        var ids = await factory.OwnerStringsAsync($"SELECT id::text FROM hr.documents WHERE tenant_id = '{company.TenantId}' ORDER BY id");
        var keys = await factory.OwnerStringsAsync($"SELECT storage_key FROM hr.documents WHERE tenant_id = '{company.TenantId}' ORDER BY id");
        storage.Missing.Add(keys[0]);
        storage.Missing.Add(keys[1]);
        storage.BeforeRead = () => factory.OwnerExecuteAsync($"UPDATE hr.documents SET storage_key = 'new/{ids[1]}' WHERE id = '{ids[1]}'");

        using var browser = app.CreateClient();
        using var response = await browser.SendAsync(Request(prepared));
        var export = Unzip(await response.Content.ReadAsByteArrayAsync());

        using var manifest = JsonDocument.Parse(export["manifest.json"]);
        var missing = manifest.RootElement.GetProperty("missing").EnumerateArray()
            .ToDictionary(entry => entry.GetProperty("documentId").GetString()!, entry => entry.GetProperty("reason").GetString()!);
        Assert.Equal("The file could not be read.", missing[ids[0]]);
        Assert.Equal("The file was replaced while the export ran.", missing[ids[1]]);
        Assert.Equal(Files - 2, manifest.RootElement.GetProperty("files").GetArrayLength());
        await WaitForStatusAsync(prepared.Id, "Completed");
        Assert.Equal(["2 4"], await factory.OwnerStringsAsync(
            $"SELECT missing_file_count || ' ' || file_count FROM hr.data_exports WHERE id = '{prepared.Id}'"));
    }

    [Fact]
    [Trait("AC", "AC-51.11")]
    public async Task A_change_committed_during_the_export_is_in_no_table()
    {
        var storage = new FaultyStorage();
        var app = Kestrel(storage, new ExportLimits());
        var (company, prepared) = await LargeExportAsync(app);
        // Committed while the tables are read: after the snapshot, before the tables go out.
        app.Services.GetRequiredService<StartHook>().AfterStart = () => factory.OwnerExecuteAsync(
            "INSERT INTO hr.sites (id, name, address, is_active, created_at, updated_at, tenant_id) "
            + $"VALUES (gen_random_uuid(), 'Too late', '', true, now(), now(), '{company.TenantId}')");

        using var browser = app.CreateClient();
        using var response = await browser.SendAsync(Request(prepared));
        var export = Unzip(await response.Content.ReadAsByteArrayAsync());

        Assert.Empty(export.Rows("sites"));
        Assert.Single(export.Csv("sites"));
    }

    [Fact]
    [Trait("AC", "AC-51.17")]
    public async Task A_running_export_reads_failed_after_the_next_start()
    {
        var company = await factory.NewExportCompanyAsync();
        var prepared = await factory.PrepareOkAsync(company);
        await factory.OwnerExecuteAsync($"UPDATE hr.data_exports SET status = 'Running', started_at = now() WHERE id = '{prepared.Id}'");

        await factory.Services.InitializeHrModuleAsync();

        Assert.Equal("Failed", await StatusAsync(prepared.Id));
    }

    private static HttpRequestMessage Request(PreparedExport prepared)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, FileUrl(prepared.Id));
        request.Headers.Add("Cookie", prepared.Cookie);
        return request;
    }

    private static async Task AssertCutOffAsync(WebApplicationFactory<Program> app, PreparedExport prepared)
    {
        using var browser = app.CreateClient();
        using var response = await browser.SendAsync(Request(prepared), HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertNotAZipAsync(await response.Content.ReadAsStreamAsync());
    }

    private async Task<string> StatusAsync(Guid id) =>
        (await factory.OwnerStringsAsync($"SELECT status FROM hr.data_exports WHERE id = '{id}'")).Single();

    private async Task WaitForStatusAsync(Guid id, string status)
    {
        for (var i = 0; i < 300 && await StatusAsync(id) != status; i++)
        {
            await Task.Delay(100);
        }

        Assert.Equal(status, await StatusAsync(id));
    }

    // The place is given back after the status is saved, so wait a moment for it.
    private static async Task<SlotOutcome> PlaceAsync(WebApplicationFactory<Program> app, string tenantId)
    {
        var (slots, id) = (app.Services.GetRequiredService<ExportSlots>(), Guid.NewGuid());
        var outcome = slots.Reserve(tenantId, id).Outcome;
        for (var i = 0; i < 100 && outcome != SlotOutcome.Taken; i++)
        {
            await Task.Delay(100);
            outcome = slots.Reserve(tenantId, id).Outcome;
        }

        slots.Release(tenantId, id);
        return outcome;
    }

    private WebApplicationFactory<Program> Kestrel(FaultyStorage storage, ExportLimits limits) => factory.ExportKestrel(storage, limits);

    // A company with more file bytes than the buffers hold; its files are written through the storage of the given host.
    private async Task<(ExportCompany, PreparedExport)> LargeExportAsync(WebApplicationFactory<Program> app)
    {
        var company = await factory.NewExportCompanyAsync();
        var storage = app.Services.GetRequiredService<IFileStorageService>();
        for (var i = 0; i < Files; i++)
        {
            var key = await storage.UploadAsync(new MemoryStream(RandomNumberGenerator.GetBytes(FileBytes)), "x.pdf", "application/pdf", default);
            await factory.OwnerExecuteAsync(
                "INSERT INTO hr.documents (id, document_type_id, original_file_name, content_type, size_bytes, storage_key, created_at, "
                + $"created_by, updated_at, updated_by, tenant_id) VALUES (gen_random_uuid(), 7, 'large.pdf', 'application/pdf', {FileBytes}, "
                + $"'{key}', now(), 'test', now(), 'test', '{company.TenantId}')");
        }

        // Confirmed on the other host: this one has no reservation, and a free place is as good (the case after a restart).
        return (company, await factory.PrepareOkAsync(company));
    }
}
