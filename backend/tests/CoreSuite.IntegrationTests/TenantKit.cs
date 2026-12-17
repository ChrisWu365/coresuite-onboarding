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

    /// <summary>A user who is an <c>Owner</c> (every permission) of each given tenant: what the former "admin" meant before roles.</summary>
    public static async Task<KitUser> CreateAdminAsync(this ApiFactory factory, params string[] tenantIds)
    {
        var user = await CreateUserAsync(factory);
        foreach (var tenantId in tenantIds)
        {
            await AddMemberAsync(factory, tenantId, user.Id, SystemRole.Owner);
        }

        return user;
    }

    public static async Task<KitUser> CreateUserAsync(this ApiFactory factory)
    {
        var email = $"user-{Guid.NewGuid():N}@coresuite.test";
        var password = $"Aa1!{Guid.NewGuid():N}";
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var user = new IdentityUser<Guid> { UserName = email, Email = email, EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        return new KitUser(user.Id, email, password);
    }

    /// <summary>A user who holds the global ASP.NET Identity role <c>Admin</c> (the one slice 31 retired), created if the database has none yet.</summary>
    public static async Task<KitUser> CreateGlobalAdminAsync(this ApiFactory factory)
    {
        var user = await CreateUserAsync(factory);
        await using var scope = factory.Services.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (!await roles.RoleExistsAsync("Admin"))
        {
            Assert.True((await roles.CreateAsync(new IdentityRole<Guid>("Admin"))).Succeeded);
        }

        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(user.Id.ToString()))!, "Admin")).Succeeded);
        return user;
    }

    /// <summary>A user who is a member of a tenant with one of its system roles.</summary>
    public static async Task<KitUser> CreateMemberAsync(this ApiFactory factory, string tenantId, SystemRole role)
    {
        var user = await CreateUserAsync(factory);
        await AddMemberAsync(factory, tenantId, user.Id, role);
        return user;
    }

    public static async Task AddMemberAsync(this ApiFactory factory, string tenantId, Guid userId, SystemRole role = SystemRole.Owner)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var roleId = await db.TenantRoles.Where(row => row.TenantId == tenantId && row.SystemKey == role).Select(row => row.Id).SingleAsync();
        db.TenantMembers.Add(new TenantMember { TenantId = tenantId, UserId = userId, RoleId = roleId, CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
    }

    /// <summary>Gives a member another system role of the same tenant; the next request of the same access token follows it.</summary>
    public static async Task ChangeRoleAsync(this ApiFactory factory, string tenantId, Guid userId, SystemRole role)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var roleId = await db.TenantRoles.Where(row => row.TenantId == tenantId && row.SystemKey == role).Select(row => row.Id).SingleAsync();
        await db.TenantMembers.Where(member => member.TenantId == tenantId && member.UserId == userId).ExecuteUpdateAsync(update => update.SetProperty(member => member.RoleId, roleId));
    }

    /// <summary>One request with exactly one <c>X-Tenant-Id</c> value (the client's default header is not added), a JSON body when given.</summary>
    public static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string url, string? tenantId, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (tenantId is not null)
        {
            request.Headers.TryAddWithoutValidation(TenantAccessAttribute.HeaderName, tenantId);
        }

        if (body is not null)
        {
            request.Content = System.Net.Http.Json.JsonContent.Create(body);
        }

        return await client.SendAsync(request);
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
