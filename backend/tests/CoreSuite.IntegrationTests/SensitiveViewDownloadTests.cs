using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 41, AC-41.9: downloading a personal file writes an entry with the kind of file, never its name.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SensitiveViewDownloadTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    /// <summary>Downloads a file and returns the entries it added to its owner (the employee when it has one, else the candidate).</summary>
    private async Task<(HttpStatusCode Status, List<CoreSuite.Modules.Hr.SensitiveViews.SensitiveView> Added, Document File, string TypeName)> DownloadAsync(
        HttpClient admin, Guid documentId, Worker worker)
    {
        var (file, typeName) = await factory.QueryAsync(async db =>
            (await db.Documents.AsNoTracking().SingleAsync(row => row.Id == documentId),
             await db.DocumentTypes.AsNoTracking().Where(type => type.Id == db.Documents.Single(row => row.Id == documentId).DocumentTypeId).Select(type => type.Name).SingleAsync()));
        var before = file.EmployeeId is { } employee ? (await factory.ViewsOfEmployeeAsync(employee)).Count : (await factory.ViewsOfCandidateAsync(file.CandidateId ?? worker.CandidateId)).Count;

        using var response = await admin.GetAsync($"{PortalTestKit.DocumentsUrl}/{documentId}/content");
        var all = file.EmployeeId is { } owner ? await factory.ViewsOfEmployeeAsync(owner) : await factory.ViewsOfCandidateAsync(file.CandidateId ?? worker.CandidateId);
        return (response.StatusCode, [.. all.Skip(before)], file, typeName);
    }

    [Fact]
    [Trait("AC", "AC-41.9")]
    public async Task Downloading_a_personal_file_writes_one_entry_with_the_kind_of_file_for_its_owner()
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);

        var (status, added, file, typeName) = await DownloadAsync(admin, worker.ProofId, worker);

        Assert.Equal(HttpStatusCode.OK, status);
        var entry = Assert.Single(added);
        Assert.Equal((typeName, true, false, false, ApiFactory.AdminEmail), (entry.Item, entry.Personal, entry.Health, entry.Pay, entry.ViewerEmail));
        Assert.NotEqual(file.OriginalFileName, entry.Item);
        Assert.Equal(file.EmployeeId is null ? (worker.CandidateId, (Guid?)null) : ((Guid?)null, file.EmployeeId), (entry.CandidateId, entry.EmployeeId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("AC", "AC-41.9")]
    public async Task An_agreement_counts_as_personal_and_pay_signed_or_not(bool signedCopy)
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);

        var (status, added, _, typeName) = await DownloadAsync(admin, signedCopy ? worker.SignedAgreementId : worker.AgreementId, worker);

        Assert.Equal(HttpStatusCode.OK, status);
        var entry = Assert.Single(added);
        Assert.Equal((typeName, true, false, true), (entry.Item, entry.Personal, entry.Health, entry.Pay));
    }

    [Fact]
    [Trait("AC", "AC-41.9")]
    public async Task The_signed_acknowledgement_is_logged_from_both_routes()
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        var acknowledgement = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{worker.CandidateId}"))!.Induction!.DocumentId;

        var (status, added, _, typeName) = await DownloadAsync(admin, acknowledgement, worker);
        var before = (await factory.ViewsOfCandidateAsync(worker.CandidateId)).Count;
        using var route = await admin.GetAsync($"{CandidatesUrl}/{worker.CandidateId}/hs-acknowledgement");
        var viaRoute = (await factory.ViewsOfCandidateAsync(worker.CandidateId)).Skip(before).ToList();

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (status, route.StatusCode));
        Assert.Equal(typeName, Assert.Single(added).Item);
        var entry = Assert.Single(viaRoute);
        Assert.Equal((typeName, true, false, false), (entry.Item, entry.Personal, entry.Health, entry.Pay));
    }

    [Fact]
    [Trait("AC", "AC-41.9")]
    public async Task A_refused_download_writes_no_entry_and_a_file_of_nobody_writes_none_either()
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        var hs = await HsDocumentKit.CreateHsOkAsync(admin);
        var template = await ContractTemplateKit.CreateOkAsync(admin);
        var ownerless = await factory.QueryAsync(async db => new[]
        {
            await db.HsDocumentVersions.AsNoTracking().Where(version => version.HsDocumentId == hs.Id).Select(version => version.DocumentId).FirstAsync(),
            await db.ContractTemplateVersions.AsNoTracking().Where(version => version.ContractTemplateId == template.Id).Select(version => version.DocumentId).FirstAsync(),
        });
        var before = await factory.CountViewsAsync();

        foreach (var id in ownerless)
        {
            using var response = await admin.GetAsync($"{PortalTestKit.DocumentsUrl}/{id}/content");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        using var refused = await admin.GetWithoutAsync($"{PortalTestKit.DocumentsUrl}/{worker.ProofId}/content", PermissionKey.SensitiveDataRead);
        using var refusedAgreement = await admin.GetWithoutAsync($"{PortalTestKit.DocumentsUrl}/{worker.AgreementId}/content", PermissionKey.PayRead);

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (refused.StatusCode, refusedAgreement.StatusCode));
        Assert.Equal(before, await factory.CountViewsAsync());
    }

    [Fact]
    [Trait("AC", "AC-41.11")]
    public async Task When_the_entry_cannot_be_saved_the_file_is_not_returned()
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        var before = await factory.CountViewsAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.TenantDb();
        var handler = ActivatorUtilities.CreateInstance<DownloadDocumentHandler>(
            scope.ServiceProvider, db, FakeMember.All, new SensitiveViewRefusalTests.FakeUser(Guid.NewGuid().ToString(), new string('a', 400)));

        await Assert.ThrowsAsync<DbUpdateException>(() => handler.HandleAsync(worker.ProofId, CancellationToken.None));

        Assert.Equal(before, await factory.CountViewsAsync());
    }
}
