using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using static CoreSuite.IntegrationTests.MembersKit;
using static CoreSuite.IntegrationTests.RolesKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 35: roles in use, what deleting leaves behind, and who may give or touch what.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class RolesAssignTests(ApiFactory factory)
{
    private static async Task AssertForbiddenAsync(params HttpResponseMessage[] responses)
    {
        foreach (var response in responses)
        {
            using (response)
            {
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
                Assert.Equal("permission_denied", await ProblemTestKit.ReasonOrNullAsync(response));
            }
        }
    }

    [Fact]
    [Trait("AC", "AC-35.9")]
    public async Task A_role_with_a_member_or_a_pending_invitation_expired_or_not_is_not_deleted_and_both_numbers_are_given()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await CreateRoleOkAsync(tenant.Client, "sites.read");
        await factory.MemberWithAsync(tenant.Id, role.Id);
        await factory.MemberWithAsync(tenant.Id, role.Id);
        var invitation = await InviteOkAsync(tenant.Client, NewEmail(), role.Id);
        await factory.ExpireAsync(invitation.Id);

        using var response = await DeleteRoleAsync(tenant.Client, role.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var problem = body.RootElement;
        Assert.Equal(("role_in_use", 2, 1), (problem.GetProperty("reason").GetString(), problem.GetProperty("memberCount").GetInt32(), problem.GetProperty("pendingInvitationCount").GetInt32()));
        Assert.True(await factory.RoleExistsAsync(role.Id));
    }

    [Fact]
    [Trait("AC", "AC-35.9")]
    [Trait("AC", "AC-35.20")]
    [Trait("AC", "AC-35.21")]
    public async Task Final_invitations_and_removed_members_do_not_block_and_the_history_still_names_the_role()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await CreateRoleOkAsync(tenant.Client, "sites.read");
        var revoked = await InviteOkAsync(tenant.Client, NewEmail(), role.Id);
        using (var revoke = await PostAsync(tenant.Client, revoked.Id, "revoke"))
        {
            Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
        }

        var accepted = NewEmail();
        var used = await InviteOkAsync(tenant.Client, accepted, role.Id);
        using (var browser = factory.CreateBrowser())
        {
            using var joined = await InvitationPages.CreateAccountAsync(browser, TokenOf(MailTo(factory, accepted)));
            Assert.Equal(HttpStatusCode.Redirect, joined.StatusCode);
        }

        var member = (await ListAsync(tenant.Client)).Members.Single(row => row.Email == accepted);
        using (var removed = await tenant.Client.DeleteAsync($"{MembersKit.Url}/{member.UserId}"))
        {
            Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        }

        using var deleted = await DeleteRoleAsync(tenant.Client, role.Id);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        foreach (var id in new[] { revoked.Id, used.Id })
        {
            Assert.Null((await factory.InvitationAsync(id)).RoleId);
            using var resend = await PostAsync(tenant.Client, id, "resend");
            using var revoke = await PostAsync(tenant.Client, id, "revoke");
            Assert.Equal(HttpStatusCode.Conflict, resend.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, revoke.StatusCode);
        }

        var history = await factory.HistoryAsync(tenant.Id);
        Assert.All(history.Where(log => log.Action == AuditAction.MemberInvited), log => Assert.Equal(role.Name, log.Note));
    }

    [Fact]
    [Trait("AC", "AC-35.21")]
    public async Task The_history_of_a_role_change_names_the_old_and_the_new_role()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await CreateRoleOkAsync(tenant.Client, "sites.read");
        var member = await factory.CreateMemberAsync(tenant.Id, SystemRole.Member);

        using var changed = await ChangeRoleAsync(tenant.Client, member.Id, role.Id);

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var row = (await factory.HistoryAsync(tenant.Id)).Single(log => log.Action == AuditAction.MemberRoleChanged);
        Assert.Equal($"Member → {role.Name}", row.Note);
    }

    [Fact]
    [Trait("AC", "AC-35.5")]
    [Trait("AC", "AC-35.11")]
    [Trait("AC", "AC-35.19")]
    public async Task Someone_who_may_manage_roles_cannot_create_edit_delete_or_give_anything_above_their_own()
    {
        var tenant = await factory.NewTenantAsync();
        var managerRole = await CreateRoleOkAsync(tenant.Client, "roles.manage", "members.manage", "members.invite");
        var high = await CreateRoleOkAsync(tenant.Client, "pay.read", "members.read");
        var (manager, client) = await factory.MemberWithAsync(tenant.Id, managerRole.Id);
        using var _ = client;
        var plain = await factory.MemberWithAsync(tenant.Id, (await CreateRoleOkAsync(tenant.Client, "members.read")).Id);
        var admin = await RoleIdAsync(tenant.Client, SystemRole.Admin);

        await AssertForbiddenAsync(
            await CreateRoleAsync(client, NewName(), "pay.read"),
            await UpdateRoleAsync(client, high.Id, high.Name, high.Version, "members.read"),
            await UpdateRoleAsync(client, high.Id, high.Name, high.Version, "pay.read", "members.read"),
            await DeleteRoleAsync(client, high.Id),
            await UpdateRoleAsync(client, managerRole.Id, managerRole.Name, managerRole.Version, "roles.manage", "pay.read"),
            await ChangeRoleAsync(client, plain.User.Id, high.Id),
            await ChangeRoleAsync(client, plain.User.Id, admin),
            await ChangeRoleAsync(client, manager.Id, admin),
            await InviteAsync(client, NewEmail(), high.Id),
            await InviteAsync(client, NewEmail(), admin));

        var list = await ListRolesAsync(client);
        Assert.False(list.Roles.Single(role => role.Id == high.Id).Editable);
        Assert.False(list.Permissions.Single(info => info.Key == SharedKernel.PermissionKey.PayRead).Grantable);
        using var within = await CreateRoleAsync(client, NewName(), "members.manage");
        Assert.Equal(HttpStatusCode.Created, within.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-35.5")]
    [Trait("AC", "AC-35.11")]
    public async Task An_invitation_with_a_role_above_the_callers_own_is_neither_resent_nor_revoked_by_them()
    {
        var tenant = await factory.NewTenantAsync();
        var managerRole = await CreateRoleOkAsync(tenant.Client, "members.manage", "members.invite");
        var high = await CreateRoleOkAsync(tenant.Client, "pay.read", "members.read");
        var (_, client) = await factory.MemberWithAsync(tenant.Id, managerRole.Id);
        using var _ = client;
        var invitation = await InviteOkAsync(tenant.Client, NewEmail(), high.Id);
        var before = await factory.InvitationAsync(invitation.Id);

        await AssertForbiddenAsync(await PostAsync(client, invitation.Id, "resend"), await PostAsync(client, invitation.Id, "revoke"));

        var after = await factory.InvitationAsync(invitation.Id);
        Assert.Equal(
            (before.Status, before.RoleId, before.TokenHash, before.ExpiresAt, before.UpdatedAt),
            (after.Status, after.RoleId, after.TokenHash, after.ExpiresAt, after.UpdatedAt));
    }

    [Fact]
    [Trait("AC", "AC-35.22")]
    public async Task A_member_with_a_permission_the_caller_lacks_cannot_be_changed_or_removed_but_may_leave()
    {
        var tenant = await factory.NewTenantAsync();
        var managerRole = await CreateRoleOkAsync(tenant.Client, "members.manage");
        var low = await CreateRoleOkAsync(tenant.Client, "members.read");
        var high = await CreateRoleOkAsync(tenant.Client, "pay.read");
        var (_, client) = await factory.MemberWithAsync(tenant.Id, managerRole.Id);
        using var _ = client;
        var above = await factory.MemberWithAsync(tenant.Id, high.Id);
        var below = await factory.MemberWithAsync(tenant.Id, low.Id);

        var rows = (await ListAsync(client)).Members;

        Assert.False(rows.Single(row => row.UserId == above.User.Id).Changeable);
        Assert.False(rows.Single(row => row.UserId == tenant.Owner.Id).Changeable);
        Assert.True(rows.Single(row => row.UserId == below.User.Id).Changeable);
        await AssertForbiddenAsync(await ChangeRoleAsync(client, above.User.Id, low.Id), await client.DeleteAsync($"{MembersKit.Url}/{above.User.Id}"));
        Assert.Equal(high.Id, await factory.RoleOfMemberAsync(tenant.Id, above.User.Id));
        using var removed = await client.DeleteAsync($"{MembersKit.Url}/{below.User.Id}");
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        using var left = await above.Client.PostAsync($"{MembersKit.Url}/leave", null);
        Assert.Equal(HttpStatusCode.NoContent, left.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-35.11")]
    public async Task A_custom_role_with_every_permission_is_not_an_owner_and_does_not_keep_the_company_open()
    {
        var tenant = await factory.NewTenantAsync();
        var all = (await ListRolesAsync(tenant.Client)).Permissions.Select(info => System.Text.Json.JsonSerializer.Serialize(info.Key).Trim('"')).ToArray();
        var everything = await CreateRoleOkAsync(tenant.Client, all);
        await factory.MemberWithAsync(tenant.Id, everything.Id);

        using var demoted = await ChangeRoleAsync(tenant.Client, tenant.Owner.Id, everything.Id);

        Assert.Equal(HttpStatusCode.Conflict, demoted.StatusCode);
        Assert.Equal("last_owner", await ProblemTestKit.ReasonOrNullAsync(demoted));
    }

    [Fact]
    [Trait("AC", "AC-35.23")]
    public async Task A_role_name_with_markup_is_plain_text_in_the_email_and_encoded_on_the_invitation_page()
    {
        var tenant = await factory.NewTenantAsync();
        const string Name = "<img src=x onerror=alert(1)> \"R&D\"";
        using var created = await CreateRoleAsync(tenant.Client, Name, "sites.read");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var role = (await created.Content.ReadFromJsonAsync<Modules.Identity.Features.Roles.RoleResponse>())!;
        var email = NewEmail();
        await InviteOkAsync(tenant.Client, email, role.Id);
        var mail = MailTo(factory, email);
        using var browser = factory.CreateBrowser();

        var page = await browser.GetStringAsync(PageUrl(TokenOf(mail)));

        // The email is sent as a text body, never as HTML, so the name is read as typed.
        Assert.Contains($"as {Name}.", mail.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", page, StringComparison.Ordinal);
        Assert.Contains("&lt;img src=x onerror=alert(1)&gt; &quot;R&amp;D&quot;", page, StringComparison.Ordinal);
    }
}
