using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Wizard step 2: the right-to-work status, the visa expiry date and the proof document.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateRightToWorkTests(ApiFactory factory)
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, .. new byte[200]];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. new byte[200]];

    private async Task<(Guid Id, string Token)> NewCandidateAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        return (created.Candidate.Id, TokenOf(created));
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    // The business "today": the New Zealand calendar day, as the server computes it.
    private static DateOnly NzToday() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland")).DateTime);

    [Theory]
    [Trait("AC", "AC-10.9")]
    [InlineData("NzCitizen")]
    [InlineData("AuCitizen")]
    [InlineData("NzResident")]
    public async Task A_status_without_a_visa_is_saved_encrypted_and_needs_no_expiry(string status)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var response = await PutStepAsync(client, token, "right-to-work", new { status });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = await factory.CandidateAsync(id);
        Assert.Equal(Enum.Parse<WorkRightsStatus>(status), row.WorkRightsStatus);
        Assert.Null(row.VisaExpiryDate);
        var raw = await factory.RawColumnsAsync(id);
        Assert.NotNull(raw.WorkRightsStatus);
        Assert.DoesNotContain(status, raw.WorkRightsStatus);
        Assert.Null(raw.VisaExpiryDate);
    }

    [Theory]
    [Trait("AC", "AC-10.9")]
    [InlineData("WorkVisa")]
    [InlineData("StudentVisa")]
    public async Task A_visa_status_needs_an_expiry_of_today_or_later_and_stores_it_encrypted(string status)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var today = NzToday();

        using var missing = await PutStepAsync(client, token, "right-to-work", new { status });
        using var past = await PutStepAsync(client, token, "right-to-work", new { status, visaExpiryDate = Iso(today.AddDays(-1)) });
        using var ok = await PutStepAsync(client, token, "right-to-work", new { status, visaExpiryDate = Iso(today) });

        await AssertFieldErrorAsync(missing, HttpStatusCode.BadRequest, "visaExpiryDate", "Visa expiry date is required.");
        await AssertFieldErrorAsync(past, HttpStatusCode.BadRequest, "visaExpiryDate", "Visa expiry date must be today or later.");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var row = await factory.CandidateAsync(id);
        Assert.Equal(today, row.VisaExpiryDate);
        Assert.DoesNotContain(today.Year.ToString(System.Globalization.CultureInfo.InvariantCulture), (await factory.RawColumnsAsync(id)).VisaExpiryDate!);
    }

    [Fact]
    [Trait("AC", "AC-10.9")]
    public async Task An_expiry_date_with_a_status_that_has_no_visa_and_an_unknown_status_return_400_and_change_nothing()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();

        using var withExpiry = await PutStepAsync(client, token, "right-to-work", new { status = "NzCitizen", visaExpiryDate = Iso(NzToday().AddDays(2)) });
        using var unknown = await PutStepAsync(client, token, "right-to-work", new { status = "Tourist" });
        using var number = await PutStepAsync(client, token, "right-to-work", new { status = 99 });
        using var absent = await PutStepAsync(client, token, "right-to-work", new { });

        await AssertFieldErrorAsync(withExpiry, HttpStatusCode.BadRequest, "visaExpiryDate", "A visa expiry date applies only to work and student visas.");
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, number.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, absent.StatusCode);
        Assert.Null((await factory.CandidateAsync(id)).WorkRightsStatus);
    }

    [Theory]
    [Trait("AC", "AC-10.10")]
    [InlineData("passport.pdf", "application/pdf", "pdf", "application/pdf")]
    [InlineData("licence.jpg", "image/jpeg", "jpeg", "image/jpeg")]
    [InlineData("licence.JPEG", "image/jpeg", "jpeg", "image/jpeg")]
    [InlineData("visa.png", "image/png", "png", "image/png")]
    public async Task The_proof_may_be_a_pdf_jpeg_or_png_stored_encrypted_with_its_own_content_type(
        string fileName, string declared, string kind, string stored)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var content = kind switch { "pdf" => Pdf(), "jpeg" => Jpeg, _ => Png };
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

        using var response = await PostUploadAsync(client, token, content, DocumentTypeIds.RightToWork, fileName, declared);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var row = Assert.Single(await factory.DocumentsOfAsync(id));
        Assert.Equal(DocumentTypeIds.RightToWork, row.DocumentTypeId);
        Assert.Equal(stored, row.ContentType);
        Assert.NotEqual(content, await File.ReadAllBytesAsync(factory.StoredPath(row.StorageKey)));
        // HR downloads it as what it is (a photo opens as an image, not as a PDF).
        using var download = await admin.GetAsync($"{DocumentsUrl}/{row.Id}/content");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(stored, download.Content.Headers.ContentType!.MediaType);
        Assert.Equal(content, await download.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    [Trait("AC", "AC-10.10")]
    public async Task A_second_proof_replaces_the_first_and_removes_its_file()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var first = await UploadAsync(client, token, Jpeg, DocumentTypeIds.RightToWork, "first.jpg", "image/jpeg");
        var firstKey = Assert.Single(await factory.DocumentsOfAsync(id)).StorageKey;
        using var replaced = await PostUploadAsync(client, token, Png, DocumentTypeIds.RightToWork, "second.png", "image/png");

        Assert.Equal(HttpStatusCode.Created, replaced.StatusCode);
        var row = Assert.Single(await factory.DocumentsOfAsync(id));
        Assert.Equal(first.Id, row.Id);
        Assert.Equal("image/png", row.ContentType);
        Assert.Equal("second.png", row.OriginalFileName);
        Assert.False(File.Exists(factory.StoredPath(firstKey)));
        Assert.Equal(
            [CandidateAuditActions.Created, CandidateAuditActions.DocumentUploaded, CandidateAuditActions.DocumentReplaced],
            await factory.AuditActionsAsync(id));
    }

    [Theory]
    [Trait("AC", "AC-10.10")]
    [InlineData("passport.gif", "image/gif", "png")]
    [InlineData("passport.png", "image/jpeg", "png")]
    [InlineData("passport.jpg", "image/jpeg", "png")]
    [InlineData("passport.png", "image/png", "text")]
    [InlineData("passport.pdf", "application/pdf", "text")]
    [InlineData("passport.exe", "application/octet-stream", "png")]
    public async Task Any_other_format_returns_400_and_stores_nothing(string fileName, string declared, string kind)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var filesBefore = factory.StoredFiles();
        var content = kind == "png" ? Png : System.Text.Encoding.ASCII.GetBytes("<html>not a document</html>");

        using var response = await PostUploadAsync(client, token, content, DocumentTypeIds.RightToWork, fileName, declared);

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "file", "File must be a PDF, JPEG or PNG.");
        Assert.Empty(await factory.DocumentsOfAsync(id));
        Assert.Equal(filesBefore, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-10.10")]
    public async Task Other_document_types_stay_pdf_only_and_a_ten_megabyte_proof_is_the_limit()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var big = new byte[(10 * 1024 * 1024) + 1];
        Png.CopyTo(big, 0);

        using var imageAsId = await PostUploadAsync(client, token, Png, DocumentTypeIds.IdDocs, "id.png", "image/png");
        using var tooBig = await PostUploadAsync(client, token, big, DocumentTypeIds.RightToWork, "big.png", "image/png");

        await AssertFieldErrorAsync(imageAsId, HttpStatusCode.BadRequest, "file", "File must be a PDF.");
        await AssertFieldErrorAsync(tooBig, HttpStatusCode.BadRequest, "file", "File must be at most 10 MB.");
        Assert.Empty(await factory.DocumentsOfAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-10.5")]
    [Trait("AC", "AC-10.10")]
    public async Task The_form_lists_the_proof_and_the_right_to_work_step_is_complete_only_with_it()
    {
        var (_, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        using var saved = await PutStepAsync(client, token, "right-to-work", new { status = "NzCitizen" });
        Assert.Empty((await saved.Content.ReadFromJsonAsync<StepSavedResponse>())!.CompletedSteps);

        await UploadAsync(client, token, Jpeg, DocumentTypeIds.RightToWork, "p.jpg", "image/jpeg");
        var form = (await client.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{token}"))!;

        Assert.Equal([OnboardingStep.RightToWork], form.CompletedSteps);
        Assert.Equal(WorkRightsStatus.NzCitizen, form.Onboarding.WorkRightsStatus);
        Assert.Equal("RightToWork", Assert.Single(form.Documents).DocumentTypeCode);
    }
}
