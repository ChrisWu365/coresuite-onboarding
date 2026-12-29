using System.Diagnostics;
using System.Net;
using CoreSuite.Modules.Hr.Features.DataExport;
using Npgsql;
using static CoreSuite.IntegrationTests.DataExportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The view log is written before the first byte, or nothing is sent; and the wait for one person holds up nobody (AC-51.14).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
[Trait("AC", "AC-51.14")]
public class DataExportViewLogTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-51.15")]
    public async Task Every_person_is_logged_and_every_owner_is_told()
    {
        var (company, employee) = await CompanyWithEmployeeAsync();
        var second = await factory.CreateAdminAsync(company.TenantId);
        var before = factory.EmailSender.Sent.Count;

        await factory.ExportAsync(company);

        // The employee and the candidate they came from, each with all three groups.
        var people = await factory.OwnerStringsAsync(
            $"SELECT id::text FROM hr.candidates WHERE tenant_id = '{company.TenantId}' UNION ALL SELECT id::text FROM hr.employees WHERE tenant_id = '{company.TenantId}'");
        Assert.Contains(employee.ToString(), people);
        Assert.Equal(
            people.Select(person => $"{person} true true true {company.Owner.Email}").Order(),
            (await factory.OwnerStringsAsync(
                "SELECT coalesce(employee_id, candidate_id) || ' ' || personal || ' ' || health || ' ' || pay || ' ' || viewer_email "
                + $"FROM hr.sensitive_views WHERE item = 'Company data export' AND tenant_id = '{company.TenantId}'")).Order());
        var until = DateTime.UtcNow.AddSeconds(10);
        while (factory.EmailSender.Sent.Skip(before).Count(mail => mail.Kind == "DataExportStarted") < 2 && DateTime.UtcNow < until)
        {
            await Task.Delay(100);
        }

        var told = factory.EmailSender.Sent.Skip(before).Where(mail => mail.Kind == "DataExportStarted").ToList();
        Assert.Equal(new[] { company.Owner.Email, second.Email }.Order(), told.Select(mail => mail.To).Order());
        Assert.All(told, mail => Assert.Contains(company.Owner.Email, mail.Body, StringComparison.Ordinal));
        Assert.All(told, mail => Assert.DoesNotContain("http", mail.Body, StringComparison.Ordinal));
    }

    [Fact]
    public async Task When_the_log_cannot_be_saved_nothing_is_sent_and_the_export_reads_failed()
    {
        var (company, _) = await CompanyWithEmployeeAsync();
        var prepared = await factory.PrepareOkAsync(company);
        await factory.OwnerExecuteAsync("ALTER TABLE hr.sensitive_views ADD CONSTRAINT ck_test_refuse CHECK (item <> 'Company data export') NOT VALID");
        try
        {
            using var response = await DownloadAsync(factory, prepared.Id, prepared.Cookie);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.NotEqual("application/zip", response.Content.Headers.ContentType?.MediaType);
            await DataExportStreamEndTests.AssertFreePlaceAsync(factory.Services, company.TenantId);
        }
        finally
        {
            await factory.OwnerExecuteAsync("ALTER TABLE hr.sensitive_views DROP CONSTRAINT ck_test_refuse");
        }

        Assert.Equal(["Failed"], await factory.OwnerStringsAsync($"SELECT status FROM hr.data_exports WHERE id = '{prepared.Id}'"));
    }

    [Fact]
    public async Task While_one_person_is_locked_the_others_can_still_be_changed_and_the_download_then_goes_on()
    {
        var (company, first) = await CompanyWithEmployeeAsync();
        using var working = TenantScopeKit.Working(company.TenantId);
        // The entries are written in the order of the ids: held is the later person, so the step already locks the first one.
        var held = (await factory.NewActiveEmployeeAsync(company.Client)).Id;
        var prepared = await factory.PrepareOkAsync(company);
        await using var holder = await factory.OpenOwnerAsync();
        await using var holding = await holder.BeginTransactionAsync();
        await LockAsync(holder, held);

        var download = DownloadAsync(factory, prepared.Id, prepared.Cookie);
        await factory.WaitForLockWaitAsync("INSERT INTO hr.sensitive_views");
        // The step holds a key-share lock on the first person while it waits for the held one; it lets go within 2 seconds.
        await using var editor = await factory.OpenOwnerAsync();
        await using var editing = await editor.BeginTransactionAsync();
        await RowSecurityKit.ExecuteAsync(editor, "SET LOCAL lock_timeout = '10s'");
        var waited = Stopwatch.StartNew();
        await LockAsync(editor, first);
        waited.Stop();
        await editing.RollbackAsync();
        Assert.True(waited.Elapsed > TimeSpan.FromMilliseconds(500), $"The first person was never held: {waited.Elapsed}.");
        Assert.True(waited.Elapsed < TimeSpan.FromSeconds(3), $"The first person was held up for {waited.Elapsed}.");
        Assert.False(download.IsCompleted, "Nothing is sent before the log is saved.");

        await holding.RollbackAsync();
        using var response = await download;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_person_who_stays_locked_ends_the_export_with_busy_and_failed()
    {
        var (company, held) = await CompanyWithEmployeeAsync();
        var app = factory.ExportKestrel(new FaultyStorage(), new ExportLimits { LockTries = 2, LockRetryDelay = TimeSpan.FromMilliseconds(100) });
        var prepared = await factory.PrepareOkAsync(company);
        await using var holder = await factory.OpenOwnerAsync();
        await using var holding = await holder.BeginTransactionAsync();
        await LockAsync(holder, held);

        using var browser = app.CreateClient();
        using var response = await browser.SendAsync(DataExportHosts.FileRequest(prepared));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        await DataExportStreamEndTests.AssertFreePlaceAsync(app.Services, company.TenantId);
        Assert.Equal(["Failed"], await factory.OwnerStringsAsync($"SELECT status FROM hr.data_exports WHERE id = '{prepared.Id}'"));
        Assert.Equal(["0"], await factory.OwnerStringsAsync($"SELECT count(*)::text FROM hr.sensitive_views WHERE item = 'Company data export' AND tenant_id = '{company.TenantId}'"));
    }

    [Fact]
    public async Task A_deadlock_counts_as_a_wait_that_was_too_long_and_ends_with_busy()
    {
        var (company, _) = await CompanyWithEmployeeAsync();
        var app = factory.ExportKestrel(new FaultyStorage(), new ExportLimits { LockTries = 2, LockRetryDelay = TimeSpan.FromMilliseconds(100) });
        var prepared = await factory.PrepareOkAsync(company);
        // As PostgreSQL ends one of two transactions that wait for each other (the deletion of the company is the other one).
        await factory.OwnerExecuteAsync(
            "CREATE FUNCTION public.test_deadlock() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'deadlock by the test' USING ERRCODE = '40P01'; END $$;"
            + $"CREATE TRIGGER test_deadlock BEFORE INSERT ON hr.sensitive_views FOR EACH ROW WHEN (NEW.tenant_id = '{company.TenantId}') EXECUTE FUNCTION public.test_deadlock()");
        try
        {
            using var browser = app.CreateClient();
            using var response = await browser.SendAsync(DataExportHosts.FileRequest(prepared));

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
        finally
        {
            await factory.OwnerExecuteAsync("DROP TRIGGER test_deadlock ON hr.sensitive_views; DROP FUNCTION public.test_deadlock()");
        }

        Assert.Equal(["Failed"], await factory.OwnerStringsAsync($"SELECT status FROM hr.data_exports WHERE id = '{prepared.Id}'"));
    }

    [Fact]
    [Trait("AC", "AC-51.18")]
    public async Task A_new_request_while_the_old_one_is_starting_is_told_that_an_export_is_running()
    {
        var (company, held) = await CompanyWithEmployeeAsync();
        var prepared = await factory.PrepareOkAsync(company);
        await using var holder = await factory.OpenOwnerAsync();
        await using var holding = await holder.BeginTransactionAsync();
        await LockAsync(holder, held);
        var download = DownloadAsync(factory, prepared.Id, prepared.Cookie);
        await factory.WaitForLockWaitAsync("INSERT INTO hr.sensitive_views");

        using var second = await factory.PrepareAsync(company);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        await holding.RollbackAsync();
        using var response = await download;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static Task<int> LockAsync(NpgsqlConnection connection, Guid employee) =>
        RowSecurityKit.ExecuteAsync(connection, "SELECT 1 FROM hr.employees WHERE id = @id FOR UPDATE", ("id", employee));

    private async Task<(ExportCompany Company, Guid Employee)> CompanyWithEmployeeAsync()
    {
        var company = await factory.NewExportCompanyAsync();
        using var working = TenantScopeKit.Working(company.TenantId);
        return (company, (await factory.NewActiveEmployeeAsync(company.Client)).Id);
    }
}
