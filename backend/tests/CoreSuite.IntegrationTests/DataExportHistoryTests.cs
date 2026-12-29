using System.Text;

namespace CoreSuite.IntegrationTests;

/// <summary>What the history of members says about what the platform administrator did, and what the members did with it (AC-51.7).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
[Trait("AC", "AC-51.7")]
public class DataExportHistoryTests(ApiFactory factory)
{
    private const string Operator = "CoreSuite administrator";
    private const string Note = "PLATFORM-REASON-7712";

    [Fact]
    public async Task A_member_is_named_for_what_they_did_with_a_platform_invitation_and_the_operator_is_not()
    {
        var company = await factory.NewExportCompanyAsync();
        var operatorUser = await factory.CreateUserAsync();
        await factory.GrantPlatformAsync(operatorUser.Id);
        using var platform = await factory.SignInAsync(operatorUser, null);
        var (memberAdmin, memberAdminClient) = await factory.NewMemberAdminAsync(company.TenantId);
        using var disposedAtTheEnd = memberAdminClient;
        var former = await factory.CreateAdminAsync(company.TenantId);
        using var formerClient = await factory.SignInAsync(former, company.TenantId);

        var first = await PlatformInviteAsync(platform, company.TenantId);
        await OkAsync(MembersKit.PostAsync(company.Client, first, "resend"));
        await OkAsync(MembersKit.PostAsync(formerClient, first, "resend"));
        await OkAsync(PlatformKit.ResendOwnerAsync(platform, company.TenantId));
        await OkAsync(PlatformKit.ResendOwnerAsync(memberAdminClient, company.TenantId));
        await OkAsync(MembersKit.PostAsync(company.Client, first, "revoke"));
        var second = await PlatformInviteAsync(platform, company.TenantId);
        await OkAsync(PlatformKit.RevokeOwnerAsync(platform, company.TenantId));
        await OkAsync(company.Client.DeleteAsync($"/api/admin/members/{former.Id}"));
        // Made by the platform, by an administrator who is also a member: still the platform's invitation.
        var third = await PlatformInviteAsync(memberAdminClient, company.TenantId);

        var export = await factory.ExportAsync(company);

        var history = export.Rows("member_history");
        List<string?> Actors(string action) => [.. history.Where(row => row.GetProperty("action").GetString() == action)
            .Select(row => row.GetProperty("actor").GetString())];
        Assert.Equal(
            [company.Owner.Id.ToString(), former.Id.ToString(), Operator, memberAdmin.Id.ToString()], Actors("InvitationResent"));
        Assert.Equal([company.Owner.Id.ToString(), Operator], Actors("InvitationRevoked"));
        Assert.Equal([Operator, Operator, Operator], Actors("TenantOwnerReplacementInvited"));
        var invitations = export.Rows("invitations").ToDictionary(row => row.GetProperty("id").GetGuid());
        Assert.Equal(company.Owner.Id.ToString(), invitations[first].GetProperty("updated_by").GetString());
        Assert.Null(invitations[second].GetProperty("updated_by").GetString());
        Assert.Equal(Operator, invitations[first].GetProperty("created_by").GetString());
        Assert.Equal(Operator, invitations[third].GetProperty("created_by").GetString());
        Assert.Equal(Operator, invitations[third].GetProperty("invited_by").GetString());
        var accounts = export.Rows("accounts").Select(row => row.GetProperty("Email").GetString()).ToList();
        Assert.Contains(memberAdmin.Email, accounts);
        Assert.Contains(former.Email, accounts);
        Assert.DoesNotContain(operatorUser.Email, accounts);
        var everything = string.Join('\n', export.Values.Select(Encoding.UTF8.GetString));
        Assert.DoesNotContain(Note, everything, StringComparison.Ordinal);
        Assert.DoesNotContain(operatorUser.Email, everything, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(operatorUser.Id.ToString(), everything, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<Guid> PlatformInviteAsync(HttpClient platform, string tenantId)
    {
        await OkAsync(PlatformKit.InviteOwnerAsync(platform, tenantId, $"owner-{Guid.NewGuid():N}@example.com", Note));
        var ids = await factory.OwnerStringsAsync(
            $"SELECT id::text FROM identity.tenant_invitations WHERE tenant_id = '{tenantId}' AND by_platform AND status = 'Pending'");
        return Guid.Parse(Assert.Single(ids));
    }

    private static async Task OkAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }
}
