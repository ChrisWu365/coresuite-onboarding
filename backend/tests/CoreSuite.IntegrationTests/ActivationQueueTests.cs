using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Dashboard.ActivationQueue;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.DashboardKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The dashboard's "Ready for activation" list: candidates whose induction is signed, oldest first.</summary>
[Collection(SharedApiDefinition.Name)]
public class ActivationQueueTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-17.1")]
    [Trait("AC", "AC-17.14")]
    public async Task Ready_candidates_are_listed_oldest_signature_first_and_leave_the_list_when_activated()
    {
        using var admin = await AdminAsync();
        var (first, _) = await factory.InductedAsync(admin);
        var (second, _) = await factory.InductedAsync(admin);
        var (signedOnly, _) = await factory.ContractSignedAsync(admin);

        var queue = await ActivationQueueAsync(admin);

        Assert.Equal(queue.Items.Count, queue.Count);
        var rows = queue.Items.ToList();
        var firstRow = Assert.Single(rows, row => row.Id == first);
        var secondRow = Assert.Single(rows, row => row.Id == second);
        Assert.DoesNotContain(rows, row => row.Id == signedOnly);
        Assert.True(rows.IndexOf(firstRow) < rows.IndexOf(secondRow));
        Assert.Equal((await factory.CandidateAsync(first)).FullName, firstRow.FullName);
        Assert.Equal((await factory.InductionRowAsync(first))!.SignedAt, firstRow.InductionSignedAt);
        var signed = queue.Items.Where(row => row.InductionSignedAt is not null).ToList();
        Assert.Equal(signed.OrderBy(row => row.InductionSignedAt).Select(row => row.Id), signed.Select(row => row.Id));
        Assert.All(rows, row => Assert.NotEqual(Guid.Empty, row.Id));

        await ActivateOkAsync(admin, first);

        var after = await ActivationQueueAsync(admin);
        Assert.DoesNotContain(after.Items, row => row.Id == first);
        Assert.Contains(after.Items, row => row.Id == second);
        Assert.Equal(queue.Count - 1, after.Count);
        Assert.Equal(CandidateStatus.Active, (await factory.CandidateAsync(first)).Status);
    }

    [Fact]
    [Trait("AC", "AC-17.1")]
    public async Task A_ready_candidate_without_an_induction_row_is_listed_with_no_signed_date_and_placed_by_its_last_change()
    {
        using var admin = await AdminAsync();
        // A candidate a data migration moved to ReadyForActivation has no induction row; built through the entity the same way.
        var id = (await CreateAsync(admin)).Candidate.Id;
        var past = DateTimeOffset.UtcNow.AddDays(-5);
        await ChangeAsync(factory, id, candidate =>
        {
            candidate.Fill(past);
            candidate.Submit(past, hasRightToWorkDocument: true);
            candidate.AgreementGeneratedOnSubmit();
            candidate.SignAgreement();
            candidate.CompleteInduction();
        });
        Assert.Null(await factory.InductionRowAsync(id));
        var (later, _) = await factory.InductedAsync(admin);

        var rows = (await ActivationQueueAsync(admin)).Items.ToList();

        var legacy = Assert.Single(rows, row => row.Id == id);
        Assert.Null(legacy.InductionSignedAt);
        // The last change (just now) is older than the signature of the candidate made after it: the legacy row comes first.
        Assert.True(rows.IndexOf(legacy) < rows.IndexOf(Assert.Single(rows, row => row.Id == later)));
    }

    [Fact]
    [Trait("AC", "AC-17.1")]
    public async Task With_nobody_ready_the_queue_is_empty()
    {
        var queue = await factory.InEmptyDatabaseAsync(db => new ActivationQueueHandler(db).HandleAsync(CancellationToken.None));

        Assert.Equal(0, queue.Count);
        Assert.Empty(queue.Items);
    }
}
