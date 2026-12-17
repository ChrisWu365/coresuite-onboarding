using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>An update or bulk action of one tenant never changes, locks or waits for a row of another (AC-29.20).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantLockTests(ApiFactory factory)
{
    // Every table whose rows a handler locks, so a request that locked a row of B by mistake would wait.
    private static readonly string[] LockedTables =
    [
        "sites", "employees", "employee_sites", "candidates", "email_outbox", "hs_documents", "hs_acknowledgements", "hs_links",
        "contracts", "contract_templates", "email_templates",
    ];

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    [Fact]
    [Trait("AC", "AC-29.20")]
    public async Task Requests_of_one_tenant_do_not_wait_while_another_tenant_holds_every_lock_it_has()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        // Every request has records of its own, made before the locks are taken, so none depends on another's outcome.
        var requests = await PrepareRequestsAsync(a.Admin);
        await using var held = await HeldLocks.TakeAsync(Connection, $"tenant_id = '{b.TenantId}'", LockedTables);

        // "To everyone" queues a link email for every employee of A, which collides with the failed jobs the retry takes back: it goes last.
        foreach (var batch in requests.GroupBy(request => request.Alone).OrderBy(group => group.Key))
        {
            var started = batch.Select(request => (request.Name, request.Expected, Task: request.Send())).ToList();
            foreach (var (name, expected, task) in started)
            {
                await BlockedRequest.WaitAsync(task, Patience);
                Assert.True(task.IsCompleted, $"'{name}' of tenant A waited for a lock held on a row of tenant B.");
                using var response = await task;
                Assert.True(response.StatusCode == expected, $"'{name}' answered {(int)response.StatusCode}, expected {(int)expected}.");
            }
        }

        await held.ReleaseAsync();
        // The assignments queued link emails.
        await factory.DrainOutboxAsync();
    }

    private async Task<List<(string Name, HttpStatusCode Expected, Func<Task<HttpResponseMessage>> Send, bool Alone)>> PrepareRequestsAsync(HttpClient admin)
    {
        var renamed = await admin.NewSiteAsync();
        var assignSite = await admin.NewSiteAsync();
        var assignee = await factory.NewEmployeeAsync(admin);
        var closing = await admin.NewSiteAsync();
        var worker = await factory.NewEmployeeAsync(admin);
        await EmployeeSiteKit.AssignOkAsync(admin, worker.Id, closing.Id);
        var updated = await factory.NewEmployeeAsync(admin);
        var failedFor = await factory.NewEmployeeAsync(admin);
        await factory.AddJobAsync(failedFor.Id, EmailOutboxStatus.Failed, DateTimeOffset.UtcNow);
        var publishing = await HsDocumentKit.CreateHsOkAsync(admin);
        var assigning = await HsDocumentKit.CreateHsOkAsync(admin);
        var assigned = await factory.NewEmployeeAsync(admin);
        var assigningAll = await HsDocumentKit.CreateHsOkAsync(admin);
        var template = await ContractTemplateKit.CreateOkAsync(admin);
        var contractHolder = await factory.NewEmployeeAsync(admin);
        var contract = await ContractKit.CreateContractOkAsync(admin, contractHolder.Id);
        var (candidateId, _) = await factory.NewCandidateInAsync(admin, CandidateStatus.PendingReview);
        var linked = await factory.NewEmployeeAsync(admin);
        var emailed = await factory.NewEmployeeAsync(admin);

        return
        [
            ("rename a site", HttpStatusCode.OK, () => admin.PutAsJsonAsync($"/api/admin/sites/{renamed.Id}", new { name = $"Renamed {Guid.NewGuid():N}", address = "" }), false),
            ("assign a site", HttpStatusCode.Created, () => EmployeeSiteKit.AssignAsync(admin, assignee.Id, EmployeeSiteKit.AssignBody(assignSite.Id, "2025-05-01")), false),
            ("deactivate a site and end its assignments", HttpStatusCode.OK, () => EmployeeSiteKit.SetActiveAsync(admin, closing.Id, false, endActiveAssignments: true), false),
            ("update an employee", HttpStatusCode.OK, () => EmployeeTestKit.PutAsync(admin, updated.Id, EmployeeTestKit.ValidUpdate()), false),
            ("retry every failed email", HttpStatusCode.OK, () => admin.PostAsync("/api/admin/email-outbox/retry-failed", null), false),
            ("publish an H&S version", HttpStatusCode.OK, () => HsDocumentKit.PublishAsync(admin, publishing.Id, PortalTestKit.Pdf()), false),
            ("assign an H&S document to chosen employees", HttpStatusCode.OK, () => HsDocumentKit.AssignHsAsync(admin, assigning.Id, new { employeeIds = new[] { assigned.Id } }), false),
            ("assign an H&S document to everyone", HttpStatusCode.OK, () => HsDocumentKit.AssignHsAsync(admin, assigningAll.Id, new { all = true }), true),
            ("publish a contract template version", HttpStatusCode.OK, () => ContractTemplateKit.PublishAsync(admin, template.Id, ContractTemplateKit.Docx("lock")), false),
            ("cancel a contract", HttpStatusCode.OK, () => ContractKit.CancelAsync(admin, contract.Id), false),
            ("review a candidate", HttpStatusCode.OK, () => ReviewTestKit.PostReviewAsync(admin, candidateId, ReviewTestKit.RequestChanges, ReviewTestKit.BodyFor(ReviewTestKit.RequestChanges)), false),
            ("copy an H&S link", HttpStatusCode.OK, () => admin.PostAsync(OutboxKit.LinkUrl(linked.Id), null), false),
            ("email an H&S link", HttpStatusCode.Accepted, () => admin.PostAsync(OutboxKit.EmailUrl(emailed.Id), null), false),
        ];
    }

    [Fact]
    [Trait("AC", "AC-29.20")]
    [Trait("AC", "AC-29.17")]
    public async Task A_request_naming_an_employee_of_another_tenant_is_answered_without_waiting_for_that_tenants_locks()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var document = await HsDocumentKit.CreateHsOkAsync(a.Admin);
        await using var held = await HeldLocks.TakeAsync(Connection, $"tenant_id = '{b.TenantId}'", LockedTables);

        // The employees of the body are locked by their ids in raw SQL: B's row must not be the one it waits for.
        var foreign = HsDocumentKit.AssignHsAsync(a.Admin, document.Id, new { employeeIds = new[] { b.EmployeeId } });
        var unknown = HsDocumentKit.AssignHsAsync(a.Admin, document.Id, new { employeeIds = new[] { Guid.NewGuid() } });
        await BlockedRequest.WaitAsync(Task.WhenAll(foreign, unknown), Patience);

        Assert.True(foreign.IsCompleted, "A's request naming B's employee waited for a lock held on B's row.");
        using var foreignResponse = await foreign;
        using var unknownResponse = await unknown;
        Assert.Equal(unknownResponse.StatusCode, foreignResponse.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, foreignResponse.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-29.20")]
    public async Task The_same_address_in_two_tenants_takes_two_advisory_locks_and_in_one_tenant_the_same_one()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var email = CandidatesApiTests.UniqueEmail("advisory");

        await using (var heldByB = await HeldLocks.TakeAdvisoryAsync(Connection, $"{b.TenantId}:{email}"))
        {
            var other = CandidatesApiTests.CreateAsync(a.Admin, email);
            await BlockedRequest.WaitAsync(other, Patience);
            Assert.True(other.IsCompleted, "A's request waited for B's lock on the same address.");
            await other;
        }

        var again = CandidatesApiTests.UniqueEmail("advisory");
        await using var heldByA = await HeldLocks.TakeAdvisoryAsync(Connection, $"{DefaultTenant.Id}:{again}");
        var same = CandidatesApiTests.CreateAsync(a.Admin, again);
        await BlockedRequest.WaitAsync(same, TimeSpan.FromSeconds(2));
        Assert.False(same.IsCompleted, "A's lock of its own address did not make a request for it wait.");
        await heldByA.ReleaseAsync();
        Assert.NotEqual(Guid.Empty, (await same.WaitAsync(Patience)).Candidate.Id);
    }

    private string Connection => factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default")!;
}
