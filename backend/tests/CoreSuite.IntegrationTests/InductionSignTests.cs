using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.UnitTests;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.InductionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.SigningKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Signing the H&amp;S declaration: the happy paths, every record and the PDF it leaves (AC-16.6 to AC-16.9, AC-16.11).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class InductionSignTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static string AllText(byte[] pdf)
    {
        using var document = PdfText.Open(pdf);
        return string.Join(' ', document.Pages.Cast<PdfSharp.Pdf.PdfPage>().Select(PdfText.Text));
    }

    private Task<List<EmailOutboxItem>> JobsOfCandidateAsync(Guid id) =>
        factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().Where(job => job.CandidateId == id).ToListAsync());

    private async Task<byte[]> DownloadAsync(string url, string token)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(url.Replace("{token}", token, StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsByteArrayAsync();
    }

    [Fact]
    [Trait("AC", "AC-16.6")]
    [Trait("AC", "AC-16.7")]
    [Trait("AC", "AC-16.12")]
    public async Task Signing_stores_the_acknowledgement_the_induction_row_the_status_the_audit_row_and_queues_the_email()
    {
        using var admin = await AdminAsync();
        var title = NewTitle();
        var guide = Pdf(5000);
        await MandatoryDocumentAsync(admin, title, pdf: guide);
        var (id, token) = await factory.ContractSignedAsync(admin);
        var legal = await factory.LegalNameAsync(id);
        using var client = factory.CreateClient();
        await factory.CompleteAllAsync(client, token);
        var filesBefore = factory.StoredFiles().Count;
        var before = DateTimeOffset.UtcNow;

        using var response = await client.PostSignInductionAsync(token, TypedDeclaration($"  {legal.ToUpperInvariant()} "), userAgent: "InductionAgent/2.0");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        var body = (await response.Content.ReadFromJsonAsync<SignInductionResponse>())!;
        Assert.InRange(body.SignedAt, before.AddSeconds(-5), DateTimeOffset.UtcNow.AddSeconds(5));
        Assert.Equal(CandidateStatus.ReadyForActivation, (await factory.CandidateAsync(id)).Status);

        var induction = (await factory.InductionRowAsync(id))!;
        Assert.Equal((Ip, "InductionAgent/2.0", SignatureMethod.Typed, legal.ToUpperInvariant()), (induction.IpAddress, induction.UserAgent, induction.Method, induction.TypedName));
        Assert.True(Math.Abs((induction.SignedAt - body.SignedAt).TotalMilliseconds) < 1);
        Assert.EndsWith(" NZDT", induction.SignedAtNz, StringComparison.Ordinal);
        var document = Assert.Single(await factory.DocumentsOfAsync(id), row => row.Id == induction.DocumentId);
        Assert.Equal(DocumentTypeIds.HsAcknowledgements, document.DocumentTypeId);
        Assert.Equal(filesBefore + 1, factory.StoredFiles().Count);

        // AC-16.7: the hash on record is the downloaded file's, and the file shows who, what, when and from where.
        var pdf = await DownloadAsync(AcknowledgementUrl("{token}"), token);
        Assert.Equal(induction.PdfSha256, Sha256(pdf));
        var text = AllText(pdf);
        Assert.Contains(legal, text, StringComparison.Ordinal);
        Assert.Contains((await factory.CandidateAsync(id)).Email, text, StringComparison.Ordinal);
        Assert.Contains($"{title} (version 1)", text, StringComparison.Ordinal);
        Assert.Contains(Sha256(guide), text, StringComparison.Ordinal);
        Assert.Contains("Quiz passed at", text, StringComparison.Ordinal);
        Assert.Contains("after 1 attempt.", text, StringComparison.Ordinal);
        Assert.Contains("I have read and understood the Health and Safety documents above.", text, StringComparison.Ordinal);
        Assert.Contains("food safety and hygiene rules.", text, StringComparison.Ordinal);
        Assert.Contains(induction.SignedAtNz, text, StringComparison.Ordinal);
        Assert.Contains(Ip, text, StringComparison.Ordinal);
        Assert.Contains("InductionAgent/2.0", text, StringComparison.Ordinal);
        Assert.Contains("Typed", text, StringComparison.Ordinal);

        var audit = (await factory.AuditLogsAsync(id)).Last();
        Assert.Equal((CandidateAuditActions.InductionSigned, "ContractSigned", "ReadyForActivation"), (audit.Action, audit.FromStatus, audit.ToStatus));

        // AC-16.12: queued in the same transaction, for the candidate and not an employee.
        var job = Assert.Single(await JobsOfCandidateAsync(id));
        Assert.Equal((EmailOutboxKind.OnboardingComplete, EmailOutboxStatus.Pending, null), (job.Kind, job.Status, job.EmployeeId));
    }

    [Fact]
    [Trait("AC", "AC-16.6")]
    [Trait("AC", "AC-16.7")]
    public async Task A_drawn_signature_is_recorded_as_drawn_and_its_image_is_in_the_pdf()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractSignedAsync(admin);
        using var client = factory.CreateClient();
        await factory.CompleteAllAsync(client, token);

        using var response = await client.PostSignInductionAsync(token, DrawnDeclaration());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var induction = (await factory.InductionRowAsync(id))!;
        Assert.Equal((SignatureMethod.Drawn, null), (induction.Method, induction.TypedName));
        using var pdf = PdfText.Open(await DownloadAsync(AcknowledgementUrl("{token}"), token));
        Assert.Contains(pdf.Pages.Cast<PdfSharp.Pdf.PdfPage>(), PdfText.HasImage);
    }

    [Fact]
    [Trait("AC", "AC-16.7")]
    public async Task A_version_confirmed_as_read_is_shown_as_read_confirmed()
    {
        using var admin = await AdminAsync();
        var title = NewTitle();
        var document = await MandatoryDocumentAsync(admin, title);
        await factory.RemoveQuizAsync(document.Id);
        var (id, token) = await factory.ContractSignedAsync(admin);
        using var signed = await factory.SignInductionOkAsync(token, id);

        var text = AllText(await DownloadAsync(AcknowledgementUrl("{token}"), token));

        Assert.Contains($"{title} (version 1)", text, StringComparison.Ordinal);
        Assert.Contains("Read confirmed at", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-16.9")]
    [Trait("AC", "AC-48.23")]
    public async Task With_no_locked_versions_the_candidate_signs_the_declaration_alone_and_the_pdf_says_so()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractSignedAsync(admin);
        await factory.UnlockAllAsync(id);
        using var client = factory.CreateClient();

        using var response = await client.PostSignInductionAsync(token, TypedDeclaration(await factory.LegalNameAsync(id)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(CandidateStatus.ReadyForActivation, (await factory.CandidateAsync(id)).Status);
        var text = AllText(await DownloadAsync(AcknowledgementUrl("{token}"), token));
        Assert.Contains("No Health and Safety documents were assigned.", text, StringComparison.Ordinal);
        Assert.Contains("No Health and Safety documents were assigned to me. I will follow the site's food safety and hygiene rules.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("I have read", text, StringComparison.Ordinal);
    }
}
