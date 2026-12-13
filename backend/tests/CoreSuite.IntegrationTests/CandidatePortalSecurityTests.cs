using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The secret link is the only credential of the public endpoints: what it must and must not open.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidatePortalSecurityTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("x")]
    [InlineData("%20")]
    public async Task Unknown_token_returns_404_on_every_public_endpoint(string token)
    {
        using var client = factory.CreateClient();
        var filesBefore = factory.StoredFiles();

        using var get = await client.GetAsync($"{PortalUrl}/{token}");
        using var upload = await PostUploadAsync(client, token, Pdf(), DocumentTypeIds.IdDocs);
        using var submit = await PostSubmitAsync(client, token);

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, upload.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, submit.StatusCode);
        foreach (var (route, body) in ValidSteps)
        {
            using var step = await PutStepAsync(client, token, route, body);
            Assert.Equal(HttpStatusCode.NotFound, step.StatusCode);
        }

        Assert.Equal("application/problem+json", get.Content.Headers.ContentType!.MediaType);
        Assert.Equal(filesBefore, factory.StoredFiles());
    }

    [Fact]
    public async Task A_token_replaced_by_a_new_link_returns_404()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var regenerated = await admin.PostAsJsonAsync($"{CandidatesUrl}/{created.Candidate.Id}/link", new { sendEmail = false });
        Assert.Equal(HttpStatusCode.OK, regenerated.StatusCode);
        using var client = factory.CreateClient();

        using var get = await client.GetAsync($"{PortalUrl}/{TokenOf(created)}");
        using var submit = await PostSubmitAsync(client, TokenOf(created));

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, submit.StatusCode);
        Assert.Equal(CandidateStatus.Invited, (await factory.CandidateAsync(created.Candidate.Id)).Status);
    }

    [Fact]
    public async Task Expired_token_returns_403_with_reason_expired_and_changes_nothing()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var token = TokenOf(created);
        await factory.ExpireLinkAsync(created.Candidate.Id);
        using var client = factory.CreateClient();
        var filesBefore = factory.StoredFiles();

        using var get = await client.GetAsync($"{PortalUrl}/{token}");
        using var upload = await PostUploadAsync(client, token, Pdf(), DocumentTypeIds.IdDocs);
        using var submit = await PostSubmitAsync(client, token);

        Assert.Equal("expired", await ForbiddenReasonAsync(get));
        Assert.Equal("expired", await ForbiddenReasonAsync(upload));
        Assert.Equal("expired", await ForbiddenReasonAsync(submit));
        foreach (var (route, body) in ValidSteps)
        {
            using var step = await PutStepAsync(client, token, route, body);
            Assert.Equal("expired", await ForbiddenReasonAsync(step));
        }

        var row = await factory.CandidateAsync(created.Candidate.Id);
        Assert.Equal(CandidateStatus.Invited, row.Status);
        Assert.Null(row.SubmittedAt);
        Assert.Null(row.Phone);
        Assert.Empty(await factory.DocumentsOfAsync(created.Candidate.Id));
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(created.Candidate.Id));
    }

    [Theory]
    [InlineData(CandidateStatus.DetailsSubmitted)]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.ReadyForActivation)]
    [InlineData(CandidateStatus.Active)]
    [InlineData(CandidateStatus.Rejected)]
    [Trait("AC", "AC-11.6")]
    [Trait("AC", "AC-11.13")]
    public async Task A_candidate_that_can_no_longer_edit_gets_403_on_every_public_endpoint(CandidateStatus status)
    {
        // A rejected application is "closed" (neutral, nothing to show); every other finished status is "locked".
        var reason = status == CandidateStatus.Rejected ? "closed" : "locked";
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var token = TokenOf(created);
        if (status == CandidateStatus.Active)
        {
            await factory.MoveToAsync(created.Candidate.Id, CandidateStatus.ReadyForActivation);
            await ActivateOkAsync(admin, created.Candidate.Id);
        }
        else
        {
            await factory.MoveToAsync(created.Candidate.Id, status);
        }

        var before = await factory.CandidateAsync(created.Candidate.Id);
        using var client = factory.CreateClient();
        var filesBefore = factory.StoredFiles();

        using var get = await client.GetAsync($"{PortalUrl}/{token}");
        using var upload = await PostUploadAsync(client, token, Pdf(), DocumentTypeIds.IdDocs);
        using var submit = await PostSubmitAsync(client, token);
        using var step = await PutStepAsync(client, token, "identity", new
        {
            legalFirstName = "Changed",
            legalLastName = "Changed",
            dateOfBirth = "1980-01-01",
            address = "changed",
            phone = "changed",
            emergencyContactName = "changed",
            emergencyContactRelationship = "changed",
            emergencyContactPhone = "changed",
        });

        Assert.Equal(reason, await ForbiddenReasonAsync(get));
        Assert.Equal(reason, await ForbiddenReasonAsync(upload));
        Assert.Equal(reason, await ForbiddenReasonAsync(submit));
        Assert.Equal(reason, await ForbiddenReasonAsync(step));
        var after = await factory.CandidateAsync(created.Candidate.Id);
        Assert.Equal(status, after.Status);
        Assert.Equal(Submission.Phone, after.Phone);
        Assert.Equal(Submission.DateOfBirth, after.DateOfBirth);
        Assert.Equal(before.SubmittedAt, after.SubmittedAt);
        Assert.Equal(before.UpdatedAt, after.UpdatedAt);
        Assert.Equal(before.LegalFirstName, after.LegalFirstName);
        Assert.NotEqual("Changed", after.LegalFirstName);
        Assert.Empty(await factory.DocumentsOfAsync(created.Candidate.Id));
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Equal(
            status == CandidateStatus.Active ? [CandidateAuditActions.Created, CandidateAuditActions.Activated] : [CandidateAuditActions.Created],
            await factory.AuditActionsAsync(created.Candidate.Id));
    }

    [Fact]
    [Trait("AC", "AC-13.17")]
    public async Task The_public_surface_is_exactly_the_approved_routes_and_candidates_cannot_download()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var client = factory.CreateClient();
        var token = TokenOf(created);
        var document = await UploadAsync(client, token, Pdf(), DocumentTypeIds.IdDocs);

        // The public surface is exactly these routes (the candidate form, the agreement, its signing, the H&S induction and the H&S link); a new one has to be added here on purpose.
        var publicRoutes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith("api/public", StringComparison.OrdinalIgnoreCase))
            .SelectMany(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods
                .Select(method => $"{method} {endpoint.RoutePattern.RawText}"))
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.Equal(
            [
                "GET api/public/candidates/{token}",
                "GET api/public/candidates/{token}/agreement",
                "GET api/public/candidates/{token}/agreement/pdf",
                "GET api/public/candidates/{token}/agreement/signed",
                "GET api/public/candidates/{token}/hs-acknowledgement/signed",
                "GET api/public/candidates/{token}/induction",
                "GET api/public/candidates/{token}/induction/{versionId:guid}/pdf",
                "GET api/public/candidates/{token}/summary",
                "GET api/public/hs/{token}",
                "GET api/public/hs/{token}/acknowledgements/{acknowledgementId:guid}/content",
                "POST api/public/candidates/{token}/agreement/sign",
                "POST api/public/candidates/{token}/documents",
                "POST api/public/candidates/{token}/induction/sign",
                "POST api/public/candidates/{token}/induction/{versionId:guid}/quiz",
                "POST api/public/candidates/{token}/induction/{versionId:guid}/read",
                "POST api/public/candidates/{token}/resend-link",
                "POST api/public/candidates/{token}/submit",
                "POST api/public/hs/{token}/acknowledgements/{acknowledgementId:guid}",
                "PUT api/public/candidates/{token}/health",
                "PUT api/public/candidates/{token}/identity",
                "PUT api/public/candidates/{token}/right-to-work",
                "PUT api/public/candidates/{token}/tax-and-bank",
            ],
            publicRoutes);

        foreach (var url in new[]
                 {
                     $"{PortalUrl}/{token}/documents/{document.Id}/content",
                     $"{PortalUrl}/{token}/documents/{document.Id}",
                     $"/api/public/documents/{document.Id}/content",
                 })
        {
            using var response = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        using var list = await client.GetAsync($"{PortalUrl}/{token}/documents");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, list.StatusCode);
    }
}
