using System.Net;
using CoreSuite.Modules.Identity.Features.Platform;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Migrations;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;
using static CoreSuite.IntegrationTests.MembersKit;
using static CoreSuite.IntegrationTests.PlatformKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Only invitations the platform made are the platform's business (slice 42, AC-34.18: nothing else changes). A company Owner may invite further
/// Owners from the Members page; those stay invisible on the company's platform page and never block a replacement.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PlatformOwnerMadeInvitationTests(ApiFactory factory)
{
    private async Task<(HttpClient Admin, TenantDetail Tenant, HttpClient OwnerClient)> CompanyWithOwnerInvitationsAsync()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Active");
        var owner = await factory.CreateAdminAsync(tenant.Id);
        var client = await factory.SignInAsync(owner, tenant.Id);
        var ownerRole = await RoleIdAsync(client, SystemRole.Owner);
        await InviteOkAsync(client, NewEmail(), ownerRole);
        await InviteOkAsync(client, NewEmail(), ownerRole);
        return (admin, tenant, client);
    }

    [Fact]
    [Trait("AC", "AC-34.18")]
    public async Task Two_Owner_invitations_made_by_an_owner_leave_the_company_page_working_and_show_no_platform_invitation()
    {
        var (admin, tenant, _) = await CompanyWithOwnerInvitationsAsync();

        var detail = await GetAsync(admin, tenant.Id);

        Assert.Equal((OwnerKind.HasOwner, null), (detail.Owner.Kind, detail.Owner.Email));
    }

    [Fact]
    [Trait("AC", "AC-34.18")]
    public async Task Owner_made_invitations_do_not_block_a_replacement_and_the_platform_cannot_resend_or_revoke_them()
    {
        var (admin, tenant, _) = await CompanyWithOwnerInvitationsAsync();

        using var resend = await ResendOwnerAsync(admin, tenant.Id);
        using var revoke = await RevokeOwnerAsync(admin, tenant.Id);
        using var invite = await InviteOwnerAsync(admin, tenant.Id, NewEmail(), "The owner's mailbox is closed");

        Assert.Equal(HttpStatusCode.NotFound, resend.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, revoke.StatusCode);
        var detail = await ReadAsync<TenantDetail>(invite, HttpStatusCode.Created);
        Assert.Equal(OwnerKind.HasOwner, detail.Owner.Kind);
        Assert.NotNull(detail.Owner.Email);
        Assert.Equal(2, await factory.InDbAsync(db => db.TenantInvitations.CountAsync(row => row.TenantId == tenant.Id && row.Status == InvitationStatus.Pending && !row.ByPlatform)));
    }

    [Fact]
    [Trait("AC", "AC-34.8")]
    [Trait("AC", "AC-34.18")]
    public async Task An_invitation_made_by_the_platform_is_marked_and_a_second_pending_one_is_refused_by_the_index()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Active");
        (await InviteOwnerAsync(admin, tenant.Id, NewEmail())).Dispose();
        var made = await factory.InDbAsync(db => db.TenantInvitations.AsNoTracking().SingleAsync(row => row.TenantId == tenant.Id));
        Assert.True(made.ByPlatform);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => factory.InDbAsync(async db =>
        {
            var second = TenantInvitation.Create(tenant.Id, NewEmail(), made.PendingRoleId, Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"), made.InvitedBy, DateTimeOffset.UtcNow, byPlatform: true);
            db.TenantInvitations.Add(second);
            await db.SaveChangesAsync();
            return 0;
        }));

        Assert.Equal(TenantInvitation.PlatformInvitationIndex, ((PostgresException)exception.InnerException!).ConstraintName);
    }

    [Fact]
    [Trait("AC", "AC-34.18")]
    public async Task The_migration_marks_the_invitations_the_platform_made_by_their_history_row_and_no_others()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Active");
        var owner = await factory.CreateAdminAsync(tenant.Id);
        var client = await factory.SignInAsync(owner, tenant.Id);
        (await InviteOwnerAsync(admin, tenant.Id, NewEmail(), "The owner's mailbox is closed")).Dispose();
        var ownerMade = await InviteOkAsync(client, NewEmail(), await RoleIdAsync(client, SystemRole.Owner));
        var platformMade = await factory.InDbAsync(db => db.TenantInvitations.AsNoTracking().SingleAsync(row => row.TenantId == tenant.Id && row.ByPlatform));
        var up = new Slice42PlatformInvitations().UpOperations.OfType<SqlOperation>().Single().Sql;
        await ExecuteAsync($"UPDATE identity.tenant_invitations SET by_platform = false WHERE tenant_id = '{tenant.Id}'");

        await ExecuteAsync(up);

        Assert.True((await factory.InvitationAsync(platformMade.Id)).ByPlatform);
        Assert.False((await factory.InvitationAsync(ownerMade.Id)).ByPlatform);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
