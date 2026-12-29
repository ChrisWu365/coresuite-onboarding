using System.Net;
using CoreSuite.Modules.Hr.Features.DataExport;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static CoreSuite.IntegrationTests.DataExportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What happens between the start step and the first byte, held open by a lock on one person.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DataExportStartEndTests(ApiFactory factory)
{
    [Theory]
    [Trait("AC", "AC-51.4")]
    [InlineData("removed")]
    [InlineData("suspended")]
    [InlineData("stamp")]
    [InlineData("error")]
    public async Task Access_that_ends_while_the_export_starts_sends_nothing(string change)
    {
        var app = factory.ExportKestrel(new FaultyStorage(), new ExportLimits());
        var (company, employee) = await CompanyWithEmployeeAsync();
        var prepared = await factory.PrepareOkAsync(company);
        await using var holder = await factory.OpenOwnerAsync();
        await using var holding = await holder.BeginTransactionAsync();
        await LockAsync(holder, employee);
        using var browser = app.CreateClient();
        var download = browser.SendAsync(DataExportHosts.FileRequest(prepared));
        await factory.WaitForLockWaitAsync("INSERT INTO hr.sensitive_views");

        switch (change)
        {
            case "removed":
                await factory.OwnerExecuteAsync($"DELETE FROM identity.tenant_members WHERE tenant_id = '{company.TenantId}'");
                break;
            case "suspended":
                await factory.OwnerExecuteAsync($"UPDATE identity.tenants SET status = 'Suspended' WHERE id = '{company.TenantId}'");
                break;
            case "stamp":
                await factory.OwnerExecuteAsync($"UPDATE identity.\"AspNetUsers\" SET \"SecurityStamp\" = 'other' WHERE \"Id\" = '{company.Owner.Id}'");
                break;
            default:
                app.Services.GetRequiredService<StartHook>().BeforeMayExport = () => throw new InvalidOperationException("No answer.");
                break;
        }

        await holding.RollbackAsync();
        using var response = await download;

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.NotEqual("application/zip", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Stopped", await factory.ExportStatusAsync(prepared.Id));
        await DataExportStreamEndTests.AssertFreePlaceAsync(app.Services, company.TenantId);
    }

    [Fact]
    [Trait("AC", "AC-51.16")]
    public async Task A_download_cancelled_before_the_first_byte_reads_stopped()
    {
        var (company, employee) = await CompanyWithEmployeeAsync();
        var prepared = await factory.PrepareOkAsync(company);
        await using var holder = await factory.OpenOwnerAsync();
        await using var holding = await holder.BeginTransactionAsync();
        await LockAsync(holder, employee);
        using var leave = new CancellationTokenSource();
        var download = DownloadAsync(factory, prepared.Id, prepared.Cookie, leave.Token);
        await factory.WaitForLockWaitAsync("INSERT INTO hr.sensitive_views");

        await leave.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => download);
        await factory.WaitForExportAsync(prepared.Id, "Stopped");
        await DataExportStreamEndTests.AssertFreePlaceAsync(factory.Services, company.TenantId);
    }

    private static Task<int> LockAsync(NpgsqlConnection connection, Guid employee) =>
        RowSecurityKit.ExecuteAsync(connection, "SELECT 1 FROM hr.employees WHERE id = @id FOR UPDATE", ("id", employee));

    private async Task<(ExportCompany Company, Guid Employee)> CompanyWithEmployeeAsync()
    {
        var company = await factory.NewExportCompanyAsync();
        using var working = TenantScopeKit.Working(company.TenantId);
        return (company, (await factory.NewActiveEmployeeAsync(company.Client)).Id);
    }
}
