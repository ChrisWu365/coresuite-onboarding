using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// A reviewer and the candidate (or two reviewers) acting on one candidate at the same moment. Whichever request
/// gets the row first decides and the other one sees its result: the outcome is always one of the two orders,
/// never a mix. Each race is repeated because the order of two simultaneous requests is not ours to choose.
/// </summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateReviewConcurrencyTests(ApiFactory factory)
{
    private const int Rounds = 10;

    private const string Reason = "Phone number is missing a digit.";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-13.15")]
    public async Task Rejecting_while_the_candidate_submits_ends_in_one_of_the_two_orders()
    {
        using var admin = await AdminAsync();
        using var anonymous = factory.CreateClient();
        for (var round = 0; round < Rounds; round++)
        {
            var (id, token) = await factory.NewCandidateInAsync(admin, CandidateStatus.Invited, wizardComplete: true, requireReview: true);

            var submitting = PostSubmitAsync(anonymous, token);
            var rejecting = PostReviewAsync(admin, id, Reject, new { reason = Reason });
            using var submit = await submitting;
            using var reject = await rejecting;

            // Nothing stops the submission; the rejection works only if the submission was already there.
            Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
            var row = await factory.CandidateAsync(id);
            var actions = await factory.AuditActionsAsync(id);
            string[] submitted = [CandidateAuditActions.Created, CandidateAuditActions.Submitted, CandidateAuditActions.ReviewRequested];
            if (reject.StatusCode == HttpStatusCode.OK)
            {
                Assert.Equal(CandidateStatus.Rejected, row.Status);
                Assert.Equal([.. submitted, CandidateAuditActions.Rejected], actions);
            }
            else
            {
                Assert.Equal(HttpStatusCode.Conflict, reject.StatusCode);
                Assert.Equal(CandidateStatus.PendingReview, row.Status);
                Assert.Equal(submitted, actions);
            }
        }
    }

    [Fact]
    public async Task Requesting_changes_while_the_candidate_submits_ends_in_one_of_the_two_orders()
    {
        using var admin = await AdminAsync();
        using var anonymous = factory.CreateClient();
        for (var round = 0; round < Rounds; round++)
        {
            var (id, token) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview, wizardComplete: true);

            var submitting = PostSubmitAsync(anonymous, token);
            var requesting = PostReviewAsync(admin, id, RequestChanges, new { reason = Reason });
            using var submit = await submitting;
            using var request = await requesting;

            Assert.Equal(HttpStatusCode.OK, request.StatusCode);
            var row = await factory.CandidateAsync(id);
            var actions = await factory.AuditActionsAsync(id);
            if (submit.StatusCode == HttpStatusCode.OK)
            {
                // Changes were requested first, so the link was open again and the candidate resubmitted.
                Assert.Equal(CandidateStatus.PendingReview, row.Status);
                Assert.Null(row.ReviewNote);
                Assert.Equal(
                    [CandidateAuditActions.Created, CandidateAuditActions.ChangesRequested, CandidateAuditActions.Submitted, CandidateAuditActions.ReviewRequested], actions);
            }
            else
            {
                // The submission came first and found the form locked; the request for changes then went through.
                Assert.Equal("locked", await ForbiddenReasonAsync(submit));
                Assert.Equal(CandidateStatus.Invited, row.Status);
                Assert.Equal(Reason, row.ReviewNote);
                Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.ChangesRequested], actions);
            }
        }
    }

    [Fact]
    public async Task Requesting_changes_while_the_candidate_uploads_ends_in_one_of_the_two_orders()
    {
        using var admin = await AdminAsync();
        using var anonymous = factory.CreateClient();
        for (var round = 0; round < Rounds; round++)
        {
            var (id, token) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
            var filesBefore = factory.StoredFiles();

            var uploading = PostUploadAsync(anonymous, token, Pdf(), DocumentTypeIds.IdDocs);
            var requesting = PostReviewAsync(admin, id, RequestChanges, new { reason = Reason });
            using var upload = await uploading;
            using var request = await requesting;

            Assert.Equal(HttpStatusCode.OK, request.StatusCode);
            Assert.Equal(CandidateStatus.Invited, (await factory.CandidateAsync(id)).Status);
            var documents = await factory.DocumentsOfAsync(id);
            var actions = await factory.AuditActionsAsync(id);
            var added = factory.StoredFiles().Except(filesBefore).ToList();
            if (upload.StatusCode == HttpStatusCode.Created)
            {
                // Changes were requested first: the upload was allowed and is complete (row, file, audit entry).
                var row = Assert.Single(documents);
                Assert.Equal(Path.GetFullPath(factory.StoredPath(row.StorageKey)), Path.GetFullPath(Assert.Single(added)));
                Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.ChangesRequested, CandidateAuditActions.DocumentUploaded], actions);
            }
            else
            {
                // The upload came first and found the form locked: no row, no file, no audit entry.
                Assert.Equal("locked", await ForbiddenReasonAsync(upload));
                Assert.Empty(documents);
                Assert.Empty(added);
                Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.ChangesRequested], actions);
            }
        }
    }

    [Fact]
    public async Task Two_reviewers_deciding_at_the_same_moment_make_exactly_one_decision()
    {
        using var admin = await AdminAsync();
        using var secondAdmin = await AdminAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);

            var approving = PostReviewAsync(admin, id, Approve, null);
            var rejecting = PostReviewAsync(secondAdmin, id, Reject, new { reason = Reason });
            using var approve = await approving;
            using var reject = await rejecting;

            var row = await factory.CandidateAsync(id);
            var actions = await factory.AuditActionsAsync(id);
            if (approve.StatusCode == HttpStatusCode.OK)
            {
                Assert.Equal(HttpStatusCode.Conflict, reject.StatusCode);
                Assert.Equal(CandidateStatus.ContractReady, row.Status);
                Assert.Null(row.ReviewNote);
                Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.Approved], actions);
            }
            else
            {
                Assert.Equal(HttpStatusCode.Conflict, approve.StatusCode);
                Assert.Equal(HttpStatusCode.OK, reject.StatusCode);
                Assert.Equal(CandidateStatus.Rejected, row.Status);
                Assert.Equal(Reason, row.ReviewNote);
                Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.Rejected], actions);
            }
        }
    }

    [Fact]
    public async Task Simultaneous_admin_uploads_of_one_type_leave_one_row_and_one_file()
    {
        using var admin = await AdminAsync();
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        var filesBefore = factory.StoredFiles();

        var responses = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(index => PostAdminUploadAsync(admin, id, Pdf(1000 + index), DocumentTypeIds.SignedContracts, $"contract-{index}.pdf")));

        try
        {
            // Each upload waits for the one before it, so all succeed: the first creates the row, the rest replace it.
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
            var row = Assert.Single(await factory.DocumentsOfAsync(id));
            var added = factory.StoredFiles().Except(filesBefore).ToList();
            Assert.Equal(Path.GetFullPath(factory.StoredPath(row.StorageKey)), Path.GetFullPath(Assert.Single(added)));
            var actions = await factory.AuditActionsAsync(id);
            Assert.Equal(1, actions.Count(action => action == CandidateAuditActions.DocumentUploaded));
            Assert.Equal(5, actions.Count(action => action == CandidateAuditActions.DocumentReplaced));
        }
        finally
        {
            Array.ForEach(responses, response => response.Dispose());
        }
    }
}
