using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;

namespace CoreSuite.IntegrationTests;

/// <summary>The status filter of the candidate list accepts the names of the statuses and nothing else.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidatesStatusFilterTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [InlineData("1")]
    [InlineData("99")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("Nonsense")]
    [InlineData("Draft,Invited")]
    public async Task A_number_or_an_undefined_value_returns_400_naming_the_parameter(string status)
    {
        using var client = await AdminAsync();

        using var response = await client.GetAsync($"{CandidatesUrl}?status={status}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var message = problem.RootElement.GetProperty("errors").GetProperty("status")[0].GetString();
        Assert.Contains("Allowed values: Draft, Invited, DetailsSubmitted, PendingReview, ContractReady, ContractSigned, ReadyForActivation, Active, Rejected", message);
    }

    [Theory]
    [InlineData("DetailsSubmitted")]
    [InlineData("detailssubmitted")]
    [InlineData("DETAILSSUBMITTED")]
    public async Task A_status_name_filters_whatever_its_casing(string status)
    {
        using var client = await AdminAsync();
        var draft = (await CreateAsync(client)).Candidate;
        var submitted = (await CreateAsync(client)).Candidate;
        await ChangeAsync(factory, submitted.Id, candidate => candidate.FillAndSubmit(DateTimeOffset.UtcNow));

        var rows = (await client.GetFromJsonAsync<List<CandidateSummary>>($"{CandidatesUrl}?status={status}"))!;

        Assert.Contains(rows, row => row.Id == submitted.Id);
        Assert.DoesNotContain(rows, row => row.Id == draft.Id);
        Assert.All(rows, row => Assert.Equal(CandidateStatus.DetailsSubmitted, row.Status));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?status=")]
    public async Task No_status_lists_every_candidate(string query)
    {
        using var client = await AdminAsync();
        var draft = (await CreateAsync(client)).Candidate;
        var submitted = (await CreateAsync(client)).Candidate;
        await ChangeAsync(factory, submitted.Id, candidate => candidate.FillAndSubmit(DateTimeOffset.UtcNow));

        var rows = (await client.GetFromJsonAsync<List<CandidateSummary>>($"{CandidatesUrl}{query}"))!;

        Assert.Contains(rows, row => row.Id == draft.Id);
        Assert.Contains(rows, row => row.Id == submitted.Id);
    }
}
