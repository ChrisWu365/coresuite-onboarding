using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateSummary;
using CoreSuite.TestSupport;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.SigningKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What the sign and download routes refuse, and that a refusal changes nothing.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateSignAgreementRefusalTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static object BodyFor(string kind, string legal) => kind switch
    {
        "consent" => Typed(legal, consent: false),
        "neither" => new { consent = true },
        "both" => new { consent = true, typedSignature = legal, drawnSignaturePng = Convert.ToBase64String(PngKit.Png(60, 30, stroke: true)) },
        "not-png" => new { consent = true, drawnSignaturePng = Convert.ToBase64String("hello world"u8.ToArray()) },
        "not-base64" => new { consent = true, drawnSignaturePng = "%%%" },
        "blank" => new { consent = true, drawnSignaturePng = Convert.ToBase64String(PngKit.Png(200, 80, stroke: false)) },
        "too-big" => new { consent = true, drawnSignaturePng = Convert.ToBase64String(PngKit.Png(60, 30, stroke: true).Concat(new byte[520 * 1024]).ToArray()) },
        "typed-empty" => new { consent = true, typedSignature = "   " },
        "typed-long" => new { consent = true, typedSignature = new string('a', 201) },
        "typed-mismatch" => Typed("Somebody Else"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    [Theory]
    [Trait("AC", "AC-14.5")]
    [InlineData("consent", "consent")]
    [InlineData("neither", "signature")]
    [InlineData("both", "signature")]
    [InlineData("not-png", "drawnSignaturePng")]
    [InlineData("not-base64", "drawnSignaturePng")]
    [InlineData("blank", "drawnSignaturePng")]
    [InlineData("too-big", "drawnSignaturePng")]
    [InlineData("typed-empty", "typedSignature")]
    [InlineData("typed-long", "typedSignature")]
    [InlineData("typed-mismatch", "typedSignature")]
    public async Task An_invalid_signature_is_a_400_naming_the_field_and_changes_nothing(string kind, string field)
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        var legal = await factory.LegalNameAsync(id);
        var files = factory.StoredFiles();
        var mails = factory.EmailSender.Sent.Count;
        using var client = factory.CreateClient();

        using var response = await client.PostSignAsync(token, BodyFor(kind, legal));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty(field, out _));
        Assert.Equal(CandidateStatus.ContractReady, (await factory.CandidateAsync(id)).Status);
        Assert.Equal(ContractStatus.Sent, Assert.Single(await factory.ContractsOfCandidateAsync(id)).Status);
        Assert.Empty(await factory.SignaturesOfAsync(id));
        Assert.Equal(files, factory.StoredFiles());
        Assert.Equal(mails, factory.EmailSender.Sent.Count);
    }

    [Fact]
    [Trait("AC", "AC-14.5")]
    public async Task A_request_without_the_consent_member_is_a_400()
    {
        using var admin = await AdminAsync();
        var (_, token) = await factory.ContractReadyAsync(admin);
        using var client = factory.CreateClient();

        using var response = await client.PostSignAsync(token, new { typedSignature = "Anyone" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [Trait("AC", "AC-14.6")]
    [InlineData(CandidateStatus.Invited, "no_agreement")]
    [InlineData(CandidateStatus.PendingReview, "no_agreement")]
    [InlineData(CandidateStatus.ContractSigned, "no_agreement")]
    [InlineData(CandidateStatus.ReadyForActivation, "no_agreement")]
    [InlineData(CandidateStatus.Active, "no_agreement")]
    [InlineData(CandidateStatus.Rejected, "closed")]
    public async Task A_candidate_who_is_not_at_the_agreement_step_gets_403_even_with_an_invalid_body(CandidateStatus status, string reason)
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.NewCandidateInAsync(admin, status);
        using var client = factory.CreateClient();

        using var response = await client.PostSignAsync(token, Typed("Anyone", consent: false));

        Assert.Equal(reason, await ForbiddenReasonAsync(response));
        Assert.Empty(await factory.SignaturesOfAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-14.6")]
    public async Task An_unknown_token_is_a_404_and_an_expired_link_is_403_expired()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        var legal = await factory.LegalNameAsync(id);
        using var client = factory.CreateClient();
        await factory.ExpireLinkAsync(id);

        using var unknown = await client.PostSignAsync($"{token}x", Typed(legal));
        using var expired = await client.PostSignAsync(token, Typed(legal));

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("expired", await ForbiddenReasonAsync(expired));
        Assert.Empty(await factory.SignaturesOfAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-14.6")]
    public async Task A_second_signing_is_refused_and_leaves_one_signature_and_one_file()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        var legal = await factory.LegalNameAsync(id);
        (await factory.SignOkAsync(token, legal)).Dispose();
        var files = factory.StoredFiles();
        using var client = factory.CreateClient();

        using var second = await client.PostSignAsync(token, Typed(legal));

        Assert.Equal("no_agreement", await ForbiddenReasonAsync(second));
        Assert.Single(await factory.SignaturesOfAsync(id));
        Assert.Equal(files, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-14.6")]
    public async Task Simultaneous_signings_sign_exactly_once()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        var legal = await factory.LegalNameAsync(id);
        var files = factory.StoredFiles().Count;
        var mails = factory.EmailSender.Sent.Count;
        using var client = factory.CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => client.PostSignAsync(token, Typed(legal))));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal("no_agreement", await ForbiddenReasonAsync(refused));
        }

        Assert.Single(await factory.SignaturesOfAsync(id));
        Assert.Equal(files + 1, factory.StoredFiles().Count);
        Assert.Equal(mails + 1, factory.EmailSender.Sent.Count);
        Assert.Single(await factory.AuditActionsAsync(id), action => action == CandidateAuditActions.AgreementSigned);
    }

    [Fact]
    [Trait("AC", "AC-14.6")]
    public async Task A_signing_waits_for_the_candidates_row_lock_and_then_signs()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        var legal = await factory.LegalNameAsync(id);
        using var client = factory.CreateClient();

        using var response = await factory.SendWhileKeyShareLockedAsync(id, () => client.PostSignAsync(token, Typed(legal)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(await factory.SignaturesOfAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-14.9")]
    public async Task A_signed_candidate_sees_the_summary_with_the_download_and_cannot_edit_or_sign_step_2()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        (await factory.SignOkAsync(token, await factory.LegalNameAsync(id))).Dispose();
        using var client = factory.CreateClient();

        var summary = (await client.GetFromJsonAsync<CandidateSummaryResponse>($"{PortalUrl}/{token}/summary"))!;
        using var download = await client.GetAsync(SignedUrl(token));
        using var edit = await PutStepAsync(client, token, "identity", ValidIdentity);
        using var terms = await client.GetAsync($"{PortalUrl}/{token}/agreement");
        using var draft = await client.GetAsync($"{PortalUrl}/{token}/agreement/pdf");

        Assert.Equal(CandidateStatus.ContractSigned, summary.Status);
        Assert.True(summary.HasSignedAgreement);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType!.MediaType);
        Assert.Equal("no-store", download.Headers.CacheControl!.ToString());
        Assert.Equal("locked", await ForbiddenReasonAsync(edit));
        Assert.Equal("no_agreement", await ForbiddenReasonAsync(terms));
        Assert.Equal("no_agreement", await ForbiddenReasonAsync(draft));
    }

    [Fact]
    [Trait("AC", "AC-14.9")]
    public async Task An_unsigned_candidates_summary_has_no_signed_agreement()
    {
        using var admin = await AdminAsync();
        var (_, token) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        using var client = factory.CreateClient();

        var summary = (await client.GetFromJsonAsync<CandidateSummaryResponse>($"{PortalUrl}/{token}/summary"))!;

        Assert.False(summary.HasSignedAgreement);
    }

    [Theory]
    [Trait("AC", "AC-14.9")]
    [InlineData(CandidateStatus.Invited, "no_agreement")]
    [InlineData(CandidateStatus.PendingReview, "no_agreement")]
    [InlineData(CandidateStatus.ContractReady, "no_agreement")]
    [InlineData(CandidateStatus.ReadyForActivation, "no_agreement")]
    [InlineData(CandidateStatus.Rejected, "closed")]
    public async Task The_signed_copy_is_refused_to_a_candidate_who_has_not_signed(CandidateStatus status, string reason)
    {
        using var admin = await AdminAsync();
        var (_, token) = await factory.NewCandidateInAsync(admin, status);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(SignedUrl(token));

        Assert.Equal(reason, await ForbiddenReasonAsync(response));
    }

    [Fact]
    [Trait("AC", "AC-14.9")]
    public async Task The_signed_copy_is_found_by_token_only_and_is_the_candidates_own()
    {
        using var admin = await AdminAsync();
        var (firstId, first) = await factory.ContractReadyAsync(admin);
        var (secondId, second) = await factory.ContractReadyAsync(admin);
        (await factory.SignOkAsync(first, await factory.LegalNameAsync(firstId))).Dispose();
        (await factory.SignOkAsync(second, await factory.LegalNameAsync(secondId))).Dispose();
        using var client = factory.CreateClient();

        var one = await factory.DownloadSignedAsync(first);
        var two = await factory.DownloadSignedAsync(second);
        using var unknown = await client.GetAsync(SignedUrl($"{first}x"));

        Assert.Equal((await factory.SignaturesOfAsync(firstId)).Single().SignedSha256, Sha256(one));
        Assert.Equal((await factory.SignaturesOfAsync(secondId)).Single().SignedSha256, Sha256(two));
        Assert.NotEqual(Sha256(one), Sha256(two));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }
}
