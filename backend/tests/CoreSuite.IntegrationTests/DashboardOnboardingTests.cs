using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Features.Dashboard.Onboarding;
using CoreSuite.Modules.Hr.Features.HsDocuments;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.DashboardKit;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

[Collection(SharedApiDefinition.Name)]
public class DashboardOnboardingTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static OnboardingItem Row(List<OnboardingItem> rows, Guid id) => rows.Single(row => row.Id == id);

    [Fact]
    [Trait("AC", "AC-06.14")]
    public async Task Several_employees_show_their_own_progress_and_only_onboarding_employees_are_listed()
    {
        using var admin = await AdminAsync();
        var bare = await factory.NewEmployeeAsync(admin);
        var signed = await factory.NewSignedEmployeeAsync(admin);
        var withSite = await factory.NewSignedEmployeeAsync(admin);
        var site = await admin.NewSiteAsync();
        await AssignOkAsync(admin, withSite.Id, site.Id);
        var active = await factory.NewActiveEmployeeAsync(admin);

        var rows = await OnboardingAsync(admin);

        Assert.Equal(new OnboardingItem(bare.Id, bare.FullName, null, 0, 0, false), Row(rows, bare.Id));
        Assert.Equal(new OnboardingItem(signed.Id, signed.FullName, ContractStatus.Signed, 0, 0, true), Row(rows, signed.Id));
        Assert.Equal(new OnboardingItem(withSite.Id, withSite.FullName, ContractStatus.Signed, 0, 1, true), Row(rows, withSite.Id));
        Assert.DoesNotContain(rows, row => row.Id == active.Id);
    }

    [Fact]
    [Trait("AC", "AC-06.14")]
    public async Task A_pending_mandatory_acknowledgement_blocks_readiness_until_it_is_acknowledged()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewSignedEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);

        var pending = Row(await OnboardingAsync(admin), employee.Id);
        await factory.AcknowledgeAsync((await factory.AcksOfAsync(document.Id, employee.Id)).Single().Id);
        var done = Row(await OnboardingAsync(admin), employee.Id);

        Assert.Equal((1, false), (pending.HsPendingCount, pending.ReadyToActivate));
        Assert.Equal((0, true), (done.HsPendingCount, done.ReadyToActivate));
        await factory.DrainOutboxAsync();
    }

    [Fact]
    [Trait("AC", "AC-06.14")]
    public async Task Only_the_current_version_of_an_active_mandatory_document_counts()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewSignedEmployeeAsync(admin);
        var superseded = await CreateHsOkAsync(admin, "Superseded");
        var deactivated = await CreateHsOkAsync(admin, "Deactivated");
        using var optionalResponse = await PostHsAsync(admin, Pdf(), "Optional", isMandatory: false);
        var optional = (await optionalResponse.Content.ReadFromJsonAsync<HsDocumentResponse>())!;
        await AssignHsOkAsync(admin, superseded.Id, employee.Id);
        await AssignHsOkAsync(admin, deactivated.Id, employee.Id);
        await AssignHsOkAsync(admin, optional.Id, employee.Id);
        await PublishOkAsync(admin, superseded.Id);
        using (await HsDocumentKit.SetActiveAsync(admin, deactivated.Id, false))
        {
        }

        // Only the version 2 row of the superseded document is left to count.
        var rows = await OnboardingAsync(admin);
        Assert.Equal((1, false), (Row(rows, employee.Id).HsPendingCount, Row(rows, employee.Id).ReadyToActivate));

        var v2 = (await factory.AcksOfAsync(superseded.Id, employee.Id)).Single(ack => ack.DocumentVersion == 2);
        await factory.AcknowledgeAsync(v2.Id);

        var after = Row(await OnboardingAsync(admin), employee.Id);
        Assert.Equal((0, true), (after.HsPendingCount, after.ReadyToActivate));
        await factory.DrainOutboxAsync();
    }

    [Fact]
    [Trait("AC", "AC-06.14")]
    public async Task The_latest_created_contract_gives_the_contract_status()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewSignedEmployeeAsync(admin);
        await CreateContractOkAsync(admin, employee.Id, "Variation");

        var row = Row(await OnboardingAsync(admin), employee.Id);

        // The newer contract is only ready to send, yet the earlier signed one still makes the employee ready.
        Assert.Equal(ContractStatus.ReadyToSend, row.LatestContractStatus);
        Assert.True(row.ReadyToActivate);
    }

    [Fact]
    [Trait("AC", "AC-06.14")]
    public async Task An_ended_assignment_is_not_counted()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var first = await admin.NewSiteAsync();
        var second = await admin.NewSiteAsync();
        var ended = await AssignOkAsync(admin, employee.Id, first.Id);
        await AssignOkAsync(admin, employee.Id, second.Id);
        using (await EndAsync(admin, employee.Id, ended.Id))
        {
        }

        Assert.Equal(1, Row(await OnboardingAsync(admin), employee.Id).ActiveSiteCount);
    }

    [Fact]
    [Trait("AC", "AC-06.14")]
    public async Task With_nobody_onboarding_the_list_is_empty()
    {
        var rows = await factory.InEmptyDatabaseAsync(db => new OnboardingHandler(db).HandleAsync(CancellationToken.None));

        Assert.Empty(rows);
    }
}
