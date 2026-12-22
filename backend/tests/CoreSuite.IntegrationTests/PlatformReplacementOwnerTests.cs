using System.Net;
using CoreSuite.Modules.Identity.Features.Platform;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.MembersKit;
using static CoreSuite.IntegrationTests.PlatformKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A replacement Owner is invited while the company still has Owners, with a reason (slice 42, AC-34.17, AC-34.18, AC-42.1).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PlatformReplacementOwnerTests(ApiFactory factory)
{
    private const string Reason = "The only owner left and their mailbox is closed";

    private const string OwnerNotice = "OwnerReplacementInvited";

    /// <summary>A company with two Owners (and one plain Admin), the first Owner signed in to its own Members page.</summary>
    private async Task<(HttpClient Admin, TenantDetail Tenant, KitUser First, KitUser Second, KitUser Other, HttpClient FirstClient)> CompanyWithOwnersAsync()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Active");
        var first = await factory.CreateAdminAsync(tenant.Id);
        var second = await factory.CreateAdminAsync(tenant.Id);
        var other = await factory.CreateMemberAsync(tenant.Id, SystemRole.Admin);
        return (admin, tenant, first, second, other, await factory.SignInAsync(first, tenant.Id));
    }

    private Task<List<AuditLog>> OfActionAsync(string tenantId, AuditAction action) =>
        factory.PlatformHistoryAsync(tenantId).ContinueWith(task => task.Result.Where(row => row.Action == action).ToList(), TaskScheduler.Default);

    [Fact]
    [Trait("AC", "AC-34.17")]
    [Trait("AC", "AC-42.1")]
    public async Task A_replacement_Owner_is_invited_with_a_reason_the_current_owners_keep_their_rights_and_one_history_row_keeps_the_reason()
    {
        var (admin, tenant, first, second, _, firstClient) = await CompanyWithOwnersAsync();
        var email = NewEmail();

        using var response = await InviteOwnerAsync(admin, tenant.Id, email, Reason);

        var detail = await ReadAsync<TenantDetail>(response, HttpStatusCode.Created);
        Assert.Equal((OwnerKind.HasOwner, email, false), (detail.Owner.Kind, detail.Owner.Email, detail.Owner.Expired));
        Assert.True(detail.Owner.ExpiresAt > DateTimeOffset.UtcNow.AddDays(6));
        var invitation = await factory.InDbAsync(db => db.TenantInvitations.AsNoTracking().SingleAsync(row => row.TenantId == tenant.Id && row.Status == InvitationStatus.Pending));
        var role = await factory.InDbAsync(db => db.TenantRoles.SingleAsync(row => row.Id == invitation.RoleId));
        Assert.Equal(SystemRole.Owner, role.SystemKey);
        Assert.False(string.IsNullOrEmpty(TokenOf(MailTo(factory, email))));
        var row = Assert.Single(await OfActionAsync(tenant.Id, AuditAction.TenantOwnerReplacementInvited));
        Assert.Equal((Reason, invitation.Id), (row.Note, row.SubjectId));
        Assert.Empty(await OfActionAsync(tenant.Id, AuditAction.TenantOwnerInvited));
        // Nothing else changes: both Owners are still Owners and the platform gained no tenant role.
        Assert.Equal(2, await factory.OwnerCountAsync(tenant.Id));
        Assert.True(await factory.IsMemberAsync(tenant.Id, first.Id) && await factory.IsMemberAsync(tenant.Id, second.Id));
        Assert.Equal(OwnerKind.HasOwner, (await GetAsync(admin, tenant.Id)).Owner.Kind);
        Assert.Equal(2, (await ListAsync(firstClient)).Members.Count(member => member.IsOwner));
    }

    [Fact]
    [Trait("AC", "AC-34.18")]
    public async Task Every_current_owner_is_told_by_email_naming_the_company_and_the_address_but_not_the_reason()
    {
        var (admin, tenant, first, second, other, _) = await CompanyWithOwnersAsync();
        var email = NewEmail();

        (await InviteOwnerAsync(admin, tenant.Id, email, Reason)).Dispose();

        foreach (var owner in new[] { first, second })
        {
            var mail = Assert.Single(await AccountKit.WaitForEmailsAsync(factory, owner.Email, OwnerNotice));
            Assert.Contains(tenant.Name, mail.Body, StringComparison.Ordinal);
            Assert.Contains(email, mail.Body, StringComparison.Ordinal);
            Assert.Contains("Members", mail.Body, StringComparison.Ordinal);
            Assert.Null(mail.Identity);
            Assert.DoesNotContain(Reason, mail.Body, StringComparison.Ordinal);
            Assert.DoesNotContain(Reason, mail.Subject, StringComparison.Ordinal);
            Assert.DoesNotContain(TokenOf(MailTo(factory, email)), mail.Body, StringComparison.Ordinal);
        }

        await AccountKit.DrainEmailQueueAsync(factory);
        Assert.DoesNotContain(factory.EmailSender.Sent, mail => mail.To == other.Email && mail.Kind == OwnerNotice);
    }

    [Fact]
    [Trait("AC", "AC-34.18")]
    public async Task The_invitation_shows_on_the_companys_members_page_where_an_owner_can_revoke_it()
    {
        var (admin, tenant, _, _, _, firstClient) = await CompanyWithOwnersAsync();
        var email = NewEmail();
        (await InviteOwnerAsync(admin, tenant.Id, email, Reason)).Dispose();

        var listed = Assert.Single((await ListAsync(firstClient)).Invitations);
        using var revoked = await PostAsync(firstClient, listed.Id, "revoke");

        Assert.Equal((email, "Owner"), (listed.Email, listed.RoleName));
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        var detail = await GetAsync(admin, tenant.Id);
        Assert.Equal((OwnerKind.HasOwner, null), (detail.Owner.Kind, detail.Owner.Email));
    }

    [Theory]
    [Trait("AC", "AC-34.17")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Without_a_reason_a_replacement_is_400_under_reason_and_nothing_is_saved_or_sent(string? reason)
    {
        var (admin, tenant, first, _, _, _) = await CompanyWithOwnersAsync();
        var email = NewEmail();

        using var response = await InviteOwnerAsync(admin, tenant.Id, email, reason);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("reason", await ErrorFieldAsync(response));
        Assert.Empty(await factory.InDbAsync(db => db.TenantInvitations.Where(row => row.TenantId == tenant.Id).ToListAsync()));
        Assert.Empty(await OfActionAsync(tenant.Id, AuditAction.TenantOwnerReplacementInvited));
        await AccountKit.DrainEmailQueueAsync(factory);
        Assert.DoesNotContain(factory.EmailSender.Sent, mail => mail.To == email);
        Assert.DoesNotContain(factory.EmailSender.Sent, mail => mail.To == first.Email && mail.Kind == OwnerNotice);
    }

    [Fact]
    [Trait("AC", "AC-34.17")]
    public async Task A_reason_longer_than_the_history_note_is_400_under_reason()
    {
        var (admin, tenant, _, _, _, _) = await CompanyWithOwnersAsync();

        using var response = await InviteOwnerAsync(admin, tenant.Id, NewEmail(), new string('x', AuditLog.NoteMaxLength + 1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("reason", await ErrorFieldAsync(response));
    }

    [Fact]
    [Trait("AC", "AC-34.17")]
    public async Task A_company_without_an_owner_keeps_the_first_owner_invitation_and_tells_nobody()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Active");
        var member = await factory.CreateMemberAsync(tenant.Id, SystemRole.Admin);

        using var response = await InviteOwnerAsync(admin, tenant.Id, NewEmail(), "Not needed for a first Owner");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(OwnerKind.Pending, (await ReadAsync<TenantDetail>(response, HttpStatusCode.Created)).Owner.Kind);
        Assert.Single(await OfActionAsync(tenant.Id, AuditAction.TenantOwnerInvited));
        Assert.Empty(await OfActionAsync(tenant.Id, AuditAction.TenantOwnerReplacementInvited));
        await AccountKit.DrainEmailQueueAsync(factory);
        Assert.DoesNotContain(factory.EmailSender.Sent, mail => mail.To == member.Email && mail.Kind == OwnerNotice);
    }

    [Fact]
    [Trait("AC", "AC-34.17")]
    public async Task A_replacement_for_a_current_member_or_beside_an_open_invitation_is_409_and_saves_nothing()
    {
        var (admin, tenant, first, _, _, _) = await CompanyWithOwnersAsync();

        using var member = await InviteOwnerAsync(admin, tenant.Id, first.Email, Reason);
        (await InviteOwnerAsync(admin, tenant.Id, NewEmail(), Reason)).Dispose();
        using var second = await InviteOwnerAsync(admin, tenant.Id, NewEmail(), Reason);

        Assert.Equal(HttpStatusCode.Conflict, member.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("email", await ErrorFieldAsync(second));
        Assert.Single(await OfActionAsync(tenant.Id, AuditAction.TenantOwnerReplacementInvited));
        Assert.Equal(1, await factory.InDbAsync(db => db.TenantInvitations.CountAsync(row => row.TenantId == tenant.Id)));
    }

    [Fact]
    [Trait("AC", "AC-34.17")]
    public async Task When_the_invitation_email_fails_nothing_is_saved_and_no_owner_is_told()
    {
        var (admin, tenant, first, _, _, _) = await CompanyWithOwnersAsync();
        factory.EmailSender.BeforeSend = () => throw new InvalidOperationException("mail server down");
        try
        {
            using var failed = await InviteOwnerAsync(admin, tenant.Id, NewEmail(), Reason);
            Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
        }

        Assert.Equal(0, await factory.InDbAsync(db => db.TenantInvitations.CountAsync(row => row.TenantId == tenant.Id)));
        Assert.Empty(await OfActionAsync(tenant.Id, AuditAction.TenantOwnerReplacementInvited));
        await AccountKit.DrainEmailQueueAsync(factory);
        Assert.DoesNotContain(factory.EmailSender.Sent, mail => mail.To == first.Email && mail.Kind == OwnerNotice);
        Assert.Equal(OwnerKind.HasOwner, (await GetAsync(admin, tenant.Id)).Owner.Kind);
    }

    [Fact]
    [Trait("AC", "AC-34.17")]
    public async Task A_replacement_into_a_suspended_company_is_409()
    {
        var (admin, tenant, _, _, _, _) = await CompanyWithOwnersAsync();
        await factory.SuspendAsync(tenant.Id);

        using var response = await InviteOwnerAsync(admin, tenant.Id, NewEmail(), Reason);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, await factory.InDbAsync(db => db.TenantInvitations.CountAsync(row => row.TenantId == tenant.Id)));
    }

    [Fact]
    [Trait("AC", "AC-34.18")]
    public async Task A_replacement_invitation_can_be_resent_and_revoked_from_the_platform_while_owners_exist()
    {
        var (admin, tenant, _, _, _, _) = await CompanyWithOwnersAsync();
        var email = NewEmail();
        (await InviteOwnerAsync(admin, tenant.Id, email, Reason)).Dispose();
        var before = await factory.InDbAsync(db => db.TenantInvitations.AsNoTracking().SingleAsync(row => row.TenantId == tenant.Id));

        using var resent = await ResendOwnerAsync(admin, tenant.Id);
        using var revoked = await RevokeOwnerAsync(admin, tenant.Id);

        var afterResend = await ReadAsync<TenantDetail>(resent);
        Assert.Equal((OwnerKind.HasOwner, email), (afterResend.Owner.Kind, afterResend.Owner.Email));
        var afterRevoke = await ReadAsync<TenantDetail>(revoked);
        Assert.Equal((OwnerKind.HasOwner, null), (afterRevoke.Owner.Kind, afterRevoke.Owner.Email));
        Assert.Equal(InvitationStatus.Revoked, (await factory.InvitationAsync(before.Id)).Status);
    }
}
