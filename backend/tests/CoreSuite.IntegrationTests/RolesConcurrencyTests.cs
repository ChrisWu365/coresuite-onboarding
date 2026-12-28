using System.Net;
using CoreSuite.Modules.Identity.Tenants;
using static CoreSuite.IntegrationTests.MembersKit;
using static CoreSuite.IntegrationTests.RolesKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 35: the role locks and the races they decide. Each lock test holds what the other request would hold.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class RolesConcurrencyTests(ApiFactory factory)
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(1.5);
    private const int Rounds = 4;

    private async Task<HttpResponseMessage> BlockedByAsync(string holdingSql, Func<Task<HttpResponseMessage>> send)
    {
        await using var held = await HeldLocks.TakeSqlAsync(factory.OwnerConnectionString, holdingSql);
        var request = send();
        await BlockedRequest.WaitAsync(request, Wait);
        Assert.False(request.IsCompleted, "The request did not wait.");
        await held.ReleaseAsync();
        return await request;
    }

    [Theory]
    [Trait("AC", "AC-35.10")]
    [InlineData("invite")]
    [InlineData("change")]
    public async Task Giving_a_role_waits_for_its_deletion_and_then_finds_no_role(string action)
    {
        var tenant = await factory.NewTenantAsync();
        var role = await CreateRoleOkAsync(tenant.Client, "sites.read");
        var member = await factory.CreateMemberAsync(tenant.Id, SystemRole.Member);
        var before = await factory.RoleOfMemberAsync(tenant.Id, member.Id);

        // The deletion, uncommitted: the request's own foreign-key check would wait too, but only the lock lets it answer 400.
        using var response = await BlockedByAsync(
            $"DELETE FROM identity.tenant_roles WHERE id = '{role.Id}'",
            () => action == "invite" ? InviteAsync(tenant.Client, NewEmail(), role.Id) : ChangeRoleAsync(tenant.Client, member.Id, role.Id));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("roleId", await ErrorFieldAsync(response));
        Assert.Equal(before, await factory.RoleOfMemberAsync(tenant.Id, member.Id));
    }

    [Fact]
    [Trait("AC", "AC-35.10")]
    public async Task Deleting_waits_for_an_invitation_in_flight_and_then_finds_the_role_in_use()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await CreateRoleOkAsync(tenant.Client, "sites.read");

        // What an invitation holds while it sends its email: the key-share lock and its uncommitted row.
        using var response = await BlockedByAsync(
            $"""
            SELECT 1 FROM identity.tenant_roles WHERE id = '{role.Id}' FOR KEY SHARE;
            INSERT INTO identity.tenant_invitations (id, tenant_id, email, normalized_email, role_id, token_hash, status, expires_at, invited_by, created_at, created_by, updated_at, updated_by)
            VALUES (gen_random_uuid(), '{tenant.Id}', 'held@coresuite.test', 'HELD@CORESUITE.TEST', '{role.Id}', md5(gen_random_uuid()::text), 'Pending', now() + interval '1 day', '{tenant.Owner.Id}', now(), 'test', now(), 'test')
            """,
            () => DeleteRoleAsync(tenant.Client, role.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("role_in_use", await ProblemTestKit.ReasonOrNullAsync(response));
    }

    [Fact]
    [Trait("AC", "AC-35.7")]
    public async Task An_edit_waits_for_another_edit_and_then_sees_the_new_version()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await CreateRoleOkAsync(tenant.Client, "sites.read");

        using var response = await BlockedByAsync(
            $"UPDATE identity.tenant_roles SET name = 'Held edit' WHERE id = '{role.Id}'",
            () => UpdateRoleAsync(tenant.Client, role.Id, "Mine", role.Version, "hs.read"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("version", await ErrorFieldAsync(response));
    }

    [Fact]
    [Trait("AC", "AC-35.3")]
    public async Task A_name_taken_while_the_request_runs_is_refused_by_the_index_under_name()
    {
        var tenant = await factory.NewTenantAsync();

        // Uncommitted, so the pre-check cannot see it: the insert meets the unique index.
        using var response = await BlockedByAsync(
            $"INSERT INTO identity.tenant_roles (id, tenant_id, name) VALUES (gen_random_uuid(), '{tenant.Id}', 'PAYROLL')",
            () => CreateRoleAsync(tenant.Client, "Payroll", "pay.read"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("name", await ErrorFieldAsync(response));
    }

    [Fact]
    [Trait("AC", "AC-35.3")]
    public async Task A_rename_colliding_with_a_name_taken_while_the_edit_runs_is_refused_under_name()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await CreateRoleOkAsync(tenant.Client, "sites.read");

        // Uncommitted, so the pre-check cannot see it: the update meets the unique index.
        using var response = await BlockedByAsync(
            $"INSERT INTO identity.tenant_roles (id, tenant_id, name) VALUES (gen_random_uuid(), '{tenant.Id}', 'PAYROLL')",
            () => UpdateRoleAsync(tenant.Client, role.Id, "Payroll", role.Version, "sites.read"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("name", await ErrorFieldAsync(response));
        Assert.Equal(role.Name, (await ListRolesAsync(tenant.Client)).Roles.Single(row => row.Id == role.Id).Name);
    }

    [Fact]
    [Trait("AC", "AC-35.3")]
    public async Task Two_creates_with_one_name_at_once_leave_one_role()
    {
        var tenant = await factory.NewTenantAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var name = NewName();

            var answers = await Task.WhenAll(CreateRoleAsync(tenant.Client, name, "sites.read"), CreateRoleAsync(tenant.Client, name.ToUpperInvariant(), "sites.read"));

            Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], answers.Select(answer => answer.StatusCode).Order());
        }
    }

    [Fact]
    [Trait("AC", "AC-35.7")]
    public async Task Two_edits_of_one_version_at_once_save_one()
    {
        var tenant = await factory.NewTenantAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var role = await CreateRoleOkAsync(tenant.Client, "sites.read");

            var answers = await Task.WhenAll(
                UpdateRoleAsync(tenant.Client, role.Id, role.Name, role.Version, "hs.read"),
                UpdateRoleAsync(tenant.Client, role.Id, role.Name, role.Version, "pay.read"));

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], answers.Select(answer => answer.StatusCode).Order());
        }
    }

    [Theory]
    [Trait("AC", "AC-35.10")]
    [InlineData("invite")]
    [InlineData("change")]
    public async Task A_deletion_racing_an_assignment_leaves_the_role_in_use_or_deleted(string action)
    {
        var tenant = await factory.NewTenantAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var role = await CreateRoleOkAsync(tenant.Client, "sites.read");
            var member = await factory.CreateMemberAsync(tenant.Id, SystemRole.Member);

            var give = action == "invite" ? InviteAsync(tenant.Client, NewEmail(), role.Id) : ChangeRoleAsync(tenant.Client, member.Id, role.Id);
            var delete = DeleteRoleAsync(tenant.Client, role.Id);
            using var given = await give;
            using var deleted = await delete;

            var exists = await factory.RoleExistsAsync(role.Id);
            Assert.Equal(exists ? HttpStatusCode.Conflict : HttpStatusCode.NoContent, deleted.StatusCode);
            var succeeded = action == "invite" ? HttpStatusCode.Created : HttpStatusCode.OK;
            Assert.Equal(exists ? succeeded : HttpStatusCode.BadRequest, given.StatusCode);
        }
    }

    [Fact]
    [Trait("AC", "AC-35.10")]
    public async Task A_deletion_racing_an_acceptance_is_refused_and_the_member_keeps_the_role()
    {
        var tenant = await factory.NewTenantAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var role = await CreateRoleOkAsync(tenant.Client, "sites.read");
            var email = NewEmail();
            await InviteOkAsync(tenant.Client, email, role.Id);
            using var browser = factory.CreateBrowser();

            var accept = InvitationPages.CreateAccountAsync(browser, TokenOf(MailTo(factory, email)));
            var delete = DeleteRoleAsync(tenant.Client, role.Id);
            using var accepted = await accept;
            using var deleted = await delete;

            Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, deleted.StatusCode);
            var member = (await ListAsync(tenant.Client)).Members.Single(row => row.Email == email);
            Assert.Equal(role.Id, member.RoleId);
        }
    }
}
