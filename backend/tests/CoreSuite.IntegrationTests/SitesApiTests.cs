using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Features.Sites;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SitesApiTests(ApiFactory factory)
{
    public const string SitesUrl = "/api/admin/sites";

    private static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(1);

    /// <summary>The database is shared by the whole collection, so every test names its own sites.</summary>
    public static string UniqueName(string prefix) => $"{prefix} {Guid.NewGuid():N}";

    [Fact]
    public async Task Unauthenticated_request_returns_401()
    {
        using var client = factory.CreateClient();

        using var list = await client.GetAsync(SitesUrl);
        using var create = await client.PostAsJsonAsync(SitesUrl, new { name = UniqueName("Anonymous"), address = "" });

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
    }

    [Fact]
    public async Task Token_for_user_without_admin_role_returns_403()
    {
        var email = $"staff-{Guid.NewGuid():N}@coresuite.test";
        var password = $"Aa1!{Guid.NewGuid():N}";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            var created = await users.CreateAsync(new IdentityUser<Guid> { UserName = email, Email = email }, password);
            Assert.True(created.Succeeded);
        }

        using var client = await factory.CreateApiClientAsync(email, password);
        var name = UniqueName("Forbidden");

        using var list = await client.GetAsync(SitesUrl);
        using var create = await client.PostAsJsonAsync(SitesUrl, new { name, address = "" });

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        await using var check = factory.Services.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<HrDbContext>();
        Assert.False(await db.Sites.AnyAsync(site => site.Name == name));
    }

    [Fact]
    public async Task Admin_signs_in_then_creates_updates_and_deactivates_a_site()
    {
        // Login page -> authorize with PKCE -> token exchange all happen inside CreateApiClientAsync.
        using var client = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var name = UniqueName("Head Office");
        var before = DateTimeOffset.UtcNow;

        using var createResponse = await client.PostAsJsonAsync(SitesUrl, new { name = $"  {name}  ", address = " 1 Queen Street " });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = (await createResponse.Content.ReadFromJsonAsync<SiteResponse>())!;
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal(name, created.Name);
        Assert.Equal("1 Queen Street", created.Address);
        Assert.True(created.IsActive);
        Assert.Equal(TimeSpan.Zero, created.CreatedAt.Offset);
        Assert.InRange(created.CreatedAt, before - ClockTolerance, DateTimeOffset.UtcNow + ClockTolerance);
        Assert.Equal(created.CreatedAt, created.UpdatedAt);
        Assert.EndsWith($"{SitesUrl}/{created.Id}", createResponse.Headers.Location!.AbsolutePath);

        var fetched = await client.GetFromJsonAsync<SiteResponse>(createResponse.Headers.Location);
        Assert.Equal(created.Id, fetched!.Id);
        Assert.Equal(name, fetched.Name);

        var renamed = UniqueName("Depot");
        using var updateResponse = await client.PutAsJsonAsync($"{SitesUrl}/{created.Id}", new { name = renamed, address = "2 King Street" });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = (await updateResponse.Content.ReadFromJsonAsync<SiteResponse>())!;
        Assert.Equal(created.Id, updated.Id);
        Assert.Equal(renamed, updated.Name);
        Assert.Equal("2 King Street", updated.Address);
        Assert.True(updated.IsActive);
        Assert.True(updated.UpdatedAt >= updated.CreatedAt);

        using var deactivateResponse = await client.PutAsJsonAsync($"{SitesUrl}/{created.Id}/active", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivateResponse.StatusCode);
        var deactivated = (await deactivateResponse.Content.ReadFromJsonAsync<SiteResponse>())!;
        Assert.False(deactivated.IsActive);
        Assert.Equal(renamed, deactivated.Name);

        // Deactivating again is a no-op, and the site can be brought back.
        using var again = await client.PutAsJsonAsync($"{SitesUrl}/{created.Id}/active", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        using var reactivateResponse = await client.PutAsJsonAsync($"{SitesUrl}/{created.Id}/active", new { isActive = true });
        Assert.True((await reactivateResponse.Content.ReadFromJsonAsync<SiteResponse>())!.IsActive);

        // The audit columns carry the admin's token subject; creation is stamped once.
        await using var scope = factory.Services.CreateAsyncScope();
        var row = await scope.ServiceProvider.GetRequiredService<HrDbContext>().Sites.SingleAsync(site => site.Id == created.Id);
        Assert.True(Guid.TryParse(row.CreatedBy, out _));
        Assert.Equal(row.CreatedBy, row.UpdatedBy);
        Assert.InRange(row.CreatedAt, created.CreatedAt - ClockTolerance, created.CreatedAt + ClockTolerance);
    }

    [Fact]
    public async Task Deactivated_sites_are_hidden_by_default_and_shown_with_includeInactive()
    {
        using var client = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var active = await CreateAsync(client, UniqueName("B Active"));
        var inactive = await CreateAsync(client, UniqueName("A Inactive"));
        using var deactivated = await client.PutAsJsonAsync($"{SitesUrl}/{inactive.Id}/active", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);

        var byDefault = (await client.GetFromJsonAsync<List<SiteResponse>>(SitesUrl))!;
        var explicitFalse = (await client.GetFromJsonAsync<List<SiteResponse>>($"{SitesUrl}?includeInactive=false"))!;
        var all = (await client.GetFromJsonAsync<List<SiteResponse>>($"{SitesUrl}?includeInactive=true"))!;

        Assert.Contains(byDefault, site => site.Id == active.Id);
        Assert.DoesNotContain(byDefault, site => site.Id == inactive.Id);
        Assert.All(byDefault, site => Assert.True(site.IsActive));
        Assert.DoesNotContain(explicitFalse, site => site.Id == inactive.Id);
        Assert.Contains(all, site => site.Id == active.Id);
        Assert.False(all.Single(site => site.Id == inactive.Id).IsActive);

        // Lists are ordered by name.
        Assert.True(all.FindIndex(site => site.Id == inactive.Id) < all.FindIndex(site => site.Id == active.Id));

        // A hidden site is still readable by id.
        var fetched = await client.GetFromJsonAsync<SiteResponse>($"{SitesUrl}/{inactive.Id}");
        Assert.False(fetched!.IsActive);
    }

    public static async Task<SiteResponse> CreateAsync(HttpClient client, string name, string address = "")
    {
        using var response = await client.PostAsJsonAsync(SitesUrl, new { name, address });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SiteResponse>())!;
    }
}
