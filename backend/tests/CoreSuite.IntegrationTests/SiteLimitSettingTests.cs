using System.Net;
using System.Text.Json;
using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using System.Net.Http.Json;

namespace CoreSuite.IntegrationTests;

/// <summary>Setting a limit (slice 55): who may, in which order the refusals come, and the history.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SiteLimitSettingTests(ApiFactory factory)
{
    private sealed record Setup(string TenantId, HttpClient Owner, KitUser OwnerUser, KitUser Member, Guid SiteA, Guid SiteB, string A, string B);

    private static Task<Setup>? built;

    private async Task<Setup> SetupAsync()
    {
        var setup = await (built ??= BuildAsync());
        await factory.WriteLimitAsync(setup.TenantId, setup.Member.Id, false, []);
        return setup;
    }

    private async Task<Setup> BuildAsync()
    {
        var tenantId = await factory.CreateTenantAsync();
        var ownerUser = await factory.CreateMemberAsync(tenantId, SystemRole.Owner);
        var member = await factory.CreateMemberAsync(tenantId, SystemRole.Member);
        var owner = await factory.SignInAsync(ownerUser, tenantId);
        var a = await owner.NewSiteAsync();
        var b = await owner.NewSiteAsync();
        return new Setup(tenantId, owner, ownerUser, member, a.Id, b.Id, a.Name, b.Name);
    }

    [Fact]
    [Trait("AC", "AC-55.1")]
    [Trait("AC", "AC-55.4")]
    public async Task Refusals_come_in_the_stated_order()
    {
        var setup = await SetupAsync();
        var admin = await factory.CreateMemberAsync(setup.TenantId, SystemRole.Admin);
        var adminClient = await factory.SignInAsync(admin, setup.TenantId);
        var unknownSite = Guid.NewGuid();

        await AssertAsync(await MembersKit.SetSitesAsync(setup.Owner, Guid.NewGuid(), false, setup.SiteA), HttpStatusCode.BadRequest, "siteIds");
        var tooMany = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToArray();
        await AssertAsync(await MembersKit.SetSitesAsync(setup.Owner, Guid.NewGuid(), true, tooMany), HttpStatusCode.BadRequest, "siteIds");
        await AssertAsync(await MembersKit.SetSitesAsync(setup.Owner, Guid.NewGuid(), true, unknownSite), HttpStatusCode.NotFound);
        // An Admin does not hold everything an Owner holds: 403 before the Owner rule.
        await AssertAsync(await MembersKit.SetSitesAsync(adminClient, setup.OwnerUser.Id, true, unknownSite), HttpStatusCode.Forbidden);
        await AssertAsync(await MembersKit.SetSitesAsync(setup.Owner, setup.OwnerUser.Id, true, unknownSite), HttpStatusCode.Conflict, "status");
        await AssertAsync(await MembersKit.SetSitesAsync(adminClient, admin.Id, true, unknownSite), HttpStatusCode.Conflict, "status");
        await AssertAsync(await MembersKit.SetSitesAsync(setup.Owner, setup.Member.Id, true, unknownSite), HttpStatusCode.BadRequest, "siteIds");
    }

    [Fact]
    [Trait("AC", "AC-55.1")]
    [Trait("AC", "AC-55.5")]
    [Trait("AC", "AC-55.6")]
    public async Task A_limit_is_shown_and_written_to_the_history_once()
    {
        var setup = await SetupAsync();

        using var set = await MembersKit.SetSitesAsync(setup.Owner, setup.Member.Id, true, setup.SiteA, setup.SiteB, setup.SiteA);
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        var response = (await set.Content.ReadFromJsonAsync<MemberResponse>())!;
        Assert.True(response.SiteLimited);
        Assert.Equal(new[] { setup.SiteA, setup.SiteB }.Order(), response.SiteIds.Order());
        await AssertAsync(await MembersKit.SetSitesAsync(setup.Owner, setup.Member.Id, true, setup.SiteB, setup.SiteA), HttpStatusCode.OK);
        await AssertAsync(await MembersKit.SetSitesAsync(setup.Owner, setup.Member.Id, true), HttpStatusCode.OK);
        await AssertAsync(await MembersKit.SetSitesAsync(setup.Owner, setup.Member.Id, false), HttpStatusCode.OK);

        var notes = (await factory.HistoryAsync(setup.TenantId))
            .Where(row => row.Action == AuditAction.MemberSitesChanged && row.SubjectId == setup.Member.Id)
            .Select(row => row.Note).ToList();
        var both = string.Join(", ", new[] { setup.A, setup.B }.Order(StringComparer.Ordinal));
        Assert.Equal([$"All sites → Only: {both}", $"Only: {both} → Only: no site", "Only: no site → All sites"], notes);
    }

    [Fact]
    [Trait("AC", "AC-55.2")]
    [Trait("AC", "AC-55.3")]
    [Trait("AC", "AC-55.6")]
    public async Task An_invitation_carries_a_checked_limit_and_resending_keeps_it()
    {
        var setup = await SetupAsync();
        var role = await MembersKit.RoleIdAsync(setup.Owner, SystemRole.Member);
        var ownerRole = await MembersKit.RoleIdAsync(setup.Owner, SystemRole.Owner);
        Task<HttpResponseMessage> Invite(Guid roleId, bool siteLimited, params Guid[] siteIds) => setup.Owner.PostAsJsonAsync(
            "/api/admin/members/invitations", new { email = MembersKit.NewEmail(), roleId, siteLimited, siteIds });

        await AssertAsync(await Invite(role, false, setup.SiteA), HttpStatusCode.BadRequest, "siteIds");
        await AssertAsync(await Invite(ownerRole, true), HttpStatusCode.BadRequest, "siteIds");
        await AssertAsync(await Invite(role, true, Guid.NewGuid()), HttpStatusCode.BadRequest, "siteIds");
        using var made = await Invite(role, true, setup.SiteA);
        Assert.Equal(HttpStatusCode.Created, made.StatusCode);
        var invitation = (await made.Content.ReadFromJsonAsync<InvitationResponse>())!;
        using var resent = await MembersKit.PostAsync(setup.Owner, invitation.Id, "resend");
        var again = (await resent.Content.ReadFromJsonAsync<InvitationResponse>())!;
        Assert.True(again.SiteLimited);
        Assert.Equal([setup.SiteA], again.SiteIds);
        var note = (await factory.HistoryAsync(setup.TenantId)).Single(row => row.Action == AuditAction.MemberInvited && row.SubjectId == invitation.Id).Note;
        Assert.Equal($"Member, only: {setup.A}", note);
    }

    [Fact]
    [Trait("AC", "AC-55.3")]
    public async Task A_limited_member_cannot_become_an_owner()
    {
        var setup = await SetupAsync();
        await factory.WriteLimitAsync(setup.TenantId, setup.Member.Id, true, [setup.SiteA]);
        var ownerRole = await MembersKit.RoleIdAsync(setup.Owner, SystemRole.Owner);

        await AssertAsync(await MembersKit.ChangeRoleAsync(setup.Owner, setup.Member.Id, ownerRole), HttpStatusCode.Conflict, "status");
    }

    private static async Task AssertAsync(HttpResponseMessage response, HttpStatusCode status, string? field = null)
    {
        using (response)
        {
            Assert.Equal(status, response.StatusCode);
            if (field is not null)
            {
                using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                Assert.Equal([field], body.RootElement.GetProperty("errors").EnumerateObject().Select(property => property.Name));
            }
        }
    }
}
