using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.HsPortalKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A portal link is all a request has: it names the tenant, and nothing else can (AC-29.23 to AC-29.25).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantPortalTests(ApiFactory factory)
{
    private const string CandidatePortal = PortalTestKit.PortalUrl;

    private const string TenantHeader = "X-Tenant-Id";

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string url, string? tenantHeader = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (tenantHeader is not null)
        {
            request.Headers.Add(TenantHeader, tenantHeader);
        }

        return await client.SendAsync(request);
    }

    [Fact]
    [Trait("AC", "AC-29.23")]
    public async Task Each_hs_link_shows_its_own_tenants_documents_and_the_other_tenants_items_are_404()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        using var client = factory.CreateClient();
        var itemsA = (await GetPortalOkAsync(client, a.HsToken)).Items.Select(item => item.Id).ToList();
        var itemsB = (await GetPortalOkAsync(client, b.HsToken)).Items.Select(item => item.Id).ToList();
        Assert.NotEmpty(itemsA);
        Assert.NotEmpty(itemsB);
        Assert.Empty(itemsA.Intersect(itemsB));

        foreach (var foreign in new[] { itemsB[0], Guid.NewGuid() })
        {
            using var content = await client.GetAsync($"{ItemUrl(a.HsToken, foreign)}/content");
            using var acknowledge = await client.PostAsync(ItemUrl(a.HsToken, foreign), null);
            Assert.Equal(HttpStatusCode.NotFound, content.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, acknowledge.StatusCode);
        }

        using var reverse = await client.PostAsync(ItemUrl(b.HsToken, itemsA[0]), null);
        Assert.Equal(HttpStatusCode.NotFound, reverse.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-29.23")]
    public async Task A_candidate_link_cannot_read_the_other_tenants_induction_pdf_and_each_link_opens_its_own_candidate()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        using var client = factory.CreateClient();
        // New candidates: other tests regenerate the links of the shared ones.
        var tokenOfA = await NewCandidateTokenAsync(a, CandidateStatus.Invited);
        var tokenOfB = await NewCandidateTokenAsync(b, CandidateStatus.Invited);
        using var own = await client.GetAsync($"{CandidatePortal}/{tokenOfA}");
        using var other = await client.GetAsync($"{CandidatePortal}/{tokenOfB}");
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);

        Guid foreignVersion;
        using (TenantScopeKit.Working(b.TenantId))
        {
            foreignVersion = await factory.QueryAsync(db => db.HsDocumentVersions.AsNoTracking().Select(version => version.Id).FirstAsync());
        }

        var token = await NewCandidateTokenAsync(a, CandidateStatus.ContractSigned);

        using var foreignPdf = await client.GetAsync($"{CandidatePortal}/{token}/induction/{foreignVersion}/pdf");
        using var randomPdf = await client.GetAsync($"{CandidatePortal}/{token}/induction/{Guid.NewGuid()}/pdf");
        Assert.Equal(HttpStatusCode.NotFound, foreignPdf.StatusCode);
        Assert.Equal(TenantRoutes.WithoutTrace(await randomPdf.Content.ReadAsStringAsync()), TenantRoutes.WithoutTrace(await foreignPdf.Content.ReadAsStringAsync()));
    }

    private async Task<string> NewCandidateTokenAsync(TenantData tenant, CandidateStatus status)
    {
        using var working = TenantScopeKit.Working(tenant.TenantId);
        return (await factory.NewCandidateInAsync(tenant.Admin, status)).Token;
    }

    [Fact]
    [Trait("AC", "AC-29.24")]
    public async Task Rows_written_through_a_link_belong_to_the_links_tenant_and_a_tenant_header_changes_nothing()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        using var client = factory.CreateClient();
        Guid employeeId;
        Guid ackId;
        string hsToken;
        Guid candidateId;
        string candidateToken;
        using (TenantScopeKit.Working(a.TenantId))
        {
            // The employee first: a document that existed at the activation is acknowledged from the start.
            employeeId = (await factory.NewEmployeeAsync(a.Admin)).Id;
            var document = await HsDocumentKit.CreateHsOkAsync(a.Admin);
            await HsDocumentKit.AssignHsOkAsync(a.Admin, document.Id, employeeId);
            ackId = await factory.AckIdAsync(document.Id, employeeId, 1);
            hsToken = await LinkTokenAsync(a.Admin, employeeId);
            (candidateId, candidateToken) = await factory.NewCandidateInAsync(a.Admin, CandidateStatus.Invited);
        }

        // The header names the other tenant on every request: the link wins.
        using var seen = await SendAsync(client, HttpMethod.Get, PortalUrl(hsToken), b.TenantId);
        Assert.Equal(HttpStatusCode.OK, seen.StatusCode);
        using var acknowledged = await SendAsync(client, HttpMethod.Post, ItemUrl(hsToken, ackId), b.TenantId);
        Assert.Equal(HttpStatusCode.OK, acknowledged.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Put, $"{CandidatePortal}/{candidateToken}/identity") { Content = JsonContent.Create(ValidIdentity) };
        request.Headers.Add(TenantHeader, b.TenantId);
        using var saved = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);

        foreach (var (tenant, expected) in new[] { (a.TenantId, 1), (b.TenantId, 0) })
        {
            using var working = TenantScopeKit.Working(tenant);
            // Activation acknowledged the older documents too, so only the presence of the entry is compared.
            Assert.Equal(expected > 0, await factory.QueryAsync(db => db.AuditLogs.AnyAsync(log => log.EntityId == employeeId && log.Action == EmployeeAuditActions.HsAcknowledged)));
            Assert.Equal(expected, await factory.QueryAsync(db => db.AuditLogs.CountAsync(log => log.EntityId == candidateId && log.Action == CandidateAuditActions.StepSaved)));
            Assert.Equal(expected, await factory.QueryAsync(db => db.HsAcknowledgements.CountAsync(row => row.Id == ackId && row.Status == HsAcknowledgementStatus.Acknowledged)));
        }
    }

    [Fact]
    [Trait("AC", "AC-29.25")]
    public async Task An_unknown_link_answers_the_same_404_with_or_without_a_tenant_header_and_names_no_tenant()
    {
        var (_, b) = await factory.TwoTenantsAsync();
        using var client = factory.CreateClient();
        foreach (var url in new[] { $"/api/public/hs/never-issued-{Guid.NewGuid():N}", $"{CandidatePortal}/never-issued-{Guid.NewGuid():N}" })
        {
            using var plain = await SendAsync(client, HttpMethod.Get, url);
            using var withHeader = await SendAsync(client, HttpMethod.Get, url, b.TenantId);
            Assert.Equal(HttpStatusCode.NotFound, plain.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, withHeader.StatusCode);
            var body = TenantRoutes.WithoutTrace(await plain.Content.ReadAsStringAsync());
            Assert.Equal(body, TenantRoutes.WithoutTrace(await withHeader.Content.ReadAsStringAsync()));
            Assert.DoesNotContain(b.TenantId, body, StringComparison.Ordinal);
            Assert.DoesNotContain("tenant", body, StringComparison.OrdinalIgnoreCase);
        }
    }
}
