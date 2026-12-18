using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 41, AC-41.10: a personal link returned to a member is a view of all three groups.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class SensitiveViewLinkTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static void AssertLinkEntry(CoreSuite.Modules.Hr.SensitiveViews.SensitiveView entry) =>
        Assert.Equal(("Personal link", true, true, true, null, ApiFactory.AdminEmail), (entry.Item, entry.Personal, entry.Health, entry.Pay, entry.Purpose, entry.ViewerEmail));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("AC", "AC-41.10")]
    public async Task Creating_a_candidate_writes_an_entry_when_the_link_is_returned(bool sendEmail)
    {
        using var admin = await AdminAsync();

        using var response = await admin.PostAsJsonAsync(
            CandidatesUrl, new { fullName = "Link Entry", email = UniqueEmail(), positionTitle = "Packer", payRate = 25m, startDate = FutureStartDate, sendEmail });
        var link = (await response.Content.ReadFromJsonAsync<CandidateLinkResponse>())!;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(link.SubmissionUrl);
        AssertLinkEntry(Assert.Single(await factory.ViewsOfCandidateAsync(link.Candidate.Id)));
    }

    [Fact]
    [Trait("AC", "AC-41.10")]
    public async Task A_member_who_does_not_get_the_link_causes_no_entry_because_it_only_goes_out_by_email()
    {
        using var admin = await AdminAsync();

        using var created = await admin.SendWithoutAsync(HttpMethod.Post, CandidatesUrl, [PermissionKey.PayRead],
            new { fullName = "No Link Entry", email = UniqueEmail(), positionTitle = "Packer", startDate = FutureStartDate, sendEmail = false });
        var link = (await created.Content.ReadFromJsonAsync<CandidateLinkResponse>())!;
        using var again = await admin.SendWithoutAsync(HttpMethod.Post, $"{CandidatesUrl}/{link.Candidate.Id}/link", [PermissionKey.HealthRead], new { sendEmail = false });
        var regenerated = (await again.Content.ReadFromJsonAsync<CandidateLinkResponse>())!;

        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.OK), (created.StatusCode, again.StatusCode));
        Assert.Null(link.SubmissionUrl);
        Assert.Null(regenerated.SubmissionUrl);
        Assert.Empty(await factory.ViewsOfCandidateAsync(link.Candidate.Id));
    }

    [Fact]
    [Trait("AC", "AC-41.10")]
    public async Task A_new_link_writes_an_entry()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);

        using var response = await admin.PostAsJsonAsync($"{CandidatesUrl}/{created.Candidate.Id}/link", new { sendEmail = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entries = await factory.ViewsOfCandidateAsync(created.Candidate.Id);
        Assert.Equal(2, entries.Count);
        Assert.All(entries, AssertLinkEntry);
    }

    [Fact]
    [Trait("AC", "AC-41.10")]
    public async Task Approving_writes_an_entry_for_the_new_link()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.InviteAndFillAsync(admin, requireReview: true, UniqueEmail());
        using var anonymous = factory.CreateClient();
        (await PostSubmitAsync(anonymous, token)).Dispose();
        var before = (await factory.ViewsOfCandidateAsync(id)).Count;

        using var response = await admin.PostAsJsonAsync($"{CandidatesUrl}/{id}/approve", new { payRate = 30m });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertLinkEntry(Assert.Single((await factory.ViewsOfCandidateAsync(id)).Skip(before)));
    }
}
