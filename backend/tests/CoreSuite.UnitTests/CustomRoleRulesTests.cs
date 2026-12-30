using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using static CoreSuite.SharedKernel.PermissionKey;

namespace CoreSuite.UnitTests;

/// <summary>Slice 35: what a custom role holds, what a permission brings along or asks for, and who may give or touch it.</summary>
public class CustomRoleRulesTests
{
    private static readonly Tenant Company = Tenant.Create("t-1", "Company");

    private static TenantRole System(SystemRole key) => Company.Roles.Single(role => role.SystemKey == key);

    private static TenantRole Custom(params PermissionKey[] permissions) => TenantRole.CreateCustom("t-1", "Custom", permissions);

    [Theory]
    [Trait("AC", "AC-35.4")]
    [Trait("AC", "AC-35.16")]
    [InlineData(CandidatesRead, new PermissionKey[0])]
    [InlineData(EmployeesManage, new[] { EmployeesRead })]
    [InlineData(SitesManage, new[] { SitesRead })]
    [InlineData(ContractTemplatesManage, new[] { ContractTemplatesRead })]
    [InlineData(MembersInvite, new[] { MembersRead })]
    [InlineData(MembersManage, new[] { MembersRead })]
    [InlineData(ContractsRead, new[] { CandidatesRead, EmployeesRead })]
    [InlineData(ContractsManage, new[] { CandidatesRead, EmployeesRead, ContractsRead })]
    [InlineData(EmailsRead, new[] { CandidatesRead, EmployeesRead })]
    [InlineData(EmailsManage, new[] { CandidatesRead, EmployeesRead, EmailsRead })]
    [InlineData(HsRead, new[] { EmployeesRead })]
    [InlineData(HsManage, new[] { EmployeesRead, HsRead })]
    [InlineData(CandidatesManage, new[] { CandidatesRead, ContractTemplatesRead })]
    [InlineData(RolesManage, new PermissionKey[0])]
    [InlineData(PayRead, new PermissionKey[0])]
    public void A_permission_includes_exactly_these_also_through_a_chain(PermissionKey permission, PermissionKey[] included)
    {
        Assert.Equal(included.Order(), PermissionRules.Includes(permission).Order());
    }

    private static HeldRole Held(TenantRole role) => new(role, role.Permissions);

    [Fact]
    [Trait("AC", "AC-35.4")]
    public void The_permissions_that_reveal_details_are_never_included_by_another_one()
    {
        var included = Enum.GetValues<PermissionKey>().SelectMany(PermissionRules.Includes).ToHashSet();

        Assert.DoesNotContain(SensitiveDataRead, included);
        Assert.DoesNotContain(HealthRead, included);
        Assert.DoesNotContain(PayRead, included);
    }

    [Fact]
    [Trait("AC", "AC-35.17"), Trait("AC", "AC-51.1")]
    public void Only_managing_candidates_and_the_data_export_need_other_permissions()
    {
        Assert.Equal([SensitiveDataRead, HealthRead, PayRead], PermissionRules.Needs(CandidatesManage));
        Assert.Equal([SensitiveDataRead, HealthRead, PayRead, SensitiveViewsRead], PermissionRules.Needs(CompanyDataExport));
        Assert.All(Enum.GetValues<PermissionKey>().Except([CandidatesManage, CompanyDataExport]), permission => Assert.Empty(PermissionRules.Needs(permission)));
        Assert.Equal([HealthRead, PayRead], PermissionRules.Missing(new HashSet<PermissionKey> { CandidatesManage, SensitiveDataRead }));
    }

    [Fact]
    [Trait("AC", "AC-35.4")]
    public void Completing_adds_what_is_included_and_never_what_is_needed()
    {
        Assert.Equal(
            [CandidatesRead, CandidatesManage, EmployeesRead, ContractTemplatesRead, HsRead, HsManage],
            PermissionRules.Complete([CandidatesManage, HsManage]).Order());
    }

    [Fact]
    [Trait("AC", "AC-35.2")]
    public void A_custom_role_is_saved_complete_with_its_name_trimmed_and_is_never_a_system_role()
    {
        var role = TenantRole.CreateCustom("t-1", "  Payroll  ", [ContractsManage]);

        Assert.Equal(("Payroll", "t-1", (SystemRole?)null), (role.Name, role.TenantId, role.SystemKey));
        Assert.Equal([CandidatesRead, EmployeesRead, ContractsRead, ContractsManage], role.Permissions.Order());
    }

