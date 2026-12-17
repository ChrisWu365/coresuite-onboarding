using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>A user made by <see cref="TenantKit"/>: sign in with <see cref="Email"/> and <see cref="Password"/>.</summary>
public sealed record KitUser(Guid Id, string Email, string Password);

/// <summary>Makes tenants, users and memberships straight through the Identity context (nothing creates them through the API yet).</summary>
public static class TenantKit
{
    public static async Task<string> CreateTenantAsync(this ApiFactory factory, string? name = null, TenantStatus status = TenantStatus.Active)
    {
        var id = Guid.NewGuid().ToString();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        db.Tenants.Add(Tenant.Create(id, name ?? $"Tenant {id[..8]}", status));
        await db.SaveChangesAsync();
        return id;
    }

    /// <summary>A user with the Admin role who is a member of each given tenant.</summary>
    public static async Task<KitUser> CreateAdminAsync(this ApiFactory factory, params string[] tenantIds)
    {
        var user = await CreateUserAsync(factory, admin: true);
        foreach (var tenantId in tenantIds)
        {
            await AddMemberAsync(factory, tenantId, user.Id);
        }

        return user;
    }

    public static async Task<KitUser> CreateUserAsync(this ApiFactory factory, bool admin)
    {
        var email = $"user-{Guid.NewGuid():N}@coresuite.test";
        var password = $"Aa1!{Guid.NewGuid():N}";
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var user = new IdentityUser<Guid> { UserName = email, Email = email, EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        if (admin)
        {
            Assert.True((await users.AddToRoleAsync(user, AdminControllerBase.RoleName)).Succeeded);
        }

        return new KitUser(user.Id, email, password);
    }

    public static async Task AddMemberAsync(this ApiFactory factory, string tenantId, Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        db.TenantMembers.Add(new TenantMember { TenantId = tenantId, UserId = userId, CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
    }

    public static async Task RemoveMemberAsync(this ApiFactory factory, string tenantId, Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        await db.TenantMembers.Where(member => member.TenantId == tenantId && member.UserId == userId).ExecuteDeleteAsync();
    }

    public static Task<HttpClient> SignInAsync(this ApiFactory factory, KitUser user, string? tenantId) =>
        factory.CreateApiClientAsync(user.Email, user.Password, tenantId);

    /// <summary>One request with exactly the given <c>X-Tenant-Id</c> values (none, one or several header lines).</summary>
    public static async Task<HttpResponseMessage> GetAsync(HttpClient client, string url, params string[] tenantValues)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Remove(TenantAccessAttribute.HeaderName);
        if (tenantValues.Length > 0)
        {
            request.Headers.TryAddWithoutValidation(TenantAccessAttribute.HeaderName, tenantValues);
        }

        return await client.SendAsync(request);
    }
}
