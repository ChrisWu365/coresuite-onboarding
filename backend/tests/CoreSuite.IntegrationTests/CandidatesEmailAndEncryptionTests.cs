using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;

namespace CoreSuite.IntegrationTests;

/// <summary>Where a candidate's personal information goes: the optional email and the encrypted columns.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidatesEmailAndEncryptionTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<T> QueryAsync<T>(Func<HrDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.TenantDb());
    }

    [Fact]
    public async Task SendEmail_true_emails_the_link_to_the_candidate()
    {
        using var client = await AdminAsync();
        var email = UniqueEmail();

        var link = await CreateAsync(client, email, sendEmail: true);

        Assert.Equal(LinkEmailResult.Sent, link.Email);
        var sent = Assert.Single(factory.EmailSender.Sent, message => message.To == email);
        Assert.Contains(link.SubmissionUrl!, sent.Body);
        Assert.Contains("Jane Doe", sent.Body);
        Assert.NotEmpty(sent.Subject);
    }

    [Fact]
    public async Task SendEmail_false_or_absent_does_not_call_the_sender()
    {
        using var client = await AdminAsync();
        var email = UniqueEmail();
        var other = UniqueEmail();

        var link = await CreateAsync(client, email, sendEmail: false);
        using var withoutFlag = await client.PostAsJsonAsync(CandidatesUrl, new { fullName = "Jane Doe", email = other, positionTitle = "Site Manager", payRate = 25.5m, startDate = CandidatesApiTests.FutureStartDate });

        Assert.Equal(LinkEmailResult.NotRequested, link.Email);
        Assert.Equal(HttpStatusCode.Created, withoutFlag.StatusCode);
        Assert.Equal(LinkEmailResult.NotRequested, (await withoutFlag.Content.ReadFromJsonAsync<CandidateLinkResponse>())!.Email);
        Assert.DoesNotContain(factory.EmailSender.Sent, message => message.To == email || message.To == other);
    }

    [Fact]
    public async Task A_failing_sender_still_creates_the_candidate_and_reports_emailSent_false()
    {
        using var client = await AdminAsync();
        var email = UniqueEmail(RecordingEmailSender.FailingRecipientMarker);
        var attemptsBefore = factory.EmailSender.Attempts;

        var link = await CreateAsync(client, email, sendEmail: true);

        Assert.Equal(LinkEmailResult.Failed, link.Email);
        Assert.True(factory.EmailSender.Attempts > attemptsBefore);
        Assert.NotEmpty(TokenOf(link));
        Assert.DoesNotContain(factory.EmailSender.Sent, message => message.To == email);
        var fetched = await client.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{link.Candidate.Id}");
        Assert.Equal(email, fetched!.Email);
    }

    [Fact]
    public async Task Personal_information_is_stored_as_ciphertext()
    {
        using var client = await AdminAsync();
        var email = UniqueEmail();
        var created = await CreateAsync(client, email);
        var id = created.Candidate.Id;
        await ChangeAsync(factory, id, candidate => candidate.FillAndSubmit(DateTimeOffset.UtcNow));

        // Read around EF Core's value converters: this is what a database dump would show.
        var raw = await QueryAsync(db => db.Database.SqlQuery<string>(
            $"""
            SELECT unnest(ARRAY[email, date_of_birth, phone, address, emergency_contact_name,
                emergency_contact_phone, emergency_contact_relationship]) AS "Value"
            FROM hr.candidates WHERE id = {id}
            """).ToListAsync());
        var plain = new[]
        {
            email, "1990-05-17", Submission.Phone!, Submission.Address!, Submission.EmergencyContactName!,
            Submission.EmergencyContactPhone!, Submission.EmergencyContactRelationship!,
        };

        Assert.Equal(7, raw.Count);
        Assert.Equal(7, raw.Distinct().Count());
        for (var index = 0; index < raw.Count; index++)
        {
            Assert.NotEqual(plain[index], raw[index]);
            Assert.DoesNotContain(plain[index], raw[index]);
            // base64(12-byte nonce + ciphertext + 16-byte tag)
            Assert.Equal(12 + plain[index].Length + 16, Convert.FromBase64String(raw[index]).Length);
        }

        // Name and position stay searchable plain text by design.
        var fullName = await QueryAsync(db => db.Database
            .SqlQuery<string>($"""SELECT full_name AS "Value" FROM hr.candidates WHERE id = {id}""").SingleAsync());
        Assert.Equal("Jane Doe", fullName);
    }

    [Fact]
    public async Task A_rejected_candidates_email_can_be_used_again_and_encrypts_differently()
    {
        // AC-02.36 blocks a second open candidate with one email; a rejected one no longer counts.
        using var client = await AdminAsync();
        var email = UniqueEmail();

        var first = await CreateAsync(client, email);
        await factory.MoveToAsync(first.Candidate.Id, CandidateStatus.Closed);
        var second = await CreateAsync(client, email);

        var ids = new[] { first.Candidate.Id, second.Candidate.Id };
        var raw = await QueryAsync(db => db.Database
            .SqlQuery<string>($"""SELECT email AS "Value" FROM hr.candidates WHERE id = ANY({ids})""").ToListAsync());
        Assert.Equal(2, raw.Distinct().Count());
        Assert.NotEqual(TokenOf(first), TokenOf(second));
    }
}
