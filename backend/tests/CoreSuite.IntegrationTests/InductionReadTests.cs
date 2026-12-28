using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using static CoreSuite.IntegrationTests.InductionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Step 3 as the candidate reads it: the locked versions, their questions, the PDF (Slice 16).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class InductionReadTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-16.1")]
    [Trait("AC", "AC-16.2")]
    public async Task The_induction_lists_the_locked_versions_in_title_order_with_the_questions_and_never_the_answers()
    {
        using var admin = await AdminAsync();
        var suffix = Guid.NewGuid().ToString("N");
        await MandatoryDocumentAsync(admin, $"Induction Z {suffix}");
        await MandatoryDocumentAsync(admin, $"Induction A {suffix}");
        var (_, token) = await factory.ContractSignedAsync(admin);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(InductionUrl(token));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("correct", raw, StringComparison.OrdinalIgnoreCase);
        var induction = (await client.GetInductionAsync(token));
        var mine = induction.Items.Where(item => item.Title.EndsWith(suffix, StringComparison.Ordinal)).ToList();
        Assert.Equal([$"Induction A {suffix}", $"Induction Z {suffix}"], mine.Select(item => item.Title));
        Assert.True(induction.Items.Count >= 2);
        Assert.False(induction.AllCompleted);
        var first = mine[0];
        Assert.True(first.HasQuiz);
        Assert.Equal((1, false, 0), (first.Version, first.Completed, first.Attempts));
        Assert.Equal(3, first.Questions.Count);
        Assert.Equal(["Yes", "No", "Maybe"], first.Questions[0].Options);
        Assert.Equal("Question 1?", first.Questions[0].Text);
    }

    [Fact]
    [Trait("AC", "AC-16.1")]
    public async Task A_version_is_downloaded_as_its_locked_pdf()
    {
        using var admin = await AdminAsync();
        var title = NewTitle();
        var pdf = Pdf(6000);
        await MandatoryDocumentAsync(admin, title, pdf: pdf);
        var (_, token) = await factory.ContractSignedAsync(admin);
        using var client = factory.CreateClient();
        var item = (await client.GetInductionAsync(token)).Items.Single(row => row.Title == title);

        using var response = await client.GetAsync(PdfUrl(token, item.VersionId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(pdf, await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    [Trait("AC", "AC-16.10")]
    public async Task A_version_the_candidate_is_not_locked_to_is_not_found_for_the_pdf_the_quiz_and_the_read()
    {
        using var admin = await AdminAsync();
        var (_, token) = await factory.ContractSignedAsync(admin);
        // Published after the invite: the candidate is not locked to it, and another candidate's version is no exception.
        var later = await MandatoryDocumentAsync(admin, NewTitle());
        var laterVersion = (await factory.HsVersionsAsync(later.Id)).Single().Id;
        using var client = factory.CreateClient();

        using var pdf = await client.GetAsync(PdfUrl(token, laterVersion));
        using var quiz = await client.PostQuizAsync(token, laterVersion, 0, 0, 0);
        using var read = await client.PostAsync(ReadUrl(token, laterVersion), null);
        using var unknown = await client.GetAsync(PdfUrl(token, Guid.NewGuid()));

        Assert.All(new[] { pdf, quiz, read, unknown }, response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
    }

    [Fact]
    [Trait("AC", "AC-16.9")]
    public async Task A_candidate_with_no_locked_versions_has_an_empty_induction_that_is_already_complete()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractSignedAsync(admin);
        await factory.UnlockAllAsync(id);
        using var client = factory.CreateClient();

        var induction = await client.GetInductionAsync(token);

        Assert.Empty(induction.Items);
        Assert.True(induction.AllCompleted);
    }

    [Fact]
    [Trait("AC", "AC-16.10")]
    public async Task A_new_link_for_a_signed_candidate_whose_link_expired_reaches_the_induction()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractSignedAsync(admin);
        var email = (await factory.CandidateAsync(id)).Email;
        await factory.ExpireLinkAsync(id);
        using var client = factory.CreateClient();

        using var expired = await client.GetAsync(InductionUrl(token));
        using var resent = await client.PostAsync($"{PortalUrl}/{token}/resend-link", null);
        using var old = await client.GetAsync(InductionUrl(token));
        var sent = Assert.Single(factory.EmailSender.Sent, mail => mail.Subject == "Your new personal link" && mail.To == email);
        const string Marker = ApiFactory.SpaOrigin + "/onboard/";
        var start = sent.Body.IndexOf(Marker, StringComparison.Ordinal) + Marker.Length;
        var newToken = sent.Body[start..].Split(['\n', ' ', '\r'])[0];
        var open = await client.GetInductionAsync(newToken);

        Assert.Equal("expired", await ForbiddenReasonAsync(expired));
        Assert.Equal(HttpStatusCode.Accepted, resent.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, old.StatusCode);
        Assert.NotNull(open);
        Assert.Equal(CandidateStatus.ContractSigned, (await factory.CandidateAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-16.10")]
    public async Task An_admin_regenerating_the_link_of_a_signed_candidate_gives_a_working_induction_link()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractSignedAsync(admin);
        using var response = await admin.PostAsJsonAsync($"{CandidatesApiTests.CandidatesUrl}/{id}/link", new { sendEmail = false });
        var link = (await response.Content.ReadFromJsonAsync<CoreSuite.Modules.Hr.Features.Candidates.CandidateLinkResponse>())!;
        using var client = factory.CreateClient();

        using var old = await client.GetAsync(InductionUrl(token));
        var induction = await client.GetInductionAsync(CandidatesApiTests.TokenOf(link));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, old.StatusCode);
        Assert.NotNull(induction);
    }
}
