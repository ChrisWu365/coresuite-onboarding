using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 52: pages, search, order, tabs and counts of the candidate list.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateListTests(ApiFactory factory)
{
    private async Task<(string Tenant, HttpClient Client)> SeedAsync(Action<HrDbContext> seed)
    {
        var (tenant, client) = await factory.NewListTenantAsync();
        await factory.InTenantAsync(tenant, db =>
        {
            seed(db);
            return db.SaveChangesAsync();
        });
        return (tenant, client);
    }

    private static void Add(HrDbContext db, string name, CandidateStatus status = CandidateStatus.Invited, bool expired = false) =>
        PagedListSeed.AddApplicant(db, name, status, expired);

    private static string[] Names(IEnumerable<CandidateSummary> rows) => [.. rows.Select(row => row.FullName)];

    private static string Query(string text) => $"?search={Uri.EscapeDataString(text)}";

    [Fact]
    [Trait("AC", "AC-52.1")]
    [Trait("AC", "AC-52.3")]
    [Trait("AC", "AC-52.8")]
    public async Task Pages_of_50_hold_every_candidate_once_also_when_all_were_created_at_the_same_instant()
    {
        var (tenant, client) = await SeedAsync(db =>
        {
            for (var index = 0; index < 53; index++)
            {
                Add(db, "Same Name");
            }
        });
        var instant = DateTimeOffset.UtcNow.AddDays(-1);
        await factory.InTenantAsync(tenant, db => db.Candidates.ExecuteUpdateAsync(set => set.SetProperty(row => row.CreatedAt, instant)));
        var ids = await factory.InTenantAsync(tenant, db => db.Candidates.Select(row => row.Id).ToListAsync());

        foreach (var sort in new[] { "Newest", "Oldest", "Name" })
        {
            var first = await client.CandidatePageAsync($"?sort={sort}");
            var second = await client.CandidatePageAsync($"?sort={sort}&page=2");
            Assert.Equal((50, 53, 1, 50), (first.Items.Count, first.TotalCount, first.Page, first.PageSize));
            Assert.Equal((3, 53, 2), (second.Items.Count, second.TotalCount, second.Page));
            var expected = sort == "Newest" ? ids.OrderDescending() : ids.Order();
            Assert.Equal(expected, first.Items.Concat(second.Items).Select(row => row.Id));
        }

        var past = await client.CandidatePageAsync("?page=3");
        Assert.Equal((0, 53, 53), (past.Items.Count, past.TotalCount, past.Counts.InProgress));
    }

    [Fact]
    [Trait("AC", "AC-52.4")]
    [Trait("AC", "AC-52.5")]
    public async Task Search_matches_name_position_or_a_whole_email_address()
    {
        var email = $"quietkiwi-{Guid.NewGuid():N}@example.com";
        var (_, client) = await SeedAsync(db =>
        {
            Add(db, "Hēmi Ngata");
            PagedListSeed.AddApplicant(db, "Aroha Smith", CandidateStatus.Invited, position: "Forklift Driver");
            PagedListSeed.AddApplicant(db, "Mail Person", CandidateStatus.Closed, email: email);
            Add(db, "Ten % Off_\\");
        });

        async Task Finds(string text, params string[] names) =>
            Assert.Equal(names.Order(), Names(await client.AllCandidatesAsync(Query(text))).Order());

        await Finds("  NGATA ", "Hēmi Ngata");
        await Finds("hĒmi", "Hēmi Ngata");
        await Finds("Hemi");
        await Finds("forklift", "Aroha Smith");
        await Finds("%", "Ten % Off_\\");
        await Finds("_\\", "Ten % Off_\\");
        await Finds($" {email.ToUpperInvariant()} ", "Mail Person");
        await Finds(email[..^4]);
        await Finds("@example.com");
    }

    [Fact]
    [Trait("AC", "AC-52.8")]
    [Trait("AC", "AC-03.1")]
    public async Task The_orders_are_newest_by_default_oldest_and_name_with_macrons_beside_plain_letters()
    {
        var (tenant, client) = await factory.NewListTenantAsync();
        var index = 0;
        foreach (var name in "bravo Āwhina alpha Awa".Split(' '))
        {
            var id = await factory.InTenantAsync(tenant, async db =>
            {
                var candidate = PagedListSeed.AddApplicant(db, name, CandidateStatus.Invited);
                await db.SaveChangesAsync();
                return candidate.Id;
            });
            var created = DateTimeOffset.UtcNow.AddDays(-10).AddMinutes(index++);
            await factory.InTenantAsync(tenant, db => db.Candidates.Where(row => row.Id == id)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.CreatedAt, created)));
        }

        Assert.Equal(["Awa", "alpha", "Āwhina", "bravo"], Names(await client.AllCandidatesAsync()));
        Assert.Equal(["bravo", "Āwhina", "alpha", "Awa"], Names(await client.AllCandidatesAsync("?sort=Oldest")));
        Assert.Equal(["alpha", "Awa", "Āwhina", "bravo"], Names(await client.AllCandidatesAsync("?sort=name")));
    }

    [Fact]
    [Trait("AC", "AC-52.7")]
    [Trait("AC", "AC-52.9")]
    public async Task Every_count_is_the_total_of_its_tab_under_the_same_search_and_named_filter()
    {
        var (_, client) = await SeedAsync(db =>
        {
            foreach (var prefix in "Kea Tui".Split(' '))
            {
                Add(db, $"{prefix} invited");
                Add(db, $"{prefix} invited expired", expired: true);
                Add(db, $"{prefix} review", CandidateStatus.PendingReview);
                Add(db, $"{prefix} ready", CandidateStatus.ReadyForActivation);
                Add(db, $"{prefix} contract", CandidateStatus.ContractReady);
                Add(db, $"{prefix} closed", CandidateStatus.Closed, expired: true);
            }

            Add(db, "Kea extra");
        });

        var all = await client.CandidatePageAsync();
        Assert.Equal((new CandidateCounts(11, 6, 5, 2, 2), 13), (all.Counts, all.TotalCount));

        foreach (var filter in new[] { "", "&search=kea", "&linkExpired=true", "&search=tui&linkExpired=true&sort=Name" })
        {
            var rows = await client.AllCandidatesAsync($"?sort=Newest{filter}");
            var needs = rows.Count(row => row.Stage == CandidateStage.NeedsYou);
            var waiting = rows.Count(row => row.Stage == CandidateStage.WaitingOnCandidate);
            var finished = rows.Count(row => row.Stage == CandidateStage.Finished);
            var ready = rows.Count(row => row.Status == CandidateStatus.ReadyForActivation);
            var expected = new CandidateCounts(needs + waiting, needs, waiting, finished, ready);
            Assert.Equal(expected, (await client.CandidatePageAsync($"?page=9{filter}")).Counts);

            foreach (var (tab, count) in new[]
            {
                (CandidateTab.InProgress, needs + waiting), (CandidateTab.NeedsYou, needs),
                (CandidateTab.WaitingOnCandidate, waiting), (CandidateTab.Finished, finished),
            })
            {
                var page = await client.CandidatePageAsync($"?tab={tab}{filter}");
                Assert.Equal((expected, count, count), (page.Counts, page.TotalCount, page.Items.Count));
                Assert.All(page.Items, row => Assert.True(tab == CandidateTab.InProgress
                    ? row.Stage != CandidateStage.Finished
                    : row.Stage.ToString() == tab.ToString()));
            }

            var invited = await client.CandidatePageAsync($"?status=Invited{filter}");
            Assert.Equal((expected, rows.Count(row => row.Status == CandidateStatus.Invited)), (invited.Counts, invited.TotalCount));
            var both = await client.CandidatePageAsync($"?status=Invited&tab=NeedsYou{filter}");
            Assert.Equal(rows.Count(row => row.Status == CandidateStatus.Invited && row.Stage == CandidateStage.NeedsYou), both.TotalCount);
        }

        Assert.Equal(["Kea invited expired", "Tui invited expired"], Names(await client.AllCandidatesAsync("?linkExpired=true&sort=Name")));
    }
}
