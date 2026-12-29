using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.DataExports;
using CoreSuite.Modules.Hr.Features.DataExport;
using CoreSuite.Modules.Hr.Features.DataExport.ListDataExports;
using CoreSuite.Modules.Hr.Features.DataExport.PrepareDataExport;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.DataExportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Two things that happen at the same moment, each made to happen at its worst point by a hook.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DataExportRaceTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-51.13")]
    public async Task An_export_that_ends_while_the_list_is_made_is_not_called_failed()
    {
        var app = factory.ExportKestrel(new FaultyStorage(), new ExportLimits());
        var company = await factory.NewExportCompanyAsync();
        var prepared = await factory.PrepareOkAsync(company);
        var slots = app.Services.GetRequiredService<ExportSlots>();
        Assert.Equal(SlotOutcome.Taken, slots.Start(company.TenantId, prepared.Id));
        await factory.OwnerExecuteAsync($"UPDATE hr.data_exports SET status = 'Running', started_at = now() WHERE id = '{prepared.Id}'");
        // As a download ends: the outcome is committed, then the place is released.
        app.Services.GetRequiredService<AfterRead>().Once = async () =>
        {
            await factory.OwnerExecuteAsync($"UPDATE hr.data_exports SET status = 'Completed', ended_at = now() WHERE id = '{prepared.Id}'");
            slots.Release(company.TenantId, prepared.Id);
        };
        DataExportsResponse? list = null;

        await TenantScope.RunAsync(app.Services, company.TenantId, async provider =>
            list = await provider.GetRequiredService<ListDataExportsHandler>().HandleAsync(default));

        Assert.Equal(DataExportStatus.Completed, Assert.Single(list!.Exports).Status);
    }

    [Fact]
    [Trait("AC", "AC-51.20")]
    public async Task Of_two_requests_at_the_same_moment_exactly_one_is_confirmed_and_can_be_downloaded()
    {
        var company = await factory.NewExportCompanyAsync();
        var other = await factory.CreateAdminAsync(company.TenantId);
        // Signing in sets up the authenticator app.
        using var signedIn = await factory.SignInAsync(other, company.TenantId);
        PreparedExport? second = null;
        Result<DataExportResponse>? first = null;
        var response = new DefaultHttpContext().Response;
        await TenantScope.RunAsync(factory.Services, company.TenantId, async provider =>
        {
            var hook = new StartHook();
            // The first has its place and checks its code; the second asks and is confirmed meanwhile.
            hook.BeforeConfirm = async () => second = await factory.PrepareOkAsync(company);
            var handler = new PrepareDataExportHandler(
                provider.GetRequiredService<HrDbContext>(), new Member(other),
                new HookedMembers(provider, hook), factory.Services.GetRequiredService<ExportSlots>(),
                factory.Services.GetRequiredService<ExportTickets>());
            var code = await TwoFactorKit.NextCodeAsync(factory, other.Email);
            first = await handler.HandleAsync(new CreateDataExportRequest(code), response, default);
        });

        Assert.True(first!.IsFailure, "Both were confirmed.");
        Assert.Equal(DataExportErrors.ExportRunning, first.Error);
        Assert.Equal(0, response.Headers.SetCookie.Count);
        using var download = await DownloadAsync(factory, second!.Id, second.Cookie);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-51.20")]
    public async Task A_request_whose_place_is_gone_after_it_was_recorded_is_refused_and_its_export_ends()
    {
        var app = factory.ExportKestrel(new FaultyStorage(), new ExportLimits());
        var company = await factory.NewExportCompanyAsync();
        var slots = app.Services.GetRequiredService<ExportSlots>();
        var reads = app.Services.GetRequiredService<AfterRead>();
        var other = Guid.NewGuid();
        // The first read is the lock of the open exports; the next is the INSERT, after the last check of the place.
        reads.Once = () =>
        {
            reads.Once = () =>
            {
                Assert.Equal(SlotOutcome.Taken, slots.Reserve(company.TenantId, other).Outcome);
                return Task.CompletedTask;
            };
            return Task.CompletedTask;
        };
        Result<DataExportResponse>? result = null;
        var response = new DefaultHttpContext().Response;

        await TenantScope.RunAsync(app.Services, company.TenantId, async provider =>
        {
            var handler = new PrepareDataExportHandler(
                provider.GetRequiredService<HrDbContext>(), new Member(company.Owner),
                provider.GetRequiredService<IDataExportMembers>(), slots, provider.GetRequiredService<ExportTickets>());
            var code = await TwoFactorKit.NextCodeAsync(factory, company.Owner.Email);
            result = await handler.HandleAsync(new CreateDataExportRequest(code), response, default);
        });
        slots.Release(company.TenantId, other);

        Assert.Equal(DataExportErrors.ExportRunning, result!.Error);
        Assert.Equal(0, response.Headers.SetCookie.Count);
        Assert.Equal(["NotStarted"], await factory.OwnerStringsAsync($"SELECT status FROM hr.data_exports WHERE tenant_id = '{company.TenantId}'"));
    }

    private sealed class Member(KitUser user) : ICurrentUser
    {
        public string? UserId => user.Id.ToString();

        public string? Email => user.Email;
    }
}
