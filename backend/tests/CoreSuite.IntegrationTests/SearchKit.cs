using System.Text.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Search;
using CoreSuite.Modules.Hr.Sites;

namespace CoreSuite.IntegrationTests;

/// <summary>Calls the global search (slice 59) and seeds one record of each area.</summary>
internal static class SearchKit
{
    public const string Url = "/api/admin/search";

    public static string UrlFor(string text) => $"{Url}?search={Uri.EscapeDataString(text)}";

    public static Task<SearchResponse> SearchAsync(this HttpClient client, string text) =>
        client.ReadAsync<SearchResponse>(UrlFor(text));

    public static void AddSite(HrDbContext db, string name, string address = "", bool active = true)
    {
        var site = new Site(name, address);
        if (!active)
        {
            site.Deactivate();
        }

        db.Sites.Add(site);
    }

    /// <summary>One employee, candidate, site, H&amp;S document and contract template whose name starts with the marker.</summary>
    public static async Task<string> SeedEveryAreaAsync(this ApiFactory factory, string tenant, HttpClient client)
    {
        var marker = $"Zq{Guid.NewGuid():N}"[..10];
        await ContractTemplateKit.CreateOkAsync(client, $"{marker} Agreement");
        await factory.InTenantAsync(tenant, async db =>
        {
            await PagedListSeed.AddPeopleAsync(db, [new Person($"{marker} Worker")]);
            PagedListSeed.AddApplicant(db, $"{marker} Applicant", CandidateStatus.Invited);
            AddSite(db, $"{marker} Yard");
            await DashboardSeed.AddHsDocumentAsync(db, $"{marker} Induction");
            return await db.SaveChangesAsync();
        });
        return marker;
    }

    /// <summary>The raw answer, for what a typed record would not show.</summary>
    public static async Task<JsonDocument> RawSearchAsync(this HttpClient client, string text) =>
        JsonDocument.Parse(await client.GetStringAsync(UrlFor(text)));

    public static string[] Names(this SearchGroup<EmployeeHit>? group) => [.. group!.Items.Select(hit => hit.FullName)];

    public static string[] Names(this SearchGroup<CandidateHit>? group) => [.. group!.Items.Select(hit => hit.FullName)];

    public static string[] Names(this SearchGroup<SiteHit>? group) => [.. group!.Items.Select(hit => hit.Name)];

    public static string[] Names(this SearchGroup<DocumentHit>? group) => [.. group!.Items.Select(hit => hit.Title)];

    public static (int Current, int Past) Numbers<T>(this SearchGroup<T>? group) => (group!.Current, group.Past);
}
