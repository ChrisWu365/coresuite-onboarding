using System.Diagnostics;
using System.Net;
using CoreSuite.Modules.Identity.Platform.Deletion;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace CoreSuite.IntegrationTests;

/// <summary>AC-60.24: 200 current and 1,800 former employees and 6,000 files.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantDeletionSpeedTests(ApiFactory factory, ITestOutputHelper output) : DeletionRoundTest(factory)
{
    private readonly ApiFactory _factory = factory;

    private sealed record Measure(TimeSpan Transaction, long Megabytes, TimeSpan SlowestAnswer, int Answers);

    [Fact]
    [Trait("AC", "AC-60.24")]
    public async Task A_large_company_is_deleted_fast_with_a_flat_number_of_statements_little_memory_and_others_are_answered()
    {
        var other = await _factory.NewExportCompanyAsync();
        var small = await _factory.NewLargeCompanyAsync(current: 5, former: 0, files: 5);
        var manyPeople = await _factory.NewLargeCompanyAsync(current: 200, former: 1800, files: 5);
        var large = await _factory.NewLargeCompanyAsync(current: 200, former: 1800, files: 6000);

        // Counted with nothing else running (requests of others would be counted too), the list made before.
        await _factory.RunRoundAsync();
        var ofSmall = await StatementsAsync(small.TenantId);
        var ofMany = await StatementsAsync(manyPeople.TenantId);
        var ofLarge = await DeleteAsync(large.TenantId, other);
        var files = Stopwatch.StartNew();
        await FinishAsync(large.TenantId);

        output.WriteLine($"Transaction: {ofLarge.Transaction.TotalSeconds:F2} s; 6000 files {files.Elapsed.TotalSeconds:F1} s");
        output.WriteLine($"Statements: 5 people {ofSmall}, 2000 people {ofMany}; memory +{ofLarge.Megabytes} MB");
        output.WriteLine($"Another company during it: {ofLarge.Answers} answers, the slowest {ofLarge.SlowestAnswer.TotalMilliseconds:F0} ms");
        Assert.Equal((0L, "Completed"), (await _factory.CompanyCountAsync(large.TenantId), await _factory.StatusOfAsync(large.TenantId)));
        Assert.True(ofLarge.Transaction < TimeSpan.FromSeconds(60), $"{ofLarge.Transaction}");
        Assert.Equal(0, await _factory.CompanyCountAsync(manyPeople.TenantId));
        Assert.NotEqual(0, ofSmall);
        Assert.Equal(ofSmall, ofMany);
        Assert.True(ofLarge.Megabytes < 100, $"Memory grew by {ofLarge.Megabytes} MB.");
        Assert.True(ofLarge.SlowestAnswer < TimeSpan.FromSeconds(5), $"{ofLarge.SlowestAnswer}");
    }

    // Each foreign key is checked when a row it points at is deleted, and each statement of the deletion names the company.
    [Fact]
    [Trait("AC", "AC-60.24")]
    public async Task The_deletion_finds_rows_by_index()
    {
        // Boots the application, which makes the schemas.
        _ = _factory.Services;
        const string indexed = "EXISTS (SELECT 1 FROM pg_index i WHERE i.indrelid = {0} AND (i.indkey::int2[])[0] = ANY ({1}))";
        var keys = await _factory.OwnerStringsAsync(
            "SELECT c.conrelid::regclass::text || '.' || c.conname FROM pg_constraint c WHERE c.contype = 'f' "
            + "AND c.connamespace IN ('hr'::regnamespace, 'identity'::regnamespace) AND NOT "
            + string.Format(System.Globalization.CultureInfo.InvariantCulture, indexed, "c.conrelid", "c.conkey") + " ORDER BY 1");
        var tables = await _factory.OwnerStringsAsync(
            "SELECT c.oid::regclass::text FROM pg_class c JOIN pg_attribute a ON a.attrelid = c.oid AND a.attname = 'tenant_id' "
            + "WHERE c.relkind = 'r' AND c.relnamespace IN ('hr'::regnamespace, 'identity'::regnamespace) AND NOT "
            + string.Format(System.Globalization.CultureInfo.InvariantCulture, indexed, "c.oid", "ARRAY[a.attnum]") + " ORDER BY 1");

        output.WriteLine("Foreign keys without an index on the referencing side: " + string.Join(", ", keys));
        output.WriteLine("Tables without an index that starts with tenant_id: " + string.Join(", ", tables));
        // identity.tenant_deletions is not deleted from. The two histories have no index that starts with the company: each is read once
        // per deletion, by one statement in the background, which does not justify an index every entry would pay for.
        Assert.Equal(["hr.audit_logs", "identity.audit_logs"], tables.Where(table => table != "identity.tenant_deletions"));
        Assert.Empty(keys);
    }

    private Task FinishAsync(string tenantId) => InScopeAsync<DeletionCompletion>(
        async completion => await completion.FinishAsync(await _factory.DeletionIdAsync(tenantId), CancellationToken.None));

    private async Task InScopeAsync<T>(Func<T, Task> work)
        where T : notnull
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await work(scope.ServiceProvider.GetRequiredService<T>());
    }

    private async Task<int> StatementsAsync(string tenantId)
    {
        await _factory.RequestAsync(tenantId);
        var before = _factory.Statements.Count + _factory.IdentityStatements.Count;
        await InScopeAsync<CompanyDeletion>(deletion => deletion.DeleteAsync(tenantId, CancellationToken.None));
        return _factory.Statements.Count + _factory.IdentityStatements.Count - before;
    }

    private async Task<Measure> DeleteAsync(string tenantId, ExportCompany other)
    {
        await _factory.RequestAsync(tenantId);
        var baseline = GC.GetTotalMemory(forceFullCollection: true);
        var peak = baseline;
        var clock = Stopwatch.StartNew();
        var transaction = TimeSpan.Zero;
        var deleting = Task.Run(async () =>
        {
            await InScopeAsync<CompanyDeletion>(deletion => deletion.DeleteAsync(tenantId, CancellationToken.None));
            transaction = clock.Elapsed;
        });
        var slowest = TimeSpan.Zero;
        var answers = 0;
        do
        {
            var answer = Stopwatch.StartNew();
            using var response = await other.Client.GetAsync("/api/admin/employees");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            slowest = answer.Elapsed > slowest ? answer.Elapsed : slowest;
            answers++;
            peak = Math.Max(peak, GC.GetTotalMemory(forceFullCollection: true));
        }
        while (!deleting.IsCompleted);

        await deleting;
        return new Measure(transaction, (peak - baseline) / 1024 / 1024, slowest, answers);
    }
}