    [Fact]
    [Trait("AC", "AC-35.6")]
    public void Changing_a_role_replaces_its_name_and_permissions()
    {
        var role = Custom(SitesManage);

        role.Change(" Supervisor ", [HsRead]);

        Assert.Equal("Supervisor", role.Name);
        Assert.Equal([EmployeesRead, HsRead], role.Permissions.Order());
    }

    [Fact]
    [Trait("AC", "AC-35.3")]
    [Trait("AC", "AC-35.17")]
    public void A_custom_role_without_a_name_a_permission_or_a_needed_permission_cannot_exist()
    {
        Assert.Throws<DomainException>(() => TenantRole.CreateCustom("t-1", "  ", [SitesRead]));
        Assert.Throws<DomainException>(() => TenantRole.CreateCustom("t-1", new string('x', TenantRole.NameMaxLength + 1), [SitesRead]));
        Assert.Throws<DomainException>(() => TenantRole.CreateCustom("t-1", "Empty", []));
        Assert.Throws<DomainException>(() => TenantRole.CreateCustom("t-1", "Recruiter", [CandidatesManage]));
        var role = Custom(SitesRead);
        Assert.Throws<DomainException>(() => role.Change("Recruiter", [CandidatesManage, PayRead]));
        Assert.Equal([SitesRead], role.Permissions);
    }

    [Theory]
    [Trait("AC", "AC-35.8")]
    [InlineData(SystemRole.Owner)]
    [InlineData(SystemRole.Admin)]
    [InlineData(SystemRole.Member)]
    public void A_system_role_cannot_be_changed(SystemRole key)
    {
        var exception = Assert.Throws<DomainException>(() => System(key).Change("Other", [SitesRead]));

        Assert.Equal(IdentityDbContext.SystemRoleLocked, exception.Error);
    }

    [Fact]
    [Trait("AC", "AC-35.11")]
    public void A_custom_role_is_given_only_by_someone_who_holds_all_of_it()
    {
        var hs = Custom(HsRead);

        Assert.True(MemberRules.CanGive(Held(System(SystemRole.Member)), hs));
        Assert.False(MemberRules.CanGive(Held(Custom(MembersInvite)), hs));
        Assert.False(MemberRules.CanGive(Held(System(SystemRole.Admin)), Custom(RolesManage)));
        Assert.True(MemberRules.CanGive(Held(System(SystemRole.Owner)), Custom(Enum.GetValues<PermissionKey>())));
    }

    [Fact]
    [Trait("AC", "AC-35.22")]
    public void A_member_is_only_touched_by_someone_who_holds_every_permission_of_their_role()
    {
        var manager = Custom(MembersManage);

        Assert.False(MemberRules.CanTouch(Held(manager), System(SystemRole.Admin)));
        Assert.False(MemberRules.CanTouch(Held(manager), Custom(PayRead)));
        Assert.True(MemberRules.CanTouch(Held(manager), Custom(MembersRead)));
        Assert.False(MemberRules.CanTouch(Held(System(SystemRole.Admin)), Custom(RolesManage)));
        Assert.True(MemberRules.CanTouch(Held(System(SystemRole.Owner)), Custom(Enum.GetValues<PermissionKey>())));
        // Holding everything is still not being an Owner.
        Assert.False(MemberRules.CanTouch(Held(Custom(Enum.GetValues<PermissionKey>())), System(SystemRole.Owner)));
    }

    [Fact]
    [Trait("AC", "AC-35.13")]
    public void The_history_note_names_the_role_and_what_was_added_and_removed()
    {
        Assert.Equal("Payroll: +sites.read +pay.read", RoleHistory.Created("Payroll", [PayRead, SitesRead]));
        Assert.Equal(
            "Payroll → Wages: +pay.read -sites.read",
            RoleHistory.Changed("Payroll", new HashSet<PermissionKey> { SitesRead, HsRead }, "Wages", new HashSet<PermissionKey> { HsRead, PayRead }));
    }

    [Fact]
    [Trait("AC", "AC-35.13")]
    public void The_longest_possible_history_note_fits_the_column()
    {
        var all = Enum.GetValues<PermissionKey>().ToHashSet();
        var none = new HashSet<PermissionKey>();
        var (before, after) = (new string('a', TenantRole.NameMaxLength), new string('b', TenantRole.NameMaxLength));

        foreach (var note in new[]
        {
            RoleHistory.Created(before, all),
            RoleHistory.Changed(before, none, after, all),
            RoleHistory.Changed(before, all, after, none),
        })
        {
            Assert.InRange(note.Length, 300, AuditLog.NoteMaxLength);
        }
    }
}
