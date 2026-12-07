using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The secret link is the only credential of the public endpoints: what it must and must not open.</summary>
[Collection(SharedApiDefinition.Name)]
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
        Assert.Equal(CandidateStatus.Draft, (await factory.CandidateAsync(created.Candidate.Id)).Status);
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
        Assert.Equal(CandidateStatus.Draft, row.Status);
        Assert.Null(row.SubmittedAt);
        Assert.Null(row.Phone);
        Assert.Empty(await factory.DocumentsOfAsync(created.Candidate.Id));
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(created.Candidate.Id));
    }

    [Theory]
    [InlineData(CandidateStatus.Submitted)]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.Approved)]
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
        await factory.MoveToAsync(created.Candidate.Id, status);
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
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(created.Candidate.Id));
    }

    [Fact]
    public async Task One_candidates_token_never_returns_or_changes_another_candidates_data_or_documents()
    {
        using var admin = await AdminAsync();
        var alice = await CreateAsync(admin, fullName: "Alice Example");
        var bob = await CreateAsync(admin, fullName: "Bob Example");
        using var client = factory.CreateClient();
        var alicePdf = Pdf();
        var aliceDocument = await UploadAsync(client, TokenOf(alice), alicePdf, DocumentTypeIds.IdDocs, "alice-passport.pdf");
        var aliceStored = Assert.Single(await factory.DocumentsOfAsync(alice.Candidate.Id));

        // Bob reads, uploads the same document type and submits with his own link.
        var bobFormBefore = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{TokenOf(bob)}"))!;
        var bobDocument = await UploadAsync(client, TokenOf(bob), Pdf(), DocumentTypeIds.IdDocs, "bob-passport.pdf");
        await CompleteWizardAsync(client, TokenOf(bob));
        using var bobSubmit = await PostSubmitAsync(client, TokenOf(bob));
        Assert.Equal(HttpStatusCode.OK, bobSubmit.StatusCode);

        Assert.Equal("Bob Example", bobFormBefore.FullName);
        Assert.Empty(bobFormBefore.Documents);
        Assert.NotEqual(aliceDocument.Id, bobDocument.Id);

        // Alice is exactly as she was: still a draft, no personal details, her own single document and file.
        var aliceRow = await factory.CandidateAsync(alice.Candidate.Id);
        Assert.Equal(CandidateStatus.Draft, aliceRow.Status);
        Assert.Null(aliceRow.Phone);
        Assert.Null(aliceRow.SubmittedAt);
        var aliceStoredAfter = Assert.Single(await factory.DocumentsOfAsync(alice.Candidate.Id));
        Assert.Equal(aliceStored.StorageKey, aliceStoredAfter.StorageKey);
        Assert.Equal("alice-passport.pdf", aliceStoredAfter.OriginalFileName);
        Assert.True(File.Exists(factory.StoredPath(aliceStored.StorageKey)));
        var aliceForm = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{TokenOf(alice)}"))!;
        Assert.Equal("Alice Example", aliceForm.FullName);
        Assert.Equal(aliceDocument.Id, Assert.Single(aliceForm.Documents).Id);
        Assert.Equal(
            [CandidateAuditActions.Created, CandidateAuditActions.DocumentUploaded], await factory.AuditActionsAsync(alice.Candidate.Id));
        // Bob has exactly two documents, both his: the identity document he uploaded and the proof the wizard added.
        var bobStored = await factory.DocumentsOfAsync(bob.Candidate.Id);
        Assert.Equal(2, bobStored.Count);
        Assert.All(bobStored, stored => Assert.Equal(bob.Candidate.Id, stored.CandidateId));
        Assert.Contains(bobStored, stored => stored.Id == bobDocument.Id && stored.DocumentTypeId == DocumentTypeIds.IdDocs);
        Assert.Single(bobStored, stored => stored.DocumentTypeId == DocumentTypeIds.RightToWork);
        Assert.Null(aliceRow.LegalFirstName);
    }

    [Fact]
    public async Task Download_requires_a_signed_in_admin()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var anonymous = factory.CreateClient();
        var document = await UploadAsync(anonymous, TokenOf(created), Pdf(), DocumentTypeIds.IdDocs);
        using var staff = await factory.CreateStaffClientAsync();

        using var withoutToken = await anonymous.GetAsync($"{DocumentsUrl}/{document.Id}/content");
        using var withoutRole = await staff.GetAsync($"{DocumentsUrl}/{document.Id}/content");

        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, withoutRole.StatusCode);
        Assert.DoesNotContain("%PDF-", await withoutToken.Content.ReadAsStringAsync());
        Assert.DoesNotContain("%PDF-", await withoutRole.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_public_surface_is_exactly_the_approved_routes_and_candidates_cannot_download()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var client = factory.CreateClient();
        var token = TokenOf(created);
        var document = await UploadAsync(client, token, Pdf(), DocumentTypeIds.IdDocs);

        // The public surface is exactly these routes (the candidate form and the H&S link); a new one has to be added here on purpose.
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
                "GET api/public/candidates/{token}/summary",
                "GET api/public/hs/{token}",
                "GET api/public/hs/{token}/acknowledgements/{acknowledgementId:guid}/content",
                "POST api/public/candidates/{token}/documents",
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
