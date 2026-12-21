using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.MembersKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Resending and revoking an invitation (slice 33): the new link, the old link ending, and the final states.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class MembersInvitationActionTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-33.5")]
    [Trait("AC", "AC-33.20")]
    public async Task Resending_replaces_the_token_and_expiry_and_the_earlier_link_stops_working()
    {
        var tenant = await factory.NewTenantAsync();
        var email = NewEmail();
        var created = await InviteOkAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, SystemRole.Member));
        var firstToken = TokenOf(MailTo(factory, email));
        await factory.ExpireAsync(created.Id);

        using var response = await PostAsync(tenant.Client, created.Id, "resend");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var resent = (await response.Content.ReadFromJsonAsync<Modules.Identity.Features.Members.InvitationResponse>())!;
        Assert.False(resent.Expired);
        var secondToken = TokenOf(MailTo(factory, email));
        Assert.NotEqual(firstToken, secondToken);
        var row = await factory.InvitationAsync(created.Id);
        Assert.Equal(LinkToken.Hash(secondToken), row.TokenHash);
        Assert.InRange(row.ExpiresAt, DateTimeOffset.UtcNow.AddDays(7).AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(7).AddMinutes(1));
        using var browser = factory.CreateBrowser();
        using var oldLink = await browser.GetAsync(PageUrl(firstToken));
        Assert.Equal(HttpStatusCode.NotFound, oldLink.StatusCode);
        Assert.Contains(AuditAction.InvitationResent, (await factory.HistoryAsync(tenant.Id)).Select(log => log.Action));
    }

    [Fact]
    [Trait("AC", "AC-33.5")]
    public async Task A_failed_resend_answers_502_and_the_earlier_link_keeps_working()
    {
        var tenant = await factory.NewTenantAsync();
        var email = NewEmail();
        var created = await InviteOkAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, SystemRole.Member));
        var before = await factory.InvitationAsync(created.Id);
        factory.EmailSender.BeforeSend = () => throw new InvalidOperationException("The mail server refused the message.");
        try
        {
            using var response = await PostAsync(tenant.Client, created.Id, "resend");
            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
        }

        var after = await factory.InvitationAsync(created.Id);
        Assert.Equal((before.TokenHash, before.ExpiresAt), (after.TokenHash, after.ExpiresAt));
        using var browser = factory.CreateBrowser();
        using var page = await browser.GetAsync(PageUrl(TokenOf(MailTo(factory, email))));
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.DoesNotContain(AuditAction.InvitationResent, (await factory.HistoryAsync(tenant.Id)).Select(log => log.Action));
    }

    [Fact]
    [Trait("AC", "AC-33.6")]
    [Trait("AC", "AC-33.20")]
    public async Task Revoking_ends_the_link_and_a_revoked_or_accepted_invitation_cannot_be_revoked_or_resent()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await RoleIdAsync(tenant.Client, SystemRole.Member);
        var email = NewEmail();
        var created = await InviteOkAsync(tenant.Client, email, role);
        var token = TokenOf(MailTo(factory, email));

        using var revoked = await PostAsync(tenant.Client, created.Id, "revoke");
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        Assert.Equal(InvitationStatus.Revoked, (await factory.InvitationAsync(created.Id)).Status);
        using var browser = factory.CreateBrowser();
        using var link = await browser.GetAsync(PageUrl(token));
        Assert.Equal(HttpStatusCode.Forbidden, link.StatusCode);
        Assert.Empty((await ListAsync(tenant.Client)).Invitations);

        var sent = factory.EmailSender.Sent.Count;
        foreach (var action in new[] { "revoke", "resend" })
        {
            using var refused = await PostAsync(tenant.Client, created.Id, action);
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal("status", await ErrorFieldAsync(refused));
        }

        Assert.Equal(sent, factory.EmailSender.Sent.Count);
        Assert.Contains(AuditAction.InvitationRevoked, (await factory.HistoryAsync(tenant.Id)).Select(log => log.Action));
    }

    [Fact]
    [Trait("AC", "AC-33.6")]
    public async Task An_accepted_invitation_cannot_be_revoked_or_resent()
    {
        var tenant = await factory.NewTenantAsync();
        var created = await InviteOkAsync(tenant.Client, NewEmail(), await RoleIdAsync(tenant.Client, SystemRole.Member));
        await factory.InDbAsync(async db =>
        {
            var row = db.TenantInvitations.Single(invitation => invitation.Id == created.Id);
            row.Accept();
            await db.SaveChangesAsync();
            return 0;
        });

        foreach (var action in new[] { "revoke", "resend" })
        {
            using var refused = await PostAsync(tenant.Client, created.Id, action);
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        }
    }

    [Theory]
    [Trait("AC", "AC-33.24")]
    [InlineData("resend")]
    [InlineData("revoke")]
    public async Task A_member_who_is_not_an_owner_cannot_resend_or_revoke_an_invitation_for_the_owner_role(string action)
    {
        var tenant = await factory.NewTenantAsync();
        var created = await InviteOkAsync(tenant.Client, NewEmail(), await RoleIdAsync(tenant.Client, SystemRole.Owner));
        var before = await factory.InvitationAsync(created.Id);
        var admin = await factory.CreateMemberAsync(tenant.Id, SystemRole.Admin);
        using var adminClient = await factory.SignInAsync(admin, tenant.Id);
        var sent = factory.EmailSender.Sent.Count;

        using var response = await PostAsync(adminClient, created.Id, action);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("permission_denied", await ProblemTestKit.ReasonAsync(response));
        var after = await factory.InvitationAsync(created.Id);
        Assert.Equal((InvitationStatus.Pending, before.TokenHash, before.ExpiresAt), (after.Status, after.TokenHash, after.ExpiresAt));
        Assert.Equal(sent, factory.EmailSender.Sent.Count);
        Assert.DoesNotContain(await factory.HistoryAsync(tenant.Id), log => log.Action is AuditAction.InvitationResent or AuditAction.InvitationRevoked);
        // The refusal is about the role, not the endpoint: an owner may do the same.
        using var byOwner = await PostAsync(tenant.Client, created.Id, action);
        Assert.Equal(HttpStatusCode.OK, byOwner.StatusCode);
    }
}
