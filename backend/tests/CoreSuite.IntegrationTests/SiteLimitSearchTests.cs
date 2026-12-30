using CoreSuite.Modules.Hr.Features.Search;

namespace CoreSuite.IntegrationTests;

/// <summary>The global search of a member limited to sites (slice 59, on top of slice 55).</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SiteLimitSearchTests(ApiFactory factory)
{
    // The word every person of the kit's company has in their name.
    private const string Surname = "Doe";

    private static IEnumerable<Guid> Ids(SearchResponse found) => found.Employees!.Items.Select(hit => hit.Id).Order();

    [Fact]
    [Trait("AC", "AC-59.2")]
    public async Task A_limited_member_finds_only_the_people_and_sites_the_lists_show_and_the_numbers_count_only_those()
    {
        var company = await factory.NewSiteCompanyAsync();
        await factory.LimitAsync(company, company.SiteA);
        var seen = company.Seen.Select(person => person.Id).Order().ToList();

        var found = await company.Client.SearchAsync(Surname);

        Assert.Equal(seen, Ids(found));
        Assert.Equal((3, 0), found.Employees.Numbers());
        Assert.Null(found.Candidates);
        Assert.Null(found.ContractTemplates);
        var sites = await company.Client.SearchAsync("Assign");
        Assert.Equal(company.SiteA, Assert.Single(sites.Sites!.Items).Id);
        Assert.Equal((1, 0), sites.Sites.Numbers());
        Assert.Equal((2, 0), (await company.Owner.SearchAsync("Assign")).Sites.Numbers());
        Assert.Equal((1, 0), (await company.Client.SearchAsync("Fire safety")).HsDocuments.Numbers());
        foreach (var person in company.Seen)
        {
            Assert.Equal(person.Id, Assert.Single((await company.Client.SearchAsync(person.Email)).Employees!.Items).Id);
        }

        foreach (var person in company.Unseen)
        {
            var hidden = await company.Client.SearchAsync(person.Email);
            Assert.Empty(hidden.Employees!.Items);
            Assert.Equal((0, 0), hidden.Employees.Numbers());
            Assert.Single((await company.Owner.SearchAsync(person.Email)).Employees!.Items);
        }
    }

    [Fact]
    [Trait("AC", "AC-59.2")]
    public async Task A_limited_member_without_a_site_finds_nobody_and_a_changed_limit_names_a_new_access_version()
    {
        var company = await factory.NewSiteCompanyAsync();
        await factory.LimitAsync(company, company.SiteA);
        async Task<string> VersionAsync()
        {
            using var response = await company.Client.GetAsync(SearchKit.UrlFor(Surname));
            return Assert.Single(response.Headers.GetValues("X-Access-Version"));
        }

        var before = await VersionAsync();
        await factory.LimitAsync(company);
        var found = await company.Client.SearchAsync(Surname);

        Assert.NotEqual(before, await VersionAsync());
        Assert.Equal((0, 0), found.Employees.Numbers());
        Assert.Empty(found.Employees!.Items);
        Assert.Equal((0, 0), (await company.Client.SearchAsync("Assign")).Sites.Numbers());
    }
}
