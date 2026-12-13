using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateSummary;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The read-only view a finished candidate gets from the same link (Slice 11).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateSummaryTests(ApiFactory factory)
{
    private static string SummaryUrl(string token) => $"{PortalUrl}/{token}/summary";

    private async Task<(Guid Id, string Token)> SubmittedAsync(HttpClient client)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        var token = TokenOf(created);
        await CompleteWizardAsync(client, token);
        using var submit = await PostSubmitAsync(client, token);
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        return (created.Candidate.Id, token);
    }

    [Fact]
    [Trait("AC", "AC-11.11")]
    [Trait("AC", "AC-11.12")]
    public async Task A_finished_candidate_gets_the_summary_with_masked_values_on_the_wire()
    {
        using var client = factory.CreateClient();
        var (_, token) = await SubmittedAsync(client);

        using var response = await client.GetAsync(SummaryUrl(token));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var raw = await response.Content.ReadAsStringAsync();
        // The raw JSON, not the typed model: the full values must never leave the server.
        Assert.DoesNotContain("049091850", raw);
        Assert.DoesNotContain("49091850", raw);
        Assert.DoesNotContain("49-091-850", raw);
        Assert.DoesNotContain("12-3456-7890123-00", raw);
        Assert.DoesNotContain("1234567890123", raw);
        Assert.DoesNotContain("Peanuts", raw);
        var summary = JsonSerializer.Deserialize<CandidateSummaryResponse>(raw, JsonSerializerOptions.Web)!;
        Assert.Equal("850", summary.IrdNumberLast3);
        Assert.Equal("3000", summary.BankAccountLast4);
        Assert.Equal(new HealthSummary(false, false, true, true, true), summary.Health);
        Assert.Equal(CandidateStatus.ContractReady, summary.Status);
        Assert.NotNull(summary.SubmittedAt);
        Assert.Equal("Jane Doe", summary.FullName);
        Assert.Equal("Site Manager", summary.PositionTitle);
        Assert.Equal("Jane", summary.LegalFirstName);
        Assert.Equal("1 Queen Street, Auckland", summary.Address);
        Assert.Equal(WorkRightsStatus.NzCitizen, summary.WorkRightsStatus);
        Assert.Equal("M", summary.TaxCode);
        Assert.Equal(3.5m, summary.KiwiSaverRate);
        var document = Assert.Single(summary.Documents);
        Assert.Equal("passport.pdf", document.OriginalFileName);
        Assert.Equal("RightToWork", document.DocumentTypeCode);
        // Names and dates only: no id, storage key or link.
        using var json = JsonDocument.Parse(raw);
        Assert.Equal(
            ["documentTypeCode", "originalFileName", "uploadedAt"],
            json.RootElement.GetProperty("documents")[0].EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain("email", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tokenExpiresAt", raw);
    }

    [Theory]
    [Trait("AC", "AC-11.11")]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.ContractReady)]
    [InlineData(CandidateStatus.ReadyForActivation)]
    public async Task The_summary_is_available_in_every_finished_status(CandidateStatus status)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        var token = TokenOf(created);
        await factory.MoveToAsync(created.Candidate.Id, status);
        using var client = factory.CreateClient();

        var summary = await client.GetFromJsonAsync<CandidateSummaryResponse>(SummaryUrl(token));

        Assert.Equal(status, summary!.Status);
    }

    [Fact]
    [Trait("AC", "AC-11.11")]
    public async Task While_the_candidate_can_still_edit_the_summary_is_409_and_shows_nothing()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        using var client = factory.CreateClient();
        await PutStepAsync(client, TokenOf(created), "identity", ValidIdentity);

        using var response = await client.GetAsync(SummaryUrl(TokenOf(created)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Jane", raw);
        Assert.DoesNotContain("Queen Street", raw);
    }

    [Fact]
    [Trait("AC", "AC-11.11")]
    public async Task An_unknown_token_gets_404_on_the_summary()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(SummaryUrl("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-11.13")]
    public async Task A_finished_candidate_still_cannot_save_upload_or_submit()
    {
        using var client = factory.CreateClient();
        var (id, token) = await SubmittedAsync(client);
        var filesBefore = factory.StoredFiles();

        using var upload = await PostUploadAsync(client, token, Pdf(), DocumentTypeIds.IdDocs);
        using var submit = await PostSubmitAsync(client, token);
        using var step = await PutStepAsync(client, token, "identity", Edit(ValidIdentity, ("legalFirstName", "Changed")));
        using var form = await client.GetAsync($"{PortalUrl}/{token}");

        Assert.Equal("locked", await ForbiddenReasonAsync(upload));
        Assert.Equal("locked", await ForbiddenReasonAsync(submit));
        Assert.Equal("locked", await ForbiddenReasonAsync(step));
        Assert.Equal("locked", await ForbiddenReasonAsync(form));
        Assert.Equal("Jane", (await factory.CandidateAsync(id)).LegalFirstName);
        Assert.Equal(filesBefore, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-11.14")]
    public async Task A_candidate_without_wizard_answers_gets_a_summary_with_nulls_and_no_error()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        // A candidate created before slice 10: submitted with the old personal details only, no wizard columns.
        await ChangeAsync(factory, created.Candidate.Id, candidate => candidate.FillAndSubmit(DateTimeOffset.UtcNow));
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE hr.candidates SET legal_first_name = NULL, legal_middle_name = NULL, legal_last_name = NULL, work_rights_status = NULL, visa_expiry_date = NULL, ird_number = NULL, tax_code = NULL, kiwisaver_status = NULL, kiwisaver_rate = NULL, bank_account = NULL, health_declarations = NULL WHERE id = {created.Candidate.Id}"));
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(SummaryUrl(TokenOf(created)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var summary = (await response.Content.ReadFromJsonAsync<CandidateSummaryResponse>())!;
        Assert.Equal("Jane Doe", summary.FullName);
        Assert.Null(summary.IrdNumberLast3);
        Assert.Null(summary.BankAccountLast4);
        Assert.Null(summary.Health);
        Assert.Null(summary.LegalFirstName);
        Assert.Null(summary.WorkRightsStatus);
        Assert.Null(summary.TaxCode);
    }

    [Fact]
    [Trait("AC", "AC-11.15")]
    public async Task The_summary_has_no_download_link_or_document_id()
    {
        using var client = factory.CreateClient();
        var (_, token) = await SubmittedAsync(client);

        var raw = await client.GetStringAsync(SummaryUrl(token));

        Assert.DoesNotContain("/content", raw);
        Assert.DoesNotContain("\"id\"", raw);
        Assert.DoesNotContain("storageKey", raw, StringComparison.OrdinalIgnoreCase);
    }
}
