using CoreSuite.Modules.Hr.Features.DataExport;
using CoreSuite.Modules.Identity.Platform.Deletion;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>A stop at each step: the next round finishes, once (slice 60).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantDeletionCrashTests(ApiFactory factory) : DeletionRoundTest(factory)
{
    private readonly ApiFactory _factory = factory;

    private async Task<(string Id, List<string> Keys)> DueCompanyAsync()
    {
        var company = await _factory.NewFullCompanyAsync();
        var keys = await _factory.StorageKeysAsync(company.Id);
        await _factory.RequestAsync(company.Id);
        return (company.Id, keys);
    }

    private async Task AssertFinishedAsync(string tenantId, List<string> keys)
    {
        Assert.Equal("Completed", await _factory.StatusOfAsync(tenantId));
        Assert.Single(await _factory.LinesOfAsync(tenantId));
        Assert.Equal(0, await _factory.CountAsync("hr.deleted_files", $"tenant_id = '{tenantId}'"));
        foreach (var key in keys)
        {
            Assert.Null(await _factory.FileHashAsync(key));
        }
    }

    private static Task RunRoundOfAsync(IServiceProvider services) => services.GetRequiredService<TenantDeletionRounds>().RunAsync(CancellationToken.None);

    [Fact]
    [Trait("AC", "AC-60.11")]
    public async Task A_stop_before_the_commit_leaves_the_company_complete_and_the_next_round_deletes_it()
    {
        var (id, keys) = await DueCompanyAsync();
        var before = await _factory.SnapshotAsync(id);
        using (await _factory.RefusingDeleteOfAsync(id))
        {
            await _factory.RunRoundAsync();
            Assert.Equal(before, await _factory.SnapshotAsync(id));
            Assert.Equal("Scheduled", await _factory.StatusOfAsync(id));
        }

        await _factory.RunRoundAsync();

        await AssertFinishedAsync(id, keys);
    }

    // What is committed and written when the application stops between two steps is the state the next round finds.
    [Theory]
    [Trait("AC", "AC-60.11")]
    [Trait("AC", "AC-60.13")]
    [InlineData("after the commit, before the list")]
    [InlineData("after the list, before the files")]
    [InlineData("after the files, before the completion")]
    public async Task A_stop_after_the_commit_is_finished_by_the_next_round_with_one_line(string stop)
    {
        var (id, keys) = await DueCompanyAsync();
        var erasure = await _factory.EraseAsync(id);
        if (stop != "after the commit, before the list")
        {
            await _factory.List().AddAsync(
                new DeletionProof(
                    await _factory.DeletionIdAsync(id), id, TenantDeletionReason.ContractEnded, DateTimeOffset.UtcNow.AddDays(-91),
                    Guid.NewGuid(), DateTimeOffset.UtcNow, erasure.RowCounts, erasure.FileCount),
                CancellationToken.None);
        }

        if (stop == "after the files, before the completion")
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<CoreSuite.SharedKernel.ITenantDataEraser>().DeleteFilesAsync(id, CancellationToken.None);
        }

        await _factory.RunRoundAsync();

        await AssertFinishedAsync(id, keys);
    }

    [Fact]
    [Trait("AC", "AC-60.13")]
    public async Task A_stop_in_the_middle_of_the_files_is_finished_after_a_restart()
    {
        var (id, keys) = await DueCompanyAsync();
        var deleted = 0;
        var storage = new FaultyStorage { Inner = _factory.Services.GetRequiredService<CoreSuite.SharedKernel.IFileStorageService>() };
        storage.BeforeDelete = key =>
        {
            // Files that other tests of the collection left behind are none of this test's.
            if (keys.Contains(key) && Interlocked.Increment(ref deleted) > 1)
            {
                throw new OperationCanceledException("The application stops.");
            }
        };
        var app = _factory.ExportKestrel(storage, new ExportLimits());

        await RunRoundOfAsync(app.Services);

        Assert.Equal("DeletingFiles", await _factory.StatusOfAsync(id));
        Assert.Equal(keys.Count - 1, await _factory.CountAsync("hr.deleted_files", $"tenant_id = '{id}'"));
        await _factory.RunRoundAsync();
        await AssertFinishedAsync(id, keys);
    }

    [Fact]
    [Trait("AC", "AC-60.13")]
    public async Task A_file_that_cannot_be_deleted_stays_listed_and_is_tried_again()
    {
        var (id, keys) = await DueCompanyAsync();
        var tries = 0;
        var storage = new FaultyStorage { Inner = _factory.Services.GetRequiredService<CoreSuite.SharedKernel.IFileStorageService>() };
        storage.BeforeDelete = key =>
        {
            if (key == keys[0])
            {
                tries++;
                throw new IOException("In use.");
            }
        };
        // A file that is missing already counts as deleted.
        await storage.Inner.DeleteAsync(keys[1], CancellationToken.None);
        var app = _factory.ExportKestrel(storage, new ExportLimits());

        await RunRoundOfAsync(app.Services);
        await RunRoundOfAsync(app.Services);

        Assert.Equal(2, tries);
        Assert.Equal("DeletingFiles", await _factory.StatusOfAsync(id));
        Assert.Equal([keys[0]], await _factory.OwnerStringsAsync($"SELECT storage_key FROM hr.deleted_files WHERE tenant_id = '{id}'"));
        storage.BeforeDelete = null;
        await RunRoundOfAsync(app.Services);
        await AssertFinishedAsync(id, keys);
    }

    [Fact]
    [Trait("AC", "AC-60.11")]
    public async Task Two_rounds_at_the_same_time_delete_once()
    {
        var (id, keys) = await DueCompanyAsync();

        using (_factory.Logs.Start())
        {
            await Task.WhenAll(Task.Run(_factory.RunRoundAsync), Task.Run(_factory.RunRoundAsync));
            Assert.DoesNotContain(_factory.Errors(), message => message.Contains(id, StringComparison.Ordinal));
        }

        await AssertFinishedAsync(id, keys);
    }

    [Fact]
    [Trait("AC", "AC-60.7")]
    [Trait("AC", "AC-60.11")]
    public async Task A_cancellation_that_comes_during_the_deletion_waits_and_finds_nothing()
    {
        var (id, keys) = await DueCompanyAsync();
        var administrator = await _factory.PlatformAdminAsync();
        var version = (await PlatformKit.GetAsync(administrator, id)).Version;
        Task round;
        Task<HttpResponseMessage> cancel;
        await using (await HeldLocks.TakeAsync(_factory.OwnerConnectionString, $"tenant_id = '{id}'", ["sites"]))
        {
            round = Task.Run(_factory.RunRoundAsync);
            await _factory.WaitForLockWaitAsync("delete_due_tenant");
            cancel = Task.Run(() => administrator.CancelDeletionAsync(id, version));
            await _factory.WaitForLockWaitAsync("identity.tenants%FOR UPDATE");
        }

        await round;
        using var response = await cancel;

        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
        await AssertFinishedAsync(id, keys);
    }

    [Fact]
    [Trait("AC", "AC-60.7")]
    [Trait("AC", "AC-60.11")]
    public async Task A_deletion_that_comes_during_a_cancellation_waits_and_deletes_nothing()
    {
        var (id, _) = await DueCompanyAsync();
        var administrator = await _factory.PlatformAdminAsync();
        var version = (await PlatformKit.GetAsync(administrator, id)).Version;
        Task round;
        Task<HttpResponseMessage> cancel;
        await using (await HeldLocks.TakeSqlAsync(
            _factory.OwnerConnectionString, $"SELECT 1 FROM identity.tenant_deletions WHERE tenant_id = '{id}' FOR UPDATE"))
        {
            cancel = Task.Run(() => administrator.CancelDeletionAsync(id, version));
            await _factory.WaitForLockWaitAsync("UPDATE identity.tenant_deletions");
            round = Task.Run(_factory.RunRoundAsync);
            await _factory.WaitForLockWaitAsync("identity.tenants%FOR UPDATE");
        }

        using var response = await cancel;
        await round;

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((1L, "Cancelled"), (await _factory.CompanyCountAsync(id), await _factory.StatusOfAsync(id)));
        Assert.Empty(await _factory.LinesOfAsync(id));
    }
}
