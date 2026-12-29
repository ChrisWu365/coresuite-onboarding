using CoreSuite.Modules.Identity.Platform.Deletion;

namespace CoreSuite.IntegrationTests;

/// <summary>The round that deletes a due company, its proof and its emails (slice 60).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantDeletionRoundTests(ApiFactory factory) : DeletionRoundTest(factory)
{
    private readonly ApiFactory _factory = factory;

    [Fact]
    [Trait("AC", "AC-60.10")]
    [Trait("AC", "AC-60.12")]
    [Trait("AC", "AC-60.18")]
    [Trait("AC", "AC-60.20")]
    public async Task A_round_deletes_the_due_company_completely_and_leaves_a_proof()
    {
        var doomed = await _factory.NewFullCompanyAsync();
        var other = await _factory.NewFullCompanyAsync();
        var keys = await _factory.StorageKeysAsync(doomed.Id);
        var before = await _factory.SnapshotAsync(other.Id);
        await _factory.RequestAsync(doomed.Id);

        await _factory.RunRoundAsync();

        Assert.Equal(0, await _factory.CompanyCountAsync(doomed.Id));
        Assert.Equal("Completed", await _factory.StatusOfAsync(doomed.Id));
        Assert.Equal(0, await _factory.CountAsync("hr.deleted_files", $"tenant_id = '{doomed.Id}'"));
        foreach (var key in keys)
        {
            Assert.Null(await _factory.FileHashAsync(key));
        }

        Assert.Equal(before, await _factory.SnapshotAsync(other.Id));
        var line = Assert.Single(await _factory.LinesOfAsync(doomed.Id));
        Assert.Equal((await _factory.DeletionIdAsync(doomed.Id), keys.Count, TenantDeletionReason.ContractEnded), (line.Id, line.FileCount, line.Reason));
        Assert.Equal(1, line.RowCounts["identity.tenants"]);
        Assert.Equal(keys.Count, line.RowCounts["hr.documents"]);
    }

    [Fact]
    [Trait("AC", "AC-60.9")]
    [Trait("AC", "AC-60.20")]
    public async Task The_former_members_are_told_and_the_administrator_who_asked_gets_the_proof()
    {
        var company = await _factory.NewExportCompanyAsync();
        var member = await _factory.MemberOfAsync(company.TenantId);
        var administrator = await _factory.CreateUserAsync();
        await _factory.RequestAsync(company.TenantId, "now() - interval '91 days'", administrator.Id);

        await _factory.RunRoundAsync();
        var sent = await _factory.EmailsAsync();

        foreach (var address in new[] { company.Owner.Email, member.Email })
        {
            var notice = Assert.Single(sent, mail => mail.To == address && mail.Subject.Contains("was deleted", StringComparison.Ordinal));
            Assert.Contains("stored files are being removed now", notice.Body, StringComparison.Ordinal);
            Assert.DoesNotContain("http", notice.Body, StringComparison.Ordinal);
            Assert.Contains(company.TenantId, notice.Body, StringComparison.Ordinal);
        }

        var proof = Assert.Single(sent, mail => mail.To == administrator.Email);
        Assert.Contains(company.TenantId, proof.Body, StringComparison.Ordinal);
        Assert.Contains("identity.tenants: 1", proof.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(company.Owner.Email, proof.Body, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-60.10")]
    [Trait("AC", "AC-60.22")]
    public async Task Nothing_happens_to_a_company_that_is_not_due_cancelled_or_held()
    {
        var early = await _factory.NewExportCompanyAsync();
        var cancelled = await _factory.NewExportCompanyAsync();
        var held = await _factory.NewExportCompanyAsync();
        var due = await _factory.NewExportCompanyAsync();
        await _factory.RequestAsync(early.TenantId, "now() - interval '89 days'");
        await _factory.RequestAsync(cancelled.TenantId);
        await _factory.OwnerExecuteAsync(
            $"UPDATE identity.tenant_deletions SET status = 'Cancelled' WHERE tenant_id = '{cancelled.TenantId}';"
            + $"UPDATE identity.tenants SET status = 'Active', status_before_leaving = NULL WHERE id = '{cancelled.TenantId}'");
        await _factory.RequestAsync(held.TenantId);
        await _factory.OwnerExecuteAsync($"UPDATE identity.tenant_deletions SET held_at = now() WHERE tenant_id = '{held.TenantId}'");
        await _factory.RequestAsync(due.TenantId);

        using (_factory.Logs.Start())
        {
            await _factory.RunRoundAsync();
            Assert.DoesNotContain(_factory.Errors(), message => message.Contains(held.TenantId, StringComparison.Ordinal));
        }

        foreach (var kept in new[] { early, cancelled, held })
        {
            Assert.Equal(1, await _factory.CompanyCountAsync(kept.TenantId));
            Assert.Empty(await _factory.LinesOfAsync(kept.TenantId));
            Assert.DoesNotContain(await _factory.EmailsAsync(), mail => mail.To == kept.Owner.Email && mail.Subject.Contains("was deleted", StringComparison.Ordinal));
        }

        Assert.Equal(0, await _factory.CompanyCountAsync(due.TenantId));
    }

    [Fact]
    [Trait("AC", "AC-60.11")]
    public async Task The_failure_of_one_company_does_not_stop_the_next()
    {
        var broken = await _factory.NewExportCompanyAsync();
        var fine = await _factory.NewExportCompanyAsync();
        await _factory.RequestAsync(broken.TenantId, "now() - interval '92 days'");
        await _factory.RequestAsync(fine.TenantId);
        using (await _factory.RefusingDeleteOfAsync(broken.TenantId))
        using (_factory.Logs.Start())
        {
            await _factory.RunRoundAsync();
            Assert.Contains(_factory.Errors(), message => message.Contains(broken.TenantId, StringComparison.Ordinal));
        }

        Assert.Equal((1L, 0L), (await _factory.CompanyCountAsync(broken.TenantId), await _factory.CompanyCountAsync(fine.TenantId)));
    }

    [Fact]
    [Trait("AC", "AC-60.9")]
    public async Task The_reminder_goes_once_14_days_before_and_not_for_held_or_past_due()
    {
        var soon = await _factory.NewExportCompanyAsync();
        var member = await _factory.MemberOfAsync(soon.TenantId);
        var later = await _factory.NewExportCompanyAsync();
        var held = await _factory.NewExportCompanyAsync();
        await _factory.RequestAsync(soon.TenantId, "now() - interval '77 days'");
        await _factory.RequestAsync(later.TenantId, "now() - interval '75 days'");
        await _factory.RequestAsync(held.TenantId, "now() - interval '80 days'");
        await _factory.OwnerExecuteAsync($"UPDATE identity.tenant_deletions SET held_at = now() WHERE tenant_id = '{held.TenantId}'");

        await _factory.RunRoundAsync();
        await _factory.RunRoundAsync();
        var sent = await _factory.EmailsAsync();

        bool Reminder(SentEmail mail, string to) => mail.To == to && mail.Subject.Contains("Reminder", StringComparison.Ordinal);
        Assert.Single(sent, mail => Reminder(mail, soon.Owner.Email));
        Assert.Single(sent, mail => Reminder(mail, member.Email));
        Assert.DoesNotContain(sent, mail => Reminder(mail, later.Owner.Email) || Reminder(mail, held.Owner.Email));
    }

    [Theory]
    [Trait("AC", "AC-60.9")]
    [InlineData(-720)]
    [InlineData(-10)]
    public async Task The_reminder_names_the_new_zealand_day_on_which_the_deletion_is_due(int minutesBeforeMidnight)
    {
        var company = await _factory.NewExportCompanyAsync();
        var day = CoreSuite.SharedKernel.NzCalendar.Today(DateTimeOffset.UtcNow).AddDays(-80);
        var requested = CoreSuite.SharedKernel.NzCalendar.StartOfNextDay(day).AddMinutes(minutesBeforeMidnight).ToUniversalTime();
        await _factory.RequestAsync(
            company.TenantId, "'" + requested.ToString("O", System.Globalization.CultureInfo.InvariantCulture) + "'::timestamptz");

        await _factory.RunRoundAsync();
        var sent = await _factory.EmailsAsync();

        var due = CoreSuite.SharedKernel.NzCalendar.Today(requested.AddDays(TenantDeletion.WaitingDays));
        var mail = Assert.Single(sent, one => one.To == company.Owner.Email && one.Subject.Contains("Reminder", StringComparison.Ordinal));
        Assert.Contains(
            "On " + due.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) + " (New Zealand time)",
            mail.Body, StringComparison.Ordinal);
    }
}
