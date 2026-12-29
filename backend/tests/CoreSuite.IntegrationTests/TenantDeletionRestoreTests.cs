using CoreSuite.Modules.Identity.Platform.Deletion;

namespace CoreSuite.IntegrationTests;

/// <summary>The start-up step after <c>deploy/restore.sh</c> (slice 60): the marker and the list.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantDeletionRestoreTests(ApiFactory factory) : DeletionRoundTest(factory)
{
    private readonly ApiFactory _factory = factory;

    private Task StartAsync() => _factory.Services.ApplyRestoredDeletionsAsync();

    // As restore.sh makes it, before the restored database gets its name.
    private Task MarkRestoredAsync() =>
        _factory.OwnerExecuteAsync("CREATE SCHEMA IF NOT EXISTS restore; CREATE TABLE IF NOT EXISTS restore.marker ()");

    private async Task<bool> MarkedAsync() =>
        (await _factory.OwnerStringsAsync("SELECT (to_regclass('restore.marker') IS NOT NULL)::text")).Single() == "true";

    private static DeletionProof Line(string tenantId, int daysAgo = 3, int waited = 90, Guid? id = null) => new(
        id ?? Guid.NewGuid(), tenantId, TenantDeletionReason.CompanyAsked, DateTimeOffset.UtcNow.AddDays(-daysAgo - waited),
        Guid.NewGuid(), DateTimeOffset.UtcNow.AddDays(-daysAgo), new Dictionary<string, long> { ["identity.tenants"] = 1 }, 7);

    private async Task ListAsync(params DeletionProof[] lines)
    {
        foreach (var line in lines)
        {
            await _factory.List().AddAsync(line, CancellationToken.None);
        }
    }

    private Task<List<string>> RequestsAsync(string tenantId) => _factory.OwnerStringsAsync(
        "SELECT id::text || ' ' || status || ' ' || (held_at IS NOT NULL)::text FROM identity.tenant_deletions "
        + $"WHERE tenant_id = '{tenantId}' ORDER BY requested_at");

    [Fact]
    [Trait("AC", "AC-60.21")]
    public async Task A_listed_company_is_leaving_again_and_deleted_without_emails_to_its_people()
    {
        var company = await _factory.NewFullCompanyAsync();
        var line = Line(company.Id);
        await ListAsync(line);
        await MarkRestoredAsync();

        await StartAsync();

        Assert.False(await MarkedAsync());
        Assert.Equal([$"{line.Id} Scheduled false"], await RequestsAsync(company.Id));
        Assert.Equal(["Leaving"], await _factory.OwnerStringsAsync($"SELECT status FROM identity.tenants WHERE id = '{company.Id}'"));

        await _factory.RunRoundAsync();

        Assert.Equal((0L, "Completed"), (await _factory.CompanyCountAsync(company.Id), await _factory.StatusOfAsync(company.Id)));
        Assert.Single(await _factory.LinesOfAsync(company.Id));
        Assert.DoesNotContain(await _factory.EmailsAsync(), mail => mail.To == company.Company.Owner.Email && mail.Subject.Contains("delete", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-60.21")]
    public async Task The_newest_of_two_lines_acts_and_another_open_request_is_cancelled()
    {
        var company = await _factory.NewExportCompanyAsync();
        await _factory.RequestAsync(company.TenantId, "now() - interval '10 days'");
        var open = await _factory.DeletionIdAsync(company.TenantId);
        var older = Line(company.TenantId, daysAgo: 30);
        var newest = Line(company.TenantId, daysAgo: 3);
        await ListAsync(newest, older);
        await MarkRestoredAsync();

        await StartAsync();

        Assert.Equal(
            new[] { $"{older.Id} Completed false", $"{newest.Id} Scheduled false", $"{open} Cancelled false" },
            await RequestsAsync(company.TenantId));
    }

    [Theory]
    [Trait("AC", "AC-60.21")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Two_lines_with_one_id_and_different_text_count_as_the_newest(bool companyExists)
    {
        var tenantId = companyExists ? (await _factory.NewExportCompanyAsync()).TenantId : Guid.NewGuid().ToString();
        // A line repaired by hand, or a list rebuilt from the database: AddAsync would not write the second one.
        var older = Line(tenantId, daysAgo: 30);
        var newest = Line(tenantId, daysAgo: 3, id: older.Id);
        await ListAsync(older);
        var path = _factory.DeletionListPath;
        var first = await File.ReadAllTextAsync(path);
        File.Delete(path);
        await ListAsync(newest);
        await File.AppendAllTextAsync(path, first);
        await MarkRestoredAsync();

        await StartAsync();

        Assert.False(await MarkedAsync());
        Assert.Equal([$"{older.Id} {(companyExists ? "Scheduled" : "Completed")} false"], await RequestsAsync(tenantId));
        Assert.Equal(["93"], await _factory.OwnerStringsAsync(
            $"SELECT round(extract(epoch FROM now() - requested_at) / 86400)::text FROM identity.tenant_deletions WHERE id = '{older.Id}'"));
    }

    [Fact]
    [Trait("AC", "AC-60.22")]
    public async Task An_open_request_that_is_not_listed_is_put_on_hold_and_never_runs()
    {
        var company = await _factory.NewExportCompanyAsync();
        await _factory.RequestAsync(company.TenantId);
        await MarkRestoredAsync();
        await ListAsync();
        await _factory.List().PrepareAsync(() => Task.FromResult<IReadOnlyList<DeletionProof>>([]), CancellationToken.None);

        await StartAsync();
        await _factory.RunRoundAsync();

        Assert.EndsWith("Scheduled true", Assert.Single(await RequestsAsync(company.TenantId)), StringComparison.Ordinal);
        Assert.Equal(1, await _factory.CompanyCountAsync(company.TenantId));
    }

    [Fact]
    [Trait("AC", "AC-60.21")]
    public async Task A_proof_the_backup_does_not_have_is_filled_in_from_the_list()
    {
        var line = Line(Guid.NewGuid().ToString());
        await ListAsync(line);
        await MarkRestoredAsync();

        await StartAsync();

        Assert.Equal(
            [$"{line.Id} Completed 7 1"],
            await _factory.OwnerStringsAsync(
                "SELECT id::text || ' ' || status || ' ' || file_count || ' ' || (row_counts ->> 'identity.tenants') "
                + $"FROM identity.tenant_deletions WHERE tenant_id = '{line.TenantId}'"));
    }

    [Theory]
    [Trait("AC", "AC-60.21")]
    [InlineData("missing", "missing")]
    [InlineData("unreadable", "cannot be read")]
    [InlineData("too early", "90 days")]
    [InlineData("first company", "first company")]
    public async Task With_a_list_that_cannot_be_trusted_the_application_does_not_start(string list, string message)
    {
        var company = await _factory.NewExportCompanyAsync();
        await _factory.RequestAsync(company.TenantId);
        await MarkRestoredAsync();
        if (list == "unreadable")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_factory.DeletionListPath)!);
            await File.WriteAllTextAsync(_factory.DeletionListPath, "nonsense");
        }
        else if (list != "missing")
        {
            await ListAsync(list == "too early" ? Line(company.TenantId, waited: 89) : Line(CoreSuite.SharedKernel.DefaultTenant.Id));
        }

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(StartAsync);

        Assert.Contains(message, failure.Message, StringComparison.Ordinal);
        Assert.Contains("deploy/README.md", failure.Message, StringComparison.Ordinal);
        Assert.True(await MarkedAsync());
        Assert.EndsWith("Scheduled false", Assert.Single(await RequestsAsync(company.TenantId)), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-60.21")]
    public async Task The_host_runs_the_step_before_it_serves()
    {
        await MarkRestoredAsync();
        await using var host = _factory.WithWebHostBuilder(_ => { });

        var failure = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains("list of deleted companies", failure.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-60.21")]
    public async Task Without_the_marker_a_listed_company_is_an_error_and_is_not_touched()
    {
        var company = await _factory.NewExportCompanyAsync();
        await ListAsync(Line(company.TenantId));

        using (_factory.Logs.Start())
        {
            await StartAsync();
            Assert.Contains(_factory.Errors(), message => message.Contains(company.TenantId, StringComparison.Ordinal));
        }

        await _factory.RunRoundAsync();
        Assert.Empty(await RequestsAsync(company.TenantId));
        Assert.Equal(1, await _factory.CompanyCountAsync(company.TenantId));
    }

    [Fact]
    [Trait("AC", "AC-60.21")]
    public async Task A_stop_inside_the_step_changes_nothing_and_keeps_the_marker()
    {
        var company = await _factory.NewExportCompanyAsync();
        await ListAsync(Line(company.TenantId));
        await MarkRestoredAsync();
        await _factory.OwnerExecuteAsync(
            "CREATE FUNCTION public.refuse_request() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'refused by the test'; END $$;"
            + "CREATE TRIGGER test_refuse BEFORE INSERT ON identity.tenant_deletions FOR EACH ROW EXECUTE FUNCTION public.refuse_request()");
        try
        {
            await Assert.ThrowsAnyAsync<Exception>(StartAsync);
        }
        finally
        {
            await _factory.OwnerExecuteAsync("DROP TRIGGER test_refuse ON identity.tenant_deletions; DROP FUNCTION public.refuse_request()");
        }

        Assert.True(await MarkedAsync());
        Assert.Empty(await RequestsAsync(company.TenantId));
        Assert.Equal(["Active"], await _factory.OwnerStringsAsync($"SELECT status FROM identity.tenants WHERE id = '{company.TenantId}'"));
    }
}
