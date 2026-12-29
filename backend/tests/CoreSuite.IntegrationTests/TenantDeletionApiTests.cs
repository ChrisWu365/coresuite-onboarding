using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Identity.Features.Platform;
using CoreSuite.Modules.Identity.Features.Platform.ListDeletedTenants;
using CoreSuite.Modules.Identity.Platform.Deletion;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;

namespace CoreSuite.IntegrationTests;

/// <summary>Asking for a deletion, cancelling it and the proof (slice 60).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantDeletionApiTests(ApiFactory factory)
{
    private async Task<(HttpClient Client, KitUser User)> AdministratorAsync()
    {
        var user = await factory.CreateUserAsync();
        await factory.GrantPlatformAsync(user.Id);
        return (await factory.SignInAsync(user, null), user);
    }

    private static Task<HttpResponseMessage> ScheduleAsync(HttpClient client, string id, string name, string code, uint version) =>
        client.PostAsJsonAsync($"{PlatformKit.Url}/{id}/deletion", new { companyName = name, reason = "ContractEnded", code, version });

    private static Task<HttpResponseMessage> CancelAsync(HttpClient client, string id, uint version) =>
        client.PostAsJsonAsync($"{PlatformKit.Url}/{id}/deletion/cancel", new { version });

    private async Task AssertEmailAsync(string to, string subjectPart, string bodyPart)
    {
        for (var i = 0; i < 100; i++)
        {
            if (factory.EmailSender.Sent.Any(mail => mail.To == to && mail.Subject.Contains(subjectPart, StringComparison.Ordinal)
                && mail.Body.Contains(bodyPart, StringComparison.Ordinal) && !mail.Body.Contains("http", StringComparison.Ordinal)))
            {
                return;
            }

            await Task.Delay(50);
        }

        Assert.Fail($"No '{subjectPart}' email.");
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string text)
    {
        using (response)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == status && body.Contains(text, StringComparison.Ordinal), $"{response.StatusCode}: {body}");
        }
    }

    [Fact]
    [Trait("AC", "AC-60.2")]
    [Trait("AC", "AC-60.3")]
    [Trait("AC", "AC-60.4")]
    [Trait("AC", "AC-60.9")]
    public async Task A_deletion_needs_the_name_then_a_code_and_tells_every_member()
    {
        var company = await factory.NewExportCompanyAsync();
        var member = await factory.MemberOfAsync(company.TenantId);
        var (client, administrator) = await AdministratorAsync();
        var detail = await PlatformKit.GetAsync(client, company.TenantId);
        var code = await TwoFactorKit.NextCodeAsync(factory, administrator.Email);

        await AssertProblemAsync(await ScheduleAsync(client, company.TenantId, "Not it", code, detail.Version), HttpStatusCode.BadRequest, "companyName");
        await AssertProblemAsync(await ScheduleAsync(client, company.TenantId, detail.Name, "000000x", detail.Version), HttpStatusCode.BadRequest, "\"code\"");
        await AssertProblemAsync(await ScheduleAsync(client, company.TenantId, detail.Name, code, detail.Version + 1), HttpStatusCode.Conflict, "tenant_stale");
        using var response = await ScheduleAsync(
            client, company.TenantId, detail.Name, await TwoFactorKit.NextCodeAsync(factory, administrator.Email), detail.Version);
        var leaving = await PlatformKit.ReadAsync<TenantDetail>(response, HttpStatusCode.Created);

        Assert.Equal((TenantStatus.Leaving, false, false), (leaving.Status, leaving.CanBeDeleted, leaving.HasAccess));
        Assert.Equal(TimeSpan.FromDays(90), leaving.Deletion!.DueAt - leaving.Deletion.RequestedAt);
        Assert.Equal(TenantDeletionReason.ContractEnded, leaving.Deletion.Reason);
        // The due moment lies within a day, and that day is the one the data goes.
        var day = NzCalendar.Today(leaving.Deletion.DueAt).ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
        await AssertEmailAsync(company.Owner.Email, "will be deleted", $"On {day} (New Zealand time)");
        await AssertEmailAsync(company.Owner.Email, "will be deleted", company.TenantId);
        await AssertEmailAsync(member.Email, "will be deleted", company.TenantId);
        await AssertProblemAsync(
            await ScheduleAsync(client, company.TenantId, detail.Name, await TwoFactorKit.NextCodeAsync(factory, administrator.Email), leaving.Version),
            HttpStatusCode.Conflict, "tenant_leaving");
    }

    [Fact]
    [Trait("AC", "AC-60.2")]
    public async Task Wrong_codes_count_towards_the_lock_and_a_locked_account_is_refused()
    {
        var company = await factory.NewExportCompanyAsync();
        var (client, administrator) = await AdministratorAsync();
        var detail = await PlatformKit.GetAsync(client, company.TenantId);
        var wrong = 0;
        var response = await ScheduleAsync(client, company.TenantId, detail.Name, "000000x", detail.Version);
        while (response.StatusCode == HttpStatusCode.BadRequest && wrong < 20)
        {
            wrong++;
            response.Dispose();
            response = await ScheduleAsync(client, company.TenantId, detail.Name, "000000x", detail.Version);
        }

        Assert.True(wrong > 0);
        await AssertProblemAsync(response, HttpStatusCode.Conflict, "account_locked");
        await AssertProblemAsync(
            await ScheduleAsync(client, company.TenantId, detail.Name, await TwoFactorKit.NextCodeAsync(factory, administrator.Email), detail.Version),
            HttpStatusCode.Conflict, "account_locked");
        Assert.Equal(0, await factory.CountAsync("identity.tenant_deletions", $"tenant_id = '{company.TenantId}'"));
    }

    [Fact]
    [Trait("AC", "AC-60.7")]
    [Trait("AC", "AC-60.9")]
    public async Task A_cancellation_gives_back_exactly_the_status_and_last_day_without_a_code()
    {
        var company = await factory.NewExportCompanyAsync();
        var (client, administrator) = await AdministratorAsync();
        await factory.OwnerExecuteAsync(
            $"UPDATE identity.tenants SET status = 'Suspended', expires_at = '2020-01-01T00:00:00Z' WHERE id = '{company.TenantId}'");
        var before = await PlatformKit.GetAsync(client, company.TenantId);
        await AssertProblemAsync(await CancelAsync(client, company.TenantId, before.Version), HttpStatusCode.Conflict, "not_leaving");
        using var scheduled = await ScheduleAsync(
            client, company.TenantId, before.Name, await TwoFactorKit.NextCodeAsync(factory, administrator.Email), before.Version);
        var leaving = await PlatformKit.ReadAsync<TenantDetail>(scheduled, HttpStatusCode.Created);

        using var response = await CancelAsync(client, company.TenantId, leaving.Version);
        var after = await PlatformKit.ReadAsync<TenantDetail>(response);

        Assert.Equal((TenantStatus.Suspended, before.ExpiresOn, true), (after.Status, after.ExpiresOn, after.CanBeDeleted));
        Assert.Null(after.Deletion);
        Assert.Equal(1, await factory.CountAsync("identity.tenant_deletions", $"tenant_id = '{company.TenantId}' AND status = 'Cancelled'"));
        await AssertEmailAsync(company.Owner.Email, "will not be deleted", company.TenantId);
    }

    [Fact]
    [Trait("AC", "AC-60.1")]
    [Trait("AC", "AC-60.2")]
    public async Task The_first_company_an_unknown_one_and_a_person_without_the_right_are_refused()
    {
        var company = await factory.NewExportCompanyAsync();
        var (client, administrator) = await AdministratorAsync();
        var first = await PlatformKit.GetAsync(client, DefaultTenant.Id);
        Assert.False(first.CanBeDeleted);

        await AssertProblemAsync(
            await ScheduleAsync(client, DefaultTenant.Id, first.Name, await TwoFactorKit.NextCodeAsync(factory, administrator.Email), first.Version),
            HttpStatusCode.Conflict, "first_company");
        using var unknown = await ScheduleAsync(client, Guid.NewGuid().ToString(), "x", "123456", 1);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        using var refused = await ScheduleAsync(company.Client, company.TenantId, "x", "123456", 1);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-60.13")]
    [Trait("AC", "AC-60.18")]
    public async Task The_list_shows_a_deleted_company_with_numbers_and_the_files_left()
    {
        var company = await factory.NewExportCompanyAsync();
        var (client, _) = await AdministratorAsync();
        await factory.InsertDocumentsAsync(company.TenantId, 3);
        await factory.RequestAsync(company.TenantId);
        await factory.EraseAsync(company.TenantId);

        var list = await client.GetFromJsonAsync<List<DeletedTenant>>("/api/platform/tenant-deletions");

        var proof = list!.Single(one => one.TenantId == company.TenantId);
        Assert.Equal((TenantDeletionStatus.DeletingFiles, 3, 3), (proof.Status, proof.FileCount, proof.FilesLeft));
        Assert.Equal(3, proof.RowCounts.Single(row => row.Name == "hr.documents").Count);
        Assert.Equal(list!.OrderByDescending(one => one.DeletedAt).Select(one => one.Id), list!.Select(one => one.Id));
        using var cancel = await CancelAsync(client, company.TenantId, 1);
        Assert.Equal(HttpStatusCode.NotFound, cancel.StatusCode);
    }
}
