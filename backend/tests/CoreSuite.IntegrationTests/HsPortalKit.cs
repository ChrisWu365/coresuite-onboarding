using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.HsPortal;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.OutboxKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the public H&amp;S link tests.</summary>
internal static class HsPortalKit
{
    public static string PortalUrl(string token) => $"/api/public/hs/{token}";

    public static string ItemUrl(string token, Guid ackId) => $"{PortalUrl(token)}/acknowledgements/{ackId}";

    /// <summary>A valid link for the employee, the way the admin gets one (the previous link stops working).</summary>
    public static async Task<string> LinkTokenAsync(HttpClient admin, Guid employeeId)
    {
        var link = await RegenerateOkAsync(admin, employeeId);
        return link.Url[(link.Url.LastIndexOf('/') + 1)..];
    }

    public static async Task<HsPortalResponse> GetPortalOkAsync(HttpClient client, string token, string? label = null)
    {
        using var response = await client.GetAsync(PortalUrl(token));
        // The body names the refusal (link_not_found, locked, expired, unavailable), which the status alone does not.
        Assert.True(response.StatusCode == System.Net.HttpStatusCode.OK,
            $"{label} GET {PortalUrl(token)} answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<HsPortalResponse>())!;
    }

    public static Task ExpireHsLinkAsync(this ApiFactory factory, Guid employeeId) => factory.QueryAsync(db =>
        db.Database.ExecuteSqlAsync($"UPDATE hr.hs_links SET expires_at = now() - interval '1 minute' WHERE employee_id = {employeeId}"));

    public static async Task<Guid> AckIdAsync(this ApiFactory factory, Guid documentId, Guid employeeId, int version) =>
        (await factory.AcksOfAsync(documentId, employeeId)).Single(row => row.DocumentVersion == version).Id;
}
