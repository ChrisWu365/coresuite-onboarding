using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Identity.Features.Me;
using CoreSuite.Modules.Identity.Features.Roles;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.MembersKit;
using static CoreSuite.IntegrationTests.RolesKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 35: listing, creating, editing and deleting roles, and what each leaves in the history.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class RolesManageTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-35.1")]
    [Trait("AC", "AC-35.4")]
    [Trait("AC", "AC-35.17")]
    public async Task The_list_holds_system_roles_first_then_custom_ones_by_name_with_their_use_and_every_permission_rule()
    {
        var tenant = await factory.NewTenantAsync();
        using var second = await CreateRoleAsync(tenant.Client, "zeta", "sites.read");
        using var first = await CreateRoleAsync(tenant.Client, "Alpha", "hs.manage");
        var alpha = (await first.Content.ReadFromJsonAsync<RoleResponse>())!;
        await factory.MemberWithAsync(tenant.Id, alpha.Id);
        var pending = await InviteOkAsync(tenant.Client, NewEmail(), alpha.Id);
        await factory.ExpireAsync(pending.Id);

        var list = await ListRolesAsync(tenant.Client);

        Assert.Equal(["Owner", "Admin", "Member", "Alpha", "zeta"], list.Roles.Select(role => role.Name));
        Assert.Equal([true, true, true, false, false], list.Roles.Select(role => role.IsSystem));
        Assert.Equal([false, false, false, true, true], list.Roles.Select(role => role.Editable));
        var listed = list.Roles.Single(role => role.Id == alpha.Id);
        Assert.Equal((1, 1), (listed.MemberCount, listed.PendingInvitationCount));
        Assert.Equal([PermissionKey.EmployeesRead, PermissionKey.HsRead, PermissionKey.HsManage], listed.Permissions);
        Assert.Equal((1, 0), (list.Roles[0].MemberCount, list.Roles[0].PendingInvitationCount));
        Assert.Equal(Enum.GetValues<PermissionKey>(), list.Permissions.Select(info => info.Key));
        Assert.All(list.Permissions, info => Assert.True(info.Grantable));
        var manage = list.Permissions.Single(info => info.Key == PermissionKey.CandidatesManage);
        Assert.Equal([PermissionKey.CandidatesRead, PermissionKey.ContractTemplatesRead], manage.Includes);
        Assert.Equal([PermissionKey.SensitiveDataRead, PermissionKey.HealthRead, PermissionKey.PayRead], manage.Needs);
    }

    [Fact]
    [Trait("AC", "AC-35.2")]
    [Trait("AC", "AC-35.11")]
    public async Task A_created_role_is_complete_and_can_be_given_to_an_invitation_and_a_member_at_once()
    {
        var tenant = await factory.NewTenantAsync();
        var member = await factory.CreateMemberAsync(tenant.Id, SystemRole.Member);

        var role = await CreateRoleOkAsync(tenant.Client, "contracts.manage", "contracts.manage");

        Assert.False(role.IsSystem);
        Assert.Equal((0, 0, true), (role.MemberCount, role.PendingInvitationCount, role.Editable));
        Assert.Equal([PermissionKey.CandidatesRead, PermissionKey.EmployeesRead, PermissionKey.ContractsRead, PermissionKey.ContractsManage], role.Permissions);
        Assert.Contains((await ListAsync(tenant.Client)).Roles, row => row.Id == role.Id && row.Assignable);
        Assert.Equal(role.Name, (await InviteOkAsync(tenant.Client, NewEmail(), role.Id)).RoleName);
        using var changed = await ChangeRoleAsync(tenant.Client, member.Id, role.Id);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(role.Id, await factory.RoleOfMemberAsync(tenant.Id, member.Id));
    }

    [Fact]
    [Trait("AC", "AC-35.6")]
    public async Task An_edited_role_applies_to_its_members_from_their_next_request()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await CreateRoleOkAsync(tenant.Client, "sites.read");
        var (_, client) = await factory.MemberWithAsync(tenant.Id, role.Id);
        using var _ = client;
        using var before = await client.GetAsync("/api/admin/employees");
        Assert.Equal(HttpStatusCode.Forbidden, before.StatusCode);

        using var edit = await UpdateRoleAsync(tenant.Client, role.Id, role.Name, role.Version, "employees.read");

        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        var saved = (await edit.Content.ReadFromJsonAsync<RoleResponse>())!;
        Assert.NotEqual(role.Version, saved.Version);
        Assert.Equal([PermissionKey.EmployeesRead], saved.Permissions);
        Assert.Equal(1, saved.MemberCount);
        using var after = await client.GetAsync("/api/admin/employees");
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        using var sites = await client.GetAsync("/api/admin/sites");
        Assert.Equal(HttpStatusCode.Forbidden, sites.StatusCode);
        var me = (await client.GetFromJsonAsync<MeResponse>("/api/admin/me"))!;
        var mine = me.Tenants.Single(row => row.Id == tenant.Id);
        Assert.Equal((role.Name, false), (mine.Role, mine.IsOwner));
    }

    [Fact]
    [Trait("AC", "AC-35.13")]
    [Trait("AC", "AC-35.9")]
    public async Task Creating_changing_and_deleting_each_write_one_history_row_and_an_unchanged_save_writes_none()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await CreateRoleOkAsync(tenant.Client, "sites.read");

        using var same = await UpdateRoleAsync(tenant.Client, role.Id, role.Name, role.Version, "sites.read");
        using var edit = await UpdateRoleAsync(tenant.Client, role.Id, "Renamed", role.Version, "pay.read");
        using var deleted = await DeleteRoleAsync(tenant.Client, role.Id);

        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.False(await factory.RoleExistsAsync(role.Id));
        var history = (await factory.HistoryAsync(tenant.Id)).Where(log => log.SubjectId == role.Id).ToList();
        Assert.Equal([AuditAction.RoleCreated, AuditAction.RoleChanged, AuditAction.RoleDeleted], history.Select(log => log.Action));
        Assert.All(history, log => Assert.Equal(tenant.Owner.Id, log.UserId));
        Assert.Equal([$"{role.Name}: +sites.read", $"{role.Name} → Renamed: +pay.read -sites.read", "Renamed"], history.Select(log => log.Note));
    }

    /// <summary>Saves a role again under its own name after its stored permissions were replaced, and returns the note.</summary>
    private async Task<(string Name, string Note)> ResaveAsync(string storedSql, params string[] permissions)
    {
        var tenant = await factory.NewTenantAsync();
        var role = await CreateRoleOkAsync(tenant.Client, "sites.read");
        await factory.SqlAsync($"UPDATE identity.tenant_roles SET permissions = {storedSql} WHERE id = '{role.Id}'");
        var version = (await ListRolesAsync(tenant.Client)).Roles.Single(row => row.Id == role.Id).Version;

        using var saved = await UpdateRoleAsync(tenant.Client, role.Id, role.Name, version, permissions);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var row = (await factory.HistoryAsync(tenant.Id)).Single(log => log.Action == AuditAction.RoleChanged);
        return (role.Name, row.Note!);
    }

    [Fact]
    [Trait("AC", "AC-35.13")]
    public async Task The_note_of_an_edit_that_keeps_the_name_names_it_once()
    {
        var (name, note) = await ResaveAsync("permissions", "pay.read");

        Assert.Equal($"{name}: +pay.read -sites.read", note);
    }

    [Fact]
    [Trait("AC", "AC-35.12")]
    [Trait("AC", "AC-35.13")]
    public async Task The_note_names_a_stored_permission_that_no_longer_exists_as_removed()
    {
        var (name, note) = await ResaveAsync("ARRAY['sites.read', 'payroll.run']", "sites.read");

        Assert.Equal($"{name}: -payroll.run", note);
    }

    [Fact]
    [Trait("AC", "AC-35.13")]
    public async Task A_note_too_long_for_the_column_is_cut_without_splitting_a_character()
    {
        var (name, note) = await ResaveAsync("ARRAY['sites.read', repeat(chr(128512), 400)]", "sites.read");

        // 27 characters of name and sign leave 473 UTF-16 units: the last one would be half a pair.
        Assert.Equal($"{name}: -{string.Concat(Enumerable.Repeat("\U0001F600", 236))}", note);
    }
}
