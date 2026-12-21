using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.HsPortalKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Portal links of a tenant without access (AC-29.26, AC-29.27, AC-37.7).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantStatusPortalTests(ApiFactory factory)
{
    private const string CandidatePortal = PortalTestKit.PortalUrl;

    private const string Detail = "This page is not available right now. Please contact your employer.";

    private sealed record Company(string TenantId, HttpClient Admin, Guid EmployeeId, Guid DocumentId, Guid AckId, string HsToken);

    private async Task<Company> NewCompanyAsync()
    {
        var tenant = await factory.CreateTenantAsync();
        await factory.Services.InitializeHrModuleAsync();
        var admin = await factory.SignInAsync(await factory.CreateAdminAsync(tenant), tenant);
        await ContractTemplateKit.EnsureActiveTemplateAsync(admin);
        using var working = TenantScopeKit.Working(tenant);
        var employee = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        return new Company(
            tenant, admin, employee.Id, document.Id, await factory.AckIdAsync(document.Id, employee.Id, 1), await LinkTokenAsync(admin, employee.Id));
    }

    private async Task<(Guid Id, string Token)> NewCandidateAsync(Company company)
    {
        using var working = TenantScopeKit.Working(company.TenantId);
        return await factory.NewCandidateInAsync(company.Admin, CandidateStatus.Invited);
    }

    private static async Task AssertUnavailableAsync(HttpResponseMessage response)
    {
        Assert.Equal(Detail, (await ProblemTestKit.ReadAsync(response)).Detail);
        Assert.Equal("unavailable", await ReasonOf(response));
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Contains("nosniff", response.Headers.GetValues("X-Content-Type-Options"));
        var body = await response.Content.ReadAsStringAsync();
        foreach (var word in new[] { "suspend", "expire", "payment", "past due" })
        {
            Assert.DoesNotContain(word, body, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static async Task<string?> ReasonOf(HttpResponseMessage response) => (await ProblemTestKit.ReadAsync(response)).Reason;

    [Fact]
    [Trait("AC", "AC-29.26")]
    public async Task Every_public_route_of_a_suspended_or_expired_tenant_answers_403_unavailable_before_any_handler_and_an_unknown_link_stays_404()
    {
        var company = await NewCompanyAsync();
        var (_, candidateToken) = await NewCandidateAsync(company);
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith("api/public", StringComparison.OrdinalIgnoreCase))
            .SelectMany(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Select(method => (Method: method, Pattern: endpoint.RoutePattern.RawText!)))
            .ToList();
        Assert.True(routes.Count >= 20, "The sweep found too few public routes.");
        Assert.Contains(routes, route => route.Pattern.EndsWith("/resend-link", StringComparison.Ordinal));
        using var client = factory.CreateClient();

        foreach (var block in new Func<string, Task>[] { factory.SuspendAsync, factory.ExpireAsync })
        {
            await block(company.TenantId);
            foreach (var (method, pattern) in routes)
            {
                var token = pattern.Contains("/hs/", StringComparison.Ordinal) ? company.HsToken : candidateToken;
                var url = "/" + pattern.Replace("{token}", token).Replace("{versionId:guid}", Guid.NewGuid().ToString()).Replace("{acknowledgementId:guid}", Guid.NewGuid().ToString());
                using var request = new HttpRequestMessage(new HttpMethod(method), url);
                using var response = await client.SendAsync(request);
                Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{method} {pattern} answered {(int)response.StatusCode}.");
                await AssertUnavailableAsync(response);
            }

            using var unknown = await client.GetAsync($"{CandidatePortal}/{Guid.NewGuid():N}");
            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
            await (block == factory.SuspendAsync ? factory.ActivateAsync(company.TenantId) : factory.ClearExpiryAsync(company.TenantId));
        }
    }

    [Fact]
    [Trait("AC", "AC-29.26")]
    [Trait("AC", "AC-29.27")]
    [Trait("AC", "AC-37.7")]
    public async Task A_candidate_with_the_page_open_when_access_ends_is_refused_and_nothing_is_saved_and_the_same_link_works_again_afterwards()
    {
        var company = await NewCompanyAsync();
        var (id, token) = await NewCandidateAsync(company);
        using var client = factory.CreateClient();
        var (route, body) = ValidSteps[0];
        using (var open = await client.GetAsync($"{CandidatePortal}/{token}"))
        {
            Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        }

        await factory.SuspendAsync(company.TenantId);
        using (var refused = await PutStepAsync(client, token, route, body))
        {
            await AssertUnavailableAsync(refused);
        }

        using var working = TenantScopeKit.Working(company.TenantId);
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));

        await factory.ActivateAsync(company.TenantId);
        using var saved = await PutStepAsync(client, token, route, body);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(2, (await factory.AuditActionsAsync(id)).Count);
    }

    [Fact]
    [Trait("AC", "AC-29.26")]
    [Trait("AC", "AC-29.27")]
    public async Task Send_me_a_new_link_is_refused_without_a_new_link_or_email_and_works_again_when_access_returns()
    {
        var company = await NewCompanyAsync();
        var (id, token) = await NewCandidateAsync(company);
        using (TenantScopeKit.Working(company.TenantId))
        {
            await factory.ExpireLinkAsync(id);
        }

        using var client = factory.CreateClient();
        await factory.ExpireAsync(company.TenantId);
        var sentBefore = factory.EmailSender.Sent.Count;

        using (var refused = await client.PostAsync($"{CandidatePortal}/{token}/resend-link", content: null))
        {
            await AssertUnavailableAsync(refused);
        }

        using var working = TenantScopeKit.Working(company.TenantId);
        Assert.Equal(sentBefore, factory.EmailSender.Sent.Count);
        Assert.Equal(LinkToken.Hash(token), (await factory.CandidateAsync(id)).TokenHash);

        await factory.ClearExpiryAsync(company.TenantId);
        using var resent = await client.PostAsync($"{CandidatePortal}/{token}/resend-link", content: null);
        Assert.Equal(HttpStatusCode.Accepted, resent.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-29.26")]
    [Trait("AC", "AC-29.27")]
    [Trait("AC", "AC-37.7")]
    public async Task An_employee_acknowledging_after_access_ends_is_refused_and_nothing_is_saved_and_can_acknowledge_when_it_returns()
    {
        var company = await NewCompanyAsync();
        using var client = factory.CreateClient();
        Assert.NotEmpty((await GetPortalOkAsync(client, company.HsToken)).Items);

        await factory.SuspendAsync(company.TenantId);
        using (var refused = await client.PostAsync(ItemUrl(company.HsToken, company.AckId), null))
        {
            await AssertUnavailableAsync(refused);
        }

        using var working = TenantScopeKit.Working(company.TenantId);
        Assert.Equal(HsAcknowledgementStatus.Pending, (await factory.AcksOfAsync(company.DocumentId, company.EmployeeId)).Single().Status);

        await factory.ActivateAsync(company.TenantId);
        using var acknowledged = await client.PostAsync(ItemUrl(company.HsToken, company.AckId), null);
        Assert.Equal(HttpStatusCode.OK, acknowledged.StatusCode);
        Assert.Equal(HsAcknowledgementStatus.Acknowledged, (await factory.AcksOfAsync(company.DocumentId, company.EmployeeId)).Single().Status);
    }
}
