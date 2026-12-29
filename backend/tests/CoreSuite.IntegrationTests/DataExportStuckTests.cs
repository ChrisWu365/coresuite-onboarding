using System.Net;
using static CoreSuite.IntegrationTests.DataExportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A row that says Running while the server holds no place for it is dead; one that holds a place is not.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
[Trait("AC", "AC-51.17")]
public class DataExportStuckTests(ApiFactory factory)
{
    [Fact]
    public async Task A_row_left_running_reads_failed_and_a_new_export_ends_it()
    {
        var company = await factory.NewExportCompanyAsync();
        var stuck = await factory.PrepareOkAsync(company);
        factory.FreeExportPlaces();
        await factory.OwnerExecuteAsync($"UPDATE hr.data_exports SET status = 'Running', started_at = now() WHERE id = '{stuck.Id}'");

        var list = await company.Client.GetStringAsync(Url);

        Assert.Contains("\"status\":\"Failed\"", list, StringComparison.Ordinal);
        await factory.PrepareOkAsync(company);
        Assert.Equal("Failed", await factory.ExportStatusAsync(stuck.Id));
    }

    [Fact]
    public async Task A_really_running_export_reads_running_and_a_new_one_is_refused()
    {
        var company = await factory.NewExportCompanyAsync();
        // Far more than the response buffer holds: the server waits for the reader, so the export really runs.
        await factory.OwnerExecuteAsync(
            "INSERT INTO hr.sites (id, name, address, is_active, created_at, updated_at, tenant_id) "
            + "SELECT gen_random_uuid(), md5(random()::text), md5(random()::text), true, now(), now(), "
            + $"'{company.TenantId}' FROM generate_series(1, 5000)");
        var prepared = await factory.PrepareOkAsync(company);
        using var browser = factory.CreateDefaultClient();
        using var response = await browser.SendAsync(DataExportHosts.FileRequest(prepared), HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await factory.WaitForExportAsync(prepared.Id, "Running");

        var list = await company.Client.GetStringAsync(Url);
        using var second = await factory.PrepareAsync(company);

        Assert.Contains("\"status\":\"Running\"", list, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("Running", await factory.ExportStatusAsync(prepared.Id));
        await response.Content.CopyToAsync(Stream.Null);
        await factory.WaitForExportAsync(prepared.Id, "Completed");
    }
}
