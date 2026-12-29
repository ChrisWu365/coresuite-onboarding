using System.Text.Json;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public class TenantRolePermissionTests
{
    [Fact]
    [Trait("AC", "AC-31.1")]
    public void A_new_tenant_carries_its_own_three_system_roles()
    {
        var tenant = Tenant.Create("t-1", "Company");

        Assert.Equal([SystemRole.Owner, SystemRole.Admin, SystemRole.Member], tenant.Roles.Select(role => role.SystemKey));
        Assert.Equal(["Owner", "Admin", "Member"], tenant.Roles.Select(role => role.Name));
        Assert.All(tenant.Roles, role => Assert.Equal("t-1", role.TenantId));
        Assert.Equal(3, tenant.Roles.Select(role => role.Id).Distinct().Count());
    }

    [Fact]
    public void Owner_holds_every_permission_including_ones_added_later()
    {
        Assert.Equal(Enum.GetValues<PermissionKey>().Order(), RolePermissions.For(SystemRole.Owner).Order());
    }

    [Fact]
    public void A_manage_permission_includes_the_read_of_its_area_and_nothing_else()
    {
        Assert.Equal(
            [PermissionKey.EmployeesRead, PermissionKey.EmployeesManage],
            RolePermissions.Expand([PermissionKey.EmployeesManage]).Order());
        Assert.Equal([PermissionKey.PayRead], RolePermissions.Expand([PermissionKey.PayRead]));
    }

    [Fact]
    public void Member_only_reads_and_Admin_lacks_only_role_management_the_view_log_and_the_data_export()
    {
        Assert.All(RolePermissions.For(SystemRole.Member), permission => Assert.EndsWith("Read", permission.ToString(), StringComparison.Ordinal));
        Assert.DoesNotContain(PermissionKey.SensitiveDataRead, RolePermissions.For(SystemRole.Member));
        Assert.Equal([PermissionKey.RolesManage, PermissionKey.SensitiveViewsRead, PermissionKey.CompanyDataExport], Enum.GetValues<PermissionKey>().Except(RolePermissions.For(SystemRole.Admin)));
    }

    [Theory]
    [InlineData(PermissionKey.CandidatesRead, "candidates.read")]
    [InlineData(PermissionKey.ContractTemplatesManage, "contract_templates.manage")]
    [InlineData(PermissionKey.SensitiveDataRead, "sensitive_data.read")]
    [InlineData(PermissionKey.RolesManage, "roles.manage")]
    [InlineData(PermissionKey.SensitiveViewsRead, "sensitive_views.read")]
    public void A_permission_is_written_in_json_by_its_wire_name(PermissionKey permission, string wire)
    {
        Assert.Equal($"\"{wire}\"", JsonSerializer.Serialize(permission));
        Assert.Equal(permission, JsonSerializer.Deserialize<PermissionKey>($"\"{wire}\""));
    }
}
