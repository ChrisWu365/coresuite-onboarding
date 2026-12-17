using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.HsPortalKit;
using static CoreSuite.IntegrationTests.InductionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.SigningKit;
using static CoreSuite.IntegrationTests.TenantMigrationKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Links issued before the migration of slice 39 work after it, to the end of the journey (AC-29.22).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantLinkMigrationTests(ApiFactory factory)
{
    private static readonly TimeSpan SameInstant = TimeSpan.FromMilliseconds(1);

    private string ApiConnection => factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default")!;

    [Fact]
    [Trait("AC", "AC-29.22")]
    public async Task A_candidate_link_and_an_hs_link_from_before_the_migration_work_at_the_same_address_with_the_same_expiry_to_the_end()
    {
        // Real data of the first tenant, made by the application's own flows: its links are the ones that existed before.
        var (a, _) = await factory.TwoTenantsAsync();
        var invited = await CreateAsync(a.Admin);
        var candidateToken = TokenOf(invited);
        var candidateExpiry = (await factory.CandidateAsync(invited.Candidate.Id)).TokenExpiresAt;
        var employee = await factory.NewEmployeeAsync(a.Admin);
        var document = await HsDocumentKit.CreateHsOkAsync(a.Admin);
        await HsDocumentKit.AssignHsOkAsync(a.Admin, document.Id, employee.Id);
        var hsToken = await LinkTokenAsync(a.Admin, employee.Id);
        var hsExpiry = (await factory.HsLinkOfAsync(employee.Id))!.ExpiresAt;

        // The same rows in a database at the last migration before this slice.
        await using var scratch = await ScratchDatabase.CreateAsync(ApiConnection);
        await using var db = scratch.NewContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("Slice27AssignmentDates");
        await using var connection = await scratch.OpenAsync();
        await CopyRowsWithoutTenantAsync(ApiConnection, a.TenantId, connection);
        Assert.Equal(0L, await ScalarAsync(connection, "SELECT count(*) FROM information_schema.columns WHERE table_schema = 'hr' AND column_name = 'tenant_id'"));

        // The application starts on it: its start-up runs the migrations.
        await using var migrated = factory.WithWebHostBuilder(builder => builder.UseSetting("ConnectionStrings:Default", scratch.ConnectionString));
        using var client = migrated.CreateClient();
        Assert.Equal(1L, await ScalarAsync(connection, "SELECT count(*) FROM hr.\"__EFMigrationsHistory\" WHERE \"MigrationId\" LIKE '%Slice39TenantData'"));

        await WalkHsLinkAsync(client, hsToken, hsExpiry);
        await WalkCandidateLinkAsync(client, candidateToken, candidateExpiry);

        // Both journeys ran on the migrated copy: its rows moved on, and they belong to the first tenant. The originals did not.
        Assert.Equal("ReadyForActivation", await ScalarTextAsync(connection, $"SELECT status FROM hr.candidates WHERE id = '{invited.Candidate.Id}' AND tenant_id = '{a.TenantId}'"));
        Assert.Equal(0L, await ScalarAsync(connection, $"SELECT count(*) FROM hr.hs_acknowledgements WHERE employee_id = '{employee.Id}' AND tenant_id = '{a.TenantId}' AND status <> 'Acknowledged'"));
        Assert.Equal(CandidateStatus.Invited, (await factory.CandidateAsync(invited.Candidate.Id)).Status);
    }

    private static async Task WalkHsLinkAsync(HttpClient client, string token, DateTimeOffset expectedExpiry)
    {
        var portal = await GetPortalOkAsync(client, token);
        Assert.Equal(expectedExpiry, portal.ExpiresAt, SameInstant);
        Assert.NotEmpty(portal.Items);
        foreach (var item in portal.Items)
        {
            using var content = await client.GetAsync($"{ItemUrl(token, item.Id)}/content");
            Assert.Equal(HttpStatusCode.OK, content.StatusCode);
            using var acknowledged = await client.PostAsync(ItemUrl(token, item.Id), null);
            Assert.Equal(HttpStatusCode.OK, acknowledged.StatusCode);
        }

        Assert.All((await GetPortalOkAsync(client, token)).Items, item => Assert.Equal(HsAcknowledgementStatus.Acknowledged, item.Status));
    }

    private async Task WalkCandidateLinkAsync(HttpClient client, string token, DateTimeOffset expectedExpiry)
    {
        var form = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalTestKit.PortalUrl}/{token}"))!;
        Assert.Equal(expectedExpiry, form.TokenExpiresAt, SameInstant);

        await CompleteWizardAsync(client, token);
        using var submitted = await PostSubmitAsync(client, token);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        using var agreement = await client.GetAsync($"{PortalTestKit.PortalUrl}/{token}/agreement/pdf");
        Assert.Equal(HttpStatusCode.OK, agreement.StatusCode);
        // The name the wizard saved: first, middle and last legal names (PortalTestKit.ValidIdentity).
        const string LegalName = "Jane Quinn Doe";
        using var signed = await client.PostSignAsync(token, Typed(LegalName));
        Assert.Equal(HttpStatusCode.OK, signed.StatusCode);
        await factory.CompleteAllAsync(client, token);
        using var inducted = await client.PostSignInductionAsync(token, TypedDeclaration(LegalName));
        Assert.Equal(HttpStatusCode.OK, inducted.StatusCode);
        using var sealedAgreement = await client.GetAsync(SignedUrl(token));
        Assert.Equal(HttpStatusCode.OK, sealedAgreement.StatusCode);
    }
}
