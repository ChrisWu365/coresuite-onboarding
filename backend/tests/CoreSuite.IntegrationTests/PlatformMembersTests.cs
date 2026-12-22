using System.Net;
using CoreSuite.Modules.Identity.Features.Platform;
using CoreSuite.Modules.Identity.Tenants;
using static CoreSuite.IntegrationTests.PlatformKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The member list on a company's platform page (slice 42, AC-34.24): who they are, never their HR data.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PlatformMembersTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-34.24")]
    public async Task The_list_names_each_member_with_role_second_step_and_which_one_is_the_caller()
    {
        var tenant = await CreateOkAsync(await factory.PlatformAdminAsync(), status: "Active");
        var (me, client) = await factory.NewMemberAdminAsync(tenant.Id);
        var (withEmail, withId) = await AccountKit.CreateUserAsync(factory);
        var (withoutEmail, withoutId) = await AccountKit.CreateUserAsync(factory, twoFactor: false);
        await factory.AddMemberAsync(tenant.Id, withId, SystemRole.Member);
        await factory.AddMemberAsync(tenant.Id, withoutId, SystemRole.Admin);

        using var response = await MembersOfAsync(client, tenant.Id);

        var members = await ReadAsync<List<PlatformMember>>(response);
        Assert.Equal(3, members.Count);
        Assert.Equal(("Owner", SystemRole.Owner, true), (members.Single(row => row.UserId == me.Id).RoleName, members.Single(row => row.UserId == me.Id).SystemRole, members.Single(row => row.UserId == me.Id).IsYou));
        Assert.Equal((withEmail, "Member", SystemRole.Member, true, false), Shape(members.Single(row => row.UserId == withId)));
        Assert.Equal((withoutEmail, "Admin", SystemRole.Admin, false, false), Shape(members.Single(row => row.UserId == withoutId)));
    }

    private static (string, string, SystemRole?, bool, bool) Shape(PlatformMember member) =>
        (member.Email, member.RoleName, member.SystemRole, member.TwoFactorEnabled, member.IsYou);

    [Fact]
    [Trait("AC", "AC-34.24")]
    public async Task The_list_holds_only_that_companys_members_and_an_unknown_company_is_404()
    {
        var admin = await factory.PlatformAdminAsync();
        var one = await CreateOkAsync(admin, status: "Active");
        var other = await CreateOkAsync(admin, status: "Active");
        var inOne = await factory.CreateAdminAsync(one.Id);
        var inOther = await factory.CreateAdminAsync(other.Id);

        using var response = await MembersOfAsync(admin, one.Id);
        using var missing = await MembersOfAsync(admin, Guid.NewGuid().ToString());

        var ids = (await ReadAsync<List<PlatformMember>>(response)).Select(row => row.UserId).ToList();
        Assert.Equal([inOne.Id], ids);
        Assert.DoesNotContain(inOther.Id, ids);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}
