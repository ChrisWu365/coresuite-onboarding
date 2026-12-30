using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static CoreSuite.IntegrationTests.InductionKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The row locks of an activation and the order they are taken in (AC-62.11, 62.16, AC-17.7).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class BulkActivationWaitTests(ApiFactory factory) : IAsyncLifetime, IDisposable
{
    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => factory.EmptyEmailOutboxAsync();

    public void Dispose()
    {
        factory.ActivationFaults.Reset();
        factory.ActivationLimits = new();
        GC.SuppressFinalize(this);
    }

    private Task<HeldLocks> HoldAsync(string sql) => HeldLocks.TakeSqlAsync(factory.OwnerConnectionString, sql);

    private static async Task StillWaitingAsync(Task request)
    {
        await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
        Assert.False(request.IsCompleted, "The request did not wait.");
    }

    private async Task WaitForDocumentWaitersAsync(int count, Task request)
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' "
            + "AND query LIKE '%hs_documents%' AND pid <> pg_backend_pid()", connection);
        var watch = Stopwatch.StartNew();
        while ((long)(await command.ExecuteScalarAsync())! < count)
        {
            Assert.False(request.IsCompleted, "A request ended without waiting.");
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"Fewer than {count} requests wait for a document.");
            await Task.Delay(TimeSpan.FromMilliseconds(20));
        }
    }

    [Fact]
    [Trait("AC", "AC-62.11")]
    public async Task A_held_candidate_is_busy_after_3_seconds_and_the_others_are_activated()
    {
        using var company = await factory.CompanyAsync();
        using var working = company.Enter();
        var ids = await factory.SeedReadyAsync(new("Ann Held"), new("Bea Free"));
        // KEY SHARE conflicts only with FOR UPDATE, so only the activation's own lock can make it wait.
        await using var held = await HoldAsync($"SELECT id FROM hr.candidates WHERE id = '{ids[0]}' FOR KEY SHARE");
        var watch = Stopwatch.StartNew();

        var done = await company.Admin.ActivateAllAsync(ids).WaitAsync(TimeSpan.FromSeconds(12));

        Assert.Equal([ActivationOutcome.Busy, ActivationOutcome.Done], done.Outcomes());
        Assert.InRange(watch.Elapsed, TimeSpan.FromSeconds(2.5), TimeSpan.FromSeconds(10));
        Assert.Equal("Ann Held", done.People[0].FullName);
    }

    [Fact]
    [Trait("AC", "AC-62.10")]
    public async Task A_candidate_closed_while_it_is_waited_for_is_not_activated()
    {
        factory.ActivationLimits = new() { LockTimeout = TimeSpan.FromSeconds(20) };
        using var company = await factory.CompanyAsync();
        using var working = company.Enter();
        var ids = await factory.SeedReadyAsync(new ReadyPerson("Ann Closing"));

        using var response = await factory.SendWhileRowIsLockedAsync(
            ids[0],
            candidate => candidate.CloseSigned(
                new(ClosingOutcome.EnteredInError, Note: "Twice."), null, true, WorkCalendar.Today(DateTimeOffset.UtcNow)),
            () => company.Admin.PostActivationAsync(ids, false));

        var done = (await response.Content.ReadFromJsonAsync<BulkActivationResult>())!;
        Assert.Equal([ActivationOutcome.NotReady], done.Outcomes());
        Assert.Empty(await factory.EmployeesFromAsync(ids));
    }

    [Fact]
    [Trait("AC", "AC-62.16")]
    public async Task Two_candidates_with_one_address_wait_for_its_lock_and_only_one_is_activated()
    {
        factory.ActivationLimits = new() { LockTimeout = TimeSpan.FromSeconds(20) };
        using var company = await factory.CompanyAsync();
        using var working = company.Enter();
        var ids = await factory.SeedReadyAsync(new("Ann Twin", "twin@example.com"), new("Bea Twin", "twin@example.com"));
        var key = $"{company.Tenant}:twin@example.com";
        await using var held = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, key);

        var first = company.Admin.ActivateAllAsync(ids[0]);
        var second = company.Admin.ActivateAllAsync(ids[1]);
        await held.WaitForAdvisoryWaitersAsync(key, 2, Task.WhenAny(first, second));
        await held.ReleaseAsync();

        ActivationOutcome[] outcomes = [(await first).People[0].Outcome, (await second).People[0].Outcome];
        Assert.Equal([ActivationOutcome.Done, ActivationOutcome.EmailTaken], outcomes.Order());
    }

    [Fact]
    [Trait("AC", "AC-17.7")]
    [Trait("AC", "AC-62.16")]
    public async Task Two_activations_that_completed_the_same_document_never_deadlock()
    {
        using var company = await factory.NewSiteCompanyForActivationAsync();
        using var working = company.Enter();
        var document = (await MandatoryDocumentAsync(company.Admin, "Shared")).Id;
        var (first, _) = await factory.InductedAsync(company.Admin);
        var (second, _) = await factory.InductedAsync(company.Admin);
        // Compatible with the key share of an acknowledgement's foreign key, not with the activation's FOR UPDATE.
        await using var held = await HoldAsync($"SELECT id FROM hr.hs_documents WHERE id = '{document}' FOR NO KEY UPDATE");

        var one = ActivationKit.PostActivateAsync(company.Admin, first);
        var two = ActivationKit.PostActivateAsync(company.Admin, second);
        // Both, or the one that came late would only meet a document that is free again.
        await WaitForDocumentWaitersAsync(2, Task.WhenAny(one, two));
        await held.ReleaseAsync();
        using var a = await one;
        using var b = await two;

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK], [a.StatusCode, b.StatusCode]);
    }

    [Fact]
    [Trait("AC", "AC-62.16")]
    public async Task A_completed_document_that_is_no_longer_mandatory_is_locked_before_its_result_is_written()
    {
        factory.ActivationLimits = new() { LockTimeout = TimeSpan.FromSeconds(20) };
        using var company = await factory.NewSiteCompanyForActivationAsync();
        using var working = company.Enter();
        var completed = (await MandatoryDocumentAsync(company.Admin, "Completed then optional")).Id;
        var (candidate, _) = await factory.InductedAsync(company.Admin);
        await factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"UPDATE hr.hs_documents SET is_mandatory = false WHERE id = {completed}"));
        var mandatory = (await MandatoryDocumentAsync(company.Admin, "Newer mandatory")).Id;
        var employee = await factory.PeopleAsync(new Person("Existing Worker"));
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var paused = 0;
        factory.ActivationFaults.BeforeCommand = async text =>
        {
            if (text.Contains("INSERT INTO hr.hs_acknowledgements", StringComparison.Ordinal) && Interlocked.Exchange(ref paused, 1) == 0)
            {
                reached.SetResult();
                await release.Task;
            }
        };

        var activation = company.Admin.ActivateAllAsync(candidate);
        Task<HttpResponseMessage> assign;
        try
        {
            await reached.Task.WaitAsync(TimeSpan.FromSeconds(20));
            assign = company.Admin.PostAsJsonAsync(BulkKit.DocumentsUrl, BulkKit.DocumentsBody(employee, [completed, mandatory], false));
            await StillWaitingAsync(assign);
        }
        finally
        {
            release.TrySetResult();
        }

        var done = await activation;
        using var assigned = await assign;
        Assert.Equal((ActivationOutcome.Done, HttpStatusCode.OK), (done.People[0].Outcome, assigned.StatusCode));
    }

    [Fact]
    [Trait("AC", "AC-62.16")]
    public async Task Waiting_for_the_former_employee_holds_no_document()
    {
        factory.ActivationLimits = new() { LockTimeout = TimeSpan.FromSeconds(20) };
        using var company = await factory.NewSiteCompanyForActivationAsync();
        using var working = company.Enter();
        var former = (await factory.PeopleAsync(new Person("Old Self", LifecycleStatus.Inactive, Email: "back@example.com")))[0];
        var document = (await MandatoryDocumentAsync(company.Admin, "Held by nobody")).Id;
        var ids = await factory.SeedReadyAsync(new ReadyPerson("New Self", "back@example.com"));
        await using var held = await HoldAsync($"SELECT id FROM hr.employees WHERE id = '{former}' FOR UPDATE");

        var activation = company.Admin.ActivateAllAsync(ids);
        await StillWaitingAsync(activation);
        // Fails at once when the waiting activation already holds the document.
        await (await HoldAsync($"SELECT id FROM hr.hs_documents WHERE id = '{document}' FOR UPDATE NOWAIT")).DisposeAsync();
        await held.ReleaseAsync();

        Assert.Equal([ActivationOutcome.Done], (await activation).Outcomes());
        Assert.Equal(former, Assert.Single(await factory.EmployeesFromAsync(ids)).PreviousEmployeeId);
    }

    [Fact]
    [Trait("AC", "AC-62.9")]
    public async Task A_former_record_that_changed_while_it_was_waited_for_is_chosen_again()
    {
        factory.ActivationLimits = new() { LockTimeout = TimeSpan.FromSeconds(20) };
        using var company = await factory.CompanyAsync();
        using var working = company.Enter();
        var former = (await factory.PeopleAsync(new Person("Old Self", LifecycleStatus.Inactive, Email: "moved@example.com")))[0];
        var ids = await factory.SeedReadyAsync(new ReadyPerson("New Self", "moved@example.com"));
        await using var held = await HoldAsync($"SELECT id FROM hr.employees WHERE id = '{former}' FOR UPDATE");

        var activation = company.Admin.ActivateAllAsync(ids);
        await StillWaitingAsync(activation);
        // The address of the former record changes, as an edit of it would.
        await held.RunAsync($"UPDATE hr.employees SET email_fingerprint = 'changed' WHERE id = '{former}'");
        await held.ReleaseAsync();

        Assert.Equal([ActivationOutcome.Done], (await activation).Outcomes());
        Assert.Null(Assert.Single(await factory.EmployeesFromAsync(ids)).PreviousEmployeeId);
    }
}
