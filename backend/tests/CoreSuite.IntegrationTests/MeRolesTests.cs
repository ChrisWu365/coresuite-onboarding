using System.Text.Json;
using CoreSuite.Modules.Identity.Tenants;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 31, AC-31.16: <c>GET /api/admin/me</c> says, for each company, the user's role and permissions there.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class MeRolesTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-31.16")]
    [Trait("AC", "AC-31.3")]
    public async Task Each_company_carries_the_role_the_owner_flag_and_the_permissions_of_that_company_and_there_is_no_top_level_roles()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (alphaName, betaName, gammaName) = ($"Alpha Ltd {suffix}", $"Beta Ltd {suffix}", $"Gamma Ltd {suffix}");
        var alpha = await factory.CreateTenantAsync(alphaName);
        var beta = await factory.CreateTenantAsync(betaName);
        var gamma = await factory.CreateTenantAsync(gammaName);
        var user = await factory.CreateMemberAsync(alpha, SystemRole.Owner);
        await factory.AddMemberAsync(beta, user.Id, SystemRole.Member);
        await factory.AddMemberAsync(gamma, user.Id, SystemRole.Admin);
        using var client = await factory.SignInAsync(user, tenantId: null);

        using var response = await client.GetAsync("/api/admin/me");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.False(body.RootElement.TryGetProperty("roles", out _));
        var tenants = body.RootElement.GetProperty("tenants").EnumerateArray().ToList();
        Assert.Equal([alphaName, betaName, gammaName], tenants.Select(tenant => tenant.GetProperty("name").GetString()));
        var expected = new[] { ("Owner", true), ("Member", false), ("Admin", false) };
        for (var i = 0; i < expected.Length; i++)
        {
            var (role, isOwner) = expected[i];
            Assert.Equal(role, tenants[i].GetProperty("role").GetString());
            Assert.Equal(isOwner, tenants[i].GetProperty("isOwner").GetBoolean());
            Assert.Equal(
                PermissionExpectations.Of(role).Order(),
                tenants[i].GetProperty("permissions").EnumerateArray().Select(permission => permission.GetString()!).Order());
        }
    }

    [Fact]
    [Trait("AC", "AC-31.16")]
    [Trait("AC", "AC-31.7")]
    public async Task Me_follows_a_changed_role_on_the_next_request()
    {
        var tenant = await factory.CreateTenantAsync();
        var user = await factory.CreateMemberAsync(tenant, SystemRole.Member);
        using var client = await factory.SignInAsync(user, tenantId: null);

        async Task<(string? Role, int Count)> ReadAsync()
        {
            using var document = JsonDocument.Parse(await client.GetStringAsync("/api/admin/me"));
            var only = document.RootElement.GetProperty("tenants")[0];
            return (only.GetProperty("role").GetString(), only.GetProperty("permissions").GetArrayLength());
        }

        Assert.Equal(("Member", PermissionExpectations.Member.Count), await ReadAsync());
        await factory.ChangeRoleAsync(tenant, user.Id, SystemRole.Owner);
        Assert.Equal(("Owner", PermissionExpectations.Owner.Count), await ReadAsync());
    }
}
