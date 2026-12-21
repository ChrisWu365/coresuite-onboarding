using System.Net;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.AccountKit;
using static CoreSuite.IntegrationTests.MembersKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The invitation page (slice 33): what each kind of link shows, and how a new or existing account joins.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class InvitationPageTests(ApiFactory factory)
{
    private async Task<(MembersTenant Tenant, string Email, string Token, Guid Id)> InvitedAsync(SystemRole role = SystemRole.Member, string? email = null)
    {
        var tenant = await factory.NewTenantAsync();
        email ??= NewEmail();
        var created = await InviteOkAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, role));
        return (tenant, email, TokenOf(MailTo(factory, email)), created.Id);
    }

    [Fact]
    [Trait("AC", "AC-33.8")]
    [Trait("AC", "AC-33.20")]
    public async Task A_new_account_sets_a_password_then_two_factor_and_joins_with_the_role_in_one_step()
    {
        var (tenant, email, token, id) = await InvitedAsync(SystemRole.Admin);
        using var browser = factory.CreateBrowser();
        var form = await browser.GetStringAsync(PageUrl(token));
        Assert.Contains(tenant.Name, form, StringComparison.Ordinal);
        Assert.Contains(email, form, StringComparison.Ordinal);
        Assert.Contains("Confirm password", form, StringComparison.Ordinal);

        using var created = await InvitationPages.CreateAccountAsync(browser, token);

        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        var user = await factory.InDbAsync(db => db.Users.SingleAsync(row => row.NormalizedEmail == TenantInvitation.Normalize(email)));
        Assert.True(user.EmailConfirmed);
        Assert.True(await factory.IsMemberAsync(tenant.Id, user.Id));
        var role = await factory.InDbAsync(db => (from m in db.TenantMembers where m.UserId == user.Id join r in db.TenantRoles on m.RoleId equals r.Id select r.Name).SingleAsync());
        Assert.Equal("Admin", role);
        Assert.Equal(InvitationStatus.Accepted, (await factory.InvitationAsync(id)).Status);
        var entry = Assert.Single(await factory.HistoryAsync(tenant.Id), log => log.Action == AuditAction.InvitationAccepted);
        Assert.Equal((user.Id, id), (entry.UserId, entry.SubjectId));

        // Straight on to the existing two-factor set-up, then back to a page that says the person joined.
        using var toSetup = await browser.GetAsync(created.Headers.Location);
        var setupUrl = toSetup.Headers.Location!;
        Assert.Contains("setup-two-factor", setupUrl.OriginalString, StringComparison.OrdinalIgnoreCase);
        using var setUp = await TwoFactorKit.SetUpAsync(browser, setupUrl);
        Assert.Equal(HttpStatusCode.OK, setUp.StatusCode);
        var returnUrl = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(setupUrl.OriginalString[setupUrl.OriginalString.IndexOf('?', StringComparison.Ordinal)..])["ReturnUrl"].ToString();
        var joined = await browser.GetStringAsync(returnUrl);
        Assert.Contains($"You joined {tenant.Name}", joined, StringComparison.Ordinal);
        Assert.Contains($"/?company={tenant.Id}", joined, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-33.8")]
    public async Task A_password_that_breaks_the_rules_or_does_not_match_creates_nothing()
    {
        var (tenant, email, token, id) = await InvitedAsync();
        using var browser = factory.CreateBrowser();

        using var tooShort = await InvitationPages.CreateAccountAsync(browser, token, "short");
        using var different = await InvitationPages.CreateAccountAsync(browser, token, InvitationPages.Password, "another-phrase-entirely");

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (tooShort.StatusCode, different.StatusCode));
        Assert.Contains("at least 8", await tooShort.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("do not match", await different.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.False(await factory.InDbAsync(db => db.Users.AnyAsync(row => row.NormalizedEmail == TenantInvitation.Normalize(email))));
        Assert.Equal(InvitationStatus.Pending, (await factory.InvitationAsync(id)).Status);
        Assert.False(await factory.InDbAsync(db => db.TenantMembers.AnyAsync(row => row.TenantId == tenant.Id && row.UserId != tenant.Owner.Id)));
    }

    [Fact]
    [Trait("AC", "AC-33.9")]
    [Trait("AC", "AC-33.20")]
    public async Task An_existing_account_signs_in_then_accepts_and_its_other_tenants_stay()
    {
        var elsewhere = await factory.NewTenantAsync();
        var (email, userId) = await CreateUserAsync(factory);
        await factory.AddMemberAsync(elsewhere.Id, userId, SystemRole.Member);
        var (tenant, _, token, id) = await InvitedAsync(SystemRole.Admin, email);
        using var signedOut = factory.CreateBrowser();

        var page = await signedOut.GetStringAsync(PageUrl(token));
        Assert.Contains("Sign in to accept", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Confirm password", page, StringComparison.Ordinal);
        Assert.Contains("/account/login?ReturnUrl=", page, StringComparison.Ordinal);
        using var noPassword = await InvitationPages.CreateAccountAsync(signedOut, token);
        Assert.NotEqual(HttpStatusCode.Redirect, noPassword.StatusCode);
        Assert.False(await factory.IsMemberAsync(tenant.Id, userId));

        using var browser = await InvitationPages.SignedInAsync(factory, email, AccountSecurityTests.Password);
        Assert.Contains("Accept invitation", await browser.GetStringAsync(PageUrl(token)), StringComparison.Ordinal);
        using var accepted = await InvitationPages.AcceptAsync(browser, token);

        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
        Assert.True(await factory.IsMemberAsync(tenant.Id, userId));
        Assert.True(await factory.IsMemberAsync(elsewhere.Id, userId));
        Assert.Equal(InvitationStatus.Accepted, (await factory.InvitationAsync(id)).Status);
        Assert.Contains($"You joined {tenant.Name}", await browser.GetStringAsync(accepted.Headers.Location), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-33.9")]
    public async Task Someone_already_a_member_marks_the_invitation_accepted_and_keeps_their_role()
    {
        var (tenant, _, _, _) = await InvitedAsync();
        var (email, userId) = await CreateUserAsync(factory);
        await factory.AddMemberAsync(tenant.Id, userId, SystemRole.Member);
        // Invited as an owner by the owner, although the address is already a member: only an invitation made before they joined can exist.
        var created = await factory.InDbAsync(async db =>
        {
            var role = await db.TenantRoles.SingleAsync(row => row.TenantId == tenant.Id && row.SystemKey == SystemRole.Admin);
            var token = LinkToken.Generate();
            var row = TenantInvitation.Create(tenant.Id, email, role.Id, LinkToken.Hash(token), tenant.Owner.Id, DateTimeOffset.UtcNow);
            db.TenantInvitations.Add(row);
            await db.SaveChangesAsync();
            return (row.Id, token);
        });
        using var browser = await InvitationPages.SignedInAsync(factory, email, AccountSecurityTests.Password);

        using var accepted = await InvitationPages.AcceptAsync(browser, created.token);

        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
        Assert.Equal(InvitationStatus.Accepted, (await factory.InvitationAsync(created.Id)).Status);
        var roleName = await factory.InDbAsync(db => (from m in db.TenantMembers where m.UserId == userId && m.TenantId == tenant.Id join r in db.TenantRoles on m.RoleId equals r.Id select r.Name).SingleAsync());
        Assert.Equal("Member", roleName);
    }

    [Fact]
    [Trait("AC", "AC-33.10")]
    public async Task Someone_signed_in_with_another_email_gets_403_wrong_account_with_a_way_to_sign_out()
    {
        var (tenant, _, token, id) = await InvitedAsync();
        var (otherEmail, otherId) = await CreateUserAsync(factory);
        using var browser = await InvitationPages.SignedInAsync(factory, otherEmail, AccountSecurityTests.Password);

        using var page = await browser.GetAsync(PageUrl(token));
        using var accept = await InvitationPages.AcceptAsync(browser, token);

        foreach (var response in new[] { page, accept })
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            var html = await response.Content.ReadAsStringAsync();
            Assert.Contains("wrong_account", html, StringComparison.Ordinal);
            Assert.Contains("Sign out", html, StringComparison.Ordinal);
            Assert.DoesNotContain(tenant.Name, html, StringComparison.Ordinal);
        }

        Assert.False(await factory.IsMemberAsync(tenant.Id, otherId));
        Assert.Equal(InvitationStatus.Pending, (await factory.InvitationAsync(id)).Status);
        using var signedOut = await InvitationPages.SignOutAsync(browser, token);
        Assert.Equal(HttpStatusCode.Redirect, signedOut.StatusCode);
        using var after = await browser.GetAsync(PageUrl(token));
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-33.18")]
    public async Task A_removed_member_can_be_invited_again_and_becomes_a_member_again()
    {
        var tenant = await factory.NewTenantAsync();
        var (email, userId) = await CreateUserAsync(factory);
        await factory.AddMemberAsync(tenant.Id, userId, SystemRole.Member);
        using var removed = await tenant.Client.DeleteAsync($"{Url}/{userId}");
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);

        await InviteOkAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, SystemRole.Admin));
        using var browser = await InvitationPages.SignedInAsync(factory, email, AccountSecurityTests.Password);
        using var accepted = await InvitationPages.AcceptAsync(browser, TokenOf(MailTo(factory, email)));

        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
        Assert.True(await factory.IsMemberAsync(tenant.Id, userId));
    }

}
