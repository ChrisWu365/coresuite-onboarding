using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>Which sign-in accounts go with a company (slice 60).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantDeletionAccountTests(ApiFactory factory)
{
    private Task<long> AccountAsync(Guid id) => factory.CountAsync("identity.\"AspNetUsers\"", $"\"Id\" = '{id}'");

    private Task HistoryAsync(Guid actor, string? tenantId, string action, Guid? subject = null) => factory.OwnerExecuteAsync(
        "INSERT INTO identity.audit_logs (id, user_id, action, occurred_at, tenant_id, subject_id) VALUES (gen_random_uuid(), "
        + $"'{actor}', '{action}', now(), {(tenantId is null ? "NULL" : $"'{tenantId}'")}, {(subject is null ? "NULL" : $"'{subject}'")})");

    [Fact]
    [Trait("AC", "AC-60.14")]
    public async Task An_account_no_company_needs_goes_with_its_sessions_and_every_other_one_stays()
    {
        var doomed = (await factory.NewExportCompanyAsync()).TenantId;
        var other = (await factory.NewExportCompanyAsync()).TenantId;
        var only = await factory.MemberOfAsync(doomed);
        using var session = await factory.SignInAsync(only, doomed);
        var earlier = await factory.CreateUserAsync();
        await HistoryAsync(only.Id, doomed, "MemberRemoved", earlier.Id);
        await HistoryAsync(only.Id, null, "PasswordChanged");
        await HistoryAsync(only.Id, null, "PlatformAdminGranted", only.Id);
        var shared = await factory.MemberOfAsync(doomed, other);
        var known = await factory.MemberOfAsync(doomed);
        await HistoryAsync(known.Id, other, "MemberLeft", known.Id);
        var administrator = await factory.MemberOfAsync(doomed);
        await factory.GrantPlatformAsync(administrator.Id);
        Assert.NotEqual(0, await factory.CountAsync("identity.\"OpenIddictTokens\"", $"\"Subject\" = '{only.Id}'"));
        await factory.RequestAsync(doomed);

        await factory.EraseAsync(doomed);

        Assert.Equal(0, await AccountAsync(only.Id));
        Assert.Equal(0, await AccountAsync(earlier.Id));
        Assert.Equal(0, await factory.CountAsync("identity.\"OpenIddictTokens\"", $"\"Subject\" = '{only.Id}'"));
        Assert.Equal(0, await factory.CountAsync("identity.\"OpenIddictAuthorizations\"", $"\"Subject\" = '{only.Id}'"));
        Assert.Equal(["PlatformAdminGranted"], await factory.OwnerStringsAsync($"SELECT action FROM identity.audit_logs WHERE user_id = '{only.Id}'"));
        foreach (var kept in new[] { shared.Id, known.Id, administrator.Id })
        {
            Assert.Equal(1, await AccountAsync(kept));
        }
    }

    [Fact]
    [Trait("AC", "AC-60.14")]
    public async Task An_account_that_is_being_added_to_another_company_at_that_moment_stays()
    {
        var doomed = (await factory.NewExportCompanyAsync()).TenantId;
        var other = (await factory.NewExportCompanyAsync()).TenantId;
        var joining = await factory.MemberOfAsync(doomed);
        await factory.RequestAsync(doomed);
        await using var owner = await factory.OpenOwnerAsync();
        await using var held = await owner.BeginTransactionAsync();
        await RowSecurityKit.ExecuteAsync(
            owner,
            "INSERT INTO identity.tenant_members (tenant_id, user_id, role_id, created_at) SELECT tenant_id, "
            + $"'{joining.Id}', id, now() FROM identity.tenant_roles WHERE tenant_id = '{other}' AND system_key = 'Member'");

        var erasing = Task.Run(() => factory.EraseAsync(doomed));
        await factory.WaitForLockWaitAsync("delete_due_tenant");
        await held.CommitAsync();
        await erasing;

        Assert.Equal(1, await AccountAsync(joining.Id));
        Assert.Equal(1, await factory.CountAsync("identity.tenant_members", $"user_id = '{joining.Id}' AND tenant_id = '{other}'"));
    }

    [Fact]
    [Trait("AC", "AC-60.14")]
    public async Task Accepting_an_invitation_with_an_account_that_was_just_deleted_answers_like_an_unknown_invitation()
    {
        var company = await factory.NewExportCompanyAsync();
        var user = await factory.CreateUserAsync();
        var invitation = await MembersKit.InviteOkAsync(company.Client, user.Email, await MembersKit.RoleIdAsync(company.Client, SystemRole.Member));
        const string token = "a-token-of-the-deletion-test";
        await factory.OwnerExecuteAsync($"UPDATE identity.tenant_invitations SET token_hash = '{LinkToken.Hash(token)}' WHERE id = '{invitation.Id}'");
        await using var scope = factory.Services.CreateAsyncScope();
        var account = (await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>().FindByIdAsync(user.Id.ToString()))!;
        await factory.OwnerExecuteAsync($"DELETE FROM identity.\"AspNetUsers\" WHERE \"Id\" = '{user.Id}'");

        var result = await scope.ServiceProvider.GetRequiredService<InvitationAcceptance>().AcceptExistingAsync(token, account, default);

        Assert.Equal((AcceptOutcome.NotOpen, InvitationState.NotFound), (result.Outcome, result.View.State));
    }
}
