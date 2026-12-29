using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Identity.Features.Me;
using CoreSuite.Modules.Identity.Features.Roles;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.MembersKit;
using static CoreSuite.IntegrationTests.RolesKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 35: what a roles request refuses (validation, system roles, stale version, other tenants, 401 and 403).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class RolesRefusalTests(ApiFactory factory)
{
    [Theory]
    [Trait("AC", "AC-35.3")]
    [Trait("AC", "AC-35.23")]
    [Trait("AC", "AC-35.17")]
    [InlineData("", "sites.read", "name")]
    [InlineData("   ", "sites.read", "name")]
    [InlineData("A name that is longer than the fifty characters allowed", "sites.read", "name")]
    [InlineData("Line\nbreak", "sites.read", "name")]
    [InlineData("Trailing break\r\n", "sites.read", "name")]
    [InlineData("Separator\u2028here", "sites.read", "name")]
    [InlineData("Zero\u200Bwidth", "sites.read", "name")]
    [InlineData("Right\u202Eleft", "sites.read", "name")]
    [InlineData("Tag\U000E0041character", "sites.read", "name")]
    [InlineData("Fine", "", "permissions")]
    [InlineData("Fine", "sites.read,sites.fly", "permissions")]
    [InlineData("Fine", "candidates.manage", "permissions")]
    [InlineData("Fine", "candidates.manage,pay.read,health.read", "permissions")]
    public async Task An_invalid_role_is_refused_with_the_field_named(string name, string permissions, string field)
    {
        var tenant = await factory.NewTenantAsync();
        var existing = await CreateRoleOkAsync(tenant.Client, "sites.read");
        var list = permissions.Split(',', StringSplitOptions.RemoveEmptyEntries);

        using var created = await CreateRoleAsync(tenant.Client, name, list);
        using var edited = await UpdateRoleAsync(tenant.Client, existing.Id, name, existing.Version, list);

        foreach (var response in new[] { created, edited })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(field, (await ErrorFieldAsync(response)).ToLowerInvariant());
        }

        Assert.Equal(4, (await ListRolesAsync(tenant.Client)).Roles.Count);
    }

    [Fact]
    [Trait("AC", "AC-35.17")]
    public async Task The_refusal_of_a_missing_needed_permission_says_in_words_what_is_missing()
    {
        var tenant = await factory.NewTenantAsync();

        using var response = await CreateRoleAsync(tenant.Client, "Recruiter", "candidates.manage", "sensitive_data.read");

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("health answers", body, StringComparison.Ordinal);
        Assert.Contains("pay rates", body, StringComparison.Ordinal);
        Assert.DoesNotContain("personal details", body, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("AC", "AC-35.3")]
    [InlineData("payroll")]
    [InlineData("  PAYROLL ")]
    [InlineData("admin")]
    public async Task A_name_used_in_the_tenant_ignoring_case_is_refused_under_name(string name)
    {
        var tenant = await factory.NewTenantAsync();
        using var first = await CreateRoleAsync(tenant.Client, "Payroll", "pay.read");
        var other = await CreateRoleOkAsync(tenant.Client, "sites.read");

        using var created = await CreateRoleAsync(tenant.Client, name, "sites.read");
        using var renamed = await UpdateRoleAsync(tenant.Client, other.Id, name, other.Version, "sites.read");

        foreach (var response in new[] { created, renamed })
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("name", await ErrorFieldAsync(response));
        }
    }

    [Fact]
    [Trait("AC", "AC-35.3")]
    public async Task A_role_keeps_its_own_name_in_another_case_and_another_tenant_may_use_it()
    {
        var tenant = await factory.NewTenantAsync();
        var elsewhere = await factory.NewTenantAsync();
        using var created = await CreateRoleAsync(tenant.Client, "Payroll", "pay.read");
        var role = (await created.Content.ReadFromJsonAsync<RoleResponse>())!;

        using var renamed = await UpdateRoleAsync(tenant.Client, role.Id, "PAYROLL", role.Version, "pay.read");
        using var same = await CreateRoleAsync(elsewhere.Client, "Payroll", "pay.read");

        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal(HttpStatusCode.Created, same.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-35.8")]
    public async Task A_system_role_is_neither_edited_nor_deleted_even_by_an_owner()
    {
        var tenant = await factory.NewTenantAsync();
        var system = (await ListRolesAsync(tenant.Client)).Roles.Where(role => role.IsSystem).ToList();

        foreach (var role in system)
        {
            using var edited = await UpdateRoleAsync(tenant.Client, role.Id, "Other", role.Version, "sites.read");
            using var deleted = await DeleteRoleAsync(tenant.Client, role.Id);

            foreach (var response in new[] { edited, deleted })
            {
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
                Assert.Equal("system_role", await ProblemTestKit.ReasonOrNullAsync(response));
            }
        }

        Assert.Equal(["Owner", "Admin", "Member"], (await ListRolesAsync(tenant.Client)).Roles.Select(role => role.Name));
    }

    [Fact]
    [Trait("AC", "AC-35.7")]
    public async Task An_edit_of_an_older_version_is_refused_with_the_advice_to_reload()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await CreateRoleOkAsync(tenant.Client, "sites.read");
        using var first = await UpdateRoleAsync(tenant.Client, role.Id, role.Name, role.Version, "hs.read");

        using var second = await UpdateRoleAsync(tenant.Client, role.Id, role.Name, role.Version, "pay.read");

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("version", await ErrorFieldAsync(second));
        Assert.Contains("Reload", await second.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        var stored = (await ListRolesAsync(tenant.Client)).Roles.Single(row => row.Id == role.Id);
        Assert.Equal([PermissionKey.EmployeesRead, PermissionKey.HsRead], stored.Permissions);
    }

    [Fact]
    [Trait("AC", "AC-35.14")]
    public async Task Another_tenants_role_and_an_unknown_one_are_not_found_and_stay_untouched()
    {
        var tenant = await factory.NewTenantAsync();
        var other = await factory.NewTenantAsync();
        var theirs = await CreateRoleOkAsync(other.Client, "sites.read");

        foreach (var id in new[] { theirs.Id, Guid.NewGuid() })
        {
            using var edited = await UpdateRoleAsync(tenant.Client, id, "Mine now", theirs.Version, "pay.read");
            using var deleted = await DeleteRoleAsync(tenant.Client, id);
            Assert.Equal(HttpStatusCode.NotFound, edited.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, deleted.StatusCode);
        }

        using var invited = await InviteAsync(tenant.Client, NewEmail(), theirs.Id);
        Assert.Equal(HttpStatusCode.BadRequest, invited.StatusCode);
        Assert.DoesNotContain((await ListRolesAsync(tenant.Client)).Roles, role => role.Id == theirs.Id);
        Assert.True(await factory.RoleExistsAsync(theirs.Id));
    }

    [Fact]
    [Trait("AC", "AC-35.14")]
    public async Task Without_roles_manage_every_route_is_403_and_without_sign_in_401()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await CreateRoleOkAsync(tenant.Client, "sites.read");
        var admin = await factory.CreateMemberAsync(tenant.Id, SystemRole.Admin);
        using var client = await factory.SignInAsync(admin, tenant.Id);
        using var anonymous = factory.CreateClient();

        foreach (var (caller, expected) in new[] { (client, HttpStatusCode.Forbidden), (anonymous, HttpStatusCode.Unauthorized) })
        {
            using var list = await caller.GetAsync(RolesKit.Url);
            using var create = await CreateRoleAsync(caller, NewName(), "sites.read");
            using var update = await UpdateRoleAsync(caller, role.Id, "Other", role.Version, "sites.read");
            using var delete = await DeleteRoleAsync(caller, role.Id);
            Assert.All(new[] { list, create, update, delete }, response => Assert.Equal(expected, response.StatusCode));
        }
    }

    [Fact]
    [Trait("AC", "AC-35.12")]
    public async Task A_stored_permission_that_no_longer_exists_gives_no_access_and_no_error()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await CreateRoleOkAsync(tenant.Client, "sites.read");
        var (_, client) = await factory.MemberWithAsync(tenant.Id, role.Id);
        using var _ = client;
        await factory.SqlAsync($"UPDATE identity.tenant_roles SET permissions = ARRAY['sites.read', 'payroll.run'] WHERE id = '{role.Id}'");

        var me = (await client.GetFromJsonAsync<MeResponse>("/api/admin/me"))!;
        var listed = (await ListRolesAsync(tenant.Client)).Roles.Single(row => row.Id == role.Id);

        Assert.Equal([PermissionKey.SitesRead], me.Tenants.Single(row => row.Id == tenant.Id).Permissions);
        Assert.Equal([PermissionKey.SitesRead], listed.Permissions);
        using var sites = await client.GetAsync("/api/admin/sites");
        Assert.Equal(HttpStatusCode.OK, sites.StatusCode);
        using var saved = await UpdateRoleAsync(tenant.Client, role.Id, listed.Name, listed.Version, "sites.read");
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
    }
}
