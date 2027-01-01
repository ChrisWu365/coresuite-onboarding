using System.Net;
using System.Text.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A candidate whose link expired asks for a new one (Slice 11).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateLinkResendTests(ApiFactory factory)
{
    private static string ResendUrl(string token) => $"{PortalUrl}/{token}/resend-link";

    private async Task<(Guid Id, string Token, string Email)> ExpiredCandidateAsync(string? email = null)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var address = email ?? UniqueEmail();
        var created = await CreateAsync(admin, address);
        await factory.ExpireLinkAsync(created.Candidate.Id);
        return (created.Candidate.Id, TokenOf(created), address);
    }

    private static Task<HttpResponseMessage> ResendAsync(HttpClient client, string token) => client.PostAsync(ResendUrl(token), content: null);

    private static string LinkIn(string body)
    {
        const string Marker = ApiFactory.SpaOrigin + "/onboard/";
        var start = body.IndexOf(Marker, StringComparison.Ordinal);
        Assert.True(start >= 0, "The email carries no link.");
        var end = start;
        while (end < body.Length && !char.IsWhiteSpace(body[end]))
        {
            end++;
        }

        return body[(start + Marker.Length)..end];
    }

    [Fact]
    [Trait("AC", "AC-11.1")]
    [Trait("AC", "AC-11.2")]
    [Trait("AC", "AC-11.3")]
    [Trait("AC", "AC-11.9")]
    [Trait("AC", "AC-45.21")]
    public async Task An_expired_link_is_replaced_and_emailed_and_only_the_new_link_works()
    {
        var (id, oldToken, email) = await ExpiredCandidateAsync();
        using var client = factory.CreateClient();
        using var expired = await client.GetAsync($"{PortalUrl}/{oldToken}");
        Assert.Equal("expired", await ForbiddenReasonAsync(expired));
        var sentBefore = factory.EmailSender.Sent.Count;
        var before = DateTimeOffset.UtcNow;

        using var response = await ResendAsync(client, oldToken);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl?.NoStore);
        var sent = Assert.Single(factory.EmailSender.Sent.Skip(sentBefore));
        Assert.Equal(email, sent.To);
        Assert.Equal("Your new personal link", sent.Subject);
        Assert.Equal(EmailTemplateKit.DefaultCompany, sent.Identity);
        Assert.Contains("Jane Doe", sent.Body);
        Assert.Contains("The link expires on", sent.Body);
        var newToken = LinkIn(sent.Body);
        var row = await factory.CandidateAsync(id);
        Assert.Equal(LinkToken.Hash(newToken), row.TokenHash);
        Assert.InRange(row.TokenExpiresAt, before.AddDays(7) - TimeSpan.FromSeconds(5), DateTimeOffset.UtcNow.AddDays(7) + TimeSpan.FromSeconds(5));
        Assert.Equal(CandidateStatus.Invited, row.Status);
        Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.LinkResent], await factory.AuditActionsAsync(id));
        var audit = (await factory.AuditLogsAsync(id))[^1];
        Assert.Equal(AuditLog.CandidateActor, audit.Actor);
        Assert.Null(audit.Reason);

        // The old link is dead for open, save and resend; the new one works.
        using var openOld = await client.GetAsync($"{PortalUrl}/{oldToken}");
        using var saveOld = await PutStepAsync(client, oldToken, "identity", ValidIdentity);
        using var resendOld = await ResendAsync(client, oldToken);
        using var openNew = await client.GetAsync($"{PortalUrl}/{newToken}");
        Assert.Equal(HttpStatusCode.NotFound, openOld.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, saveOld.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, resendOld.StatusCode);
        Assert.Equal(HttpStatusCode.OK, openNew.StatusCode);
        Assert.Single(factory.EmailSender.Sent.Skip(sentBefore));
    }

    [Fact]
    [Trait("AC", "AC-11.2")]
    public async Task A_candidate_asked_for_changes_may_also_resend()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        await factory.MoveToAsync(created.Candidate.Id, CandidateStatus.Invited);
        await factory.ExpireLinkAsync(created.Candidate.Id);
        using var client = factory.CreateClient();

        using var response = await ResendAsync(client, TokenOf(created));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(CandidateStatus.Invited, (await factory.CandidateAsync(created.Candidate.Id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-11.4")]
    public async Task A_link_that_has_not_expired_is_refused_with_409_and_nothing_changes()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        var before = await factory.CandidateAsync(created.Candidate.Id);
        var sentBefore = factory.EmailSender.Attempts;
        using var client = factory.CreateClient();

        using var response = await ResendAsync(client, TokenOf(created));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("The current link has not expired yet.", problem.RootElement.GetProperty("errors").GetProperty("token")[0].GetString());
        var after = await factory.CandidateAsync(created.Candidate.Id);
        Assert.Equal(before.TokenHash, after.TokenHash);
        Assert.Equal(before.TokenExpiresAt, after.TokenExpiresAt);
        Assert.Equal(sentBefore, factory.EmailSender.Attempts);
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(created.Candidate.Id));
    }

    [Theory]
    [Trait("AC", "AC-11.5")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("x")]
    [InlineData("%20")]
    public async Task An_unknown_token_gets_404_and_nothing_is_emailed(string token)
    {
        var attempts = factory.EmailSender.Attempts;
        using var client = factory.CreateClient();

        using var response = await ResendAsync(client, token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(attempts, factory.EmailSender.Attempts);
    }

    [Theory]
    [Trait("AC", "AC-11.6")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_rejected_application_is_closed_whether_or_not_the_link_expired(bool expired)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        var token = TokenOf(created);
        await factory.MoveToAsync(created.Candidate.Id, CandidateStatus.Closed);
        if (expired)
        {
            await factory.ExpireLinkAsync(created.Candidate.Id);
        }

        var attempts = factory.EmailSender.Attempts;
        var before = await factory.CandidateAsync(created.Candidate.Id);
        using var client = factory.CreateClient();

        using var resend = await ResendAsync(client, token);
        using var open = await client.GetAsync($"{PortalUrl}/{token}");
        using var summary = await client.GetAsync($"{PortalUrl}/{token}/summary");

        Assert.Equal("closed", await ForbiddenReasonAsync(resend));
        Assert.Equal("closed", await ForbiddenReasonAsync(open));
        Assert.Equal("closed", await ForbiddenReasonAsync(summary));
        Assert.DoesNotContain("Jane", await resend.Content.ReadAsStringAsync());
        Assert.Equal(attempts, factory.EmailSender.Attempts);
        Assert.Equal(before.TokenHash, (await factory.CandidateAsync(created.Candidate.Id)).TokenHash);
    }

    [Theory]
    [Trait("AC", "AC-11.10")]
    [InlineData(CandidateStatus.DetailsSubmitted)]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.ReadyForActivation)]
    public async Task A_finished_candidate_with_an_expired_link_stays_locked_and_gets_no_new_link(CandidateStatus status)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        var token = TokenOf(created);
        await factory.MoveToAsync(created.Candidate.Id, status);
        await factory.ExpireLinkAsync(created.Candidate.Id);
        var attempts = factory.EmailSender.Attempts;
        var hash = (await factory.CandidateAsync(created.Candidate.Id)).TokenHash;
        using var client = factory.CreateClient();

        using var open = await client.GetAsync($"{PortalUrl}/{token}");
        using var resend = await ResendAsync(client, token);
        using var summary = await client.GetAsync($"{PortalUrl}/{token}/summary");

        Assert.Equal("locked", await ForbiddenReasonAsync(open));
        Assert.Equal("locked", await ForbiddenReasonAsync(resend));
        Assert.Equal("locked", await ForbiddenReasonAsync(summary));
        Assert.Equal(attempts, factory.EmailSender.Attempts);
        Assert.Equal(hash, (await factory.CandidateAsync(created.Candidate.Id)).TokenHash);
    }

    [Fact]
    [Trait("AC", "AC-11.7")]
    public async Task When_the_email_cannot_be_sent_the_old_token_is_kept_and_no_audit_row_is_written()
    {
        var (id, token, _) = await ExpiredCandidateAsync($"{RecordingEmailSender.FailingRecipientMarker}-{Guid.NewGuid():N}@example.com");
        var before = await factory.CandidateAsync(id);
        var attempts = factory.EmailSender.Attempts;
        using var client = factory.CreateClient();

        using var response = await ResendAsync(client, token);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("We could not send a new link. Please contact the person who invited you.", problem.RootElement.GetProperty("detail").GetString());
        Assert.Equal(attempts + 1, factory.EmailSender.Attempts);
        var after = await factory.CandidateAsync(id);
        Assert.Equal(before.TokenHash, after.TokenHash);
        Assert.Equal(before.TokenExpiresAt, after.TokenExpiresAt);
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
        // The button works again later: the same old token still reaches the expired answer.
        using var again = await client.GetAsync($"{PortalUrl}/{token}");
        Assert.Equal("expired", await ForbiddenReasonAsync(again));
    }

    [Fact]
    [Trait("AC", "AC-11.7")]
    public async Task When_the_email_limit_of_the_day_is_used_up_the_candidate_is_told_to_try_again_tomorrow()
    {
        var (id, token, _) = await ExpiredCandidateAsync();
        var before = await factory.CandidateAsync(id);
        factory.EmailSender.BeforeSend = () => throw new EmailQuotaExceededException("limit") { Daily = true };
        try
        {
            using var client = factory.CreateClient();
            using var response = await ResendAsync(client, token);

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("email_daily_limit", body, StringComparison.Ordinal);
            Assert.Contains("Please try again tomorrow.", body, StringComparison.Ordinal);
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
        }

        Assert.Equal(before.TokenHash, (await factory.CandidateAsync(id)).TokenHash);
    }

    [Fact]
    [Trait("AC", "AC-11.7")]
    public async Task When_the_mail_service_is_not_configured_the_answer_is_503_and_nothing_rotates()
    {
        var (id, token, _) = await ExpiredCandidateAsync();
        var before = await factory.CandidateAsync(id);
        try
        {
            using var client = factory.CreateClient();
            factory.EmailSender.BeforeSend = () => throw new EmailNotConfiguredException();
            using var response = await ResendAsync(client, token);

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            // The candidate cannot repair the server: not "try again", and nothing about its set-up.
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains("email_failed", body, StringComparison.Ordinal);
            Assert.Contains("Please contact the person who invited you.", body, StringComparison.Ordinal);
            Assert.DoesNotContain("set up", body, StringComparison.Ordinal);
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
        }

        Assert.Equal(before.TokenHash, (await factory.CandidateAsync(id)).TokenHash);
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-11.7")]
    public async Task A_database_timeout_while_the_email_is_prepared_is_a_busy_system_and_not_an_unsent_email()
    {
        var (id, token, _) = await ExpiredCandidateAsync();
        var before = await factory.CandidateAsync(id);
        var attempts = factory.EmailSender.Attempts;
        factory.Faults.Table = "email_templates";
        try
        {
            using var client = factory.CreateClient();
            using var response = await ResendAsync(client, token);

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal("database_busy", JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("reason").GetString());
        }
        finally
        {
            factory.Faults.Table = null;
        }

        Assert.Equal(attempts, factory.EmailSender.Attempts);
        Assert.Equal(before.TokenHash, (await factory.CandidateAsync(id)).TokenHash);
    }
}
