using System.Diagnostics;
using CoreSuite.Modules.Hr.Features.DataExport;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What runs while a company leaves or is deleted: an export, the email sender (slice 60).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantDeletionRunningTests(ApiFactory factory) : DeletionRoundTest(factory)
{
    private readonly ApiFactory _factory = factory;

    [Fact]
    [Trait("AC", "AC-60.15")]
    public async Task An_export_that_runs_when_the_company_is_deleted_is_cut_off_and_writes_nothing()
    {
        var company = await _factory.NewFullCompanyAsync();
        var storage = new FaultyStorage();
        var app = _factory.ExportKestrel(storage, new ExportLimits { AccessCheckEvery = TimeSpan.FromSeconds(1) });
        storage.Inner = _factory.Services.GetRequiredService<CoreSuite.SharedKernel.IFileStorageService>();
        await _factory.RequestAsync(company.Id);
        var prepared = await _factory.PrepareOkAsync(company.Company);
        var sinceDeletion = new Stopwatch();
        storage.BeforeRead = async () =>
        {
            await _factory.RunRoundAsync();
            sinceDeletion.Start();
            // The watch ends the download meanwhile; the next file is never read.
            await Task.Delay(TimeSpan.FromSeconds(4));
        };
        using var browser = app.CreateClient();

        using var response = await browser.SendAsync(DataExportHosts.FileRequest(prepared), HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        await CutOff.AssertNotAZipAsync(await response.Content.ReadAsStreamAsync());

        Assert.True(sinceDeletion.IsRunning && sinceDeletion.Elapsed < TimeSpan.FromSeconds(30), $"{sinceDeletion.Elapsed}");
        // The end of the download is saved after the response.
        await Task.Delay(TimeSpan.FromSeconds(2));
        foreach (var table in (await _factory.TenantTablesAsync()).Where(table => table is not ("hr.deleted_files" or "identity.tenant_deletions")))
        {
            Assert.Equal((table, 0L), (table, await _factory.CountAsync(table, $"tenant_id = '{company.Id}'")));
        }
    }

    [Fact]
    [Trait("AC", "AC-60.5")]
    public async Task The_email_sender_sends_nothing_of_a_leaving_company()
    {
        var company = await _factory.NewExportCompanyAsync();
        var document = await CreateHsOkAsync(company.Client);
        using var working = TenantScopeKit.Working(company.TenantId);
        var employee = await _factory.NewLegacyEmployeeAsync(company.Client);
        await AssignHsOkAsync(company.Client, document.Id, employee.Id);
        await _factory.RequestAsync(company.TenantId, "now() - interval '1 day'");
        var queued = await _factory.OwnerStringsAsync($"SELECT status FROM hr.email_outbox WHERE tenant_id = '{company.TenantId}'");

        await _factory.Services.GetRequiredService<EmailOutboxTurns>().RunAsync(DateTimeOffset.UtcNow, CancellationToken.None);

        Assert.NotEmpty(queued);
        Assert.Equal(queued, await _factory.OwnerStringsAsync($"SELECT status FROM hr.email_outbox WHERE tenant_id = '{company.TenantId}'"));
        Assert.All(queued, status => Assert.Equal("Pending", status));
    }

    [Fact]
    [Trait("AC", "AC-60.5")]
    public async Task An_open_invitation_of_a_leaving_company_cannot_be_accepted()
    {
        var company = await _factory.NewExportCompanyAsync();
        var user = await _factory.CreateUserAsync();
        var invitation = await MembersKit.InviteOkAsync(company.Client, user.Email, await MembersKit.RoleIdAsync(company.Client, SystemRole.Member));
        const string token = "an-invitation-of-a-leaving-company";
        await _factory.OwnerExecuteAsync($"UPDATE identity.tenant_invitations SET token_hash = '{LinkToken.Hash(token)}' WHERE id = '{invitation.Id}'");
        await _factory.RequestAsync(company.TenantId, "now() - interval '1 day'");
        await using var scope = _factory.Services.CreateAsyncScope();
        var account = (await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>().FindByIdAsync(user.Id.ToString()))!;

        var result = await scope.ServiceProvider.GetRequiredService<InvitationAcceptance>().AcceptExistingAsync(token, account, default);

        Assert.NotEqual(AcceptOutcome.Joined, result.Outcome);
        Assert.Equal(0, await _factory.CountAsync("identity.tenant_members", $"user_id = '{user.Id}'"));
    }
}
