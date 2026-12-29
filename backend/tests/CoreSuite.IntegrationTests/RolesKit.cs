using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Features.Roles;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>Custom roles through the API, and members who hold one (slice 35).</summary>
internal static class RolesKit
{
    public const string Url = "/api/admin/roles";

    public static string NewName() => $"Role {Guid.NewGuid():N}"[..24];

    public static async Task<RolesResponse> ListRolesAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<RolesResponse>())!;
    }

    public static Task<HttpResponseMessage> CreateRoleAsync(HttpClient client, string name, params string[] permissions) =>
        client.PostAsJsonAsync(Url, new { name, permissions });

    public static async Task<RoleResponse> CreateRoleOkAsync(HttpClient client, params string[] permissions)
    {
        using var response = await CreateRoleAsync(client, NewName(), permissions);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<RoleResponse>())!;
    }

    public static Task<HttpResponseMessage> UpdateRoleAsync(HttpClient client, Guid id, string name, uint version, params string[] permissions) =>
        client.PutAsJsonAsync($"{Url}/{id}", new { name, permissions, version });

    public static Task<HttpResponseMessage> DeleteRoleAsync(HttpClient client, Guid id) => client.DeleteAsync($"{Url}/{id}");

    /// <summary>A new user who is a member with the given role, signed in.</summary>
    public static async Task<(KitUser User, HttpClient Client)> MemberWithAsync(this ApiFactory factory, string tenantId, Guid roleId)
    {
        var user = await factory.CreateUserAsync();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            db.TenantMembers.Add(new TenantMember { TenantId = tenantId, UserId = user.Id, RoleId = roleId, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }

        return (user, await factory.SignInAsync(user, tenantId));
    }

    public static Task<Guid> RoleOfMemberAsync(this ApiFactory factory, string tenantId, Guid userId) =>
        factory.InDbAsync(db => db.TenantMembers.Where(member => member.TenantId == tenantId && member.UserId == userId).Select(member => member.RoleId).SingleAsync());

    public static Task<bool> RoleExistsAsync(this ApiFactory factory, Guid roleId) =>
        factory.InDbAsync(db => db.TenantRoles.AnyAsync(role => role.Id == roleId));

    public static async Task SqlAsync(this ApiFactory factory, string sql)
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
