using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.TestSupport;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.InductionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What the declaration refuses, what a failure leaves behind and how concurrent signings behave (AC-16.8, AC-16.10, AC-16.11).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class InductionSignRefusalTests(ApiFactory factory) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    // The completion emails these tests queue are sent here, so the next test's drain does not meet them.
    public Task DisposeAsync() => factory.DrainOutboxAsync();

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private Task<List<EmailOutboxItem>> JobsOfCandidateAsync(Guid id) =>
        factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().Where(job => job.CandidateId == id).ToListAsync());

    [Fact]
    [Trait("AC", "AC-16.8")]
    public async Task Signing_before_every_version_is_completed_is_refused_and_changes_nothing()
    {
        using var admin = await AdminAsync();
        await MandatoryDocumentAsync(admin, NewTitle());
        var (id, token) = await factory.ContractSignedAsync(admin);
        using var client = factory.CreateClient();
        var files = factory.StoredFiles();

        using var none = await client.PostSignInductionAsync(token, TypedDeclaration(await factory.LegalNameAsync(id)));
        var first = (await client.GetInductionAsync(token)).Items[0];
        await factory.CompleteItemAsync(client, token, first);
        using var some = await client.PostSignInductionAsync(token, TypedDeclaration(await factory.LegalNameAsync(id)));

        foreach (var refused in new[] { none, some })
        {
            await AssertFieldErrorAsync(refused, HttpStatusCode.BadRequest, "induction", "Complete every Health and Safety document before signing the declaration.");
        }

        Assert.Equal(CandidateStatus.ContractSigned, (await factory.CandidateAsync(id)).Status);
        Assert.Equal(0, await factory.InductionCountAsync(id));
        Assert.Equal(files, factory.StoredFiles());
        Assert.Empty(await JobsOfCandidateAsync(id));
    }

    [Theory]
    [Trait("AC", "AC-16.8")]
    [InlineData("declaration", "declarationAccepted")]
    [InlineData("neither", "signature")]
    [InlineData("both", "signature")]
    [InlineData("mismatch", "typedSignature")]
    [InlineData("not-png", "drawnSignaturePng")]
    public async Task A_missing_declaration_or_an_invalid_signature_is_refused_and_changes_nothing(string kind, string field)
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractSignedAsync(admin);
        var legal = await factory.LegalNameAsync(id);
        using var client = factory.CreateClient();
        await factory.CompleteAllAsync(client, token);
        var files = factory.StoredFiles();
        object body = kind switch
        {
            "declaration" => TypedDeclaration(legal, accepted: false),
            "neither" => new { declarationAccepted = true },
            "both" => new { declarationAccepted = true, typedSignature = legal, drawnSignaturePng = Convert.ToBase64String(PngKit.Png(60, 30, stroke: true)) },
            "mismatch" => TypedDeclaration("Somebody Else"),
            _ => new { declarationAccepted = true, drawnSignaturePng = Convert.ToBase64String("hello"u8.ToArray()) },
        };

        using var response = await client.PostSignInductionAsync(token, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains($"\"{field}\"", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(CandidateStatus.ContractSigned, (await factory.CandidateAsync(id)).Status);
        Assert.Equal(0, await factory.InductionCountAsync(id));
        Assert.Equal(files, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-16.11")]
    public async Task A_failure_while_building_the_pdf_is_a_server_error_that_changes_nothing_and_signing_again_works()
    {
        using var admin = await AdminAsync();
        var title = NewTitle();
        await MandatoryDocumentAsync(admin, title);
        var (id, token) = await factory.ContractSignedAsync(admin);
        using var client = factory.CreateClient();
        await factory.CompleteAllAsync(client, token);
        var versionId = (await client.GetInductionAsync(token)).Items.Single(item => item.Title == title).VersionId;
        var documentId = (await factory.QueryAsync(db => db.HsDocumentVersions.AsNoTracking().SingleAsync(version => version.Id == versionId))).DocumentId;
        var storageKey = (await factory.QueryAsync(db => db.Documents.AsNoTracking().SingleAsync(document => document.Id == documentId))).StorageKey;
        var path = factory.StoredPath(storageKey);
        var hidden = $"{path}.hidden";
        var files = factory.StoredFiles().Count;
        var legal = await factory.LegalNameAsync(id);

        // A locked H&S file that cannot be read makes the hash, and so the PDF, impossible: it fails before anything is stored.
        File.Move(path, hidden);
        HttpResponseMessage failed;
        try
        {
            failed = await client.PostSignInductionAsync(token, TypedDeclaration(legal));
        }
        finally
        {
            File.Move(hidden, path);
        }

        using (failed)
        {
            Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        }

        Assert.Equal(CandidateStatus.ContractSigned, (await factory.CandidateAsync(id)).Status);
        Assert.Equal(0, await factory.InductionCountAsync(id));
        Assert.Equal(files, factory.StoredFiles().Count);
        Assert.Empty(await JobsOfCandidateAsync(id));
        using var again = await client.PostSignInductionAsync(token, TypedDeclaration(legal));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-16.10")]
    public async Task Simultaneous_signings_sign_exactly_once()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractSignedAsync(admin);
        var legal = await factory.LegalNameAsync(id);
        using var client = factory.CreateClient();
        await factory.CompleteAllAsync(client, token);
        var files = factory.StoredFiles().Count;

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => client.PostSignInductionAsync(token, TypedDeclaration(legal))));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal("no_induction", await ForbiddenReasonAsync(refused));
        }

        Assert.Equal(1, await factory.InductionCountAsync(id));
        Assert.Equal(files + 1, factory.StoredFiles().Count);
        Assert.Single(await JobsOfCandidateAsync(id));
        Assert.Single(await factory.AuditActionsAsync(id), action => action == CandidateAuditActions.InductionSigned);
    }

    [Fact]
    [Trait("AC", "AC-16.10")]
    public async Task A_signing_waits_for_the_candidates_row_lock_and_then_signs()
    {
        using var admin = await AdminAsync();
        var (id, token) = await factory.ContractSignedAsync(admin);
        var legal = await factory.LegalNameAsync(id);
        using var client = factory.CreateClient();
        await factory.CompleteAllAsync(client, token);

        // FOR KEY SHARE: the signing updates the locked row (its status), and a stronger lock would also stop that update.
        using var response = await factory.SendWhileKeyShareLockedAsync(id, () => client.PostSignInductionAsync(token, TypedDeclaration(legal)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, await factory.InductionCountAsync(id));
    }
}
