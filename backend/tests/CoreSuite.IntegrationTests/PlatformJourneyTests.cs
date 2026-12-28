using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Identity.Features.Platform;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.MembersKit;
using static CoreSuite.IntegrationTests.PlatformKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A second customer on the same installation (slice 34, AC-34.15): the first company is never touched.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class PlatformJourneyTests(ApiFactory factory)
{
    private static readonly string[] FirstCompanyLists =
    [
        "/api/admin/sites", "/api/admin/candidates", "/api/admin/employees", "/api/admin/employees/choices", "/api/admin/email-templates",
        "/api/admin/email-outbox", "/api/admin/members", "/api/admin/hs-documents", "/api/admin/contract-templates",
    ];

    private static async Task<Dictionary<string, string>> ListsAsync(HttpClient admin)
    {
        var lists = new Dictionary<string, string>();
        foreach (var url in FirstCompanyLists)
        {
            using var response = await admin.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            lists[url] = await response.Content.ReadAsStringAsync();
        }

        return lists;
    }

    // The status and the reason of the portal answer: what a submitted candidate sees is not the subject, only that it is the same again.
    private static async Task<(HttpStatusCode Status, string? Reason)> PortalAnswerAsync(HttpClient anonymous, string token)
    {
        using var response = await anonymous.GetAsync($"{PortalUrl}/{token}");
        return (response.StatusCode, response.StatusCode == HttpStatusCode.OK ? null : await ReasonOfAsync(response));
    }

    // The first company's own history rows, whichever company the test is working in (the owner's connection sees every tenant).
    private async Task<int> FirstCompanyHistoryAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.OwnerTenantDb(DefaultTenant.Id).AuditLogs.CountAsync();
    }

    [Fact]
    [Trait("AC", "AC-34.15")]
    [Trait("AC", "AC-34.10")]
    [Trait("AC", "AC-34.5")]
    public async Task A_second_company_runs_the_whole_candidate_journey_while_the_first_stays_unchanged_and_a_suspension_closes_only_it()
    {
        var platform = await factory.PlatformAdminAsync();
        using var first = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var listsBefore = await ListsAsync(first);
        var historyBefore = await FirstCompanyHistoryAsync();
        var mailsBefore = factory.EmailSender.Sent.Count(mail => mail.To.EndsWith("@coresuite.test", StringComparison.Ordinal) && mail.Kind != "MemberInvitation");

        // The administrator creates the company and invites its first owner, who joins with an existing account.
        var created = await CreateOkAsync(platform, status: "Trial");
        var (email, userId) = await AccountKit.CreateUserAsync(factory);
        using (var invited = await InviteOwnerAsync(platform, created.Id, email))
        {
            Assert.Equal(HttpStatusCode.Created, invited.StatusCode);
        }

        using (var browser = await InvitationPages.SignedInAsync(factory, email, AccountSecurityTests.Password))
        {
            using var accepted = await InvitationPages.AcceptAsync(browser, TokenOf(MailTo(factory, email)));
            Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
        }

        using var second = await factory.SignInAsync(new KitUser(userId, email, AccountSecurityTests.Password), created.Id);
        using var working = TenantScopeKit.Working(created.Id);

        // The company starts with the predefined templates and nothing else; then a site and a candidate who finishes the portal.
        using (var templates = await second.GetAsync("/api/admin/email-templates"))
        {
            Assert.Equal(listsBefore["/api/admin/email-templates"].Split("\"key\"").Length, (await templates.Content.ReadAsStringAsync()).Split("\"key\"").Length);
        }

        using (var sites = await second.GetAsync("/api/admin/sites"))
        {
            Assert.Equal("[]", await sites.Content.ReadAsStringAsync());
        }

        var site = await second.NewSiteAsync();
        var link = await CandidatesApiTests.CreateAsync(second);
        using var anonymous = factory.CreateClient();
        await UploadAsync(anonymous, TokenOf(link), Pdf(), DocumentTypeIds.IdDocs);
        await CompleteWizardAsync(anonymous, TokenOf(link));
        using (var submitted = await PostSubmitAsync(anonymous, TokenOf(link)))
        {
            Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        }

        var detail = (await second.GetFromJsonAsync<CoreSuite.Modules.Hr.Features.Candidates.CandidateDetail>($"{CandidatesUrl}/{link.Candidate.Id}"))!;
        Assert.NotEqual(CandidateStatus.Invited, detail.Status);

        // A suspension closes the second company's members and portal link at the next request; the first company keeps working.
        var portalBefore = await PortalAnswerAsync(anonymous, TokenOf(link));
        var live = await GetAsync(platform, created.Id);
        var suspended = await ReadAsync<TenantDetail>(await StatusAsync(platform, created.Id, "Suspended", live.Version, "Unpaid invoice"));
        using (var members = await second.GetAsync("/api/admin/members"))
        {
            Assert.Equal("tenant_suspended", await ProblemTestKit.ReasonAsync(members));
        }

        using (var portal = await anonymous.GetAsync($"{PortalUrl}/{TokenOf(link)}"))
        {
            Assert.Equal("unavailable", await ProblemTestKit.ReasonAsync(portal));
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            Assert.DoesNotContain(created.Id, await scope.ServiceProvider.GetRequiredService<ITenantDirectory>().ListIdsWithAccessAsync(CancellationToken.None));
        }

        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/api/admin/sites")).StatusCode);

        // Reactivating restores access with the data unchanged.
        await ReadAsync<TenantDetail>(await StatusAsync(platform, created.Id, "Active", suspended.Version));
        using (var sitesAgain = await second.GetAsync("/api/admin/sites"))
        {
            Assert.Contains(site.Id.ToString(), await sitesAgain.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        Assert.Equal(portalBefore, await PortalAnswerAsync(anonymous, TokenOf(link)));

        // The first company: same lists, same history, no email.
        Assert.Equal(listsBefore, await ListsAsync(first));
        Assert.Equal(historyBefore, await FirstCompanyHistoryAsync());
        Assert.Equal(mailsBefore, factory.EmailSender.Sent.Count(mail => mail.To.EndsWith("@coresuite.test", StringComparison.Ordinal) && mail.Kind != "MemberInvitation"));
        Assert.Equal(DefaultTenant.Id, (await GetAsync(platform, DefaultTenant.Id)).Id);
    }
}
