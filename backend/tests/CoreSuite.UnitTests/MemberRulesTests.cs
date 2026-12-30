using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Tenants;

namespace CoreSuite.UnitTests;

public class MemberRulesTests
{
    private static readonly Tenant Company = Tenant.Create("t-1", "Company");

    private static TenantRole Role(SystemRole key) => Company.Roles.Single(role => role.SystemKey == key);

    private static HeldRole Held(TenantRole role) => new(role, role.Permissions);

    [Theory]
    [Trait("AC", "AC-33.4")]
    [InlineData(SystemRole.Owner, SystemRole.Owner, true)]
    [InlineData(SystemRole.Owner, SystemRole.Admin, true)]
    [InlineData(SystemRole.Admin, SystemRole.Owner, false)]
    [InlineData(SystemRole.Admin, SystemRole.Admin, true)]
    [InlineData(SystemRole.Admin, SystemRole.Member, true)]
    [InlineData(SystemRole.Member, SystemRole.Admin, false)]
    [InlineData(SystemRole.Member, SystemRole.Member, true)]
    public void A_role_is_given_only_when_the_giver_holds_every_permission_of_it_and_only_an_owner_gives_owner(SystemRole caller, SystemRole given, bool allowed)
    {
        Assert.Equal(allowed, MemberRules.CanGive(Held(Role(caller)), Role(given)));
    }

    [Theory]
    [Trait("AC", "AC-33.4")]
    [InlineData(SystemRole.Owner, SystemRole.Owner, true)]
    [InlineData(SystemRole.Admin, SystemRole.Owner, false)]
    [InlineData(SystemRole.Admin, SystemRole.Admin, true)]
    [InlineData(SystemRole.Admin, SystemRole.Member, true)]
    public void Only_an_owner_changes_or_removes_an_owner(SystemRole caller, SystemRole target, bool allowed)
    {
        Assert.Equal(allowed, MemberRules.CanTouch(Held(Role(caller)), Role(target)));
    }
}
