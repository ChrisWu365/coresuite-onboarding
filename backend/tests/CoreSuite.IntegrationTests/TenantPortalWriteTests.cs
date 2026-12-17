using System.Net;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.InductionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.SigningKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What a portal link writes belongs to the tenant of the link, whatever the request says about tenants (AC-29.24).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantPortalWriteTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-29.24")]
    public async Task A_whole_journey_through_a_link_writes_every_row_in_the_links_tenant_whatever_tenant_header_is_sent()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        // One candidate of B, who needs an induction of its own.
        using (TenantScopeKit.Working(b.TenantId))
        {
            await MandatoryDocumentAsync(b.Admin, NewTitle());
        }

        var created = await CreateAsync(b.Admin);
        var (id, token) = (created.Candidate.Id, TokenOf(created));
        // Every request of the journey names tenant A in the header.
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-Id", a.TenantId);
        await CompleteWizardAsync(client, token);
        using var submitted = await PostSubmitAsync(client, token);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        string legalName;
        using (TenantScopeKit.Working(b.TenantId))
        {
            legalName = await factory.LegalNameAsync(id);
        }

        using var signed = await client.PostSignAsync(token, Typed(legalName));
        Assert.Equal(HttpStatusCode.OK, signed.StatusCode);
        using (TenantScopeKit.Working(b.TenantId))
        {
            await factory.CompleteAllAsync(client, token);
        }

        using var inducted = await client.PostSignInductionAsync(token, TypedDeclaration(legalName));
        Assert.Equal(HttpStatusCode.OK, inducted.StatusCode);

        var written = new (string Table, List<string> Tenants)[]
        {
            ("documents", await TenantsAsync(db => db.Database.SqlQuery<string>($"""SELECT DISTINCT tenant_id AS "Value" FROM hr.documents WHERE candidate_id = {id}"""))),
            ("contract_signatures", await TenantsAsync(db => db.Database.SqlQuery<string>($"""SELECT DISTINCT tenant_id AS "Value" FROM hr.contract_signatures WHERE candidate_id = {id}"""))),
            ("hs_inductions", await TenantsAsync(db => db.Database.SqlQuery<string>($"""SELECT DISTINCT tenant_id AS "Value" FROM hr.hs_inductions WHERE candidate_id = {id}"""))),
            ("audit_logs", await TenantsAsync(db => db.Database.SqlQuery<string>($"""SELECT DISTINCT tenant_id AS "Value" FROM hr.audit_logs WHERE entity_id = {id}"""))),
            ("email_outbox", await TenantsAsync(db => db.Database.SqlQuery<string>($"""SELECT DISTINCT tenant_id AS "Value" FROM hr.email_outbox WHERE candidate_id = {id}"""))),
        };
        foreach (var (table, tenants) in written)
        {
            // Rows exist (an empty list would pass for the wrong reason) and all of them are B's.
            Assert.True(tenants.Count > 0, $"{table} holds no row of the candidate.");
            Assert.True(tenants.SequenceEqual([b.TenantId]), $"{table} holds rows of {string.Join(", ", tenants)}, expected only {b.TenantId}.");
        }

        // The completion email is B's job: B's worker turn sends it, A's has nothing to do with it.
        await factory.DrainOutboxAsync();
    }

    private Task<List<string>> TenantsAsync(Func<CoreSuite.Modules.Hr.HrDbContext, IQueryable<string>> query) =>
        factory.OwnerQueryAsync(db => query(db).ToListAsync());
}
