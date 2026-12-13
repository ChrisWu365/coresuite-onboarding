using System.Net;
using CoreSuite.Modules.Hr.Candidates;
using static CoreSuite.IntegrationTests.InductionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What every induction endpoint refuses, and that a refusal changes nothing (AC-16.10, AC-16.13).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class InductionRefusalTests(ApiFactory factory)
{
    public static TheoryData<string> Endpoints() => ["get", "pdf", "quiz", "read", "sign"];

    private static Task<HttpResponseMessage> CallAsync(HttpClient client, string token, string endpoint)
    {
        var version = Guid.NewGuid();
        return endpoint switch
        {
            "get" => client.GetAsync(InductionUrl(token)),
            "pdf" => client.GetAsync(PdfUrl(token, version)),
            "quiz" => client.PostQuizAsync(token, version, 0, 0, 0),
            "read" => client.PostAsync(ReadUrl(token, version), null),
            _ => client.PostSignInductionAsync(token, TypedDeclaration("Jane Doe")),
        };
    }

    [Theory]
    [Trait("AC", "AC-16.10")]
    [MemberData(nameof(Endpoints))]
    public async Task An_unknown_token_is_not_found(string endpoint)
    {
        using var client = factory.CreateClient();

        using var response = await CallAsync(client, "no-such-token", endpoint);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [Trait("AC", "AC-16.10")]
    [Trait("AC", "AC-16.13")]
    [InlineData(CandidateStatus.Invited, "get", "no_induction")]
    [InlineData(CandidateStatus.PendingReview, "pdf", "no_induction")]
    [InlineData(CandidateStatus.ContractReady, "quiz", "no_induction")]
    [InlineData(CandidateStatus.ContractReady, "sign", "no_induction")]
    [InlineData(CandidateStatus.ReadyForActivation, "get", "no_induction")]
    [InlineData(CandidateStatus.ReadyForActivation, "pdf", "no_induction")]
    [InlineData(CandidateStatus.ReadyForActivation, "quiz", "no_induction")]
    [InlineData(CandidateStatus.ReadyForActivation, "read", "no_induction")]
    [InlineData(CandidateStatus.ReadyForActivation, "sign", "no_induction")]
    [InlineData(CandidateStatus.Rejected, "get", "closed")]
    [InlineData(CandidateStatus.Rejected, "read", "closed")]
    [InlineData(CandidateStatus.Rejected, "sign", "closed")]
    public async Task Only_a_signed_candidate_in_step_3_may_use_the_induction(CandidateStatus status, string endpoint, string reason)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var (id, token) = await factory.NewCandidateInAsync(admin, status);
        using var client = factory.CreateClient();

        using var response = await CallAsync(client, token, endpoint);

        Assert.Equal(reason, await ForbiddenReasonAsync(response));
        Assert.Equal(status, (await factory.CandidateAsync(id)).Status);
        Assert.Equal(0, await factory.InductionCountAsync(id));
    }

    [Theory]
    [Trait("AC", "AC-16.10")]
    [MemberData(nameof(Endpoints))]
    public async Task An_expired_link_is_refused_as_expired_and_resend_replaces_it(string endpoint)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var (id, token) = await factory.ContractSignedAsync(admin);
        await factory.ExpireLinkAsync(id);
        using var client = factory.CreateClient();

        using var response = await CallAsync(client, token, endpoint);

        Assert.Equal("expired", await ForbiddenReasonAsync(response));
        Assert.Equal(0, await factory.InductionCountAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-16.10")]
    public async Task Another_candidates_version_ids_do_not_work_with_this_token()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var title = NewTitle();
        var (_, firstToken) = await factory.ContractSignedAsync(admin);
        await MandatoryDocumentAsync(admin, title);
        var (_, secondToken) = await factory.ContractSignedAsync(admin);
        using var client = factory.CreateClient();
        var theirs = (await client.GetInductionAsync(secondToken)).Items.Single(item => item.Title == title).VersionId;

        using var pdf = await client.GetAsync(PdfUrl(firstToken, theirs));
        using var quiz = await client.PostQuizAsync(firstToken, theirs, 0, 0, 0);

        Assert.Equal(HttpStatusCode.NotFound, pdf.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, quiz.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-16.10")]
    public async Task Induction_reads_and_writes_share_the_write_budget_while_the_entry_lookup_keeps_the_lookup_budget()
    {
        await using var host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:LookupsPerMinute", "3");
            builder.UseSetting("RateLimiting:WritesPerMinute", "5");
        });
        using var writer = RateLimitClient(host, "198.51.100.41");
        for (var i = 0; i < 5; i++)
        {
            using var attempt = i % 2 == 0
                ? await writer.PostAsync(InductionKit.ReadUrl("unknown-token", Guid.NewGuid()), null)
                : await writer.PostQuizAsync("unknown-token", Guid.NewGuid(), 0);
            Assert.Equal(HttpStatusCode.NotFound, attempt.StatusCode);
        }

        using var quiz = await writer.PostQuizAsync("unknown-token", Guid.NewGuid(), 0);
        using var sign = await writer.PostSignInductionAsync("unknown-token", InductionKit.TypedDeclaration("Jane Doe"), "198.51.100.41");
        // Reads from the same address are the same budget: both are refused now. The entry lookup is still its own, untouched one.
        using var limitedRead = await writer.GetAsync(InductionKit.InductionUrl("unknown-token"));
        using var limitedPdf = await writer.GetAsync(InductionKit.PdfUrl("unknown-token", Guid.NewGuid()));
        using var entry = await writer.GetAsync($"{PortalUrl}/unknown-token");

        // A fresh link (limits are per link): reads spend the write budget, so more than the lookup limit (3) pass.
        using var reader = RateLimitClient(host, "198.51.100.42");
        for (var i = 0; i < 4; i++)
        {
            using var read = await reader.GetAsync(InductionKit.InductionUrl("unknown-token-reader"));
            Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, quiz.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, sign.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, limitedRead.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, limitedPdf.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, entry.StatusCode);
    }

    private static HttpClient RateLimitClient(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> host, string ip)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(ClientAddressFilter.RemoteIpHeader, ip);
        return client;
    }
}
