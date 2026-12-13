using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>One candidate's secret link never reaches another candidate's data, and documents download only to an admin.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidatePortalIsolationTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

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
        Assert.Equal(CandidateStatus.Invited, aliceRow.Status);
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
        // Bob has exactly three documents, all his: the identity document he uploaded, the proof the wizard added and his agreement.
        var bobStored = await factory.DocumentsOfAsync(bob.Candidate.Id);
        Assert.Equal(3, bobStored.Count);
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
}
