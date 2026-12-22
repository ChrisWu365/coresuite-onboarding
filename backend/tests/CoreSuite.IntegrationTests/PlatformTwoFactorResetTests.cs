using System.Net;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.AccountKit;
using static CoreSuite.IntegrationTests.PlatformKit;
using static CoreSuite.IntegrationTests.TwoFactorKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The platform administrator resets a member's second sign-in step (slice 42, AC-34.24, AC-42.1): what <c>deploy/reset-two-factor.sql</c> did by hand.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PlatformTwoFactorResetTests(ApiFactory factory)
{
    private const string Reason = "Lost phone and recovery codes, identity checked by phone";

    private async Task<(string TenantId, string Email, Guid Id, IReadOnlyList<string> Codes)> MemberAsync(string? tenantId = null)
    {
        tenantId ??= (await CreateOkAsync(await factory.PlatformAdminAsync(), status: "Active")).Id;
        var (email, id, codes) = await CreateMemberAsync(factory);
        await factory.AddMemberAsync(tenantId, id, SystemRole.Member);
        return (tenantId, email, id, codes);
    }

    private Task<int> CountAsync(string sql, Guid id) => factory.InDbAsync(async db =>
        await db.Database.SqlQueryRaw<int>(sql, id).SingleAsync());

    [Fact]
    [Trait("AC", "AC-34.24")]
    [Trait("AC", "AC-42.1")]
    public async Task A_reset_clears_the_second_step_ends_every_session_writes_the_history_and_tells_the_user()
    {
        var admin = await factory.PlatformAdminAsync();
        var (tenantId, email, id, _) = await MemberAsync();
        var other = await MemberAsync(tenantId);
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, email, AccountSecurityTests.Password);
        using var trusted = factory.CreateBrowser();
        using var trustedLogin = await OAuthFlow.PostLoginAsync(trusted, LoginUrl, email, AccountSecurityTests.Password);
        using var trustedCode = await PostCodeAsync(trusted, trustedLogin.Headers.Location!, await NextCodeAsync(factory, email), trust: true);
        var stampBefore = await factory.InDbAsync(db => db.Users.Where(user => user.Id == id).Select(user => user.SecurityStamp).SingleAsync());

        using var response = await ResetTwoFactorAsync(admin, tenantId, id, Reason);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await CountAsync("""SELECT count(*)::int AS "Value" FROM identity."AspNetUserTokens" WHERE "UserId" = {0}""", id));
        Assert.Equal(0, await CountAsync("""SELECT count(*)::int AS "Value" FROM identity.authenticator_steps WHERE user_id = {0}""", id));
        var stored = await factory.InDbAsync(db => db.Users.AsNoTracking().SingleAsync(user => user.Id == id));
        Assert.False(stored.TwoFactorEnabled);
        Assert.NotEqual(stampBefore, stored.SecurityStamp);
        using var refresh = await SignOutKit.RefreshAsync(browser, tokens);
        await SignOutKit.AssertInvalidGrantAsync(refresh);
        // Not even the trusted browser gets past the set-up: the new stamp ended the trust.
        using var again = await OAuthFlow.PostLoginAsync(trusted, LoginUrl, email, AccountSecurityTests.Password);
        Assert.Equal(TwoFactorPath, again.Headers.Location.PathOf());
        using var toSetup = await trusted.GetAsync(again.Headers.Location);
        Assert.Equal(SetupPath, toSetup.Headers.Location.PathOf());
        var row = Assert.Single(await factory.PlatformHistoryAsync(tenantId), entry => entry.Action == AuditAction.TwoFactorReset);
        Assert.Equal((id, Reason), (row.SubjectId, row.Note));
        Assert.NotEqual(id, row.UserId);
        var mail = Assert.Single(await WaitForEmailsAsync(factory, email, "TwoFactorReset"));
        Assert.DoesNotContain(Reason, mail.Body, StringComparison.Ordinal);
        Assert.Null(mail.Identity);
        // Another member of the company keeps their second step.
        Assert.Equal(1, await CountAsync("""SELECT count(*)::int AS "Value" FROM identity."AspNetUserTokens" WHERE "UserId" = {0} AND "Name" = 'AuthenticatorKey'""", other.Id));
    }

    [Fact]
    [Trait("AC", "AC-34.24")]
    public async Task The_account_is_global_so_the_reset_applies_in_every_company_of_the_user()
    {
        var admin = await factory.PlatformAdminAsync();
        var (tenantId, _, id, _) = await MemberAsync();
        var second = await CreateOkAsync(admin, status: "Active");
        await factory.AddMemberAsync(second.Id, id, SystemRole.Member);

        (await ResetTwoFactorAsync(admin, tenantId, id, Reason)).Dispose();

        Assert.False(await factory.InDbAsync(db => db.Users.Where(user => user.Id == id).Select(user => user.TwoFactorEnabled).SingleAsync()));
        // The history names the company the reset was done from, not the other one.
        Assert.DoesNotContain(await factory.PlatformHistoryAsync(second.Id), entry => entry.Action == AuditAction.TwoFactorReset);
    }

    [Theory]
    [Trait("AC", "AC-34.24")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Without_a_reason_it_is_400_under_reason_and_changes_nothing(string? reason)
    {
        var admin = await factory.PlatformAdminAsync();
        var (tenantId, _, id, _) = await MemberAsync();

        using var response = await ResetTwoFactorAsync(admin, tenantId, id, reason);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("reason", await MembersKit.ErrorFieldAsync(response));
        Assert.True(await factory.InDbAsync(db => db.Users.Where(user => user.Id == id).Select(user => user.TwoFactorEnabled).SingleAsync()));
        Assert.DoesNotContain(await factory.PlatformHistoryAsync(tenantId), entry => entry.Action == AuditAction.TwoFactorReset);
    }

    [Fact]
    [Trait("AC", "AC-34.24")]
    public async Task A_user_who_is_not_a_member_of_that_company_is_404_even_if_they_belong_to_another()
    {
        var admin = await factory.PlatformAdminAsync();
        var (_, _, id, _) = await MemberAsync();
        var elsewhere = await CreateOkAsync(admin, status: "Active");

        using var notMember = await ResetTwoFactorAsync(admin, elsewhere.Id, id, Reason);
        using var unknownUser = await ResetTwoFactorAsync(admin, elsewhere.Id, Guid.NewGuid(), Reason);
        using var unknownCompany = await ResetTwoFactorAsync(admin, Guid.NewGuid().ToString(), id, Reason);

        Assert.All(new[] { notMember, unknownUser, unknownCompany }, response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
        Assert.True(await factory.InDbAsync(db => db.Users.Where(user => user.Id == id).Select(user => user.TwoFactorEnabled).SingleAsync()));
    }

    [Fact]
    [Trait("AC", "AC-34.24")]
    public async Task An_administrator_cannot_reset_their_own_account()
    {
        var tenant = await CreateOkAsync(await factory.PlatformAdminAsync(), status: "Active");
        var (me, client) = await factory.NewMemberAdminAsync(tenant.Id);

        using var response = await ResetTwoFactorAsync(client, tenant.Id, me.Id, Reason);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("reset_own_account", await ReasonOfAsync(response));
        Assert.DoesNotContain(await factory.PlatformHistoryAsync(tenant.Id), entry => entry.Action == AuditAction.TwoFactorReset);
    }

    [Fact]
    [Trait("AC", "AC-34.24")]
    public async Task A_member_without_a_second_step_is_409_two_factor_not_set_up_and_gets_no_email_or_history()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Active");
        var (email, id) = await CreateUserAsync(factory, twoFactor: false);
        await factory.AddMemberAsync(tenant.Id, id, SystemRole.Member);

        using var response = await ResetTwoFactorAsync(admin, tenant.Id, id, Reason);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("two_factor_not_set_up", await ReasonOfAsync(response));
        Assert.DoesNotContain(await factory.PlatformHistoryAsync(tenant.Id), entry => entry.Action == AuditAction.TwoFactorReset);
        await DrainEmailQueueAsync(factory);
        Assert.DoesNotContain(factory.EmailSender.Sent, mail => mail.To == email && mail.Kind == "TwoFactorReset");
    }

    [Fact]
    [Trait("AC", "AC-34.24")]
    public async Task A_reset_leaves_the_users_password_and_the_company_membership_alone()
    {
        var admin = await factory.PlatformAdminAsync();
        var (tenantId, email, id, _) = await MemberAsync();

        (await ResetTwoFactorAsync(admin, tenantId, id, Reason)).Dispose();

        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        Assert.True(await users.CheckPasswordAsync((await users.FindByEmailAsync(email))!, AccountSecurityTests.Password));
        Assert.True(await factory.IsMemberAsync(tenantId, id));
    }

    [Fact]
    [Trait("AC", "AC-34.24")]
    public async Task Of_two_administrators_resetting_the_same_member_at_once_exactly_one_succeeds_and_one_history_row_and_one_email_are_made()
    {
        var (tenantId, email, id, _) = await MemberAsync();
        using var first = await factory.NewPlatformAdminAsync(null);
        using var second = await factory.NewPlatformAdminAsync(null);

        var responses = await Task.WhenAll(ResetTwoFactorAsync(first, tenantId, id, Reason), ResetTwoFactorAsync(second, tenantId, id, Reason));

        try
        {
            Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], responses.Select(response => response.StatusCode).Order());
            Assert.Equal(1, (await factory.PlatformHistoryAsync(tenantId)).Count(entry => entry.Action == AuditAction.TwoFactorReset));
            Assert.Single(await WaitForEmailsAsync(factory, email, "TwoFactorReset"));
            await DrainEmailQueueAsync(factory);
            Assert.Single(factory.EmailSender.Sent, mail => mail.To == email && mail.Kind == "TwoFactorReset");
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }
}
