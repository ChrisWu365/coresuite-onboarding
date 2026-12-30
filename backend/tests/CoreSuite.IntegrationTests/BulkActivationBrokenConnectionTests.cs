using CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>A lost connection, a row that cannot be seen and a cancellation that is not the request's (AC-62.11).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding), Trait("AC", "AC-62.11")]
public class BulkActivationBrokenConnectionTests(ApiFactory factory) : IDisposable
{
    public void Dispose()
    {
        factory.ActivationFaults.Reset();
        GC.SuppressFinalize(this);
    }

    private async Task<(BulkCompany Company, Guid[] Ids)> ThreeAsync()
    {
        var company = await factory.CompanyAsync();
        using var working = company.Enter();
        return (company, await factory.SeedReadyAsync(new("Ann One"), new("Bea Two"), new("Cal Three")));
    }

    private async Task OwnerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task A_connection_lost_at_the_commit_loses_only_that_person()
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        var commits = 0;
        factory.ActivationFaults.BeforeCommit = async () =>
        {
            if (Interlocked.Increment(ref commits) == 1)
            {
                // Waits until the process has ended, so the COMMIT meets a connection that is really gone.
                await OwnerAsync($"SELECT pg_terminate_backend({factory.ActivationFaults.CommittingBackend}, 5000)");
            }
        };

        var done = await company.Admin.ActivateAllAsync(ids);

        Assert.Equal([ActivationOutcome.Failed, ActivationOutcome.Done, ActivationOutcome.Done], done.Outcomes());
        using var working = company.Enter();
        Assert.Equal(ids[1..].Order(), (await factory.EmployeesFromAsync(ids)).Select(row => row.CandidateId!.Value).Order());
    }

    [Fact]
    public async Task A_connection_lost_after_the_commit_is_unknown_and_a_second_run_is_harmless()
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        var commits = 0;
        factory.ActivationFaults.AfterCommit = async () =>
        {
            if (Interlocked.Increment(ref commits) == 1)
            {
                await OwnerAsync($"SELECT pg_terminate_backend({factory.ActivationFaults.CommittingBackend}, 5000)");
                throw new InvalidOperationException("boom");
            }
        };
        // Idle connections of earlier tests would decide who meets the dead one; with none, the second read does.
        NpgsqlConnection.ClearAllPools();

        var done = await company.Admin.ActivateAllAsync(ids);

        // The pool hands the dead connection to the second read, so the truth cannot be told yet; it is never "failed".
        Assert.Equal([ActivationOutcome.Unknown, ActivationOutcome.Done, ActivationOutcome.Done], done.Outcomes());
        var again = await company.Admin.ActivateAllAsync(ids);
        Assert.All(again.People, person => Assert.Equal(ActivationOutcome.AlreadyActivated, person.Outcome));
        using var working = company.Enter();
        Assert.Equal(3, (await factory.EmployeesFromAsync(ids)).Count);
    }

    // The failure itself and the read that found nothing, each with the candidate's id.
    private void AssertBothFailuresLogged(Guid id) => Assert.Equal(2, factory.Logs.Entries.Count(entry =>
        entry.Level == LogLevel.Error && entry.Values.TryGetValue("CandidateId", out var logged) && logged?.ToString() == id.ToString()));

    [Fact]
    public async Task A_row_that_the_second_read_cannot_see_is_unknown()
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        var commits = 0;
        factory.ActivationFaults.BeforeCommit = () => Interlocked.Increment(ref commits) == 1
            ? throw new InvalidOperationException("boom")
            : Task.CompletedTask;
        factory.ActivationFaults.BeforeCommand = text => text.Contains("FOR SHARE", StringComparison.Ordinal)
            && text.Contains("candidates", StringComparison.Ordinal)
                ? OwnerAsync($"DELETE FROM hr.candidates WHERE id = '{ids[0]}'")
                : Task.CompletedTask;

        using var capture = factory.Logs.Start();

        var done = await company.Admin.ActivateAllAsync(ids);

        Assert.Equal([ActivationOutcome.Unknown, ActivationOutcome.Done, ActivationOutcome.Done], done.Outcomes());
        AssertBothFailuresLogged(ids[0]);
    }

    [Fact]
    public async Task A_row_that_the_activation_cannot_see_although_its_name_was_read_is_unknown()
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        var locks = 0;
        factory.ActivationFaults.BeforeCommand = text => text.Contains("FOR UPDATE", StringComparison.Ordinal)
            && text.Contains("candidates", StringComparison.Ordinal) && Interlocked.Increment(ref locks) == 1
                ? OwnerAsync($"DELETE FROM hr.candidates WHERE id = '{ids[0]}'")
                : Task.CompletedTask;

        using var capture = factory.Logs.Start();

        var done = await company.Admin.ActivateAllAsync(ids);

        Assert.Equal([ActivationOutcome.Unknown, ActivationOutcome.Done, ActivationOutcome.Done], done.Outcomes());
        AssertBothFailuresLogged(ids[0]);
    }

    [Fact]
    public async Task A_cancellation_that_is_not_the_requests_loses_only_that_person()
    {
        var (company, ids) = await ThreeAsync();
        using var owned = company;
        var inserts = 0;
        factory.ActivationFaults.BeforeCommand = text =>
            text.Contains("INSERT INTO hr.employees", StringComparison.Ordinal) && Interlocked.Increment(ref inserts) == 2
                ? throw new OperationCanceledException()
                : Task.CompletedTask;

        var done = await company.Admin.ActivateAllAsync(ids);

        Assert.Equal([ActivationOutcome.Done, ActivationOutcome.Failed, ActivationOutcome.Done], done.Outcomes());
    }
}
