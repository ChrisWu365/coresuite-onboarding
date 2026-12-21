using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Identity;
using static CoreSuite.IntegrationTests.MembersKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Inviting, resending and revoking (slice 33): the offer, its link, who may give which role, and the list.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class MembersInviteTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-33.1")]
    [Trait("AC", "AC-33.20")]
    public async Task An_invitation_is_pending_for_seven_days_emailed_with_a_link_and_stored_only_as_a_hash()
    {
        var tenant = await factory.NewTenantAsync();
        var email = NewEmail();

        var created = await InviteOkAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, SystemRole.Admin));

        Assert.Equal(email, created.Email);
        Assert.Equal("Admin", created.RoleName);
        Assert.False(created.Expired);
        Assert.InRange(created.ExpiresAt, DateTimeOffset.UtcNow.AddDays(7).AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(7).AddMinutes(1));
        var mail = MailTo(factory, email);
        Assert.Contains(tenant.Name, mail.Body, StringComparison.Ordinal);
        Assert.Contains("Admin", mail.Body, StringComparison.Ordinal);
        Assert.Contains("7 days", mail.Body, StringComparison.Ordinal);
        var token = TokenOf(mail);
        var row = await factory.InvitationAsync(created.Id);
        Assert.Equal(InvitationStatus.Pending, row.Status);
        Assert.Equal(LinkToken.Hash(token), row.TokenHash);
        Assert.NotEqual(token, row.TokenHash);
        Assert.Equal(tenant.Id, row.TenantId);
        var history = Assert.Single(await factory.HistoryAsync(tenant.Id));
        Assert.Equal((AuditAction.MemberInvited, tenant.Owner.Id, created.Id), (history.Action, history.UserId, history.SubjectId));
    }

    [Fact]
    [Trait("AC", "AC-33.1")]
    public async Task The_link_is_never_returned_to_the_inviter()
    {
        var tenant = await factory.NewTenantAsync();
        var email = NewEmail();

        using var response = await InviteAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, SystemRole.Member));

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("token", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(TokenOf(MailTo(factory, email)), body, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-33.2")]
    public async Task A_failed_send_answers_502_and_saves_no_invitation()
    {
        var tenant = await factory.NewTenantAsync();
        var email = $"{RecordingEmailSender.FailingRecipientMarker}-{Guid.NewGuid():N}@coresuite.test";

        using var response = await InviteAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, SystemRole.Member));

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Empty((await ListAsync(tenant.Client)).Invitations);
        Assert.Empty(await factory.HistoryAsync(tenant.Id));
        // The address is free again: a later invitation for it is not refused as a duplicate.
        using var again = await InviteAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, SystemRole.Member));
        Assert.Equal(HttpStatusCode.BadGateway, again.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-33.3")]
    public async Task An_active_member_or_an_open_invitation_makes_409_under_email_ignoring_case_and_spaces()
    {
        var tenant = await factory.NewTenantAsync();
        var member = await factory.CreateMemberAsync(tenant.Id, SystemRole.Member);
        var role = await RoleIdAsync(tenant.Client, SystemRole.Member);

        using var existing = await InviteAsync(tenant.Client, $" {member.Email.ToUpperInvariant()} ", role);
        Assert.Equal(HttpStatusCode.Conflict, existing.StatusCode);
        Assert.Equal("email", await ErrorFieldAsync(existing));

        var email = NewEmail();
        var open = await InviteOkAsync(tenant.Client, email, role);
        using var duplicate = await InviteAsync(tenant.Client, email.ToUpperInvariant(), role);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("email", await ErrorFieldAsync(duplicate));
        Assert.Contains("resend", await duplicate.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        await factory.ExpireAsync(open.Id);
        using var expired = await InviteAsync(tenant.Client, email, role);
        Assert.Equal(HttpStatusCode.Conflict, expired.StatusCode);
        Assert.Single((await ListAsync(tenant.Client)).Invitations);
    }

    [Fact]
    [Trait("AC", "AC-33.3")]
    public async Task One_open_invitation_per_tenant_and_email_holds_when_two_requests_arrive_together()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await RoleIdAsync(tenant.Client, SystemRole.Member);
        var email = NewEmail();

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => InviteAsync(tenant.Client, email, role)));

        Assert.Equal(1, answers.Count(answer => answer.StatusCode == HttpStatusCode.Created));
        Assert.All(answers.Where(answer => answer.StatusCode != HttpStatusCode.Created), answer => Assert.Equal(HttpStatusCode.Conflict, answer.StatusCode));
        Assert.Single((await ListAsync(tenant.Client)).Invitations);
    }

    [Fact]
    [Trait("AC", "AC-33.4")]
    public async Task A_role_above_the_inviter_is_403_and_a_role_of_another_tenant_is_400_under_roleId()
    {
        var tenant = await factory.NewTenantAsync();
        var other = await factory.NewTenantAsync();
        var admin = await factory.CreateMemberAsync(tenant.Id, SystemRole.Admin);
        using var adminClient = await factory.SignInAsync(admin, tenant.Id);
        var ownerRole = await RoleIdAsync(tenant.Client, SystemRole.Owner);

        using var tooHigh = await InviteAsync(adminClient, NewEmail(), ownerRole);
        Assert.Equal(HttpStatusCode.Forbidden, tooHigh.StatusCode);
        Assert.Equal("permission_denied", await ProblemTestKit.ReasonAsync(tooHigh));

        using var foreign = await InviteAsync(tenant.Client, NewEmail(), await RoleIdAsync(other.Client, SystemRole.Member));
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal("roleId", await ErrorFieldAsync(foreign));

        // An owner gives owner; an admin gives admin.
        await InviteOkAsync(tenant.Client, NewEmail(), ownerRole);
        await InviteOkAsync(adminClient, NewEmail(), await RoleIdAsync(adminClient, SystemRole.Admin));
        Assert.DoesNotContain(factory.EmailSender.Sent, mail => mail.To.Contains(RecordingEmailSender.FailingRecipientMarker, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("AC", "AC-33.4")]
    [Trait("AC", "AC-33.15")]
    public async Task The_roles_say_which_of_them_the_caller_may_give()
    {
        var tenant = await factory.NewTenantAsync();
        var admin = await factory.CreateMemberAsync(tenant.Id, SystemRole.Admin);
        using var adminClient = await factory.SignInAsync(admin, tenant.Id);

        var owner = (await ListAsync(tenant.Client)).Roles.ToDictionary(role => role.Name, role => role.Assignable);
        var asAdmin = (await ListAsync(adminClient)).Roles.ToDictionary(role => role.Name, role => role.Assignable);

        Assert.Equal([true, true, true], new[] { owner["Owner"], owner["Admin"], owner["Member"] });
        Assert.Equal([false, true, true], new[] { asAdmin["Owner"], asAdmin["Admin"], asAdmin["Member"] });
    }

    [Fact]
    [Trait("AC", "AC-33.7")]
    public async Task The_answer_does_not_tell_whether_the_address_has_an_account_or_belongs_to_another_tenant()
    {
        var tenant = await factory.NewTenantAsync();
        var elsewhere = await factory.NewTenantAsync();
        var role = await RoleIdAsync(tenant.Client, SystemRole.Member);

        using var known = await InviteAsync(tenant.Client, elsewhere.Owner.Email, role);
        using var unknown = await InviteAsync(tenant.Client, NewEmail(), role);

        Assert.Equal(HttpStatusCode.Created, known.StatusCode);
        Assert.Equal(unknown.StatusCode, known.StatusCode);
        Assert.Equal(await PropertyNamesAsync(unknown), await PropertyNamesAsync(known));
    }

    private static async Task<string[]> PropertyNamesAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return [.. body.RootElement.EnumerateObject().Select(property => property.Name)];
    }

    [Theory]
    [Trait("AC", "AC-33.2")]
    [InlineData("")]
    [InlineData("not-an-email")]
    public async Task A_missing_or_malformed_address_is_400_under_email(string email)
    {
        var tenant = await factory.NewTenantAsync();

        using var response = await InviteAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, SystemRole.Member));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Email", await ErrorFieldAsync(response), ignoreCase: true);
        using var noRole = await tenant.Client.PostAsJsonAsync($"{Url}/invitations", new { email = NewEmail() });
        Assert.Equal(HttpStatusCode.BadRequest, noRole.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-33.1")]
    public async Task An_address_longer_than_the_user_table_holds_is_400_under_email_and_the_longest_one_is_invited()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await RoleIdAsync(tenant.Client, SystemRole.Member);
        const string domain = "@coresuite.test";
        // The width of the user table the invitee is created in: an address that does not fit would be invited and mailed, and fail when accepted.
        var userEmailLength = await factory.InDbAsync(db => Task.FromResult(db.Users.EntityType.FindProperty(nameof(IdentityUser.Email))!.GetMaxLength()!.Value));
        var longest = $"{new string('e', userEmailLength - domain.Length)}{domain}";

        using var tooLong = await InviteAsync(tenant.Client, $"e{longest}", role);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal("Email", await ErrorFieldAsync(tooLong), ignoreCase: true);
        Assert.Empty((await ListAsync(tenant.Client)).Invitations);

        Assert.Equal(userEmailLength, longest.Length);
        await InviteOkAsync(tenant.Client, longest, role);
    }

    [Fact]
    [Trait("AC", "AC-33.3")]
    public async Task A_second_invitation_that_meets_the_unique_index_before_the_first_commits_is_409_under_email()
    {
        var tenant = await factory.NewTenantAsync();
        var role = await RoleIdAsync(tenant.Client, SystemRole.Member);
        var email = NewEmail();
        // A pending row for the same tenant and address, inserted and not yet committed: the handler's pre-check cannot see it, its own
        // insert waits for the index and fails once the row commits. Without the constraint catch that is a 500.
        await using var held = await HeldLocks.TakeSqlAsync(factory.OwnerConnectionString, $"""
            INSERT INTO identity.tenant_invitations (id, tenant_id, email, normalized_email, role_id, token_hash, status, expires_at, invited_by, created_at, updated_at)
            VALUES ('{Guid.NewGuid()}', '{tenant.Id}', '{email}', '{TenantInvitation.Normalize(email)}', '{role}', '{LinkToken.Hash(LinkToken.Generate())}',
                    'Pending', now() + interval '7 days', '{tenant.Owner.Id}', now(), now())
            """);

        var request = InviteAsync(tenant.Client, email, role);
        await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(1.5));
        Assert.False(request.IsCompleted, "The request did not wait for the unique index.");
        await held.ReleaseAsync();

        using var response = await request;
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("email", await ErrorFieldAsync(response));
        Assert.Single((await ListAsync(tenant.Client)).Invitations);
        Assert.DoesNotContain(factory.EmailSender.Sent, mail => mail.To == email);
    }
}
