using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Identity.Tenants;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 37: the guard answers by the tenant's status and expiry on every request (AC-29.12, AC-37.2, AC-37.3, AC-37.6).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantStatusAccessTests(ApiFactory factory)
{
    private const string SitesUrl = "/api/admin/sites";

    private const string MeUrl = "/api/admin/me";

    private async Task<(string Tenant, HttpClient Client)> MemberAsync()
    {
        var tenant = await factory.CreateTenantAsync();
        var user = await factory.CreateAdminAsync(tenant);
        return (tenant, await factory.SignInAsync(user, tenant));
    }

    private static async Task AssertReasonAsync(HttpClient client, string url, string reason)
    {
        using var response = await client.GetAsync(url);
        Assert.Equal(reason, await ProblemTestKit.ReasonAsync(response));
    }

    [Fact]
    [Trait("AC", "AC-29.12")]
    public async Task Trial_active_and_past_due_tenants_are_served_with_no_expiry_or_a_future_one()
    {
        var (tenant, client) = await MemberAsync();
        using var _ = client;
        await factory.ChangeTenantAsync(tenant, row => row.SetExpiry(DateTimeOffset.UtcNow.AddDays(1)));

        foreach (var move in new Action<Tenant>[] { row => row.MarkPastDue(), row => row.Activate() })
        {
            await factory.ChangeTenantAsync(tenant, move);
            using var served = await client.GetAsync(SitesUrl);
            Assert.Equal(HttpStatusCode.OK, served.StatusCode);
        }

        var trial = await factory.CreateTenantAsync(status: TenantStatus.Trial);
        var user = await factory.CreateAdminAsync(trial);
        using var trialClient = await factory.SignInAsync(user, trial);
        using var trialServed = await trialClient.GetAsync(SitesUrl);
        Assert.Equal(HttpStatusCode.OK, trialServed.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-29.12")]
    [Trait("AC", "AC-37.2")]
    public async Task A_suspension_and_an_expiry_apply_to_the_next_request_with_the_same_access_token_and_lifting_them_applies_as_fast()
    {
        var (tenant, client) = await MemberAsync();
        using var _ = client;
        await AssertOkAsync(client);

        await factory.SuspendAsync(tenant);
        await AssertReasonAsync(client, SitesUrl, "tenant_suspended");
        await factory.ActivateAsync(tenant);
        await AssertOkAsync(client);

        await factory.ExpireAsync(tenant);
        await AssertReasonAsync(client, SitesUrl, "tenant_expired");
        await factory.ClearExpiryAsync(tenant);
        await AssertOkAsync(client);
    }

    [Fact]
    [Trait("AC", "AC-29.12")]
    [Trait("AC", "AC-37.6")]
    public async Task A_tenant_that_is_both_suspended_and_expired_answers_suspended()
    {
        var (tenant, client) = await MemberAsync();
        using var _ = client;
        await factory.ChangeTenantAsync(tenant, row =>
        {
            row.SetExpiry(DateTimeOffset.UtcNow.AddMinutes(-5));
            row.Suspend();
        });

        await AssertReasonAsync(client, SitesUrl, "tenant_suspended");
    }

    [Fact]
    [Trait("AC", "AC-29.12")]
    public async Task A_refused_write_runs_no_handler_and_saves_nothing()
    {
        var (tenant, client) = await MemberAsync();
        using var _ = client;
        var name = $"Blocked {Guid.NewGuid():N}";
        await factory.SuspendAsync(tenant);

        using var refused = await client.PostAsJsonAsync(SitesUrl, new { name, address = "" });
        Assert.Equal("tenant_suspended", await ProblemTestKit.ReasonAsync(refused));

        await factory.ActivateAsync(tenant);
        using var listed = await client.GetAsync(SitesUrl);
        Assert.DoesNotContain(name, await listed.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-37.3")]
    public async Task A_non_member_gets_tenant_forbidden_whatever_the_status_so_the_status_stays_hidden()
    {
        var blocked = await factory.CreateTenantAsync();
        await factory.SuspendAsync(blocked);
        var expired = await factory.CreateTenantAsync();
        await factory.ExpireAsync(expired);
        var outsider = await factory.CreateAdminAsync(await factory.CreateTenantAsync());
        using var client = await factory.SignInAsync(outsider, tenantId: null);

        using var suspended = await TenantKit.GetAsync(client, SitesUrl, blocked);
        using var ended = await TenantKit.GetAsync(client, SitesUrl, expired);
        using var unknown = await TenantKit.GetAsync(client, SitesUrl, Guid.NewGuid().ToString());

        var suspendedBody = await ProblemTestKit.ReadAsync(suspended);
        var endedBody = await ProblemTestKit.ReadAsync(ended);
        var unknownBody = await ProblemTestKit.ReadAsync(unknown);
        Assert.Equal("tenant_forbidden", suspendedBody.Reason);
        Assert.Equal(suspendedBody, endedBody);
        Assert.Equal(suspendedBody, unknownBody);
    }

    [Fact]
    [Trait("AC", "AC-37.3")]
    public async Task Me_lists_the_status_and_access_of_every_tenant_also_a_blocked_one()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var open = await factory.CreateTenantAsync($"Open Co {suffix}");
        var pastDue = await factory.CreateTenantAsync($"Past Due Co {suffix}");
        var suspended = await factory.CreateTenantAsync($"Suspended Co {suffix}");
        var expired = await factory.CreateTenantAsync($"Expired Co {suffix}");
        await factory.ChangeTenantAsync(pastDue, row => row.MarkPastDue());
        await factory.SuspendAsync(suspended);
        await factory.ExpireAsync(expired);
        var user = await factory.CreateAdminAsync(open, pastDue, suspended, expired);
        using var client = await factory.SignInAsync(user, tenantId: null);

        using var response = await client.GetAsync(MeUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var tenants = body.RootElement.GetProperty("tenants").EnumerateArray()
            .ToDictionary(item => item.GetProperty("id").GetString()!, item => (Status: item.GetProperty("status").GetString(), Access: item.GetProperty("hasAccess").GetBoolean()));
        Assert.Equal(("Active", true), tenants[open]);
        Assert.Equal(("PastDue", true), tenants[pastDue]);
        Assert.Equal(("Suspended", false), tenants[suspended]);
        Assert.Equal(("Active", false), tenants[expired]);
    }

    private static async Task AssertOkAsync(HttpClient client)
    {
        using var response = await client.GetAsync(SitesUrl);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
