using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Identity.Features.Platform;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.IntegrationTests;

/// <summary>The platform area (slice 34): an administrator, the routes, and what they leave behind.</summary>
internal static class PlatformKit
{
    public const string Url = "/api/platform/tenants";

    private static readonly ConcurrentDictionary<ApiFactory, Lazy<Task<HttpClient>>> Admins = new();

    /// <summary>A signed-in platform administrator who is a member of no tenant; built once per factory.</summary>
    public static Task<HttpClient> PlatformAdminAsync(this ApiFactory factory) =>
        Admins.GetOrAdd(factory, key => new Lazy<Task<HttpClient>>(async () => await key.NewPlatformAdminAsync(null))).Value;

    public static async Task<HttpClient> NewPlatformAdminAsync(this ApiFactory factory, string? tenantId)
    {
        var user = tenantId is null ? await factory.CreateUserAsync() : await factory.CreateAdminAsync(tenantId);
        await factory.GrantPlatformAsync(user.Id);
        return await factory.SignInAsync(user, null);
    }

    public static Task GrantPlatformAsync(this ApiFactory factory, Guid userId) => factory.InDbAsync(async db =>
    {
        db.PlatformAdmins.Add(new PlatformAdmin { UserId = userId, GrantedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        return 0;
    });

    public static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    public static string NewName() => $"Co {Guid.NewGuid():N}"[..24];

    public static Task<HttpResponseMessage> PostCreateAsync(HttpClient client, string? name = null, string status = "Trial", string? expiresOn = null) =>
        client.PostAsJsonAsync(Url, new { name = name ?? NewName(), status, expiresOn });

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.Equal(expected, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public static async Task<TenantDetail> CreateOkAsync(HttpClient client, string? name = null, string status = "Trial", string? expiresOn = null)
    {
        using var response = await PostCreateAsync(client, name, status, expiresOn);
        return await ReadAsync<TenantDetail>(response, HttpStatusCode.Created);
    }

    public static async Task<TenantDetail> GetAsync(HttpClient client, string id)
    {
        using var response = await client.GetAsync($"{Url}/{id}");
        return await ReadAsync<TenantDetail>(response);
    }

    public static Task<HttpResponseMessage> RenameAsync(HttpClient client, string id, string name, uint version) =>
        client.PutAsJsonAsync($"{Url}/{id}/name", new { name, version });

    public static Task<HttpResponseMessage> StatusAsync(HttpClient client, string id, string status, uint version, string? reason = null) =>
        client.PostAsJsonAsync($"{Url}/{id}/status", new { status, reason, version });

    public static Task<HttpResponseMessage> ExpiryAsync(HttpClient client, string id, string? expiresOn, uint version) =>
        client.PutAsJsonAsync($"{Url}/{id}/expiry", new { expiresOn, version });

    public static Task<HttpResponseMessage> InviteOwnerAsync(HttpClient client, string id, string email, string? reason = null) =>
        client.PostAsJsonAsync($"{Url}/{id}/owner-invitation", new { email, reason });

    public static Task<HttpResponseMessage> MembersOfAsync(HttpClient client, string id) => client.GetAsync($"{Url}/{id}/members");

    public static Task<HttpResponseMessage> ResetTwoFactorAsync(HttpClient client, string id, Guid userId, string? reason) =>
        client.PostAsJsonAsync($"{Url}/{id}/members/{userId}/two-factor-reset", new { reason });

    public static Task<HttpResponseMessage> ReplyToAsync(HttpClient client, string id, string? replyTo, uint version) =>
        client.PutAsJsonAsync($"{Url}/{id}/reply-to", new { replyTo, version });

    /// <summary>A platform administrator who is also an Owner of the company, with the user's id (to try an administrator's own account).</summary>
    public static async Task<(KitUser User, HttpClient Client)> NewMemberAdminAsync(this ApiFactory factory, string tenantId)
    {
        var user = await factory.CreateAdminAsync(tenantId);
        await factory.GrantPlatformAsync(user.Id);
        return (user, await factory.SignInAsync(user, null));
    }

    public static Task<HttpResponseMessage> ResendOwnerAsync(HttpClient client, string id) =>
        client.PostAsync($"{Url}/{id}/owner-invitation/resend", null);

    public static Task<HttpResponseMessage> RevokeOwnerAsync(HttpClient client, string id) =>
        client.DeleteAsync($"{Url}/{id}/owner-invitation");

    /// <summary>The history rows of a tenant written by the platform, oldest first.</summary>
    public static Task<List<AuditLog>> PlatformHistoryAsync(this ApiFactory factory, string tenantId) => factory.InDbAsync(db =>
        db.AuditLogs.AsNoTracking().Where(log => log.TenantId == tenantId).OrderBy(log => log.OccurredAt).ThenBy(log => log.Id).ToListAsync());

    public static Task<int> TenantCountAsync(this ApiFactory factory) => factory.InDbAsync(db => db.Tenants.CountAsync());

    /// <summary>The tenant as stored, with its roles.</summary>
    public static Task<Tenant> StoredAsync(this ApiFactory factory, string id) =>
        factory.InDbAsync(db => db.Tenants.AsNoTracking().Include(tenant => tenant.Roles).SingleAsync(tenant => tenant.Id == id));

    /// <summary>The machine-readable <c>reason</c> of a 4xx problem body, whatever its status.</summary>
    public static async Task<string?> ReasonOfAsync(HttpResponseMessage response)
    {
        using var body = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.TryGetProperty("reason", out var reason) ? reason.GetString() : null;
    }
}
