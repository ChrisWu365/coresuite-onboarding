using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using static CoreSuite.IntegrationTests.MembersKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The member list, role changes, removal and leaving (slice 33), with the owner rules and the next-request effects.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class MembersManageTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-33.15")]
    public async Task The_list_shows_members_with_role_and_since_and_open_invitations_with_who_invited_and_whether_expired()
    {
        var tenant = await factory.NewTenantAsync();
        var member = await factory.CreateMemberAsync(tenant.Id, SystemRole.Member);
        var role = await RoleIdAsync(tenant.Client, SystemRole.Admin);
        var fresh = await InviteOkAsync(tenant.Client, NewEmail(), role);
        var stale = await InviteOkAsync(tenant.Client, NewEmail(), role);
        await factory.ExpireAsync(stale.Id);

        var list = await ListAsync(tenant.Client);

        Assert.Equal(2, list.Members.Count);
        var you = list.Members.Single(row => row.IsYou);
        Assert.Equal((tenant.Owner.Email, "Owner", true), (you.Email, you.RoleName, you.IsOwner));
        var other = list.Members.Single(row => !row.IsYou);
        Assert.Equal((member.Id, member.Email, "Member", false), (other.UserId, other.Email, other.RoleName, other.IsOwner));
        Assert.True(other.Since <= DateTimeOffset.UtcNow);
        Assert.Equal(2, list.Invitations.Count);
        Assert.All(list.Invitations, row => Assert.Equal((tenant.Owner.Email, "Admin"), (row.InvitedByEmail, row.RoleName)));
        Assert.False(list.Invitations.Single(row => row.Id == fresh.Id).Expired);
        Assert.True(list.Invitations.Single(row => row.Id == stale.Id).Expired);
    }

    [Fact]
    [Trait("AC", "AC-33.16")]
    [Trait("AC", "AC-33.20")]
    public async Task A_changed_role_applies_to_the_next_request_of_the_same_token_and_is_recorded()
    {
        var tenant = await factory.NewTenantAsync();
        var member = await factory.CreateMemberAsync(tenant.Id, SystemRole.Member);
        using var memberClient = await factory.SignInAsync(member, tenant.Id);
        using var before = await memberClient.GetAsync(Url);
        Assert.Equal(HttpStatusCode.Forbidden, before.StatusCode);

        using var changed = await ChangeRoleAsync(tenant.Client, member.Id, await RoleIdAsync(tenant.Client, SystemRole.Admin));

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal("Admin", (await changed.Content.ReadFromJsonAsync<MemberResponse>())!.RoleName);
        using var after = await memberClient.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        var entry = Assert.Single(await factory.HistoryAsync(tenant.Id));
        Assert.Equal((AuditAction.MemberRoleChanged, tenant.Owner.Id, member.Id), (entry.Action, entry.UserId, entry.SubjectId));

        // And back down: the lost permission is refused on the very next request.
        using var demoted = await ChangeRoleAsync(tenant.Client, member.Id, await RoleIdAsync(tenant.Client, SystemRole.Member));
        Assert.Equal(HttpStatusCode.OK, demoted.StatusCode);
        using var refused = await memberClient.GetAsync(Url);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("permission_denied", await ProblemTestKit.ReasonAsync(refused));
    }

    [Fact]
    [Trait("AC", "AC-33.16")]
    [Trait("AC", "AC-33.20")]
    [Trait("AC", "AC-33.23")]
    public async Task A_removed_member_is_refused_with_tenant_forbidden_on_the_next_request_and_keeps_their_account_and_other_tenants()
    {
        var tenant = await factory.NewTenantAsync();
        var elsewhere = await factory.NewTenantAsync();
        var member = await factory.CreateMemberAsync(tenant.Id, SystemRole.Admin);
        await factory.AddMemberAsync(elsewhere.Id, member.Id, SystemRole.Member);
        using var memberClient = await factory.SignInAsync(member, tenant.Id);
        using var other = await factory.SignInAsync(member, elsewhere.Id);

        using var removed = await tenant.Client.DeleteAsync($"{Url}/{member.Id}");

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        using var refused = await memberClient.GetAsync("/api/admin/sites");
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("tenant_forbidden", await ProblemTestKit.ReasonAsync(refused));
        using var stillThere = await other.GetAsync("/api/admin/sites");
        Assert.Equal(HttpStatusCode.OK, stillThere.StatusCode);
        Assert.False(await factory.IsMemberAsync(tenant.Id, member.Id));
        var entry = Assert.Single(await factory.HistoryAsync(tenant.Id));
        Assert.Equal((AuditAction.MemberRemoved, tenant.Owner.Id, member.Id), (entry.Action, entry.UserId, entry.SubjectId));
    }

    [Fact]
    [Trait("AC", "AC-33.16")]
    public async Task What_a_member_wrote_before_removal_stays_in_the_history()
    {
        var tenant = await factory.NewTenantAsync();
        var admin = await factory.CreateMemberAsync(tenant.Id, SystemRole.Admin);
        using var adminClient = await factory.SignInAsync(admin, tenant.Id);
        var invited = await InviteOkAsync(adminClient, NewEmail(), await RoleIdAsync(adminClient, SystemRole.Member));

        using var removed = await tenant.Client.DeleteAsync($"{Url}/{admin.Id}");

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        var history = await factory.HistoryAsync(tenant.Id);
        Assert.Contains(history, entry => entry is { Action: AuditAction.MemberInvited, SubjectId: var id } && id == invited.Id && entry.UserId == admin.Id);
    }

    [Fact]
    [Trait("AC", "AC-33.17")]
    public async Task The_last_owner_can_be_neither_removed_nor_demoted_nor_leave()
    {
        var tenant = await factory.NewTenantAsync();

        using var demote = await ChangeRoleAsync(tenant.Client, tenant.Owner.Id, await RoleIdAsync(tenant.Client, SystemRole.Admin));
        using var remove = await tenant.Client.DeleteAsync($"{Url}/{tenant.Owner.Id}");
        using var leave = await tenant.Client.PostAsync($"{Url}/leave", null);

        foreach (var refused in new[] { demote, remove, leave })
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Contains("last_owner", await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        Assert.Equal(1, await factory.OwnerCountAsync(tenant.Id));
        Assert.Empty(await factory.HistoryAsync(tenant.Id));
    }

    [Fact]
    [Trait("AC", "AC-33.17")]
    [Trait("AC", "AC-33.19")]
    [Trait("AC", "AC-33.20")]
    public async Task With_a_second_owner_one_owner_can_leave_and_it_is_recorded_as_left()
    {
        var tenant = await factory.NewTenantAsync();
        var second = await factory.CreateMemberAsync(tenant.Id, SystemRole.Owner);
        using var secondClient = await factory.SignInAsync(second, tenant.Id);

        using var left = await secondClient.PostAsync($"{Url}/leave", null);

        Assert.Equal(HttpStatusCode.NoContent, left.StatusCode);
        Assert.False(await factory.IsMemberAsync(tenant.Id, second.Id));
        var entry = Assert.Single(await factory.HistoryAsync(tenant.Id));
        Assert.Equal((AuditAction.MemberLeft, second.Id, second.Id), (entry.Action, entry.UserId, entry.SubjectId));
        using var gone = await secondClient.GetAsync("/api/admin/sites");
        Assert.Equal("tenant_forbidden", await ProblemTestKit.ReasonAsync(gone));
    }

    [Fact]
    [Trait("AC", "AC-33.19")]
    public async Task A_member_without_any_permission_to_manage_can_leave_and_removing_yourself_by_id_counts_as_leaving()
    {
        var tenant = await factory.NewTenantAsync();
        var first = await factory.CreateMemberAsync(tenant.Id, SystemRole.Member);
        var second = await factory.CreateMemberAsync(tenant.Id, SystemRole.Admin);
        using var firstClient = await factory.SignInAsync(first, tenant.Id);
        using var secondClient = await factory.SignInAsync(second, tenant.Id);

        using var left = await firstClient.PostAsync($"{Url}/leave", null);
        using var self = await secondClient.DeleteAsync($"{Url}/{second.Id}");

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NoContent), (left.StatusCode, self.StatusCode));
        Assert.Equal(
            [AuditAction.MemberLeft, AuditAction.MemberLeft],
            (await factory.HistoryAsync(tenant.Id)).Select(entry => entry.Action));
    }

    [Fact]
    [Trait("AC", "AC-33.4")]
    public async Task Only_an_owner_changes_or_removes_an_owner_and_nobody_gives_a_role_above_their_own()
    {
        var tenant = await factory.NewTenantAsync();
        var second = await factory.CreateMemberAsync(tenant.Id, SystemRole.Owner);
        var admin = await factory.CreateMemberAsync(tenant.Id, SystemRole.Admin);
        var member = await factory.CreateMemberAsync(tenant.Id, SystemRole.Member);
        using var adminClient = await factory.SignInAsync(admin, tenant.Id);
        var ownerRole = await RoleIdAsync(tenant.Client, SystemRole.Owner);
        var adminRole = await RoleIdAsync(tenant.Client, SystemRole.Admin);

        using var demoteOwner = await ChangeRoleAsync(adminClient, second.Id, adminRole);
        using var removeOwner = await adminClient.DeleteAsync($"{Url}/{second.Id}");
        using var makeOwner = await ChangeRoleAsync(adminClient, member.Id, ownerRole);

        foreach (var refused in new[] { demoteOwner, removeOwner, makeOwner })
        {
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
            Assert.Equal("permission_denied", await ProblemTestKit.ReasonAsync(refused));
        }

        Assert.Equal(2, await factory.OwnerCountAsync(tenant.Id));
        // The owner may do all three, and an admin may still change a member below them.
        using var promoted = await ChangeRoleAsync(tenant.Client, member.Id, ownerRole);
        Assert.Equal(HttpStatusCode.OK, promoted.StatusCode);
        using var adminChange = await ChangeRoleAsync(adminClient, admin.Id, await RoleIdAsync(adminClient, SystemRole.Member));
        Assert.Equal(HttpStatusCode.OK, adminChange.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-33.4")]
    public async Task A_role_of_another_tenant_is_400_under_roleId_and_an_unknown_member_is_404()
    {
        var tenant = await factory.NewTenantAsync();
        var other = await factory.NewTenantAsync();
        var member = await factory.CreateMemberAsync(tenant.Id, SystemRole.Member);

        using var foreign = await ChangeRoleAsync(tenant.Client, member.Id, await RoleIdAsync(other.Client, SystemRole.Member));
        using var unknown = await ChangeRoleAsync(tenant.Client, Guid.NewGuid(), await RoleIdAsync(tenant.Client, SystemRole.Member));
        using var elsewhere = await tenant.Client.DeleteAsync($"{Url}/{other.Owner.Id}");

        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal("roleId", await ErrorFieldAsync(foreign));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, elsewhere.StatusCode);
        Assert.True(await factory.IsMemberAsync(other.Id, other.Owner.Id));
    }

    [Fact]
    [Trait("AC", "AC-33.21")]
    public async Task Another_tenants_invitation_is_404_without_permission_403_and_without_a_token_401()
    {
        var tenant = await factory.NewTenantAsync();
        var other = await factory.NewTenantAsync();
        var theirs = await InviteOkAsync(other.Client, NewEmail(), await RoleIdAsync(other.Client, SystemRole.Member));
        var member = await factory.CreateMemberAsync(tenant.Id, SystemRole.Member);
        using var memberClient = await factory.SignInAsync(member, tenant.Id);
        using var anonymous = factory.CreateClient();

        foreach (var action in new[] { "resend", "revoke" })
        {
            using var response = await PostAsync(tenant.Client, theirs.Id, action);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        Assert.Equal("Pending", InvitationStatusOf(await factory.InvitationAsync(theirs.Id)));
        using var noInvite = await InviteAsync(memberClient, NewEmail(), await RoleIdAsync(tenant.Client, SystemRole.Member));
        using var noManage = await memberClient.DeleteAsync($"{Url}/{member.Id}");
        using var noRead = await memberClient.GetAsync(Url);
        Assert.Equal([HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden], [noInvite.StatusCode, noManage.StatusCode, noRead.StatusCode]);
        using var unauthenticated = await anonymous.GetAsync(Url);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
    }

    private static string InvitationStatusOf(Modules.Identity.Members.TenantInvitation row) => row.Status.ToString();
}
