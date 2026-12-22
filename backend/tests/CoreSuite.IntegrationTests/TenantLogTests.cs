using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CoreSuite.IntegrationTests;

/// <summary>Log entries of an admin request carry the tenant id, never its name (AC-29.37).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantLogTests(ApiFactory factory)
{
    private static TenantLogSink Sink => TenantLogHost.Sink;

    private WebApplicationFactory<Program> LogHost() => TenantLogHost.Of(factory);

    [Fact]
    [Trait("AC", "AC-29.37")]
    public async Task Entries_of_a_tenants_request_carry_its_id_and_never_its_name_and_other_requests_carry_none()
    {
        var name = $"Quokka Holdings {Guid.NewGuid():N}"[..24];
        var tenant = await factory.CreateTenantAsync(name);
        var user = await factory.CreateAdminAsync(tenant);
        var host = LogHost();
        using var client = host.CreateClient();
        using var token = await OAuthFlow.CreateApiClientAsync(factory, user.Email, user.Password, tenant);
        var bearer = token.DefaultRequestHeaders.Authorization;

        // Sign-in used the other host's database too: only entries written by the two requests below count.
        Sink.Clear();
        using (var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/sites"))
        {
            request.Headers.Authorization = bearer;
            request.Headers.Add("X-Tenant-Id", tenant);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var tenantEntries = Sink.Take();
        Assert.Contains(tenantEntries, entry => entry.TenantId == tenant && entry.Text.Contains("Probe entry", StringComparison.Ordinal));
        Assert.DoesNotContain(tenantEntries, entry => entry.Text.Contains(name, StringComparison.Ordinal));

        using (var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/me"))
        {
            request.Headers.Authorization = bearer;
            request.Headers.Add("X-Tenant-Id", tenant);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        // /me names no tenant of its own: its entries carry none, even though the header was sent.
        Assert.NotEmpty(Sink.Peek());
        Assert.All(Sink.Take(), entry => Assert.Null(entry.TenantId));
    }
}
