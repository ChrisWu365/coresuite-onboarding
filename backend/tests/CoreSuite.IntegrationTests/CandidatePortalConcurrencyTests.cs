using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Two requests with the same link at the same moment (a double click, two tabs) must not both take effect.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidatePortalConcurrencyTests(ApiFactory factory)
{
    private const int Parallel = 6;

    private async Task<(Guid Id, string Token)> NewCandidateAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        return (created.Candidate.Id, TokenOf(created));
    }

    [Fact]
    public async Task Simultaneous_submissions_submit_exactly_once()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        await CompleteWizardAsync(client, token);

        var responses = await Task.WhenAll(Enumerable.Range(0, Parallel).Select(_ => PostSubmitAsync(client, token)));

        try
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            foreach (var refused in responses.Where(response => response.StatusCode != HttpStatusCode.OK))
            {
                Assert.Equal("locked", await ForbiddenReasonAsync(refused));
            }

            Assert.Equal(CandidateStatus.ContractReady, (await factory.CandidateAsync(id)).Status);
            Assert.Single(await factory.ContractsOfCandidateAsync(id));
            Assert.Equal(
                [
                    CandidateAuditActions.Created, CandidateAuditActions.StepSaved, CandidateAuditActions.StepSaved, CandidateAuditActions.StepSaved, CandidateAuditActions.StepSaved,
                    CandidateAuditActions.DocumentUploaded, CandidateAuditActions.Submitted,
                    CandidateAuditActions.AgreementGenerated,
                ],
                await factory.AuditActionsAsync(id));
        }
        finally
        {
            Array.ForEach(responses, response => response.Dispose());
        }
    }

    [Fact]
    public async Task Simultaneous_uploads_of_one_type_leave_one_row_and_one_file()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var filesBefore = factory.StoredFiles();

        var responses = await Task.WhenAll(Enumerable.Range(0, Parallel)
            .Select(index => PostUploadAsync(client, token, Pdf(1000 + index), DocumentTypeIds.IdDocs, $"passport-{index}.pdf")));

        try
        {
            // Each upload waits for the one before it, so all succeed: the first creates the row, the rest replace it.
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
            var row = Assert.Single(await factory.DocumentsOfAsync(id));
            var added = factory.StoredFiles().Except(filesBefore).ToList();
            Assert.Equal(Path.GetFullPath(factory.StoredPath(row.StorageKey)), Path.GetFullPath(Assert.Single(added)));
            var actions = await factory.AuditActionsAsync(id);
            Assert.Equal(1, actions.Count(action => action == CandidateAuditActions.DocumentUploaded));
            Assert.Equal(Parallel - 1, actions.Count(action => action == CandidateAuditActions.DocumentReplaced));
        }
        finally
        {
            Array.ForEach(responses, response => response.Dispose());
        }
    }

    [Fact]
    public async Task A_new_link_and_a_submission_at_the_same_moment_never_both_take_effect()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        using var client = factory.CreateClient();

        // Whichever request gets the candidate first decides; the other one must see its result. Repeated because
        // the order of two simultaneous requests is not ours to choose.
        for (var round = 0; round < 10; round++)
        {
            var created = await CreateAsync(admin);
            var id = created.Candidate.Id;
            var oldToken = TokenOf(created);
            await factory.CompleteDetailsAsync(id);

            var submitting = PostSubmitAsync(client, oldToken);
            var regenerating = admin.PostAsJsonAsync($"{CandidatesUrl}/{id}/link", new { sendEmail = false });
            using var submit = await submitting;
            using var link = await regenerating;

            var row = await factory.CandidateAsync(id);
            var actions = await factory.AuditActionsAsync(id);
            if (submit.StatusCode == HttpStatusCode.OK)
            {
                // Submitted first: the candidate is at the agreement, where a new link is still wanted, so it replaces the old one.
                Assert.Equal(HttpStatusCode.OK, link.StatusCode);
                Assert.Equal(CandidateStatus.ContractReady, row.Status);
                Assert.NotEqual(LinkToken.Hash(oldToken), row.TokenHash);
                Assert.Equal(
                    [CandidateAuditActions.Created, CandidateAuditActions.Submitted, CandidateAuditActions.AgreementGenerated, CandidateAuditActions.LinkRegenerated],
                    actions);
            }
            else
            {
                // Link replaced first: the old token is dead, so nothing was submitted with it.
                Assert.Equal(HttpStatusCode.NotFound, submit.StatusCode);
                Assert.Equal(HttpStatusCode.OK, link.StatusCode);
                Assert.Equal(CandidateStatus.Invited, row.Status);
                Assert.NotEqual(LinkToken.Hash(oldToken), row.TokenHash);
                Assert.Null(row.SubmittedAt);
                Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.LinkRegenerated], actions);
            }
        }
    }
}
