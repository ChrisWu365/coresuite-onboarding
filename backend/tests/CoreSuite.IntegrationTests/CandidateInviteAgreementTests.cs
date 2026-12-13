using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.ContractTemplateKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The invite fixes the agreement terms: template version, H&amp;S set, start date, review setting (AC-13.1 to AC-13.4).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateInviteAgreementTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static object Body(string email, object? startDate = null, Guid? contractTemplateId = null, bool review = false) => new
    {
        fullName = "Jane Doe",
        email,
        positionTitle = "Site Manager",
        payRate = 25.5m,
        startDate = startDate ?? FutureStartDate,
        requireReviewBeforeContract = review,
        contractTemplateId,
    };

    private Task<List<LockedHsRow>> LockedHsAsync(Guid candidateId) => factory.QueryAsync(db => db.CandidateHsVersions.AsNoTracking()
        .Where(row => row.CandidateId == candidateId).Select(row => new LockedHsRow(row.HsDocumentVersionId)).ToListAsync());

    private sealed record LockedHsRow(Guid HsDocumentVersionId);

    [Fact]
    [Trait("AC", "AC-13.1")]
    public async Task An_invite_locks_the_default_template_version_and_the_mandatory_hs_set_and_is_audited()
    {
        using var admin = await AdminAsync();
        await CreateOkAsync(admin, $"Older {Guid.NewGuid():N}");
        var newest = await CreateOkAsync(admin, $"Newest {Guid.NewGuid():N}");
        var hs = await CreateHsOkAsync(admin, $"Fire {Guid.NewGuid():N}");
        var optional = await PostHsAsync(admin, Pdf(), $"Optional {Guid.NewGuid():N}", isMandatory: false);
        var optionalId = (await optional.Content.ReadFromJsonAsync<CoreSuite.Modules.Hr.Features.HsDocuments.HsDocumentResponse>())!.Id;
        var email = UniqueEmail();

        using var response = await admin.PostAsJsonAsync(CandidatesUrl, Body(email, review: true));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var link = (await response.Content.ReadFromJsonAsync<CandidateLinkResponse>())!;
        Assert.Equal(CandidateStatus.Invited, link.Candidate.Status);
        Assert.Equal(new LockedTemplate(newest.Id, newest.Title, 1), link.ContractTemplate);
        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{link.Candidate.Id}"))!;
        Assert.Equal(FutureStartDate, detail.StartDate);
        Assert.True(detail.RequireReviewBeforeContract);
        Assert.Equal(link.ContractTemplate, detail.ContractTemplate);
        Assert.Contains(detail.HsDocuments, locked => locked.HsDocumentId == hs.Id && locked.Version == 1);
        Assert.DoesNotContain(detail.HsDocuments, locked => locked.HsDocumentId == optionalId);
        var row = await factory.CandidateAsync(link.Candidate.Id);
        Assert.NotNull(row.ContractTemplateVersionId);
        Assert.Equal(detail.HsDocuments.Count, (await LockedHsAsync(link.Candidate.Id)).Count);
        var log = Assert.Single(await factory.AuditLogsAsync(link.Candidate.Id));
        Assert.Equal((CandidateAuditActions.Created, null, "Invited"), (log.Action, log.FromStatus, log.ToStatus));
    }

    [Fact]
    [Trait("AC", "AC-13.1")]
    public async Task A_chosen_template_is_locked_and_review_defaults_to_off()
    {
        using var admin = await AdminAsync();
        var chosen = await CreateOkAsync(admin, $"Chosen {Guid.NewGuid():N}");
        await CreateOkAsync(admin, $"Newer {Guid.NewGuid():N}");

        var link = (await (await admin.PostAsJsonAsync(CandidatesUrl, new
        {
            fullName = "Jane Doe",
            email = UniqueEmail(),
            positionTitle = "Cook",
            payRate = 25m,
            startDate = FutureStartDate,
            contractTemplateId = chosen.Id,
        })).Content.ReadFromJsonAsync<CandidateLinkResponse>())!;

        Assert.Equal(chosen.Id, link.ContractTemplate!.ContractTemplateId);
        Assert.False((await factory.CandidateAsync(link.Candidate.Id)).RequireReviewBeforeContract);
    }

    [Fact]
    [Trait("AC", "AC-13.2")]
    public async Task Later_versions_and_deactivation_do_not_change_what_a_candidate_is_locked_to()
    {
        using var admin = await AdminAsync();
        var template = await CreateOkAsync(admin, $"Locked {Guid.NewGuid():N}");
        var hs = await CreateHsOkAsync(admin, $"Locked fire {Guid.NewGuid():N}");
        var link = (await (await admin.PostAsJsonAsync(CandidatesUrl, Body(UniqueEmail(), contractTemplateId: template.Id))).Content
            .ReadFromJsonAsync<CandidateLinkResponse>())!;
        var versionBefore = (await factory.CandidateAsync(link.Candidate.Id)).ContractTemplateVersionId;
        var hsBefore = (await LockedHsAsync(link.Candidate.Id)).Select(row => row.HsDocumentVersionId).Order().ToList();

        await ContractTemplateKit.PublishOkAsync(admin, template.Id);
        await PublishHsAsync(admin, hs.Id);
        (await ContractTemplateKit.SetActiveAsync(admin, template.Id, false)).Dispose();
        (await HsDocumentKit.SetActiveAsync(admin, hs.Id, false)).Dispose();

        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{link.Candidate.Id}"))!;
        Assert.Equal(versionBefore, (await factory.CandidateAsync(link.Candidate.Id)).ContractTemplateVersionId);
        Assert.Equal(1, detail.ContractTemplate!.Version);
        Assert.Equal(1, detail.HsDocuments.Single(locked => locked.HsDocumentId == hs.Id).Version);
        Assert.Equal(hsBefore, (await LockedHsAsync(link.Candidate.Id)).Select(row => row.HsDocumentVersionId).Order().ToList());
    }

    private static async Task PublishHsAsync(HttpClient admin, Guid id) => await HsDocumentKit.PublishOkAsync(admin, id);

    [Fact]
    [Trait("AC", "AC-13.3")]
    public async Task An_unknown_template_is_a_400_and_an_inactive_one_a_409_and_nothing_is_created()
    {
        using var admin = await AdminAsync();
        var inactive = await CreateOkAsync(admin, $"Off {Guid.NewGuid():N}");
        (await ContractTemplateKit.SetActiveAsync(admin, inactive.Id, false)).Dispose();
        var unknownEmail = UniqueEmail();
        var inactiveEmail = UniqueEmail();

        using var unknown = await admin.PostAsJsonAsync(CandidatesUrl, Body(unknownEmail, contractTemplateId: Guid.NewGuid()));
        using var off = await admin.PostAsJsonAsync(CandidatesUrl, Body(inactiveEmail, contractTemplateId: inactive.Id));

        await AssertFieldErrorAsync(unknown, HttpStatusCode.BadRequest, "contractTemplateId", "The contract template does not exist.");
        await AssertFieldErrorAsync(off, HttpStatusCode.Conflict, "contractTemplateId", "The contract template is inactive.");
        var list = (await admin.GetFromJsonAsync<List<CandidateSummary>>(CandidatesUrl))!;
        Assert.DoesNotContain(list, candidate => candidate.Email == unknownEmail || candidate.Email == inactiveEmail);
    }

    [Fact]
    [Trait("AC", "AC-13.3")]
    public async Task Without_an_active_template_the_invite_is_a_409_and_nothing_is_created()
    {
        using var admin = await AdminAsync();
        await EnsureActiveTemplateAsync(admin);
        var email = UniqueEmail();

        using var response = await AgreementKit.WithNoActiveTemplateAsync(admin, () => admin.PostAsJsonAsync(CandidatesUrl, Body(email)));

        await AssertFieldErrorAsync(
            response, HttpStatusCode.Conflict, "contractTemplateId", "There is no active contract template. Upload or reactivate one first.");
        Assert.DoesNotContain((await admin.GetFromJsonAsync<List<CandidateSummary>>(CandidatesUrl))!, candidate => candidate.Email == email);
    }

    [Theory]
    [Trait("AC", "AC-13.4")]
    [InlineData("missing")]
    [InlineData("yesterday")]
    public async Task A_missing_or_past_start_date_is_a_400_on_start_date(string kind)
    {
        using var admin = await AdminAsync();
        await EnsureActiveTemplateAsync(admin);
        var email = UniqueEmail();
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2);
        var body = kind == "missing"
            ? System.Text.Json.JsonSerializer.Serialize(new { fullName = "Jane", email, positionTitle = "Cook", payRate = 25m })
            : System.Text.Json.JsonSerializer.Serialize(Body(email, yesterday));

        using var response = await admin.PostAsync(CandidatesUrl, new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("startDate", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain((await admin.GetFromJsonAsync<List<CandidateSummary>>(CandidatesUrl))!, candidate => candidate.Email == email);
    }

    [Fact]
    [Trait("AC", "AC-13.4")]
    public async Task Today_in_new_zealand_is_a_valid_start_date_and_the_other_invite_rules_still_apply()
    {
        using var admin = await AdminAsync();
        await EnsureActiveTemplateAsync(admin);
        var email = UniqueEmail();
        var nzToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Pacific/Auckland"));

        using var today = await admin.PostAsJsonAsync(CandidatesUrl, Body(email, nzToday));
        using var duplicate = await admin.PostAsJsonAsync(CandidatesUrl, Body(email));
        using var badRate = await admin.PostAsJsonAsync(CandidatesUrl, new
        {
            fullName = "Jane",
            email = UniqueEmail(),
            positionTitle = "Cook",
            payRate = 0m,
            startDate = FutureStartDate,
        });

        Assert.Equal(HttpStatusCode.Created, today.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badRate.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-13.1")]
    public async Task Inviting_waits_for_the_row_lock_of_the_template()
    {
        using var admin = await AdminAsync();
        var template = await CreateOkAsync(admin, $"Held {Guid.NewGuid():N}");
        var email = UniqueEmail();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // FOR NO KEY UPDATE conflicts with the handler's FOR SHARE but not with a plain read, and the candidate row's
        // foreign key points at the version, not at the template: only the handler's own lock can make the invite wait.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.contract_templates WHERE id = {template.Id} FOR NO KEY UPDATE");

        var request = admin.PostAsJsonAsync(CandidatesUrl, Body(email, contractTemplateId: template.Id));
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The invite finished while another transaction held the template's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}
