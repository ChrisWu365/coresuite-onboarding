using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SubmitCandidate;
using CoreSuite.Modules.Hr.Features.Candidates;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The candidate's journey through the secret link: open the form, upload, submit, and submit again after a review.</summary>
[Collection(SharedApiDefinition.Name)]
public class CandidatePortalFlowTests(ApiFactory factory)
{
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(5);

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    public async Task Create_open_upload_and_submit_ends_in_Submitted_with_an_audit_trail()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin, fullName: "Jane Doe");
        var id = created.Candidate.Id;
        var token = TokenOf(created);
        using var client = factory.CreateClient();

        // 1. The link opens an empty form for the right person.
        using var opened = await client.GetAsync($"{PortalUrl}/{token}");
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        var json = await opened.Content.ReadAsStringAsync();
        var form = JsonSerializer.Deserialize<CandidateFormResponse>(json, JsonSerializerOptions.Web)!;
        Assert.Equal("Jane Doe", form.FullName);
        Assert.Equal("Site Manager", form.PositionTitle);
        Assert.Equal(CandidateStatus.Draft, form.Status);
        Assert.InRange(form.TokenExpiresAt, created.ExpiresAt - TimeSpan.FromMilliseconds(1), created.ExpiresAt + TimeSpan.FromMilliseconds(1));
        Assert.Null(form.DateOfBirth);
        Assert.Null(form.Phone);
        Assert.Null(form.ReviewNote);
        Assert.Empty(form.Documents);
        // The form is for the holder of the link: it reveals neither ids nor the email nor the token hash.
        Assert.DoesNotContain(id.ToString(), json);
        Assert.DoesNotContain(created.Candidate.Email, json);
        Assert.DoesNotContain("tokenHash", json);

        // 2. A document is uploaded and listed with its metadata.
        var document = await UploadAsync(client, token, Pdf(), DocumentTypeIds.IdDocs);
        form = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{token}"))!;
        var listed = Assert.Single(form.Documents);
        Assert.Equal(document.Id, listed.Id);
        Assert.Equal("passport.pdf", listed.OriginalFileName);
        Assert.Equal(document.SizeBytes, listed.SizeBytes);
        Assert.Equal("IdDocs", listed.DocumentTypeCode);

        // 3. Submitting stores the details and locks the form.
        var before = DateTimeOffset.UtcNow;
        using var submitted = await PostSubmitAsync(client, token);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        var result = (await submitted.Content.ReadFromJsonAsync<CandidateSubmittedResponse>())!;
        Assert.Equal(CandidateStatus.Submitted, result.Status);
        Assert.InRange(result.SubmittedAt, before - ClockTolerance, DateTimeOffset.UtcNow + ClockTolerance);

        var row = await factory.CandidateAsync(id);
        Assert.Equal(CandidateStatus.Submitted, row.Status);
        Assert.NotNull(row.SubmittedAt);
        Assert.InRange(row.SubmittedAt.Value, result.SubmittedAt - TimeSpan.FromMilliseconds(1), result.SubmittedAt + TimeSpan.FromMilliseconds(1));
        Assert.Equal(new DateOnly(1990, 5, 17), row.DateOfBirth);
        Assert.Equal("021 555 0100", row.Phone);
        Assert.Equal("1 Queen Street, Auckland", row.Address);
        Assert.Equal("Alex Doe", row.EmergencyContactName);
        Assert.Equal("021 555 0199", row.EmergencyContactPhone);
        Assert.Equal("Partner", row.EmergencyContactRelationship);
        Assert.Equal("locked", await ForbiddenReasonAsync(await client.GetAsync($"{PortalUrl}/{token}")));
        Assert.Equal("locked", await ForbiddenReasonAsync(await PostSubmitAsync(client, token)));

        // 4. The audit trail names the candidate as the actor of the upload and the submission.
        var logs = await factory.QueryAsync(db => db.AuditLogs.AsNoTracking().Where(log => log.EntityId == id)
            .OrderBy(log => log.OccurredAt).ThenBy(log => log.Id).ToListAsync());
        Assert.Equal(
            [CandidateAuditActions.Created, CandidateAuditActions.DocumentUploaded, CandidateAuditActions.Submitted],
            logs.Select(log => log.Action));
        Assert.All(logs.Skip(1), log => Assert.Equal(AuditLog.CandidateActor, log.Actor));
        // The history says which document was uploaded.
        Assert.Equal("IdDocs", logs[1].Reason);
        Assert.Equal("Draft", logs[2].FromStatus);
        Assert.Equal("Submitted", logs[2].ToStatus);

        // 5. The administrator sees the details, the history and the document.
        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;
        Assert.Equal(CandidateStatus.Submitted, detail.Status);
        Assert.Equal("021 555 0100", detail.Phone);
        var shown = Assert.Single(detail.Documents);
        Assert.Equal(document.Id, shown.Id);
        Assert.Equal(DocumentTypeIds.IdDocs, shown.DocumentTypeId);
        Assert.Equal("IdDocs", shown.DocumentTypeCode);
        Assert.Equal("passport.pdf", shown.OriginalFileName);
        Assert.Equal(document.SizeBytes, shown.SizeBytes);
        Assert.Equal(3, detail.History.Count);
    }

    [Fact]
    public async Task Submitting_without_any_document_works()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var client = factory.CreateClient();

        using var response = await PostSubmitAsync(client, TokenOf(created));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(CandidateStatus.Submitted, (await factory.CandidateAsync(created.Candidate.Id)).Status);
        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{created.Candidate.Id}"))!;
        Assert.Empty(detail.Documents);
    }

    [Fact]
    public async Task After_changes_are_requested_the_form_is_prefilled_and_can_be_corrected_and_resubmitted()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var id = created.Candidate.Id;
        var token = TokenOf(created);
        using var client = factory.CreateClient();
        var document = await UploadAsync(client, token, Pdf(), DocumentTypeIds.CandidateDocs);
        using var first = await PostSubmitAsync(client, token);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstSubmittedAt = (await factory.CandidateAsync(id)).SubmittedAt;
        await ChangeAsync(factory, id, candidate =>
        {
            candidate.StartReview();
            candidate.RequestChanges("Phone number is wrong.", DateTimeOffset.UtcNow);
        });

        // The same link works again and shows what was entered, the reviewer's note and the document.
        var form = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{token}"))!;
        Assert.Equal(CandidateStatus.ChangesRequested, form.Status);
        Assert.Equal("Phone number is wrong.", form.ReviewNote);
        Assert.Equal(new DateOnly(1990, 5, 17), form.DateOfBirth);
        Assert.Equal("021 555 0100", form.Phone);
        Assert.Equal("1 Queen Street, Auckland", form.Address);
        Assert.Equal("Alex Doe", form.EmergencyContactName);
        Assert.Equal("021 555 0199", form.EmergencyContactPhone);
        Assert.Equal("Partner", form.EmergencyContactRelationship);
        Assert.Equal(document.Id, Assert.Single(form.Documents).Id);

        var replacement = await UploadAsync(client, token, Pdf(), DocumentTypeIds.CandidateDocs, "corrected.pdf");
        using var second = await PostSubmitAsync(client, token, new
        {
            dateOfBirth = "1990-05-17",
            phone = "  021 555 0111  ",
            address = "1 Queen Street, Auckland",
            emergencyContactName = "Alex Doe",
            emergencyContactPhone = "021 555 0199",
            emergencyContactRelationship = "Partner",
        });

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(document.Id, replacement.Id);
        var row = await factory.CandidateAsync(id);
        Assert.Equal(CandidateStatus.Submitted, row.Status);
        Assert.Equal("021 555 0111", row.Phone);
        Assert.Null(row.ReviewNote);
        Assert.True(row.SubmittedAt > firstSubmittedAt);
        var logs = await factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityId == id && log.Action == CandidateAuditActions.Submitted)
            .OrderBy(log => log.OccurredAt).ThenBy(log => log.Id).ToListAsync());
        Assert.Equal(["Draft", "ChangesRequested"], logs.Select(log => log.FromStatus));
        Assert.All(logs, log => Assert.Equal("Submitted", log.ToStatus));
        var replaced = Assert.Single(await factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityId == id && log.Action == CandidateAuditActions.DocumentReplaced).ToListAsync()));
        Assert.Equal("CandidateDocs", replaced.Reason);
        Assert.Equal(AuditLog.CandidateActor, replaced.Actor);
    }

    [Theory]
    [InlineData("""{ }""", "dateOfBirth", "Date of birth is required.")]
    [InlineData("""{ "dateOfBirth": "2999-01-01" }""", "dateOfBirth", "Date of birth must be in the past.")]
    [InlineData("""{ "dateOfBirth": "1850-01-01" }""", "dateOfBirth", "Date of birth must be within the last 120 years.")]
    [InlineData("""{ "dateOfBirth": "1990-05-17", "phone": "" }""", "phone", "Phone is required.")]
    [InlineData("""{ "dateOfBirth": "1990-05-17", "phone": "   " }""", "phone", "Phone is required.")]
    [InlineData("""{ "dateOfBirth": "1990-05-17" }""", "address", "Address is required.")]
    [InlineData("""{ "dateOfBirth": "1990-05-17" }""", "emergencyContactName", "Emergency contact name is required.")]
    [InlineData("""{ "dateOfBirth": "1990-05-17" }""", "emergencyContactPhone", "Emergency contact phone is required.")]
    [InlineData("""{ "dateOfBirth": "1990-05-17" }""", "emergencyContactRelationship", "Emergency contact relationship is required.")]
    public async Task An_incomplete_or_invalid_submission_returns_400_and_stays_a_draft(string body, string field, string message)
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var client = factory.CreateClient();
        using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");

        using var response = await client.PostAsync($"{PortalUrl}/{TokenOf(created)}/submit", content);

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, field, message);
        var row = await factory.CandidateAsync(created.Candidate.Id);
        Assert.Equal(CandidateStatus.Draft, row.Status);
        Assert.Null(row.SubmittedAt);
        Assert.Null(row.DateOfBirth);
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(created.Candidate.Id));
    }

    [Fact]
    public async Task Over_long_fields_and_a_malformed_date_return_400()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var client = factory.CreateClient();

        using var tooLong = await PostSubmitAsync(client, TokenOf(created), new
        {
            dateOfBirth = "1990-05-17",
            phone = new string('1', 51),
            address = new string('a', 501),
            emergencyContactName = new string('n', 201),
            emergencyContactPhone = new string('2', 51),
            emergencyContactRelationship = new string('r', 101),
        });
        using var malformed = await PostSubmitAsync(client, TokenOf(created), new { dateOfBirth = "17/05/1990" });

        await AssertFieldErrorAsync(tooLong, HttpStatusCode.BadRequest, "phone", "Phone must be at most 50 characters.");
        await AssertFieldErrorAsync(tooLong, HttpStatusCode.BadRequest, "address", "Address must be at most 500 characters.");
        await AssertFieldErrorAsync(tooLong, HttpStatusCode.BadRequest, "emergencyContactName", "Emergency contact name must be at most 200 characters.");
        await AssertFieldErrorAsync(tooLong, HttpStatusCode.BadRequest, "emergencyContactPhone", "Emergency contact phone must be at most 50 characters.");
        await AssertFieldErrorAsync(
            tooLong, HttpStatusCode.BadRequest, "emergencyContactRelationship", "Emergency contact relationship must be at most 100 characters.");
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal(CandidateStatus.Draft, (await factory.CandidateAsync(created.Candidate.Id)).Status);
    }
}
