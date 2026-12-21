using System.Net;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.MembersKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Locks and races of slice 33: the last owner, one acceptance, and acceptance against revocation.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class MembersConcurrencyTests(ApiFactory factory)
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(1.5);

    [Fact]
    [Trait("AC", "AC-33.17")]
    public async Task Two_owners_demoting_each_other_at_the_same_moment_leave_one()
    {
        for (var round = 0; round < 4; round++)
        {
            var tenant = await factory.NewTenantAsync();
            var second = await factory.CreateMemberAsync(tenant.Id, SystemRole.Owner);
            using var secondClient = await factory.SignInAsync(second, tenant.Id);
            var admin = await RoleIdAsync(tenant.Client, SystemRole.Admin);

            var answers = await Task.WhenAll(ChangeRoleAsync(tenant.Client, second.Id, admin), ChangeRoleAsync(secondClient, tenant.Owner.Id, admin));

            Assert.Equal(1, await factory.OwnerCountAsync(tenant.Id));
            Assert.Contains(answers, answer => answer.StatusCode == HttpStatusCode.OK);
            Assert.All(answers, answer => Assert.Contains(answer.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict, HttpStatusCode.Forbidden }));
        }
    }

    [Fact]
    [Trait("AC", "AC-33.17")]
    public async Task Two_owners_removing_each_other_at_the_same_moment_leave_one()
    {
        var tenant = await factory.NewTenantAsync();
        var second = await factory.CreateMemberAsync(tenant.Id, SystemRole.Owner);
        using var secondClient = await factory.SignInAsync(second, tenant.Id);

        await Task.WhenAll(tenant.Client.DeleteAsync($"{Url}/{second.Id}"), secondClient.DeleteAsync($"{Url}/{tenant.Owner.Id}"));

        Assert.Equal(1, await factory.OwnerCountAsync(tenant.Id));
    }

    [Theory]
    [Trait("AC", "AC-33.17")]
    [InlineData("demote")]
    [InlineData("remove")]
    [InlineData("leave")]
    public async Task A_change_that_could_remove_an_owner_waits_for_the_tenant_row(string action)
    {
        var tenant = await factory.NewTenantAsync();
        var second = await factory.CreateMemberAsync(tenant.Id, SystemRole.Owner);
        using var secondClient = await factory.SignInAsync(second, tenant.Id);
        var admin = await RoleIdAsync(tenant.Client, SystemRole.Admin);
        // NO KEY UPDATE: the request does not update the tenant row, and a plain FOR UPDATE would also block the foreign-key checks of unrelated inserts.
        await using var held = await HeldLocks.TakeSqlAsync(factory.OwnerConnectionString, $"SELECT 1 FROM identity.tenants WHERE id = '{tenant.Id}' FOR NO KEY UPDATE");

        var request = action switch
        {
            "demote" => ChangeRoleAsync(tenant.Client, second.Id, admin),
            "remove" => tenant.Client.DeleteAsync($"{Url}/{second.Id}"),
            _ => secondClient.PostAsync($"{Url}/leave", null),
        };
        await BlockedRequest.WaitAsync(request, Wait);
        Assert.False(request.IsCompleted, "The request did not wait for the lock on the tenant row.");
        await held.ReleaseAsync();

        using var response = await request;
        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal(1, await factory.OwnerCountAsync(tenant.Id));
    }

    // A concurrent transition held uncommitted: a request that does not lock first reads "pending", waits for its own update and then
    // overwrites the other's result. With the lock it waits first, reads what was committed and refuses.
    [Theory]
    [Trait("AC", "AC-33.5")]
    [Trait("AC", "AC-33.6")]
    [Trait("AC", "AC-33.12")]
    [InlineData("resend")]
    [InlineData("revoke")]
    public async Task Resending_and_revoking_lock_the_invitation_first_so_a_transition_in_flight_is_not_overwritten(string action)
    {
        var tenant = await factory.NewTenantAsync();
        var email = NewEmail();
        var created = await InviteOkAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, SystemRole.Member));
        var sent = factory.EmailSender.Sent.Count;
        await using var held = await HeldLocks.TakeSqlAsync(factory.OwnerConnectionString, $"UPDATE identity.tenant_invitations SET status = 'Accepted' WHERE id = '{created.Id}'");

        var request = PostAsync(tenant.Client, created.Id, action);
        await BlockedRequest.WaitAsync(request, Wait);
        Assert.False(request.IsCompleted, "The request did not wait for the lock on the invitation.");
        await held.ReleaseAsync();

        using var response = await request;
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(InvitationStatus.Accepted, (await factory.InvitationAsync(created.Id)).Status);
        Assert.Equal(sent, factory.EmailSender.Sent.Count);
    }

    [Fact]
    [Trait("AC", "AC-33.12")]
    public async Task An_acceptance_locks_the_invitation_first_so_a_revocation_in_flight_wins()
    {
        var tenant = await factory.NewTenantAsync();
        var email = NewEmail();
        var created = await InviteOkAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, SystemRole.Member));
        var token = TokenOf(MailTo(factory, email));
        using var browser = factory.CreateBrowser();
        await browser.GetStringAsync(PageUrl(token));
        await using var held = await HeldLocks.TakeSqlAsync(factory.OwnerConnectionString, $"UPDATE identity.tenant_invitations SET status = 'Revoked' WHERE id = '{created.Id}'");

        var request = InvitationPages.CreateAccountAsync(browser, token);
        await BlockedRequest.WaitAsync(request, Wait);
        Assert.False(request.IsCompleted, "The acceptance did not wait for the lock on the invitation.");
        await held.ReleaseAsync();

        using var response = await request;
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(await factory.InDbAsync(db => db.Users.AnyAsync(row => row.NormalizedEmail == TenantInvitation.Normalize(email))));
        Assert.Equal(InvitationStatus.Revoked, (await factory.InvitationAsync(created.Id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-33.12")]
    public async Task Two_acceptances_at_the_same_moment_make_one_account_and_one_membership()
    {
        var tenant = await factory.NewTenantAsync();
        var email = NewEmail();
        var created = await InviteOkAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, SystemRole.Member));
        var token = TokenOf(MailTo(factory, email));
        using var first = factory.CreateBrowser();
        using var second = factory.CreateBrowser();
        await first.GetStringAsync(PageUrl(token));
        await second.GetStringAsync(PageUrl(token));

        var answers = await Task.WhenAll(InvitationPages.CreateAccountAsync(first, token), InvitationPages.CreateAccountAsync(second, token, "another-lowercase-phrase"));

        Assert.Equal(1, answers.Count(answer => answer.StatusCode == HttpStatusCode.Redirect));
        Assert.Equal(1, await factory.InDbAsync(db => db.Users.CountAsync(row => row.NormalizedEmail == TenantInvitation.Normalize(email))));
        Assert.Equal(2, await factory.InDbAsync(db => db.TenantMembers.CountAsync(row => row.TenantId == tenant.Id)));
        Assert.Equal(InvitationStatus.Accepted, (await factory.InvitationAsync(created.Id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-33.12")]
    public async Task An_acceptance_racing_a_revocation_ends_in_one_state_never_both()
    {
        for (var round = 0; round < 3; round++)
        {
            var tenant = await factory.NewTenantAsync();
            var email = NewEmail();
            var created = await InviteOkAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, SystemRole.Member));
            var token = TokenOf(MailTo(factory, email));
            using var browser = factory.CreateBrowser();
            await browser.GetStringAsync(PageUrl(token));

            var accept = InvitationPages.CreateAccountAsync(browser, token);
            var revoke = PostAsync(tenant.Client, created.Id, "revoke");
            await Task.WhenAll(accept, revoke);
            using var accepted = await accept;
            using var revoked = await revoke;

            var status = (await factory.InvitationAsync(created.Id)).Status;
            var members = await factory.InDbAsync(db => db.TenantMembers.CountAsync(row => row.TenantId == tenant.Id));
            var accounts = await factory.InDbAsync(db => db.Users.CountAsync(row => row.NormalizedEmail == TenantInvitation.Normalize(email)));
            if (status == InvitationStatus.Accepted)
            {
                Assert.Equal((2, 1, HttpStatusCode.Redirect, HttpStatusCode.Conflict), (members, accounts, accepted.StatusCode, revoked.StatusCode));
            }
            else
            {
                Assert.Equal((InvitationStatus.Revoked, 1, 0), (status, members, accounts));
                Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Forbidden), (revoked.StatusCode, accepted.StatusCode));
            }
        }
    }
}
