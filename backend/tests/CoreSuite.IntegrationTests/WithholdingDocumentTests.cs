using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 40, AC-31.12: what a file needs depends on the kind of file, decided before storage is read.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class WithholdingDocumentTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static string Content(Guid id) => $"{DocumentsUrl}/{id}/content";

    private static async Task<HttpStatusCode> StatusAsync(HttpClient admin, Guid id, params PermissionKey[] without)
    {
        using var response = await admin.GetWithoutAsync(Content(id), without);
        return response.StatusCode;
    }

    /// <summary>A file row of the given type and owner whose bytes are not in storage, so a read of storage shows as 404 and a refusal as 403.</summary>
    private async Task<Guid> RowAsync(short type, Guid? candidateId = null, Guid? employeeId = null)
    {
        var id = Guid.CreateVersion7();
        await factory.QueryAsync(async db =>
        {
            var document = new Document
            {
                Id = id,
                DocumentTypeId = type,
                CandidateId = candidateId,
                OriginalFileName = "row.pdf",
                ContentType = "application/pdf",
                SizeBytes = 1,
                StorageKey = $"tests/{Guid.NewGuid():N}",
            };
            if (employeeId is { } owner)
            {
                document.AssignToEmployee(owner);
            }

            db.Documents.Add(document);
            return await db.SaveChangesAsync();
        });
        return id;
    }

    [Theory]
    [InlineData("full", HttpStatusCode.OK)]
    [InlineData("no-health", HttpStatusCode.OK)]
    [InlineData("no-personal", HttpStatusCode.Forbidden)]
    [InlineData("no-pay", HttpStatusCode.Forbidden)]
    [InlineData("only-personal", HttpStatusCode.Forbidden)]
    [InlineData("only-pay", HttpStatusCode.Forbidden)]
    [InlineData("nothing", HttpStatusCode.Forbidden)]
    [Trait("AC", "AC-31.12")]
    public async Task An_agreement_needs_sensitive_data_and_pay_whoever_owns_the_file(string name, HttpStatusCode expected)
    {
        var access = Access.Named(name);
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        var employee = await factory.NewEmployeeAsync(admin);
        var contract = await ContractKit.CreateContractOkAsync(admin, employee.Id);

        // The candidate's unsigned agreement, its sealed copy, and a contract's file on an employee: three owners, one rule.
        Assert.True(contract.UnsignedDocument.DocumentTypeId is DocumentTypeIds.EmploymentContracts or DocumentTypeIds.SignedContracts);
        foreach (var id in new[] { worker.AgreementId, worker.SignedAgreementId, contract.UnsignedDocument.Id })
        {
            Assert.Equal(expected, await StatusAsync(admin, id, access.Without));
        }
    }

    [Theory]
    [InlineData("full", HttpStatusCode.OK)]
    [InlineData("no-health", HttpStatusCode.OK)]
    [InlineData("no-pay", HttpStatusCode.OK)]
    [InlineData("only-pay", HttpStatusCode.Forbidden)]
    [InlineData("no-personal", HttpStatusCode.Forbidden)]
    [InlineData("nothing", HttpStatusCode.Forbidden)]
    [Trait("AC", "AC-31.12")]
    public async Task Any_other_file_of_a_candidate_or_an_employee_needs_sensitive_data_read(string name, HttpStatusCode expected)
    {
        var access = Access.Named(name);
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        var employee = await factory.NewEmployeeAsync(admin);
        using var upload = await EmployeeUploadKit.PostEmployeeUploadAsync(admin, employee.Id, Pdf(), DocumentTypeIds.Other);
        var uploaded = (await upload.Content.ReadFromJsonAsync<Modules.Hr.Features.Documents.DocumentResponse>())!;
        // An H&S-type file attached to a person is personal data like the rest: only the unowned H&S documents follow hs.read.
        var hsOnCandidate = await RowAsync(DocumentTypeIds.HsDocs, candidateId: (await CreateAsync(admin)).Candidate.Id);

        // The first two bytes of the answer matter less than the status: rows without a stored file answer 404 once the check passes.
        Assert.Equal(expected, await StatusAsync(admin, worker.ProofId, access.Without));
        Assert.Equal(expected, await StatusAsync(admin, uploaded.Id, access.Without));
        Assert.Equal(expected == HttpStatusCode.OK ? HttpStatusCode.NotFound : expected, await StatusAsync(admin, hsOnCandidate, access.Without));
    }

    [Theory]
    [InlineData("nothing", HttpStatusCode.OK)]
    [InlineData("no-personal", HttpStatusCode.OK)]
    [InlineData("no-pay", HttpStatusCode.OK)]
    [Trait("AC", "AC-31.12")]
    public async Task A_contract_template_file_and_an_hs_document_need_only_their_own_read_permission(string name, HttpStatusCode expected)
    {
        var access = Access.Named(name);
        using var admin = await AdminAsync();
        var template = await ContractTemplateKit.CreateOkAsync(admin);
        var templateFile = (await ContractTemplateKit.GetDetailAsync(admin, template.Id)).Versions[0].DocumentId;
        var hsFile = (await HsDocumentKit.CreateHsOkAsync(admin)).CurrentDocument.Id;

        Assert.Equal(expected, await StatusAsync(admin, templateFile, access.Without));
        Assert.Equal(expected, await StatusAsync(admin, hsFile, access.Without));
        // Each one's own permission is what it needs, not the other's and not the personal ones.
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(admin, templateFile, [.. access.Without, PermissionKey.ContractTemplatesRead]));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(admin, templateFile, [.. access.Without, PermissionKey.HsRead]));
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(admin, hsFile, [.. access.Without, PermissionKey.HsRead]));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(admin, hsFile, [.. access.Without, PermissionKey.ContractTemplatesRead]));
    }

    [Theory]
    [InlineData(new PermissionKey[0], HttpStatusCode.NotFound)]
    [InlineData(new[] { PermissionKey.SensitiveDataRead }, HttpStatusCode.Forbidden)]
    [InlineData(new[] { PermissionKey.PayRead }, HttpStatusCode.Forbidden)]
    [InlineData(new[] { PermissionKey.ContractTemplatesRead }, HttpStatusCode.Forbidden)]
    [InlineData(new[] { PermissionKey.HsRead }, HttpStatusCode.Forbidden)]
    [InlineData(new[] { PermissionKey.HealthRead }, HttpStatusCode.NotFound)]
    [Trait("AC", "AC-31.12")]
    public async Task An_unknown_file_is_404_only_for_a_caller_who_may_read_every_kind_and_403_for_anyone_else(PermissionKey[] without, HttpStatusCode expected)
    {
        using var admin = await AdminAsync();

        Assert.Equal(expected, await StatusAsync(admin, Guid.NewGuid(), without));
    }

    [Fact]
    [Trait("AC", "AC-31.12")]
    public async Task The_check_comes_before_storage_is_read_and_is_the_same_403_the_middleware_writes()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var file = await RowAsync(DocumentTypeIds.Other, candidateId: created.Candidate.Id);

        // The row has no file behind it: with the permission that is a 404 from storage, without it the answer is the refusal.
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(admin, file));
        using var refused = await admin.GetWithoutAsync(Content(file), PermissionKey.SensitiveDataRead);

        Assert.Equal("permission_denied", await ForbiddenReasonAsync(refused));
        Assert.Contains("no-store", refused.Headers.CacheControl!.ToString());
    }
}
