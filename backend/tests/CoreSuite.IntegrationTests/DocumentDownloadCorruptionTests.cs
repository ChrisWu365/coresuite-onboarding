using System.Net;
using System.Text.Json;
using CoreSuite.Modules.Hr.Documents;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class DocumentDownloadCorruptionTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-01.37")]
    public async Task A_stored_file_that_fails_decryption_returns_500_problem_details_without_internals()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        using var anonymous = factory.CreateClient();
        var document = await UploadAsync(anonymous, TokenOf(created), Pdf(), DocumentTypeIds.IdDocs);
        var row = Assert.Single(await factory.DocumentsOfAsync(created.Candidate.Id));
        var path = factory.StoredPath(row.StorageKey);
        var bytes = await File.ReadAllBytesAsync(path);
        bytes[^1] ^= 0xFF;
        await File.WriteAllBytesAsync(path, bytes);

        using var response = await admin.GetAsync($"{DocumentsUrl}/{document.Id}/content");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        var text = await response.Content.ReadAsStringAsync();
        using var problem = JsonDocument.Parse(text);
        Assert.Equal(500, problem.RootElement.GetProperty("status").GetInt32());
        Assert.DoesNotContain(row.StorageKey, text, StringComparison.Ordinal);
        Assert.DoesNotContain("Cryptographic", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("   at ", text, StringComparison.Ordinal);
    }
}
