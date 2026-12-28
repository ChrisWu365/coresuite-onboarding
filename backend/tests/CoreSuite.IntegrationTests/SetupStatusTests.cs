using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.ContractTemplates;
using CoreSuite.Modules.Hr.Features.Dashboard;
using CoreSuite.Modules.Hr.Features.Dashboard.Setup;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.DashboardSeed;

namespace CoreSuite.IntegrationTests;

/// <summary>The set-up checklist's answer (slice 48): what counts as a done step and who may know which one.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class SetupStatusTests(ApiFactory factory)
{
    private const string Url = "/api/admin/dashboard/setup";

    // One instance for the class: every distinct interceptor makes EF build another service provider.
    private static readonly CommandSpy Spy = new();

    private static readonly HsQuiz Quiz = HsQuiz.Create(
        Enumerable.Range(1, 3).Select(number => new HsQuizQuestion($"Question {number}?", ["Yes", "No"], 0)).ToList()).Value;

    private static Task<SetupStatusResponse> ReadAsync(HrDbContext db, ICurrentMember? member = null) =>
        new SetupStatusHandler(db, member ?? FakeMember.All).HandleAsync(CancellationToken.None);

    private static async Task<ContractTemplate> AddTemplateAsync(HrDbContext db)
    {
        var file = Document.ForContractTemplate("t.docx", "application/octet-stream", 1, $"t-{Guid.NewGuid():N}");
        db.Documents.Add(file);
        await db.SaveChangesAsync();
        var (template, version) = ContractTemplate.Create($"T {Guid.NewGuid():N}", file.Id, "actor", DateTimeOffset.UtcNow);
        db.ContractTemplates.Add(template);
        db.ContractTemplateVersions.Add(version);
        await db.SaveChangesAsync();
        return template;
    }

    private static async Task<HsDocument> AddMandatoryAsync(HrDbContext db)
    {
        var file = Document.ForHsDocument("hs.pdf", "application/pdf", 1, $"hs-{Guid.NewGuid():N}");
        db.Documents.Add(file);
        await db.SaveChangesAsync();
        var (document, version) = HsDocument.Create(
            $"Hs {Guid.NewGuid():N}", null, true, file.Id, Quiz, HsSourceFormat.Pdf, DateTimeOffset.UtcNow);
        db.HsDocuments.Add(document);
        db.HsDocumentVersions.Add(version);
        await db.SaveChangesAsync();
        return document;
    }

    [Fact]
    [Trait("AC", "AC-48.1")]
    public async Task A_new_company_has_every_step_open_and_each_is_done_by_its_first_record()
    {
        var steps = await factory.InEmptyDatabaseAsync(async db =>
        {
            var results = new List<SetupStatusResponse> { await ReadAsync(db) };
            await AddTemplateAsync(db);
            results.Add(await ReadAsync(db));
            await AddMandatoryAsync(db);
            results.Add(await ReadAsync(db));
            AddSite(db, "Depot");
            await db.SaveChangesAsync();
            results.Add(await ReadAsync(db));
            AddCandidate(db, "First", CandidateStatus.Invited, DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
            results.Add(await ReadAsync(db));
            return results;
        });

        Assert.Equal(
            [
                new(false, false, false, false),
                new(true, false, false, false),
                new(true, true, false, false),
                new(true, true, true, false),
                new(true, true, true, true),
            ],
            steps);
    }

    [Fact]
    [Trait("AC", "AC-48.1")]
    [Trait("AC", "AC-48.4")]
    [Trait("AC", "AC-48.7")]
    public async Task Inactive_and_non_mandatory_records_leave_a_step_open_but_a_closed_candidate_completes_its_step()
    {
        var status = await factory.InEmptyDatabaseAsync(async db =>
        {
            (await AddTemplateAsync(db)).Deactivate();
            (await AddMandatoryAsync(db)).Deactivate();
            await AddHsDocumentAsync(db, "Optional");
            AddSite(db, "Closed depot", active: false);
            AddCandidate(db, "Gone", CandidateStatus.Closed, DateTimeOffset.UtcNow.AddDays(-1));
            await db.SaveChangesAsync();
            return await ReadAsync(db);
        });

        Assert.Equal(new SetupStatusResponse(false, false, false, true), status);
    }

    [Fact]
    [Trait("AC", "AC-48.1")]
    [Trait("AC", "AC-48.3")]
    [Trait("AC", "AC-48.6")]
    [Trait("AC", "AC-48.21")]
    public async Task A_member_learns_only_the_steps_of_their_areas_and_nothing_else_is_queried()
    {
        var runs = await factory.InEmptyDatabaseAsync(Spy, async db =>
        {
            async Task<(SetupStatusResponse, string)> RunAsync(params PermissionKey[] permissions)
            {
                Spy.Clear();
                var status = await ReadAsync(db, new FakeMember(permissions));
                return (status, string.Join('\n', Spy.Commands));
            }

            return new[]
            {
                await RunAsync(),
                await RunAsync(PermissionKey.CandidatesManage),
                await RunAsync(PermissionKey.ContractTemplatesManage),
                await RunAsync(PermissionKey.HsManage),
                await RunAsync(PermissionKey.SitesManage),
            };
        });

        Assert.Equal(new SetupStatusResponse(null, null, null, null), runs[0].Item1);
        Assert.Equal(string.Empty, runs[0].Item2);
        Assert.Equal(new SetupStatusResponse(false, false, null, false), runs[1].Item1);
        Assert.DoesNotContain("sites", runs[1].Item2, StringComparison.Ordinal);
        Assert.Equal(new SetupStatusResponse(false, null, null, null), runs[2].Item1);
        Assert.DoesNotContain("hs_documents", runs[2].Item2, StringComparison.Ordinal);
        Assert.Equal(new SetupStatusResponse(null, false, null, null), runs[3].Item1);
        Assert.DoesNotContain("contract_templates", runs[3].Item2, StringComparison.Ordinal);
        Assert.Equal(new SetupStatusResponse(null, null, false, null), runs[4].Item1);
        Assert.DoesNotContain("candidates", runs[4].Item2, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-48.4")]
    public async Task Deactivating_the_last_template_mandatory_document_or_site_opens_that_step_again()
    {
        var tenant = await factory.CreateTenantAsync($"Again {Guid.NewGuid():N}"[..20]);
        using var admin = await factory.SignInAsync(await factory.CreateAdminAsync(tenant), tenant);
        await ContractTemplateKit.EnsureActiveTemplateAsync(admin);
        var template = Assert.Single((await DashboardKit.GetOkAsync<List<ContractTemplateResponse>>(admin, ContractTemplateKit.Url)));
        var document = await HsDocumentKit.CreateHsOkAsync(admin);
        var site = await admin.NewSiteAsync();
        Task<SetupStatusResponse> SetupAsync() => DashboardKit.GetOkAsync<SetupStatusResponse>(admin, Url);
        Assert.Equal(new SetupStatusResponse(true, true, true, false), await SetupAsync());

        using var templateOff = await ContractTemplateKit.SetActiveAsync(admin, template.Id, false);
        Assert.Equal(HttpStatusCode.OK, templateOff.StatusCode);
        Assert.Equal(new SetupStatusResponse(false, true, true, false), await SetupAsync());

        using var documentOff = await HsDocumentKit.SetActiveAsync(admin, document.Id, false);
        Assert.Equal(HttpStatusCode.OK, documentOff.StatusCode);
        Assert.Equal(new SetupStatusResponse(false, false, true, false), await SetupAsync());

        using var siteOff = await EmployeeSiteKit.SetActiveAsync(admin, site.Id, false);
        Assert.Equal(HttpStatusCode.OK, siteOff.StatusCode);
        Assert.Equal(new SetupStatusResponse(false, false, false, false), await SetupAsync());
    }

    [Fact]
    [Trait("AC", "AC-48.21")]
    public async Task Without_a_session_it_is_401()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-48.1")]
    [Trait("AC", "AC-48.21")]
    public async Task Another_companys_records_never_complete_a_step_and_a_member_role_is_told_nothing()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        await ContractTemplateKit.EnsureActiveTemplateAsync(admin);
        await HsDocumentKit.CreateHsOkAsync(admin);
        await admin.NewSiteAsync();
        await CandidatesApiTests.CreateAsync(admin);
        var tenantB = await factory.CreateTenantAsync($"Setup {Guid.NewGuid():N}"[..20]);
        using var other = await factory.SignInAsync(await factory.CreateAdminAsync(tenantB), tenantB);
        using var member = await factory.SignInAsync(await factory.CreateMemberAsync(tenantB, SystemRole.Member), tenantB);

        Assert.Equal(new SetupStatusResponse(true, true, true, true), await DashboardKit.GetOkAsync<SetupStatusResponse>(admin, Url));
        Assert.Equal(new SetupStatusResponse(false, false, false, false), await DashboardKit.GetOkAsync<SetupStatusResponse>(other, Url));
        Assert.Equal(new SetupStatusResponse(null, null, null, null), await DashboardKit.GetOkAsync<SetupStatusResponse>(member, Url));
    }
}
