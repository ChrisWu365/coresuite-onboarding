using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Candidates;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What a caller sees when a business rule throws instead of returning a failed result.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class ErrorHandlingTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-01.28")]
    public async Task A_domain_exception_that_no_handler_catches_is_409_under_errors_status()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        // Approving a candidate that is not under review makes the state machine throw; the review handler does not catch it.
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.Invited);

        using var response = await PostReviewAsync(admin, id, Approve, BodyFor(Approve));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(409, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("errors").GetProperty("status")[0].GetString()));
        Assert.Equal(CandidateStatus.Invited, (await factory.CandidateAsync(id)).Status);
    }
}
