using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;
using CoreSuite.Modules.Hr.Features.Candidates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PdfSharp.Pdf.IO;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.SigningKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Signing the agreement through the portal: the happy paths and everything the sealed copy and the records must show.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateSignAgreementTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-14.2")]
    [Trait("AC", "AC-14.4")]
    [Trait("AC", "AC-14.8")]
    public async Task A_typed_signature_seals_the_agreement_and_leaves_every_record()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        var legal = await factory.LegalNameAsync(id);
        var unsignedContract = Assert.Single(await factory.ContractsOfCandidateAsync(id));
        var filesBefore = factory.StoredFiles().Count;
        var mailsBefore = factory.EmailSender.Sent.Count;
        using var client = factory.CreateClient();

        using var response = await client.PostSignAsync(token, Typed($"  {legal.ToUpperInvariant()}  "), userAgent: "TestAgent/1.0");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        var body = (await response.Content.ReadFromJsonAsync<SignAgreementResponse>())!;
        Assert.True(body.EmailSent);

        Assert.Equal(CandidateStatus.ContractSigned, (await factory.CandidateAsync(id)).Status);
        var contract = Assert.Single(await factory.ContractsOfCandidateAsync(id));
        Assert.Equal(unsignedContract.Id, contract.Id);
        Assert.Equal(ContractStatus.Signed, contract.Status);
        Assert.NotNull(contract.SignedDocumentId);
        Assert.True(Math.Abs((contract.SignedAt!.Value - body.SignedAt).TotalMilliseconds) < 1);

        var signature = Assert.Single(await factory.SignaturesOfAsync(id));
        Assert.Equal(contract.Id, signature.ContractId);
        Assert.Equal(contract.SignedDocumentId, signature.SignedDocumentId);
        Assert.Equal(Ip, signature.IpAddress);
        Assert.Equal("TestAgent/1.0", signature.UserAgent);
        Assert.True(signature.ConsentGiven);
        Assert.Equal(SignatureMethod.Typed, signature.Method);
        Assert.Equal(legal.ToUpperInvariant(), signature.TypedName);
        Assert.Equal(UnsignedHash(), signature.UnsignedSha256);

        // AC-14.4: the hash of the downloaded copy is the stored one, and it is a real two-page PDF (the page and the certificate).
        var downloaded = await factory.DownloadSignedAsync(token);
        Assert.Equal(signature.SignedSha256, Sha256(downloaded));
        Assert.NotEqual(signature.UnsignedSha256, signature.SignedSha256);
        using (var pdf = PdfReader.Open(new MemoryStream(downloaded), PdfDocumentOpenMode.Import))
        {
            Assert.Equal(2, pdf.PageCount);
        }

        var signed = Assert.Single(await factory.DocumentsOfAsync(id), document => document.Id == contract.SignedDocumentId);
        Assert.Equal(DocumentTypeIds.SignedContracts, signed.DocumentTypeId);
        Assert.Equal(filesBefore + 1, factory.StoredFiles().Count);

        var contractAudit = (await factory.ContractAuditAsync(contract.Id)).Last();
        Assert.Equal(ContractAuditActions.ContractSigned, contractAudit.Action);
        Assert.Equal("Sent", contractAudit.FromStatus);
        Assert.Equal("Signed", contractAudit.ToStatus);
        var candidateAudit = (await factory.AuditLogsAsync(id)).Last();
        Assert.Equal(CandidateAuditActions.AgreementSigned, candidateAudit.Action);
        Assert.Equal("ContractReady", candidateAudit.FromStatus);
        Assert.Equal("ContractSigned", candidateAudit.ToStatus);
        Assert.True(candidateAudit.OccurredAt > contractAudit.OccurredAt);

        var mail = Assert.Single(factory.EmailSender.Sent.Skip(mailsBefore));
        Assert.Equal((await factory.CandidateAsync(id)).Email, mail.To);
        Assert.Equal(EmailTemplateKit.DefaultCompany, mail.Identity);
        Assert.NotNull(mail.Attachment);
        Assert.Equal(signature.SignedSha256, Sha256(mail.Attachment.Content.ToArray()));
    }

    [Fact]
    [Trait("AC", "AC-14.2")]
    public async Task A_drawn_signature_is_sealed_and_recorded_as_drawn()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        using var client = factory.CreateClient();

        using var response = await client.PostSignAsync(token, Drawn());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var signature = Assert.Single(await factory.SignaturesOfAsync(id));
        Assert.Equal(SignatureMethod.Drawn, signature.Method);
        Assert.Null(signature.TypedName);
        Assert.Equal(signature.SignedSha256, Sha256(await factory.DownloadSignedAsync(token)));
    }

    [Fact]
    [Trait("AC", "AC-14.10")]
    [Trait("AC", "AC-14.12")]
    public async Task The_admin_sees_the_signature_the_history_and_downloads_the_signed_pdf()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        var legal = await factory.LegalNameAsync(id);
        (await factory.SignOkAsync(token, legal)).Dispose();

        var detail = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;
        using var content = await admin.GetAsync($"{DocumentsUrl}/{detail.Signature!.SignedDocumentId}/content");
        using var list = await admin.GetAsync($"{CandidatesUrl}?status=ContractSigned");

        Assert.Equal(CandidateStatus.ContractSigned, detail.Status);
        var signature = detail.Signature;
        Assert.EndsWith(" NZDT", signature.SignedAtNz, StringComparison.Ordinal);
        Assert.Equal(Masked.Ip(Ip), signature.IpAddressMasked);
        Assert.Equal(Masked.UserAgent("TestAgent/1.0"), signature.UserAgentMasked);
        Assert.Equal(SignatureMethod.Typed, signature.Method);
        Assert.Equal(UnsignedHash(), signature.UnsignedSha256);
        Assert.Equal(ContractStatus.Signed, detail.Agreement!.Status);
        Assert.Contains(detail.Documents, document => document.Id == signature.SignedDocumentId && document.DocumentTypeCode == "SignedContracts");
        Assert.Contains(detail.History, entry => entry.Action == CandidateAuditActions.AgreementSigned && entry.ToStatus == "ContractSigned");
        Assert.Equal(HttpStatusCode.OK, content.StatusCode);
        Assert.Equal(signature.SignedSha256, Sha256(await content.Content.ReadAsByteArrayAsync()));
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Contains(id.ToString(), await list.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-14.12")]
    public async Task The_admin_endpoints_need_a_sign_in_and_an_unknown_candidate_is_404()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        (await factory.SignOkAsync(token, await factory.LegalNameAsync(id))).Dispose();
        var documentId = (await factory.SignaturesOfAsync(id)).Single().SignedDocumentId;
        using var anonymous = factory.CreateClient();

        using var detail = await anonymous.GetAsync($"{CandidatesUrl}/{id}");
        using var content = await anonymous.GetAsync($"{DocumentsUrl}/{documentId}/content");
        using var unknown = await admin.GetAsync($"{CandidatesUrl}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, content.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-14.8")]
    public async Task A_failed_email_does_not_undo_the_signing()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        var legal = await factory.LegalNameAsync(id);
        using var client = factory.CreateClient();
        factory.EmailSender.BeforeSend = () => throw new InvalidOperationException("The mail server is down.");
        HttpResponseMessage response;
        try
        {
            response = await client.PostSignAsync(token, Typed(legal));
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
        }

        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.False((await response.Content.ReadFromJsonAsync<SignAgreementResponse>())!.EmailSent);
        }

        Assert.Equal(CandidateStatus.ContractSigned, (await factory.CandidateAsync(id)).Status);
        Assert.Single(await factory.SignaturesOfAsync(id));
        Assert.NotEmpty(await factory.DownloadSignedAsync(token));
    }

    [Fact]
    [Trait("AC", "AC-14.8")]
    public async Task The_email_uses_the_editable_agreement_signed_template()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        var mailsBefore = factory.EmailSender.Sent.Count;
        try
        {
            await EmailTemplateKit.SaveOkAsync(admin, Modules.Hr.EmailTemplates.EmailTemplateKey.AgreementSigned, "Signed: {{Name}}", "Your copy is attached, {{Name}}.");

            (await factory.SignOkAsync(token, await factory.LegalNameAsync(id))).Dispose();
        }
        finally
        {
            await EmailTemplateKit.ResetAllAsync(admin);
        }

        var candidate = await factory.CandidateAsync(id);
        var mail = Assert.Single(factory.EmailSender.Sent.Skip(mailsBefore));
        Assert.Equal($"Signed: {candidate.FullName}", mail.Subject);
        Assert.Contains($"Your copy is attached, {candidate.FullName}.", mail.Body, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-14.2")]
    public async Task The_recorded_client_is_normalised_a_mapped_ipv4_address_and_a_long_user_agent_cut_to_512()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        var legal = await factory.LegalNameAsync(id);
        using var client = factory.CreateClient();

        using var response = await client.PostSignAsync(token, Typed(legal), ip: "::ffff:203.0.113.9", userAgent: new string('a', 8000));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var signature = Assert.Single(await factory.SignaturesOfAsync(id));
        Assert.Equal("203.0.113.9", signature.IpAddress);
        Assert.Equal(new string('a', 512), signature.UserAgent);
        Assert.NotEmpty(await factory.DownloadSignedAsync(token));
    }

    [Fact]
    [Trait("AC", "AC-14.7")]
    public async Task A_sealing_failure_is_a_server_error_that_changes_nothing_and_signing_again_works()
    {
        using var admin = await AdminAsync();
        factory.PdfConverter.OutputOverride = System.Text.Encoding.ASCII.GetBytes("%PDF-1.4 this is not a readable pdf");
        (Guid Id, string Token) ready;
        try
        {
            ready = await factory.ContractReadyAsync(admin);
        }
        finally
        {
            factory.PdfConverter.OutputOverride = null;
        }

        var (id, token) = ready;
        var legal = await factory.LegalNameAsync(id);
        var filesBefore = factory.StoredFiles();
        var mailsBefore = factory.EmailSender.Sent.Count;
        using var client = factory.CreateClient();

        using var failed = await client.PostSignAsync(token, Typed(legal));

        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Equal(CandidateStatus.ContractReady, (await factory.CandidateAsync(id)).Status);
        Assert.Equal(ContractStatus.Sent, Assert.Single(await factory.ContractsOfCandidateAsync(id)).Status);
        Assert.Empty(await factory.SignaturesOfAsync(id));
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Equal(mailsBefore, factory.EmailSender.Sent.Count);
        Assert.DoesNotContain(CandidateAuditActions.AgreementSigned, await factory.AuditActionsAsync(id));

        // The unsigned file is replaced by a readable one (data repair, not a status change): the same link signs now.
        await RepointUnsignedPdfAsync(id);
        using var again = await client.PostSignAsync(token, Typed(legal));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Single(await factory.SignaturesOfAsync(id));
    }

    private async Task RepointUnsignedPdfAsync(Guid candidateId)
    {
        var contract = Assert.Single(await factory.ContractsOfCandidateAsync(candidateId));
        await using var scope = factory.Services.CreateAsyncScope();
        var storage = scope.ServiceProvider.GetRequiredService<CoreSuite.SharedKernel.IFileStorageService>();
        await using var content = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(FakePdfConverter.Output));
        var key = await storage.UploadAsync(content, "agreement.pdf", "application/pdf", CancellationToken.None);
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE hr.documents SET storage_key = {key} WHERE id = {contract.UnsignedDocumentId}"));
    }

    [Fact]
    [Trait("AC", "AC-14.11")]
    [Trait("AC", "AC-17.3")]
    public async Task Activating_a_signed_candidate_moves_the_signed_agreement_and_its_pdf_to_the_employee()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractReadyAsync(admin);
        (await factory.SignOkAsync(token, await factory.LegalNameAsync(id))).Dispose();
        var signed = Assert.Single(await factory.ContractsOfCandidateAsync(id));
        (await factory.SignInductionOkAsync(token, id)).Dispose();

        var employee = await ActivateOkAsync(admin, id);

        Assert.Equal(CandidateStatus.Active, (await factory.CandidateAsync(id)).Status);
        var moved = Assert.Single(await factory.ContractsOfCandidateAsync(id));
        Assert.Equal(signed.Id, moved.Id);
        Assert.Equal(employee.Id, moved.EmployeeId);
        Assert.Equal(ContractStatus.Signed, moved.Status);
        Assert.Equal(signed.SignedDocumentId, moved.SignedDocumentId);
        var document = Assert.Single(await factory.DocumentsOfAsync(id), row => row.Id == moved.SignedDocumentId);
        Assert.Equal(employee.Id, document.EmployeeId);
        var listed = Assert.Single((await admin.GetFromJsonAsync<List<Modules.Hr.Features.Contracts.ContractResponse>>(ContractKit.ContractsUrl(employee.Id)))!);
        Assert.Equal(ContractStatus.Signed, listed.Status);
        // The candidate's link still serves the copy they signed.
        Assert.NotEmpty(await factory.DownloadSignedAsync(token));
    }

    [Fact]
    [Trait("AC", "AC-14.6")]
    public async Task The_sign_route_is_limited_by_the_public_write_policy()
    {
        await using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:WritesPerMinute", "3"));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(ClientAddressFilter.RemoteIpHeader, "198.51.100.77");
        for (var i = 0; i < 3; i++)
        {
            using var allowed = await client.PostSignAsync("unknown-token", Typed("Anyone"), ip: "198.51.100.77");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var limited = await client.PostSignAsync("unknown-token", Typed("Anyone"), ip: "198.51.100.77");

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }
}
