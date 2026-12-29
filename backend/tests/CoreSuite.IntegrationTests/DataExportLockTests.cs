using System.Net;
using System.Text.Json;
using CoreSuite.Modules.Hr.Features.DataExport;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static CoreSuite.IntegrationTests.DataExportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The row locks on an export: each held from a second connection, so the request has to wait.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DataExportLockTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-51.18")]
    public async Task A_new_request_waits_for_the_earlier_export_before_it_ends_it()
    {
        var company = await factory.NewExportCompanyAsync();
        var earlier = await factory.PrepareOkAsync(company);
        await using var holder = await factory.OpenOwnerAsync();
        await using var holding = await holder.BeginTransactionAsync();
        await HoldAsync(holder, earlier.Id);

        var request = factory.PrepareAsync(company);
        await factory.WaitForLockWaitAsync("hr.data_exports%FOR UPDATE");
        await holding.RollbackAsync();
        using var response = await request;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("NotStarted", await factory.ExportStatusAsync(earlier.Id));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        factory.Services.GetRequiredService<ExportSlots>().Release(company.TenantId, body.RootElement.GetProperty("id").GetGuid());
    }

    [Fact]
    [Trait("AC", "AC-51.18")]
    public async Task A_download_waits_for_its_export_before_it_starts()
    {
        var company = await factory.NewExportCompanyAsync();
        var prepared = await factory.PrepareOkAsync(company);
        await using var holder = await factory.OpenOwnerAsync();
        await using var holding = await holder.BeginTransactionAsync();
        await HoldAsync(holder, prepared.Id);

        var download = DownloadAsync(factory, prepared.Id, prepared.Cookie);
        await factory.WaitForLockWaitAsync("hr.data_exports%FOR UPDATE");
        // Still before the start: the save of the end takes the same lock and would be a wait of its own.
        Assert.Equal("Prepared", await factory.ExportStatusAsync(prepared.Id));
        await holding.RollbackAsync();
        using var response = await download;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Completed", await factory.ExportStatusAsync(prepared.Id));
    }

    // Key share: it blocks FOR UPDATE, and not the request's own change of the status.
    private static Task<int> HoldAsync(NpgsqlConnection connection, Guid export) =>
        RowSecurityKit.ExecuteAsync(connection, "SELECT 1 FROM hr.data_exports WHERE id = @id FOR KEY SHARE", ("id", export));
}
