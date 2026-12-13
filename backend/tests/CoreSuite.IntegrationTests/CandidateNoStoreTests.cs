using System.Net;
using CoreSuite.Modules.Hr.Documents;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The candidate portal, the admin candidate endpoints and the document download return IRD numbers, bank accounts,
/// health answers and identity documents, so no browser or proxy may keep a copy of any response (success or error).
/// </summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateNoStoreTests(ApiFactory factory)
{
    private static void AssertNoStore(HttpResponseMessage response)
    {
        Assert.True(response.Headers.CacheControl?.NoStore, $"{response.RequestMessage?.RequestUri}: Cache-Control: no-store is missing.");
        Assert.Equal(["nosniff"], response.Headers.GetValues("X-Content-Type-Options"));
    }

    [Fact]
    public async Task Public_portal_responses_are_never_cached_whatever_their_status()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        var token = TokenOf(created);
        using var client = factory.CreateClient();

        using var form = await client.GetAsync($"{PortalUrl}/{token}");
        using var saved = await PutStepAsync(client, token, "identity", ValidIdentity);
        using var invalid = await PutStepAsync(client, token, "identity", Edit(ValidIdentity, ("legalFirstName", " ")));
        using var incomplete = await PostSubmitAsync(client, token);
        using var unknown = await client.GetAsync($"{PortalUrl}/unknown-token");
        using var upload = await PostUploadAsync(client, token, Pdf(), DocumentTypeIds.RightToWork);

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.NotFound, HttpStatusCode.Created],
            [form.StatusCode, saved.StatusCode, invalid.StatusCode, incomplete.StatusCode, unknown.StatusCode, upload.StatusCode]);
        foreach (var response in new[] { form, saved, invalid, incomplete, unknown, upload })
        {
            AssertNoStore(response);
        }
    }

    [Fact]
    public async Task Admin_candidate_list_detail_and_the_document_download_are_never_cached()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        var id = created.Candidate.Id;
        using var client = factory.CreateClient();
        var document = await UploadAsync(client, TokenOf(created), Pdf(), DocumentTypeIds.IdDocs);

        using var list = await admin.GetAsync(CandidatesUrl);
        using var detail = await admin.GetAsync($"{CandidatesUrl}/{id}");
        using var download = await admin.GetAsync($"{DocumentsUrl}/{document.Id}/content");
        using var missing = await admin.GetAsync($"{DocumentsUrl}/{Guid.NewGuid()}/content");

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.NotFound],
            [list.StatusCode, detail.StatusCode, download.StatusCode, missing.StatusCode]);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType!.MediaType);
        foreach (var response in new[] { list, detail, download, missing })
        {
            AssertNoStore(response);
        }
    }
}
