using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The review endpoints and the admin upload are for administrators only.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateReviewAuthorizationTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    /// <summary>Sends each transition from the status it would work from, then an upload, and expects one status for all.</summary>
    private async Task AssertAllRefusedAsync(HttpClient client, HttpStatusCode expected)
    {
        using var admin = await AdminAsync();
        var filesBefore = factory.StoredFiles();
        foreach (var transition in Transitions)
        {
            var from = CandidateStatus.PendingReview;
            var (id, _) = await factory.NewCandidateInAsync(admin, from);

            using var response = await PostReviewAsync(client, id, transition, BodyFor(transition));

            Assert.Equal(expected, response.StatusCode);
            var row = await factory.CandidateAsync(id);
            Assert.Equal(from, row.Status);
            Assert.Null(row.ReviewNote);
            Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
        }

        var (submitted, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        using var upload = await PostAdminUploadAsync(client, submitted, Pdf(), DocumentTypeIds.EmploymentContracts);

        Assert.Equal(expected, upload.StatusCode);
        Assert.Empty(await factory.DocumentsOfAsync(submitted));
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(submitted));
    }

    [Fact]
    public async Task Unauthenticated_requests_return_401_and_change_nothing()
    {
        using var client = factory.CreateClient();

        await AssertAllRefusedAsync(client, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_user_without_the_admin_role_gets_403_and_changes_nothing()
    {
        using var client = await factory.CreateStaffClientAsync();

        await AssertAllRefusedAsync(client, HttpStatusCode.Forbidden);
    }
}
