using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.TenantKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 31: what a refusal does and does not do (AC-31.4, AC-31.8), and that the role is per tenant and read on every request (AC-31.3, AC-31.7).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PermissionOrderTests(ApiFactory factory)
{
    private const string SitesUrl = "/api/admin/sites";

    private static object NewSite() => new { name = $"Perm {Guid.NewGuid():N}", address = "" };

    private static async Task AssertDeniedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("permission_denied", await ProblemTestKit.ReasonOrNullAsync(response));
    }

    [Fact]
    [Trait("AC", "AC-31.4")]
    [Trait("AC", "AC-31.8")]
    public async Task A_refused_request_changes_nothing_and_is_refused_before_validation_while_the_permission_works_as_before()
    {
        var tenant = await factory.CreateTenantAsync();
        var member = await factory.SignInAsync(await factory.CreateMemberAsync(tenant, SystemRole.Member), tenant);
        var admin = await factory.SignInAsync(await factory.CreateMemberAsync(tenant, SystemRole.Admin), tenant);
        var site = NewSite();

        // A valid body is refused, and nothing was created: the handler did not run.
        using (var refused = await member.PostAsJsonAsync(SitesUrl, site))
        {
            await AssertDeniedAsync(refused);
        }

        Assert.Empty(await member.GetFromJsonAsync<List<SiteBrief>>(SitesUrl) ?? []);

        // AC-31.8: an invalid body is a 403 for the member and a 400 for the one who may write.
        using (var invalidAsMember = await member.PostAsJsonAsync(SitesUrl, new { }))
        {
            await AssertDeniedAsync(invalidAsMember);
        }

        using (var invalidAsAdmin = await admin.PostAsJsonAsync(SitesUrl, new { }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, invalidAsAdmin.StatusCode);
        }

        using (var allowed = await admin.PostAsJsonAsync(SitesUrl, site))
        {
            Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
        }

        Assert.Single(await member.GetFromJsonAsync<List<SiteBrief>>(SitesUrl) ?? []);
    }

    private sealed record SiteBrief(Guid Id, string Name);

    [Fact]
    [Trait("AC", "AC-31.8")]
    public async Task The_checks_run_in_the_order_signed_in_then_tenant_then_permission_then_record()
    {
        var mine = await factory.CreateTenantAsync();
        var other = await factory.CreateTenantAsync();
        var member = await factory.CreateMemberAsync(mine, SystemRole.Member);
        var owner = await factory.CreateMemberAsync(mine, SystemRole.Owner);
        using var memberClient = await factory.SignInAsync(member, mine);
        using var ownerClient = await factory.SignInAsync(owner, mine);
        var unknown = $"{SitesUrl}/{Guid.NewGuid()}";

        // 1. Not signed in: 401, whatever tenant and permission.
        using (var anonymous = factory.CreateClient())
        {
            using var response = await SendAsync(anonymous, HttpMethod.Put, unknown, mine, new { });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        // 2. A tenant the user does not belong to: the tenant's 403, not the permission's.
        using (var wrongTenant = await SendAsync(memberClient, HttpMethod.Put, unknown, other, new { }))
        {
            Assert.Equal("tenant_forbidden", await ProblemTestKit.ReasonOrNullAsync(wrongTenant));
        }

        // 3. The permission, before validation (an empty body) and before the lookup (an unknown id).
        using (var denied = await SendAsync(memberClient, HttpMethod.Put, unknown, mine, new { }))
        {
            await AssertDeniedAsync(denied);
        }

        // 4. With the permission the same request reaches the lookup: 404 for a valid body, 400 for an empty one.
        using (var missing = await SendAsync(ownerClient, HttpMethod.Put, unknown, mine, new { name = "Renamed", address = "" }))
        {
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }

        using (var invalid = await SendAsync(ownerClient, HttpMethod.Put, unknown, mine, new { }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    [Trait("AC", "AC-31.8")]
    public async Task Without_the_permission_an_existing_record_and_an_unknown_one_are_answered_identically()
    {
        var owner = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var member = await factory.SignInAsync(await factory.CreateMemberAsync(DefaultTenant.Id, SystemRole.Member), DefaultTenant.Id);
        var site = await owner.NewSiteAsync();
        var employee = await factory.NewActiveEmployeeAsync(owner);

        foreach (var url in new[] { SitesUrl, "/api/admin/employees" })
        {
            var existing = url == SitesUrl ? site.Id : employee.Id;
            using var onExisting = await member.PutAsJsonAsync($"{url}/{existing}", new { });
            using var onUnknown = await member.PutAsJsonAsync($"{url}/{Guid.NewGuid()}", new { });

            await AssertDeniedAsync(onExisting);
            await AssertDeniedAsync(onUnknown);
            Assert.Equal(
                TenantRoutes.WithoutTrace(await onUnknown.Content.ReadAsStringAsync()),
                TenantRoutes.WithoutTrace(await onExisting.Content.ReadAsStringAsync()));
        }
    }

    [Fact]
    [Trait("AC", "AC-31.3")]
    public async Task A_user_who_is_Owner_in_one_tenant_and_Member_in_another_has_owner_rights_in_the_first_only()
    {
        var (a, b) = (await factory.CreateTenantAsync(), await factory.CreateTenantAsync());
        var user = await factory.CreateMemberAsync(a, SystemRole.Owner);
        await factory.AddMemberAsync(b, user.Id, SystemRole.Member);
        using var client = await factory.SignInAsync(user, tenantId: null);

        using var inA = await SendAsync(client, HttpMethod.Post, SitesUrl, a, NewSite());
        using var inB = await SendAsync(client, HttpMethod.Post, SitesUrl, b, NewSite());
        using var readInB = await SendAsync(client, HttpMethod.Get, SitesUrl, b);

        Assert.Equal(HttpStatusCode.Created, inA.StatusCode);
        await AssertDeniedAsync(inB);
        Assert.Equal(HttpStatusCode.OK, readInB.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-31.7")]
    public async Task A_changed_role_applies_to_the_next_request_with_the_same_access_token()
    {
        var tenant = await factory.CreateTenantAsync();
        var user = await factory.CreateMemberAsync(tenant, SystemRole.Member);
        using var client = await factory.SignInAsync(user, tenant);

        using (var before = await client.PostAsJsonAsync(SitesUrl, NewSite()))
        {
            await AssertDeniedAsync(before);
        }

        await factory.ChangeRoleAsync(tenant, user.Id, SystemRole.Admin);
        using (var promoted = await client.PostAsJsonAsync(SitesUrl, NewSite()))
        {
            Assert.Equal(HttpStatusCode.Created, promoted.StatusCode);
        }

        await factory.ChangeRoleAsync(tenant, user.Id, SystemRole.Member);
        using (var demoted = await client.PostAsJsonAsync(SitesUrl, NewSite()))
        {
            await AssertDeniedAsync(demoted);
        }
    }
}
