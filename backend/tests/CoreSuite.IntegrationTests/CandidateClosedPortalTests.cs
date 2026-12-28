using System.Net;
using System.Net.Http.Json;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.CorrectionKit;
using static CoreSuite.IntegrationTests.InductionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The candidate's link after closing (slice 46).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateClosedPortalTests(ApiFactory factory)
{
    private const string Route = PublicControllerBase.RoutePrefix + "/candidates/{token}";

    /// <summary>One valid request for every candidate portal route: an invalid body would be refused before the closed check.</summary>
    private static Dictionary<string, Func<HttpClient, string, Task<HttpResponseMessage>>> Requests()
    {
        var version = Guid.NewGuid();
        var requests = new Dictionary<string, Func<HttpClient, string, Task<HttpResponseMessage>>>
        {
            [$"GET {Route}"] = (c, t) => c.GetAsync($"{PortalUrl}/{t}"),
            [$"GET {Route}/summary"] = (c, t) => c.GetAsync($"{PortalUrl}/{t}/summary"),
            [$"GET {Route}/agreement"] = (c, t) => c.GetAsync($"{PortalUrl}/{t}/agreement"),
            [$"GET {Route}/agreement/pdf"] = (c, t) => c.GetAsync($"{PortalUrl}/{t}/agreement/pdf"),
            [$"GET {Route}/agreement/signed"] = (c, t) => c.GetAsync(SigningKit.SignedUrl(t)),
            [$"POST {Route}/agreement/sign"] = (c, t) => SigningKit.PostSignAsync(c, t, SigningKit.Typed("Jane Doe")),
            [$"GET {Route}/induction"] = (c, t) => c.GetAsync(InductionUrl(t)),
            [$"GET {Route}/induction/{{versionId:guid}}/pdf"] = (c, t) => c.GetAsync(PdfUrl(t, version)),
            [$"POST {Route}/induction/{{versionId:guid}}/quiz"] = (c, t) => c.PostQuizAsync(t, version, 0),
            [$"POST {Route}/induction/{{versionId:guid}}/read"] = (c, t) => c.PostAsync(ReadUrl(t, version), null),
            [$"POST {Route}/induction/sign"] = (c, t) =>
                c.PostSignInductionAsync(t, new { declarationAccepted = true, typedSignature = "Jane Doe" }),
            [$"GET {Route}/hs-acknowledgement/signed"] = (c, t) => c.GetAsync(AcknowledgementUrl(t)),
            [$"POST {Route}/documents"] = (c, t) => PostUploadAsync(c, t, Pdf(), 6),
            [$"POST {Route}/submit"] = PostSubmitAsync,
            [$"POST {Route}/resend-link"] = (c, t) => c.PostAsync($"{PortalUrl}/{t}/resend-link", null),
        };
        foreach (var (step, body) in ValidSteps)
        {
            requests[$"PUT {Route}/{step}"] = (c, t) => c.PutAsJsonAsync($"{PortalUrl}/{t}/{step}", body);
        }

        return requests;
    }

    [Fact]
    [Trait("AC", "AC-46.4")]
    public async Task Every_portal_route_of_a_closed_candidate_answers_closed_and_no_email_is_sent()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        var (id, token) = (created.Candidate.Id, TokenOf(created));
        using var anonymous = factory.CreateClient();
        using (var close = await CloseAsync(admin, id, "Secret reason."))
        {
            Assert.Equal(HttpStatusCode.OK, close.StatusCode);
        }

        var requests = Requests();
        // Read from the application itself, so a new portal route cannot be forgotten here.
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith(Route, StringComparison.Ordinal))
            .SelectMany(endpoint => endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods
                .Select(method => $"{method} {endpoint.RoutePattern.RawText}"))
            .Order(StringComparer.Ordinal);
        Assert.Equal(requests.Keys.Order(StringComparer.Ordinal), routes);

        await AssertAllClosedAsync(requests, anonymous, token);
        await factory.ExpireLinkAsync(id);
        await AssertAllClosedAsync(requests, anonymous, token);

        Assert.DoesNotContain(factory.EmailSender.Sent, message => message.To == created.Candidate.Email);
    }

    private static async Task AssertAllClosedAsync(
        Dictionary<string, Func<HttpClient, string, Task<HttpResponseMessage>>> requests, HttpClient anonymous, string token)
    {
        foreach (var (name, request) in requests)
        {
            using var response = await request(anonymous, token);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{name} answered {(int)response.StatusCode}.");
            Assert.Equal("closed", await ForbiddenReasonAsync(response));
            Assert.DoesNotContain("Secret reason.", await response.Content.ReadAsStringAsync());
        }
    }
}
