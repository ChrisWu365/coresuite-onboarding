using System.Net.Http.Json;
using System.Net;
using static CoreSuite.IntegrationTests.BulkKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Two requests that name the same rows in opposite order. Both must queue for the lowest id and hold no other row, whatever
/// order they were asked in.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance), Trait("AC", "AC-53.11")]
public class BulkLockOrderTests(ApiFactory factory)
{
    private async Task AssertLocksInIdOrderAsync(
        string table, Guid[] ids, Func<Task<HttpResponseMessage>> first, Func<Task<HttpResponseMessage>> second)
    {
        await using var held = await HeldLocks.TakeSqlAsync(
            factory.OwnerConnectionString, $"SELECT id FROM hr.{table} WHERE id = '{ids[0]}' FOR SHARE");
        var one = first();
        await BlockedRequest.WaitAsync(one, TimeSpan.FromSeconds(2));
        var two = second();
        await BlockedRequest.WaitAsync(two, TimeSpan.FromSeconds(2));
        Assert.False(one.IsCompleted || two.IsCompleted, "A request finished without waiting for the held row.");

        // NOWAIT fails at once when one of the waiting requests already holds the higher row.
        await using (await HeldLocks.TakeSqlAsync(
            factory.OwnerConnectionString, $"SELECT id FROM hr.{table} WHERE id = '{ids[1]}' FOR UPDATE NOWAIT"))
        {
        }

        await held.ReleaseAsync();
        using var answered = await one.WaitAsync(TimeSpan.FromSeconds(30));
        using var alsoAnswered = await two.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (answered.StatusCode, alsoAnswered.StatusCode));
    }

    [Fact]
    public async Task Overlapping_site_assignments_lock_the_people_in_id_order()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        var site = (await company.Admin.NewSiteAsync()).Id;
        var ids = (await factory.PeopleAsync(new Person("One"), new Person("Two"))).Order().ToArray();

        await AssertLocksInIdOrderAsync(
            "employees", ids,
            () => company.Admin.PostAsJsonAsync(SiteUrl, SiteBody(ids, site, false)),
            () => company.Admin.PostAsJsonAsync(SiteUrl, SiteBody([ids[1], ids[0]], site, false)));
    }

    [Fact]
    public async Task Overlapping_document_assignments_lock_the_documents_in_id_order()
    {
        using var company = await factory.CompanyAsync();
        using var companyScope = company.Enter();
        Guid[] documents = [(await CreateHsOkAsync(company.Admin, "Order one")).Id, (await CreateHsOkAsync(company.Admin, "Order two")).Id];
        documents = [.. documents.Order()];
        var people = await factory.PeopleAsync(new Person("One"), new Person("Two"));

        await AssertLocksInIdOrderAsync(
            "hs_documents", documents,
            () => company.Admin.PostAsJsonAsync(DocumentsUrl, DocumentsBody([people[0]], documents, false)),
            () => company.Admin.PostAsJsonAsync(DocumentsUrl, DocumentsBody([people[1]], [documents[1], documents[0]], false)));
    }
}
