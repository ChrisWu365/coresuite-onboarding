using System.Diagnostics;
using System.Net;
using CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>Failures, the time budget and a cancelled request during a bulk activation (AC-62.11, 62.14, 62.19).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class BulkActivationFaultTests(ApiFactory factory) : IDisposable
{
    public void Dispose()
    {
        factory.ActivationFaults.Reset();
        factory.ActivationLimits = new();
        GC.SuppressFinalize(this);
    }

    private async Task<(BulkCompany Company, Guid[] Ids)> ThreeAsync()
    {
        var company = await factory.CompanyAsync();
        using var working = company.Enter();
        return (company, await factory.SeedReadyAsync(new("Ann One"), new("Bea Two"), new("Cal Three")));
    }

    private async Task<Guid[]> ActivatedAsync(BulkCompany company, Guid[] ids)
    {
        using var working = company.Enter();
        var employees = await factory.EmployeesFromAsync(ids);
        return [.. ids.Where(id => employees.Any(employee => employee.CandidateId == id))];
    }

    // Runs `act` at the n-th call of a hook only.
    private static Func<Task> At(int n, Func<Task> act)
    {
        var calls = 0;
        return () => Interlocked.Increment(ref calls) == n ? act() : Task.CompletedTask;
    }

    private static Func<string, Task> AtStatement(string part, int n, Func<Task> act)
    {
        var once = At(n, act);
        return text => text.Contains(part, StringComparison.Ordinal) ? once() : Task.CompletedTask;
    }

    private static Task Fail() => throw new InvalidOperationException("boom personal@example.com");

    [Fact]
    [Trait("AC", "AC-62.11")]
    public async Task An_unexpected_error_in_the_middle_loses_only_that_person_and_is_logged_without_personal_values()
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        factory.ActivationFaults.BeforeCommand = AtStatement("pg_advisory_xact_lock", 2, Fail);
        using var capture = factory.Logs.Start();

        var done = await company.Admin.ActivateAllAsync(ids);

        Assert.Equal([ActivationOutcome.Done, ActivationOutcome.Failed, ActivationOutcome.Done], done.Outcomes());
        Assert.Equal((2, "Bea Two"), (done.DoneCount, done.People[1].FullName));
        Assert.Equal([ids[0], ids[2]], await ActivatedAsync(company, ids));
        var entry = Assert.Single(factory.Logs.Entries, log => log.Values.ContainsKey("CandidateId"));
        Assert.Equal((Microsoft.Extensions.Logging.LogLevel.Error, ids[1].ToString()), (entry.Level, entry.Values["CandidateId"]));
        AssertNoPersonalValues();
    }

    // Every entry, not only the handler's own: whatever else was logged on the way must not name the person either.
    private void AssertNoPersonalValues() => Assert.All(factory.Logs.Entries, log =>
    {
        Assert.DoesNotContain("personal@example.com", log.AllText);
        Assert.DoesNotContain("Bea Two", log.AllText);
    });

    [Fact]
    [Trait("AC", "AC-62.11")]
    public async Task A_failure_inside_the_save_loses_only_that_person()
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        // The insert of the employee fails like a refusal of the database, so the error arrives through SaveChanges.
        factory.ActivationFaults.BeforeCommand = AtStatement(
            "INSERT INTO hr.employees", 2, () => throw new PostgresException("boom", "ERROR", "ERROR", PostgresErrorCodes.CheckViolation));
        using var capture = factory.Logs.Start();

        var done = await company.Admin.ActivateAllAsync(ids);

        Assert.Equal([ActivationOutcome.Done, ActivationOutcome.Failed, ActivationOutcome.Done], done.Outcomes());
        Assert.Equal([ids[0], ids[2]], await ActivatedAsync(company, ids));
        AssertNoPersonalValues();
    }

    [Fact]
    [Trait("AC", "AC-62.11")]
    public async Task A_commit_that_fails_is_read_again_and_answers_failed()
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        factory.ActivationFaults.BeforeCommit = At(2, Fail);

        var done = await company.Admin.ActivateAllAsync(ids);

        Assert.Equal([ActivationOutcome.Done, ActivationOutcome.Failed, ActivationOutcome.Done], done.Outcomes());
        Assert.Equal([ids[0], ids[2]], await ActivatedAsync(company, ids));
    }

    [Fact]
    [Trait("AC", "AC-62.11")]
    public async Task An_error_after_the_commit_is_read_again_and_answers_done()
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        factory.ActivationFaults.AfterCommit = At(1, Fail);

        var done = await company.Admin.ActivateAllAsync(ids);

        Assert.Equal([ActivationOutcome.Done, ActivationOutcome.Done, ActivationOutcome.Done], done.Outcomes());
        Assert.Equal(ids, await ActivatedAsync(company, ids));
    }

    [Fact]
    [Trait("AC", "AC-62.11")]
    public async Task A_person_who_cannot_be_read_again_is_unknown()
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        factory.ActivationFaults.BeforeCommit = At(1, Fail);
        factory.ActivationFaults.BeforeCommand = AtStatement("FOR SHARE", 1, Fail);

        var done = await company.Admin.ActivateAllAsync(ids);

        Assert.Equal([ActivationOutcome.Unknown, ActivationOutcome.Done, ActivationOutcome.Done], done.Outcomes());
    }

    [Fact]
    [Trait("AC", "AC-62.11")]
    public async Task A_person_somebody_else_activated_before_the_second_read_is_already_activated()
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        using var other = await factory.SignInAsync(await factory.CreateAdminAsync(company.Tenant), company.Tenant);
        factory.ActivationFaults.BeforeCommit = At(1, Fail);
        factory.ActivationFaults.BeforeCommand = AtStatement("FOR SHARE", 1, () => ActivationKit.ActivateOkAsync(other, ids[0]));

        var done = await company.Admin.ActivateAllAsync(ids[0]);

        Assert.Equal([ActivationOutcome.AlreadyActivated], done.Outcomes());
        Assert.Equal(0, done.DoneCount);
    }

    [Theory]
    [InlineData(PostgresErrorCodes.LockNotAvailable)]
    [InlineData(PostgresErrorCodes.DeadlockDetected)]
    [InlineData(PostgresErrorCodes.QueryCanceled)]
    [Trait("AC", "AC-62.11")]
    public async Task A_lock_timeout_a_deadlock_and_a_cancelled_statement_are_busy(string sqlState)
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        factory.ActivationFaults.BeforeCommand = AtStatement(
            "INSERT INTO hr.employees", 1, () => throw new PostgresException("busy", "ERROR", "ERROR", sqlState));

        var done = await company.Admin.ActivateAllAsync(ids);

        Assert.Equal([ActivationOutcome.Busy, ActivationOutcome.Done, ActivationOutcome.Done], done.Outcomes());
        Assert.Equal([ids[1], ids[2]], await ActivatedAsync(company, ids));
    }

    [Fact]
    [Trait("AC", "AC-62.19")]
    public async Task After_the_budget_no_further_person_is_started_and_a_second_request_finishes_the_rest()
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        factory.ActivationLimits = new() { Budget = TimeSpan.Zero };

        var done = await company.Admin.ActivateAllAsync(ids);

        Assert.Equal([ActivationOutcome.Done, ActivationOutcome.NotTried, ActivationOutcome.NotTried], done.Outcomes());
        Assert.Equal([ids[0]], await ActivatedAsync(company, ids));
        factory.ActivationLimits = new();
        var again = await company.Admin.ActivateAllAsync(ids);
        Assert.Equal([ActivationOutcome.AlreadyActivated, ActivationOutcome.Done, ActivationOutcome.Done], again.Outcomes());
    }

    [Fact]
    [Trait("AC", "AC-62.12")]
    public async Task A_cancelled_request_finishes_the_commit_and_starts_nobody_else()
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        using var gone = new CancellationTokenSource();
        var request = Guid.NewGuid().ToString("N");
        company.Admin.DefaultRequestHeaders.Add(ClientAddressFilter.IdHeader, request);
        factory.ActivationFaults.BeforeCommit = At(1, async () =>
        {
            // The server's own token: only once it has fired does the server know that the browser is gone.
            var server = factory.Services.GetRequiredService<IHttpContextAccessor>().HttpContext!.RequestAborted;
            var aborted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var registration = server.Register(() => aborted.TrySetResult());
            await gone.CancelAsync();
            await aborted.Task.WaitAsync(TimeSpan.FromSeconds(20));
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            using var response = await company.Admin.PostActivationAsync(ids, false, gone.Token);
            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        });

        // The server has finished the request, so nobody can be activated after this.
        var watch = Stopwatch.StartNew();
        while (!factory.ClientAddress.Seen.ContainsKey(request))
        {
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), "The server did not finish the request.");
            await Task.Delay(TimeSpan.FromMilliseconds(20));
        }

        Assert.Equal([ids[0]], await ActivatedAsync(company, ids));
    }
}
