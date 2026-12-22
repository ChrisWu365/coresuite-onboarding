using System.Net;
using CoreSuite.Modules.Identity.Features.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.PlatformKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Renaming a company and changing its last day with access (slice 34).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PlatformEditTests(ApiFactory factory)
{
    private static DateOnly Today => NzCalendar.Today(DateTimeOffset.UtcNow);

    [Fact]
    [Trait("AC", "AC-34.27")]
    [Trait("AC", "AC-34.14")]
    public async Task A_company_is_renamed_and_one_row_records_the_old_and_new_name()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin);
        var name = NewName();

        var renamed = await ReadAsync<TenantDetail>(await RenameAsync(admin, tenant.Id, name, tenant.Version));
        var sameInOtherCase = await ReadAsync<TenantDetail>(await RenameAsync(admin, tenant.Id, name.ToUpperInvariant(), renamed.Version));

        Assert.Equal(name, renamed.Name);
        Assert.Equal(name.ToUpperInvariant(), sameInOtherCase.Name);
        Assert.NotEqual(tenant.Version, renamed.Version);
        var row = (await factory.PlatformHistoryAsync(tenant.Id)).First(entry => entry.Action == AuditAction.TenantRenamed);
        Assert.Equal($"{tenant.Name} -> {name}", row.Note);
    }

    [Theory]
    [Trait("AC", "AC-34.27")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("@other")]
    [InlineData("@toolong")]
    public async Task A_rename_to_an_empty_used_or_too_long_name_is_refused_under_name(string name)
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin);
        var other = await CreateOkAsync(admin);
        var sent = name == "@other" ? other.Name.ToLowerInvariant() : name == "@toolong" ? new string('n', 201) : name;

        using var response = await RenameAsync(admin, tenant.Id, sent, tenant.Version);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("name", await MembersKit.ErrorFieldAsync(response));
        Assert.Equal(tenant.Name, (await GetAsync(admin, tenant.Id)).Name);
    }

    [Fact]
    [Trait("AC", "AC-34.12")]
    [Trait("AC", "AC-34.14")]
    public async Task The_last_day_is_set_changed_and_cleared_at_once_and_each_change_writes_a_row()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Active");

        var today = await ReadAsync<TenantDetail>(await ExpiryAsync(admin, tenant.Id, Iso(Today), tenant.Version));
        var later = await ReadAsync<TenantDetail>(await ExpiryAsync(admin, tenant.Id, Iso(Today.AddDays(40)), today.Version));
        var cleared = await ReadAsync<TenantDetail>(await ExpiryAsync(admin, tenant.Id, null, later.Version));

        Assert.Equal((Today, true), (today.ExpiresOn, today.HasAccess));
        Assert.Equal(Today.AddDays(40), later.ExpiresOn);
        Assert.Null(cleared.ExpiresOn);
        Assert.Null((await factory.StoredAsync(tenant.Id)).ExpiresAt);
        var rows = (await factory.PlatformHistoryAsync(tenant.Id)).Where(row => row.Action == AuditAction.TenantExpiryChanged).ToList();
        Assert.Equal([$"none -> {Iso(Today)}", $"{Iso(Today)} -> {Iso(Today.AddDays(40))}", $"{Iso(Today.AddDays(40))} -> none"], rows.Select(row => row.Note));
    }

    [Fact]
    [Trait("AC", "AC-34.12")]
    public async Task The_stored_end_of_access_is_the_start_of_the_next_new_zealand_day()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin);
        var day = Today.AddDays(10);

        await ReadAsync<TenantDetail>(await ExpiryAsync(admin, tenant.Id, Iso(day), tenant.Version));

        Assert.Equal(NzCalendar.StartOfNextDay(day), (await factory.StoredAsync(tenant.Id)).ExpiresAt);
    }

    [Fact]
    [Trait("AC", "AC-34.12")]
    public async Task A_day_before_today_in_new_zealand_is_refused_under_expires_on_and_changes_nothing()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin);

        using var response = await ExpiryAsync(admin, tenant.Id, Iso(Today.AddDays(-1)), tenant.Version);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("expiresOn", await MembersKit.ErrorFieldAsync(response));
        Assert.Null((await GetAsync(admin, tenant.Id)).ExpiresOn);
    }

    [Fact]
    [Trait("AC", "AC-34.12")]
    public async Task A_last_day_that_has_passed_closes_the_company_to_its_members()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Active");
        var owner = await factory.CreateAdminAsync(tenant.Id);
        using var member = await factory.SignInAsync(owner, tenant.Id);
        await ReadAsync<TenantDetail>(await ExpiryAsync(admin, tenant.Id, Iso(Today), tenant.Version));
        using (var open = await member.GetAsync("/api/admin/members"))
        {
            Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        }

        await factory.ExpireAsync(tenant.Id);

        using var closed = await member.GetAsync("/api/admin/members");
        Assert.Equal("tenant_expired", await ProblemTestKit.ReasonAsync(closed));
        Assert.False((await GetAsync(admin, tenant.Id)).HasAccess);
    }

    [Fact]
    [Trait("AC", "AC-34.11")]
    public async Task An_unknown_company_is_404_on_every_route_that_names_one()
    {
        var admin = await factory.PlatformAdminAsync();
        var missing = Guid.NewGuid().ToString();

        using var get = await admin.GetAsync($"{Url}/{missing}");
        using var rename = await RenameAsync(admin, missing, "X", 1);
        using var status = await StatusAsync(admin, missing, "Active", 1);
        using var expiry = await ExpiryAsync(admin, missing, null, 1);
        using var invite = await InviteOwnerAsync(admin, missing, MembersKit.NewEmail());

        Assert.All(new[] { get, rename, status, expiry, invite }, response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
    }
}
