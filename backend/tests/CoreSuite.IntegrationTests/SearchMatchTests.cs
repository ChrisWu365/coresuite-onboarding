using Microsoft.EntityFrameworkCore;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 59: what the search matches, what it refuses and what an answer holds.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SearchMatchTests(ApiFactory factory)
{
    private static readonly string[] Titles = ["Site 100%", "Site 100x", "Lot a_b", "Lot aXb", @"Bay c\d", "Bay cd"];

    [Fact]
    [Trait("AC", "AC-59.5")]
    public async Task A_part_of_a_name_position_address_or_title_matches_ignoring_case_and_keeping_macrons()
    {
        var (tenant, client) = await factory.NewListTenantAsync();
        await ContractTemplateKit.CreateOkAsync(client, "Casual Wharenui Agreement");
        await factory.InTenantAsync(tenant, async db =>
        {
            await PagedListSeed.AddPeopleAsync(db, [new Person("Tāne Māhuta", Position: "Glazier")]);
            PagedListSeed.AddApplicant(db, "Rewi Alley", Modules.Hr.Candidates.CandidateStatus.Invited, position: "Scaffolder");
            SearchKit.AddSite(db, "Depot", "12 Kauri Road");
            await DashboardSeed.AddHsDocumentAsync(db, "Working at height");
            return await db.SaveChangesAsync();
        });

        Assert.Equal(["Tāne Māhuta"], (await client.SearchAsync("MĀHU")).Employees.Names());
        Assert.Empty((await client.SearchAsync("mahu")).Employees!.Items);
        Assert.Equal(["Tāne Māhuta"], (await client.SearchAsync("  lazie ")).Employees.Names());
        Assert.Equal(["Rewi Alley"], (await client.SearchAsync("WI AL")).Candidates.Names());
        Assert.Equal(["Rewi Alley"], (await client.SearchAsync("caffold")).Candidates.Names());
        Assert.Equal(["Depot"], (await client.SearchAsync("epo")).Sites.Names());
        Assert.Equal(["Depot"], (await client.SearchAsync("kauri")).Sites.Names());
        Assert.Equal(["Working at height"], (await client.SearchAsync("AT HEI")).HsDocuments.Names());
        Assert.Equal(["Casual Wharenui Agreement"], (await client.SearchAsync("wharen")).ContractTemplates.Names());
    }

    [Fact]
    [Trait("AC", "AC-59.5")]
    public async Task Percent_underscore_and_backslash_are_ordinary_characters()
    {
        var (tenant, client) = await factory.NewListTenantAsync();
        await factory.InTenantAsync(tenant, async db =>
        {
            await PagedListSeed.AddPeopleAsync(db,
            [
                new Person("Ann 100% Sure"), new Person("Ann 100x Sure"), new Person("Bob under_score"),
                new Person("Bob underXscore"), new Person(@"Cy back\slash"), new Person("Cy backslash"),
            ]);
            foreach (var name in Titles)
            {
                SearchKit.AddSite(db, name);
                await DashboardSeed.AddHsDocumentAsync(db, name);
            }

            return await db.SaveChangesAsync();
        });

        Assert.Equal(["Ann 100% Sure"], (await client.SearchAsync("0%")).Employees.Names());
        Assert.Equal(["Bob under_score"], (await client.SearchAsync("r_s")).Employees.Names());
        Assert.Equal([@"Cy back\slash"], (await client.SearchAsync(@"k\s")).Employees.Names());
        foreach (var (text, name) in new[] { ("0%", "Site 100%"), ("a_", "Lot a_b"), (@"c\", @"Bay c\d") })
        {
            var found = await client.SearchAsync(text);
            Assert.Equal([name], found.Sites.Names());
            Assert.Equal([name], found.HsDocuments.Names());
        }
    }

    [Fact]
    [Trait("AC", "AC-59.5")]
    public async Task A_whole_email_address_finds_the_person_and_a_part_of_it_nobody()
    {
        var (tenant, client) = await factory.NewListTenantAsync();
        var mail = $"qx{Guid.NewGuid():N}@example.com";
        var other = $"ap{Guid.NewGuid():N}@example.com";
        await factory.InTenantAsync(tenant, async db =>
        {
            await PagedListSeed.AddPeopleAsync(db, [new Person("Mailed Worker", Email: mail)]);
            PagedListSeed.AddApplicant(db, "Mailed Applicant", Modules.Hr.Candidates.CandidateStatus.Invited, email: other);
            return await db.SaveChangesAsync();
        });

        var worker = await client.SearchAsync($"  {mail.ToUpperInvariant()} ");
        Assert.Equal(["Mailed Worker"], worker.Employees.Names());
        Assert.Equal((1, 0), worker.Employees.Numbers());
        Assert.Equal(["Mailed Applicant"], (await client.SearchAsync(other)).Candidates.Names());
        foreach (var part in new[] { mail[..20], "@example.com" })
        {
            var found = await client.SearchAsync(part);
            Assert.Empty(found.Employees!.Items);
            Assert.Empty(found.Candidates!.Items);
        }
    }

    [Fact]
    [Trait("AC", "AC-59.6")]
    public async Task Too_short_too_long_and_NUL_texts_are_refused_under_search()
    {
        var (_, client) = await factory.NewListTenantAsync();
        string[] refused =
        [
            SearchKit.Url, SearchKit.UrlFor(""), SearchKit.UrlFor("a"), SearchKit.UrlFor("   "), SearchKit.UrlFor("  a  "),
            SearchKit.UrlFor(new string('a', 255)), $"{SearchKit.Url}?search=ab%00",
        ];

        foreach (var url in refused)
        {
            Assert.Equal(["search"], await client.RejectedFieldsAsync(url));
        }

        foreach (var text in new[] { "ab", " ab ", new string('a', 254) })
        {
            Assert.Empty((await client.SearchAsync(text)).Employees!.Items);
        }
    }

    [Fact]
    [Trait("AC", "AC-59.3")]
    public async Task An_answer_holds_only_what_the_lists_show_and_the_search_writes_no_record_of_itself()
    {
        var (tenant, client) = await factory.NewListTenantAsync();
        var marker = await factory.SeedEveryAreaAsync(tenant, client);
        Task<(int, int)> RecordsAsync() => factory.InTenantAsync(tenant,
            async db => (await db.SensitiveViews.CountAsync(), await db.AuditLogs.CountAsync()));
        var before = await RecordsAsync();

        using var found = await client.RawSearchAsync(marker);

        string[] Fields(string group) => [.. found.RootElement.GetProperty(group).GetProperty("items")[0].EnumerateObject().Select(field => field.Name)];
        Assert.Equal(["id", "fullName", "positionTitle", "lifecycleStatus"], Fields("employees"));
        Assert.Equal(["id", "fullName", "positionTitle", "status"], Fields("candidates"));
        Assert.Equal(["id", "name", "address", "isActive"], Fields("sites"));
        Assert.Equal(["id", "title", "isActive"], Fields("hsDocuments"));
        Assert.Equal(["id", "title", "isActive"], Fields("contractTemplates"));
        Assert.Equal("Active", found.RootElement.GetProperty("employees").GetProperty("items")[0].GetProperty("lifecycleStatus").GetString());
        Assert.Equal(before, await RecordsAsync());
    }
}
