using System.Net;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Features.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.MembersKit;
using static CoreSuite.IntegrationTests.PlatformKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The first Owner of a new company is invited by the platform administrator (slice 34, AC-34.8 and AC-34.26).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PlatformOwnerTests(ApiFactory factory)
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(1.5);

    private async Task<(HttpClient Admin, TenantDetail Tenant)> NewCompanyAsync(string status = "Active") =>
        (await factory.PlatformAdminAsync(), await CreateOkAsync(await factory.PlatformAdminAsync(), status: status));

    private Task<TenantInvitation> OpenInvitationAsync(string tenantId) => factory.InDbAsync(db =>
        db.TenantInvitations.AsNoTracking().SingleAsync(row => row.TenantId == tenantId && row.Status == InvitationStatus.Pending));

    private Task<int> InvitationCountAsync(string tenantId) => factory.InDbAsync(db => db.TenantInvitations.CountAsync(row => row.TenantId == tenantId));

    [Fact]
    [Trait("AC", "AC-34.8")]
    [Trait("AC", "AC-34.14")]
    [Trait("AC", "AC-34.26")]
    public async Task The_first_owner_is_invited_by_email_and_the_pending_invitation_shows_on_the_company()
    {
        var (admin, tenant) = await NewCompanyAsync();
        var email = NewEmail();

        using var response = await InviteOwnerAsync(admin, tenant.Id, email);

        var detail = await ReadAsync<TenantDetail>(response, HttpStatusCode.Created);
        Assert.Equal((OwnerKind.Pending, email, false), (detail.Owner.Kind, detail.Owner.Email, detail.Owner.Expired));
        Assert.True(detail.Owner.ExpiresAt > DateTimeOffset.UtcNow.AddDays(6));
        var invitation = await OpenInvitationAsync(tenant.Id);
        var role = await factory.InDbAsync(db => db.TenantRoles.SingleAsync(row => row.Id == invitation.RoleId));
        Assert.Equal(SystemRole.Owner, role.SystemKey);
        Assert.False(string.IsNullOrEmpty(TokenOf(MailTo(factory, email))));
        var row = Assert.Single(await factory.PlatformHistoryAsync(tenant.Id), entry => entry.Action == AuditAction.TenantOwnerInvited);
        Assert.Equal(invitation.Id, row.SubjectId);
        Assert.Equal(OwnerKind.Pending, (await GetAsync(admin, tenant.Id)).Owner.Kind);
    }

    [Fact]
    [Trait("AC", "AC-34.26")]
    public async Task Once_the_invitation_is_accepted_a_new_one_needs_a_reason_and_nothing_is_open_to_resend_or_revoke()
    {
        var (admin, tenant) = await NewCompanyAsync();
        var (email, userId) = await AccountKit.CreateUserAsync(factory);
        using var invited = await InviteOwnerAsync(admin, tenant.Id, email);
        Assert.Equal(HttpStatusCode.Created, invited.StatusCode);
        using var browser = await InvitationPages.SignedInAsync(factory, email, AccountSecurityTests.Password);
        using var accepted = await InvitationPages.AcceptAsync(browser, TokenOf(MailTo(factory, email)));
        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);

        // Slice 42 (AC-34.17) lifts the owner_exists refusal: a company with an Owner can be given a replacement, but only with a reason.
        using var again = await InviteOwnerAsync(admin, tenant.Id, NewEmail());
        using var resend = await ResendOwnerAsync(admin, tenant.Id);
        using var revoke = await RevokeOwnerAsync(admin, tenant.Id);

        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal("reason", await ErrorFieldAsync(again));
        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (resend.StatusCode, revoke.StatusCode));

        var detail = await GetAsync(admin, tenant.Id);
        Assert.Equal((OwnerKind.HasOwner, 1), (detail.Owner.Kind, detail.ActiveMembers));
        Assert.True(await factory.IsMemberAsync(tenant.Id, userId));
    }

    [Fact]
    [Trait("AC", "AC-34.26")]
    public async Task A_second_invitation_while_one_is_open_is_409_and_resend_replaces_the_link()
    {
        var (admin, tenant) = await NewCompanyAsync();
        var email = NewEmail();
        (await InviteOwnerAsync(admin, tenant.Id, email)).Dispose();
        var before = await OpenInvitationAsync(tenant.Id);
        var firstToken = TokenOf(MailTo(factory, email));

        using var second = await InviteOwnerAsync(admin, tenant.Id, NewEmail());
        using var resent = await ResendOwnerAsync(admin, tenant.Id);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("email", await ErrorFieldAsync(second));
        Assert.Equal(1, await InvitationCountAsync(tenant.Id));
        Assert.Equal(OwnerKind.Pending, (await ReadAsync<TenantDetail>(resent)).Owner.Kind);
        var after = await OpenInvitationAsync(tenant.Id);
        Assert.Equal(before.Id, after.Id);
        Assert.NotEqual(before.TokenHash, after.TokenHash);
        Assert.NotEqual(firstToken, TokenOf(MailTo(factory, email)));
        Assert.Contains(await factory.PlatformHistoryAsync(tenant.Id), row => row.Action == AuditAction.InvitationResent && row.SubjectId == before.Id);
    }

    [Fact]
    [Trait("AC", "AC-34.26")]
    public async Task An_expired_invitation_shows_as_expired_and_can_be_revoked_and_then_replaced()
    {
        var (admin, tenant) = await NewCompanyAsync();
        (await InviteOwnerAsync(admin, tenant.Id, NewEmail())).Dispose();
        var invitation = await OpenInvitationAsync(tenant.Id);
        await factory.ExpireAsync(invitation.Id);
        Assert.True((await GetAsync(admin, tenant.Id)).Owner.Expired);

        var revoked = await ReadAsync<TenantDetail>(await RevokeOwnerAsync(admin, tenant.Id));
        using var replacement = await InviteOwnerAsync(admin, tenant.Id, NewEmail());

        Assert.Equal(OwnerKind.None, revoked.Owner.Kind);
        Assert.Equal(InvitationStatus.Revoked, (await factory.InvitationAsync(invitation.Id)).Status);
        Assert.Equal(HttpStatusCode.Created, replacement.StatusCode);
        Assert.Contains(await factory.PlatformHistoryAsync(tenant.Id), row => row.Action == AuditAction.InvitationRevoked && row.SubjectId == invitation.Id);
    }

    [Fact]
    [Trait("AC", "AC-34.26")]
    public async Task Resending_or_revoking_without_an_open_invitation_is_404()
    {
        var (admin, tenant) = await NewCompanyAsync();

        using var resend = await ResendOwnerAsync(admin, tenant.Id);
        using var revoke = await RevokeOwnerAsync(admin, tenant.Id);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (resend.StatusCode, revoke.StatusCode));
    }

    [Theory]
    [Trait("AC", "AC-34.26")]
    [InlineData("suspended")]
    [InlineData("expired")]
    public async Task Inviting_into_a_suspended_or_expired_company_is_409_and_saves_nothing(string closed)
    {
        var (admin, tenant) = await NewCompanyAsync();
        await (closed == "suspended" ? factory.SuspendAsync(tenant.Id) : factory.ExpireAsync(tenant.Id));
        var mailsBefore = factory.EmailSender.Sent.Count;

        using var response = await InviteOwnerAsync(admin, tenant.Id, NewEmail());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, await InvitationCountAsync(tenant.Id));
        Assert.Equal(mailsBefore, factory.EmailSender.Sent.Count);
    }

    [Theory]
    [Trait("AC", "AC-34.8")]
    [InlineData("")]
    [InlineData("not-an-address")]
    public async Task An_invalid_email_is_400_under_email(string email)
    {
        var (admin, tenant) = await NewCompanyAsync();

        using var response = await InviteOwnerAsync(admin, tenant.Id, email);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("email", await ErrorFieldAsync(response));
    }

    [Fact]
    [Trait("AC", "AC-34.8")]
    public async Task When_the_email_fails_the_company_stays_nothing_is_saved_and_the_invitation_can_be_sent_again()
    {
        var (admin, tenant) = await NewCompanyAsync();
        var email = NewEmail();
        factory.EmailSender.BeforeSend = () => throw new InvalidOperationException("mail server down");
        try
        {
            using var failed = await InviteOwnerAsync(admin, tenant.Id, email);
            Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
            Assert.Contains("Something unexpected went wrong. Check the server log.", await failed.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
        }

        Assert.Equal(0, await InvitationCountAsync(tenant.Id));
        Assert.DoesNotContain(await factory.PlatformHistoryAsync(tenant.Id), row => row.Action == AuditAction.TenantOwnerInvited);
        Assert.Equal(OwnerKind.None, (await GetAsync(admin, tenant.Id)).Owner.Kind);

        using var again = await InviteOwnerAsync(admin, tenant.Id, email);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-34.26")]
    public async Task When_the_resend_email_fails_the_earlier_link_stays_valid()
    {
        var (admin, tenant) = await NewCompanyAsync();
        (await InviteOwnerAsync(admin, tenant.Id, NewEmail())).Dispose();
        var before = await OpenInvitationAsync(tenant.Id);
        factory.EmailSender.BeforeSend = () => throw new InvalidOperationException("mail server down");
        try
        {
            using var failed = await ResendOwnerAsync(admin, tenant.Id);
            Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
        }

        Assert.Equal(before.TokenHash, (await OpenInvitationAsync(tenant.Id)).TokenHash);
    }

    [Theory]
    [Trait("AC", "AC-34.8")]
    [InlineData("invite")]
    [InlineData("resend")]
    [InlineData("revoke")]
    public async Task An_owner_invitation_change_waits_for_the_company_row_lock(string action)
    {
        var (admin, tenant) = await NewCompanyAsync();
        (await InviteOwnerAsync(admin, tenant.Id, NewEmail())).Dispose();
        if (action == "invite")
        {
            (await RevokeOwnerAsync(admin, tenant.Id)).Dispose();
        }

        // NO KEY UPDATE, as members' locks are tested: the request locks the row without changing it.
        await using var held = await HeldLocks.TakeSqlAsync(factory.OwnerConnectionString, $"SELECT 1 FROM identity.tenants WHERE id = '{tenant.Id}' FOR NO KEY UPDATE");

        var request = action switch
        {
            "invite" => InviteOwnerAsync(admin, tenant.Id, NewEmail()),
            "resend" => ResendOwnerAsync(admin, tenant.Id),
            _ => RevokeOwnerAsync(admin, tenant.Id),
        };
        await BlockedRequest.WaitAsync(request, Wait);
        Assert.False(request.IsCompleted, "The request did not wait for the lock on the company row.");
        await held.ReleaseAsync();

        using var response = await request;
        Assert.True(response.IsSuccessStatusCode);
    }
}
