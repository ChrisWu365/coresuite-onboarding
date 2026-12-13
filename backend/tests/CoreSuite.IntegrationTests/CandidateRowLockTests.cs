using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The admin handlers that change a candidate take its row lock before they read it. Each test holds that lock
/// in its own transaction, in which it also makes the change the request depends on, and leaves it uncommitted:
/// the request must wait, and once the transaction commits it must act on the committed status. A handler that
/// read the candidate without the lock would see the earlier status and refuse with 409 straight away, so these
/// tests fail when the lock is missing, whatever the timing.
/// </summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateRowLockTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    public async Task Approving_waits_for_the_row_lock_and_then_acts_on_the_committed_status()
    {
        using var admin = await AdminAsync();
        // An invited candidate cannot be approved; the details are submitted inside the transaction that holds the lock.
        var id = (await CandidatesApiTests.CreateAsync(admin, requireReview: true)).Candidate.Id;

        using var response = await factory.SendWhileRowIsLockedAsync(
            id, candidate => candidate.FillAndSubmit(DateTimeOffset.UtcNow), () => PostReviewAsync(admin, id, Approve, null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(CandidateStatus.ContractReady, (await factory.CandidateAsync(id)).Status);
        var approval = (await factory.AuditLogsAsync(id))[^1];
        Assert.Equal(CandidateAuditActions.Approved, approval.Action);
        Assert.Equal(nameof(CandidateStatus.PendingReview), approval.FromStatus);
        Assert.Equal(nameof(CandidateStatus.ContractReady), approval.ToStatus);
    }

    [Fact]
    public async Task An_admin_upload_waits_for_the_row_lock_and_then_acts_on_the_committed_status()
    {
        using var admin = await AdminAsync();
        // A draft accepts no admin documents; the candidate is submitted inside the transaction that holds the lock.
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.Invited);
        var filesBefore = factory.StoredFiles();

        using var response = await factory.SendWhileRowIsLockedAsync(
            id,
            candidate => candidate.FillAndSubmit(DateTimeOffset.UtcNow),
            () => PostAdminUploadAsync(admin, id, Pdf(), DocumentTypeIds.SignedContracts));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var row = Assert.Single(await factory.DocumentsOfAsync(id));
        var added = factory.StoredFiles().Except(filesBefore).ToList();
        Assert.Equal(Path.GetFullPath(factory.StoredPath(row.StorageKey)), Path.GetFullPath(Assert.Single(added)));
        Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.DocumentUploaded], await factory.AuditActionsAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-17.7")]
    public async Task Activating_waits_for_the_row_lock_and_then_acts_on_the_committed_status()
    {
        using var admin = await AdminAsync();
        // Only a candidate ready for activation activates; that status is reached inside the transaction that holds the lock
        // (a candidate in ContractSigned completes its induction there).
        var (id, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.ContractSigned);

        using var response = await factory.SendWhileRowIsLockedAsync(
            id, candidate => candidate.CompleteInduction(), () => PostActivateAsync(admin, id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var employee = Assert.Single(await factory.EmployeesOfAsync(id));
        var stored = await factory.CandidateAsync(id);
        Assert.Equal(CandidateStatus.Active, stored.Status);
        Assert.Equal(employee.Id, stored.ConvertedEmployeeId);
        Assert.Equal([CandidateAuditActions.Created, CandidateAuditActions.Activated], await factory.AuditActionsAsync(id));
    }
}
