using System.Net;
using CoreSuite.Modules.Hr.Features.DataExport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CoreSuite.IntegrationTests;

/// <summary>Every way a started download can end leaves a final entry and a free place, over real Kestrel.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DataExportStreamEndTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-51.16")]
    [Trait("AC", "AC-51.20")]
    public async Task A_reader_that_pauses_in_the_directory_of_the_zip_is_stopped_too()
    {
        var storage = new FaultyStorage { Inner = new OneByteStorage() };
        var app = factory.ExportKestrel(storage, new ExportLimits { SlowWindow = TimeSpan.FromSeconds(3), MinimumBytes = 1024 });
        var company = await factory.NewExportCompanyAsync();
        // Small files, many of them: the directory at the end is far larger than the buffers of both sides, which are kept small.
        await factory.InsertDocumentsAsync(company.TenantId, 30_000);
        var prepared = await factory.PrepareOkAsync(company);
        using var browser = app.SlowReader();
        using var response = await browser.SendAsync(DataExportHosts.FileRequest(prepared), HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStreamAsync();
        await ReadUntilDirectoryAsync(body);

        await factory.WaitForExportAsync(prepared.Id, "Stopped");
        await AssertFreePlaceAsync(app.Services, company.TenantId);
        await CutOff.AssertNotAZipAsync(body);
    }

    [Fact]
    [Trait("AC", "AC-51.16")]
    public async Task A_reader_that_leaves_while_the_owners_are_told_leaves_no_export_running()
    {
        var app = factory.ExportKestrel(new FaultyStorage(), new ExportLimits());
        var company = await factory.NewExportCompanyAsync();
        var prepared = await factory.PrepareOkAsync(company);
        using var leave = new CancellationTokenSource();
        app.Services.GetRequiredService<StartHook>().BeforeNotify = async ct =>
        {
            await leave.CancelAsync();
            await Task.WhenAny(Task.Delay(TimeSpan.FromSeconds(5), ct));
        };
        using var browser = app.CreateClient();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => browser.SendAsync(DataExportHosts.FileRequest(prepared), leave.Token));

        await factory.WaitForExportAsync(prepared.Id, "Stopped");
        await AssertFreePlaceAsync(app.Services, company.TenantId);
    }

    [Theory]
    [Trait("AC", "AC-51.17")]
    [InlineData("Completed")]
    [InlineData("Failed")]
    public async Task The_end_of_an_export_is_saved_also_after_a_short_database_error(string end)
    {
        var storage = new FaultyStorage { Inner = new OneByteStorage() };
        if (end == "Failed")
        {
            storage.BeforeRead = () => throw new InvalidOperationException("The disk broke.");
        }

        var app = factory.ExportKestrel(storage, new ExportLimits());
        var company = await factory.NewExportCompanyAsync();
        await factory.InsertDocumentsAsync(company.TenantId, 1);
        var prepared = await factory.PrepareOkAsync(company);
        var name = $"test_end_{prepared.Id:N}";
        await factory.OwnerExecuteAsync(
            $"CREATE SEQUENCE hr.{name}_tries; "
            + $"CREATE FUNCTION hr.{name}() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER AS $$ BEGIN "
            + $"IF nextval('hr.{name}_tries') <= 2 THEN RAISE EXCEPTION 'a short database error'; END IF; RETURN NEW; END $$; "
            + $"CREATE TRIGGER {name} BEFORE UPDATE ON hr.data_exports FOR EACH ROW WHEN (NEW.id = '{prepared.Id}' AND NEW.status = '{end}') "
            + $"EXECUTE FUNCTION hr.{name}()");
        try
        {
            using var browser = app.CreateClient();
            // The failed case cuts the connection off.
            await Record.ExceptionAsync(async () => (await browser.SendAsync(DataExportHosts.FileRequest(prepared))).Dispose());

            await factory.WaitForExportAsync(prepared.Id, end);
            Assert.Equal(end, await factory.ExportStatusAsync(prepared.Id));
        }
        finally
        {
            await factory.OwnerExecuteAsync(
                $"DROP TRIGGER {name} ON hr.data_exports; DROP FUNCTION hr.{name}(); DROP SEQUENCE hr.{name}_tries");
        }
    }

    [Fact]
    [Trait("AC", "AC-51.13")]
    public async Task The_end_of_an_export_waits_for_the_lock_of_its_entry()
    {
        var storage = new FaultyStorage { Inner = new OneByteStorage() };
        var app = factory.ExportKestrel(storage, new ExportLimits());
        var company = await factory.NewExportCompanyAsync();
        await factory.InsertDocumentsAsync(company.TenantId, 1);
        var prepared = await factory.PrepareOkAsync(company);
        await using var holder = await factory.OpenOwnerAsync();
        await using var holding = await holder.BeginTransactionAsync();
        // Taken while the files go out, after the start. A key share lock does not stop an update, only FOR UPDATE.
        storage.BeforeRead = () => RowSecurityKit.ExecuteAsync(holder, $"SELECT 1 FROM hr.data_exports WHERE id = '{prepared.Id}' FOR KEY SHARE");
        using var browser = app.CreateClient();

        var download = browser.SendAsync(DataExportHosts.FileRequest(prepared));

        await factory.WaitForLockWaitAsync("hr.data_exports%FOR UPDATE");
        Assert.Equal("Running", await factory.ExportStatusAsync(prepared.Id));
        await holding.RollbackAsync();
        using var response = await download;
        await factory.WaitForExportAsync(prepared.Id, "Completed");
    }

    [Fact]
    [Trait("AC", "AC-51.17")]
    public async Task A_download_ended_by_a_server_shutdown_reads_failed()
    {
        var storage = new FaultyStorage { Inner = new OneByteStorage() };
        using var app = factory.ExportKestrel(storage, new ExportLimits(), own: true);
        var company = await factory.NewExportCompanyAsync();
        await factory.InsertDocumentsAsync(company.TenantId, 1);
        var prepared = await factory.PrepareOkAsync(company);
        var stopping = new TaskCompletionSource();
        storage.BeforeRead = async () =>
        {
            app.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
            stopping.SetResult();
            await Task.Delay(TimeSpan.FromSeconds(5));
        };
        using var browser = app.CreateClient();
        var response = await browser.SendAsync(DataExportHosts.FileRequest(prepared), HttpCompletionOption.ResponseHeadersRead);
        await stopping.Task;

        // The server's own shutdown closes the connections; here the test does.
        response.Dispose();

        await factory.WaitForExportAsync(prepared.Id, "Failed");
        Assert.Equal("Failed", await factory.ExportStatusAsync(prepared.Id));
    }

    private static async Task ReadUntilDirectoryAsync(Stream body)
    {
        // "PK\x01\x02" starts an entry of the directory; the last bytes of a piece are kept for a signature across two.
        byte[] signature = [0x50, 0x4B, 0x01, 0x02];
        var piece = new byte[8192];
        var kept = 0;
        while (true)
        {
            var read = await body.ReadAsync(piece.AsMemory(kept));
            Assert.True(read > 0, "The file ended before its directory.");
            var have = kept + read;
            if (piece.AsSpan(0, have).IndexOf(signature) >= 0)
            {
                return;
            }

            kept = Math.Min(3, have);
            piece.AsSpan(have - kept, kept).CopyTo(piece);
        }
    }

    // The place is given back after the status is saved, so wait a moment for it.
    internal static async Task AssertFreePlaceAsync(IServiceProvider services, string tenantId)
    {
        var (slots, id) = (services.GetRequiredService<ExportSlots>(), Guid.NewGuid());
        var outcome = slots.Reserve(tenantId, id).Outcome;
        for (var i = 0; i < 100 && outcome != SlotOutcome.Taken; i++)
        {
            await Task.Delay(100);
            outcome = slots.Reserve(tenantId, id).Outcome;
        }

        slots.Release(tenantId, id);
        Assert.Equal(SlotOutcome.Taken, outcome);
    }
}
