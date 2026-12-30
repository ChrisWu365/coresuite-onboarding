using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.AccountKit;
using static CoreSuite.IntegrationTests.MembersKit;
using static CoreSuite.IntegrationTests.PagedListKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What accepting a limited invitation does (slice 55).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class SiteLimitInvitationTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-55.2")]
    public async Task Whoever_accepts_a_limited_invitation_is_limited_from_the_first_request()
    {
        var company = await factory.NewSiteCompanyAsync();
        var (email, _) = await CreateUserAsync(factory);
        var roleId = await RoleIdAsync(company.Owner, SystemRole.Admin);
        using var invited = await company.Owner.PostAsJsonAsync(
            "/api/admin/members/invitations", new { email, roleId, siteLimited = true, siteIds = new[] { company.SiteA } });
        Assert.Equal(HttpStatusCode.Created, invited.StatusCode);
        using var browser = await InvitationPages.SignedInAsync(factory, email, AccountSecurityTests.Password);
        using var accepted = await InvitationPages.AcceptAsync(browser, TokenOf(MailTo(factory, email)));
        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);

        using var client = await factory.CreateApiClientAsync(email, AccountSecurityTests.Password, company.TenantId);
        var listed = await client.GetStringAsync(Employees);

        Assert.All(company.Seen, person => Assert.Contains(person.Id.ToString(), listed, StringComparison.Ordinal));
        Assert.All(company.Unseen, person => Assert.DoesNotContain(person.Id.ToString(), listed, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-55.2")]
    public async Task A_member_who_accepts_a_limited_invitation_keeps_role_and_all_sites()
    {
        var company = await factory.NewSiteCompanyAsync();
        var roleId = await RoleIdAsync(company.Owner, SystemRole.Member);
        var token = LinkToken.Generate();
        // Only an invitation made before the person joined can exist for a member.
        await factory.InDbAsync(db =>
        {
            db.TenantInvitations.Add(TenantInvitation
                .Create(company.TenantId, company.Supervisor.Email, roleId, LinkToken.Hash(token), company.OwnerUser.Id, DateTimeOffset.UtcNow)
                .LimitTo([company.SiteA]));
            return db.SaveChangesAsync();
        });
        using var browser = await InvitationPages.SignedInAsync(factory, company.Supervisor.Email, company.Supervisor.Password);

        using var accepted = await InvitationPages.AcceptAsync(browser, token);

        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
        var member = await factory.InDbAsync(db => db.TenantMembers.AsNoTracking()
            .SingleAsync(row => row.TenantId == company.TenantId && row.UserId == company.Supervisor.Id));
        Assert.False(member.SiteLimited);
        Assert.NotEqual(roleId, member.RoleId);
    }
}
