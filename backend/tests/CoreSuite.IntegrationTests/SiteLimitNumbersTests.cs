using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.IntegrationTests;

/// <summary>The files and the numbers of a limited member (slice 55), against what the whole company has.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SiteLimitNumbersTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-55.14")]
    public async Task A_file_of_a_person_answers_like_an_unknown_one_and_a_file_of_an_hs_document_opens()
    {
        var company = await factory.NewSiteCompanyAsync();
        await factory.LimitAsync(company, company.SiteA);
        var unknown = await AnswerAsync(company.Client, Guid.NewGuid());
        Assert.StartsWith("403 ", unknown, StringComparison.Ordinal);

        foreach (var person in new[] { company.Other, company.Own })
        {
            var file = await factory.OwnerQueryAsync(db => db.Database.SqlQuery<Guid>($"""
                SELECT d.id AS "Value" FROM hr.documents AS d JOIN hr.employees AS e
                    ON d.employee_id = e.id OR d.candidate_id = e.candidate_id
                WHERE e.id = {person.Id} ORDER BY d.id LIMIT 1
                """).SingleAsync());
            using var owner = await company.Owner.GetAsync($"/api/admin/documents/{file}/content");
            Assert.Equal(HttpStatusCode.OK, owner.StatusCode);
            Assert.Equal(unknown, await AnswerAsync(company.Client, file));
        }

        var hs = await HsDocumentKit.GetDetailAsync(company.Owner, company.HsDocumentId);
        using var open = await company.Client.GetAsync($"/api/admin/documents/{hs.Document.CurrentDocument.Id}/content");
        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-55.13")]
    public async Task The_numbers_count_only_own_people()
    {
        var company = await factory.NewSiteCompanyAsync();
        using var working = TenantScopeKit.Working(company.TenantId);
        // Signed: one own and one other. Pending: one own and one other.
        await HsDocumentKit.AssignHsOkAsync(company.Owner, company.HsDocumentId, company.Both.Id, company.Nowhere.Id);
        foreach (var person in new[] { company.Own, company.Other })
        {
            await factory.AcknowledgeAsync(await factory.AckIdAsync(company.HsDocumentId, person.Id, 1));
        }

        await factory.LimitAsync(company, company.SiteA);

        Assert.Equal((2, 2), await HsNumbersAsync(company.Owner, company.HsDocumentId));
        Assert.Equal((1, 1), await HsNumbersAsync(company.Client, company.HsDocumentId));
        var overview = await JsonAsync(company.Client, "/api/admin/dashboard/overview");
        Assert.Equal(3, overview.GetProperty("workforce").GetProperty("active").GetInt32());
        Assert.Equal(6, (await JsonAsync(company.Owner, "/api/admin/dashboard/overview")).GetProperty("workforce").GetProperty("active").GetInt32());
        var site = Assert.Single(overview.GetProperty("sites").EnumerateArray());
        Assert.Equal(company.SiteA, site.GetProperty("siteId").GetGuid());
        // Own, Both and Planned: the company has two sites with people, the supervisor learns of one.
        Assert.Equal(3, site.GetProperty("headcount").GetInt32());
        Assert.Equal(2, (await JsonAsync(company.Owner, "/api/admin/dashboard/overview")).GetProperty("sites").GetArrayLength());
    }

    private static async Task<(int Pending, int Acknowledged)> HsNumbersAsync(HttpClient client, Guid id)
    {
        var document = (await HsDocumentKit.GetDetailAsync(client, id)).Document;
        return (document.PendingCount, document.AcknowledgedCount);
    }

    private static async Task<JsonElement> JsonAsync(HttpClient client, string url) =>
        JsonDocument.Parse(await client.GetStringAsync(url)).RootElement;

    private static async Task<string> AnswerAsync(HttpClient client, Guid id)
    {
        using var response = await client.GetAsync($"/api/admin/documents/{id}/content");
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var parts = body.EnumerateObject().Where(property => property.Name != "traceId").Select(property => $"{property.Name}={property.Value}");
        return $"{(int)response.StatusCode} {string.Join(';', parts)}";
    }
}
