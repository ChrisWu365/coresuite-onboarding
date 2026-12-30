using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>A tenant made for a members test, with its first owner already signed in.</summary>
internal sealed record MembersTenant(string Id, string Name, KitUser Owner, HttpClient Client);

/// <summary>Tenants, invitations and what they leave behind, for the slice 33 tests (all through the API or the Identity context).</summary>
internal static partial class MembersKit
{
    public const string Url = "/api/admin/members";

    public static string NewEmail() => $"invitee-{Guid.NewGuid():N}@coresuite.test";

    public static async Task<MembersTenant> NewTenantAsync(this ApiFactory factory)
    {
        var name = $"Harbour {Guid.NewGuid():N}"[..20];
        var id = await factory.CreateTenantAsync(name);
        var owner = await factory.CreateAdminAsync(id);
        return new MembersTenant(id, name, owner, await factory.SignInAsync(owner, id));
    }

    public static async Task<MembersResponse> ListAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MembersResponse>())!;
    }

    public static async Task<Guid> RoleIdAsync(HttpClient client, SystemRole role) =>
        (await ListAsync(client)).Roles.Single(row => row.Name == role.ToString()).Id;

    public static Task<HttpResponseMessage> InviteAsync(HttpClient client, string email, Guid roleId) =>
        client.PostAsJsonAsync($"{Url}/invitations", new { email, roleId, siteLimited = false });

    public static async Task<InvitationResponse> InviteOkAsync(HttpClient client, string email, Guid roleId)
    {
        using var response = await InviteAsync(client, email, roleId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<InvitationResponse>())!;
    }

    public static Task<HttpResponseMessage> PostAsync(HttpClient client, Guid invitationId, string action) =>
        client.PostAsync($"{Url}/invitations/{invitationId}/{action}", null);

    public static Task<HttpResponseMessage> ChangeRoleAsync(HttpClient client, Guid userId, Guid roleId) =>
        client.PutAsJsonAsync($"{Url}/{userId}/role", new { roleId });

    public static Task<HttpResponseMessage> SetSitesAsync(HttpClient client, Guid userId, bool siteLimited = false, params Guid[] siteIds) =>
        client.PutAsJsonAsync($"{Url}/{userId}/sites", new { siteLimited, siteIds });

    /// <summary>The newest invitation email to the address, which is where the link goes.</summary>
    public static SentEmail MailTo(ApiFactory factory, string email) =>
        factory.EmailSender.Sent.Last(mail => mail.To == email && mail.Kind == AccountEmailKinds.MemberInvitation);

    public static string TokenOf(SentEmail mail)
    {
        var match = LinkPattern().Match(mail.Body);
        Assert.True(match.Success, "The invitation email holds no link.");
        return match.Groups["token"].Value;
    }

    public static string PageUrl(string token) => $"/account/invitation?token={token}";

    public static async Task<T> InDbAsync<T>(this ApiFactory factory, Func<IdentityDbContext, Task<T>> read)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<IdentityDbContext>());
    }

    public static Task<TenantInvitation> InvitationAsync(this ApiFactory factory, Guid id) =>
        factory.InDbAsync(db => db.TenantInvitations.AsNoTracking().SingleAsync(row => row.Id == id));

    public static Task<int> OwnerCountAsync(this ApiFactory factory, string tenantId) => factory.InDbAsync(db =>
        db.TenantMembers.CountAsync(member => member.TenantId == tenantId
            && db.TenantRoles.Any(role => role.TenantId == tenantId && role.Id == member.RoleId && role.SystemKey == SystemRole.Owner)));

    public static Task<bool> IsMemberAsync(this ApiFactory factory, string tenantId, Guid userId) =>
        factory.InDbAsync(db => db.TenantMembers.AnyAsync(member => member.TenantId == tenantId && member.UserId == userId));

    public static Task<List<AuditLog>> HistoryAsync(this ApiFactory factory, string tenantId) =>
        factory.InDbAsync(db => db.AuditLogs.AsNoTracking().Where(log => log.TenantId == tenantId).OrderBy(log => log.OccurredAt).ToListAsync());

    /// <summary>Makes an invitation expired (the one thing a test cannot wait for) by moving its expiry into the past.</summary>
    public static Task ExpireAsync(this ApiFactory factory, Guid id) => factory.InDbAsync(async db =>
    {
        await db.TenantInvitations.Where(row => row.Id == id).ExecuteUpdateAsync(update => update.SetProperty(row => row.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1)));
        return 0;
    });

    public static async Task<string> ErrorFieldAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return string.Join(',', body.RootElement.GetProperty("errors").EnumerateObject().Select(property => property.Name));
    }

    [GeneratedRegex(@"https?://\S+/account/invitation\?token=(?<token>[A-Za-z0-9_-]+)")]
    private static partial Regex LinkPattern();
}

/// <summary>The invitation page as a browser drives it.</summary>
internal static class InvitationPages
{
    // The page itself may refuse (403, no form): the antiforgery token comes from a page that always has one, as the account kit does for the reset link.
    private static async Task<HttpResponseMessage> PostAsync(HttpClient browser, string url, Dictionary<string, string>? fields = null)
    {
        var token = AccountKit.AntiforgeryTokenIn(await browser.GetStringAsync("/account/forgot-password"));
        return await browser.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string>(fields ?? []) { ["__RequestVerificationToken"] = token }));
    }

    public const string Password = "plain-lowercase-phrase";

    public static Task<HttpResponseMessage> CreateAccountAsync(HttpClient browser, string token, string password = Password, string? confirm = null) =>
        PostAsync(browser, MembersKit.PageUrl(token), new()
        {
            ["NewPassword"] = password,
            ["ConfirmPassword"] = confirm ?? password,
        });

    public static Task<HttpResponseMessage> AcceptAsync(HttpClient browser, string token) => PostAsync(browser, $"{MembersKit.PageUrl(token)}&handler=accept");

    public static Task<HttpResponseMessage> SignOutAsync(HttpClient browser, string token) => PostAsync(browser, $"{MembersKit.PageUrl(token)}&handler=signout");

    /// <summary>A browser signed in as an existing user (password, then the code), with the session cookie set.</summary>
    public static async Task<HttpClient> SignedInAsync(ApiFactory factory, string email, string password)
    {
        var browser = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(browser, email, password);
        return browser;
    }
}
