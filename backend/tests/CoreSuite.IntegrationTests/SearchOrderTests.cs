using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Search;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 59: the order inside an area, the five rows shown and the numbers beside them.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SearchOrderTests(ApiFactory factory)
{
    private async Task<SearchResponse> SearchSeededAsync(Func<HrDbContext, Task> seed, string text)
    {
        var (tenant, client) = await factory.NewListTenantAsync();
        await factory.InTenantAsync(tenant, async db =>
        {
            await seed(db);
            return await db.SaveChangesAsync();
        });
        return await client.SearchAsync(text);
    }

    [Fact]
    [Trait("AC", "AC-59.7")]
    public async Task A_word_start_comes_first_then_the_name_then_the_position_and_current_before_former_inside_each()
    {
        var found = await SearchSeededAsync(db => PagedListSeed.AddPeopleAsync(db,
        [
            new Person("Aaron Berg", Position: "Polisher"),
            new Person("Zed Polisher", LifecycleStatus.Inactive, Position: "Polisher II"),
            new Person("Abe Colin", LifecycleStatus.Inactive),
            new Person("Oliver Stone"),
            new Person("Li Wei", LifecycleStatus.Inactive),
            new Person("Li Na", LifecycleStatus.OnboardingInProgress),
        ]), "li");

        // "Zed Polisher" matches in the middle of a name too, so it follows the other former name match.
        Assert.Equal(["Li Na", "Li Wei", "Oliver Stone", "Abe Colin", "Zed Polisher"], found.Employees.Names());
        Assert.Equal((3, 3), found.Employees.Numbers());
        Assert.Equal(LifecycleStatus.OnboardingInProgress, found.Employees!.Items[0].LifecycleStatus);
        Assert.Equal(LifecycleStatus.Inactive, found.Employees.Items[1].LifecycleStatus);
    }

    [Fact]
    [Trait("AC", "AC-59.7")]
    public async Task A_position_match_of_a_current_person_stands_below_a_former_name_match()
    {
        var found = await SearchSeededAsync(db => PagedListSeed.AddPeopleAsync(db,
        [
            new Person("Aaron Berg", Position: "Polisher"),
            new Person("Abe Colin", LifecycleStatus.Inactive),
        ]), "li");

        Assert.Equal(["Abe Colin", "Aaron Berg"], found.Employees.Names());
    }

    [Fact]
    [Trait("AC", "AC-59.7")]
    public async Task A_word_starts_after_a_space_hyphen_apostrophe_or_opening_bracket()
    {
        var found = await SearchSeededAsync(db => PagedListSeed.AddPeopleAsync(db,
        [
            new Person("Adeline Vu"), new Person("Sam D’Li"), new Person("Pat O'Li"),
            new Person("Jo (Li) Chen"), new Person("Anne-Li Park"),
        ]), "li");

        Assert.Equal(["Anne-Li Park", "Jo (Li) Chen", "Pat O'Li", "Sam D’Li", "Adeline Vu"], found.Employees.Names());
    }

    [Fact]
    [Trait("AC", "AC-59.7")]
    public async Task Candidates_sites_and_documents_follow_the_same_order_and_carry_their_status()
    {
        var found = await SearchSeededAsync(async db =>
        {
            PagedListSeed.AddApplicant(db, "Li Gone", CandidateStatus.Closed);
            PagedListSeed.AddApplicant(db, "Ben Li", CandidateStatus.Invited);
            PagedListSeed.AddApplicant(db, "Alice Wu", CandidateStatus.Invited);
            PagedListSeed.AddApplicant(db, "Ann Fu", CandidateStatus.Invited, position: "Polisher");
            SearchKit.AddSite(db, "Alpha", "1 Police Street");
            SearchKit.AddSite(db, "Basalt Cliff");
            SearchKit.AddSite(db, "Lime Yard", active: false);
            SearchKit.AddSite(db, "North (Lime)");
            foreach (var (title, active) in new[] { ("Cliff work", true), ("Lifting", false), ("Manual lifting", true) })
            {
                var document = await DashboardSeed.AddHsDocumentAsync(db, title);
                if (!active)
                {
                    document.Deactivate();
                }
            }
        }, "li");

        Assert.Equal(["Ben Li", "Li Gone", "Alice Wu", "Ann Fu"], found.Candidates.Names());
        Assert.Equal((3, 1), found.Candidates.Numbers());
        Assert.Equal(CandidateStatus.Closed, found.Candidates!.Items[1].Status);
        Assert.Equal(["North (Lime)", "Lime Yard", "Basalt Cliff", "Alpha"], found.Sites.Names());
        Assert.Equal((3, 1), found.Sites.Numbers());
        Assert.False(found.Sites!.Items[1].IsActive);
        Assert.Equal(["Manual lifting", "Lifting", "Cliff work"], found.HsDocuments.Names());
        Assert.Equal((2, 1), found.HsDocuments.Numbers());
        Assert.False(found.HsDocuments!.Items[1].IsActive);
    }

    [Fact]
    [Trait("AC", "AC-59.7")]
    public async Task Contract_templates_follow_the_same_order()
    {
        var (tenant, client) = await factory.NewListTenantAsync();
        foreach (var title in new[] { "Cliff crew", "Lime casual", "Part time lime" })
        {
            await ContractTemplateKit.CreateOkAsync(client, title);
        }

        await factory.InTenantAsync(tenant, async db =>
        {
            (await db.ContractTemplates.SingleAsync(template => template.Title == "Lime casual")).Deactivate();
            return await db.SaveChangesAsync();
        });

        var found = await client.SearchAsync("li");

        Assert.Equal(["Part time lime", "Lime casual", "Cliff crew"], found.ContractTemplates.Names());
        Assert.Equal((2, 1), found.ContractTemplates.Numbers());
    }

    [Fact]
    [Trait("AC", "AC-59.8")]
    public async Task Five_results_are_shown_and_the_numbers_equal_what_the_lists_report()
    {
        var (tenant, client) = await factory.NewListTenantAsync();
        await factory.InTenantAsync(tenant, async db =>
        {
            await PagedListSeed.AddPeopleAsync(db,
            [
                .. Enumerable.Range(0, 7).Select(index => new Person($"Kauri {index}")),
                .. Enumerable.Range(0, 3).Select(index => new Person($"Kauri Gone {index}", LifecycleStatus.Inactive)),
                new Person("Somebody Else"),
            ]);
            for (var index = 0; index < 8; index++)
            {
                PagedListSeed.AddApplicant(db, $"Kauri Applicant {index}", index < 6 ? CandidateStatus.Invited : CandidateStatus.Closed);
                SearchKit.AddSite(db, $"Kauri Site {index}");
            }

            return await db.SaveChangesAsync();
        });

        var found = await client.SearchAsync("kauri");
        var employees = (await client.EmployeePageAsync("?search=kauri")).Counts;
        var candidates = (await client.CandidatePageAsync("?search=kauri")).Counts;

        Assert.Equal(["Kauri 0", "Kauri 1", "Kauri 2", "Kauri 3", "Kauri 4"], found.Employees.Names());
        Assert.Equal((7, 3), found.Employees.Numbers());
        Assert.Equal((employees.Current, employees.Inactive), found.Employees.Numbers());
        Assert.Equal((candidates.InProgress, candidates.Finished), found.Candidates.Numbers());
        // Two closed applicants and the ten employees, who each came from a candidate.
        Assert.Equal((6, 12), found.Candidates.Numbers());
        Assert.Equal(5, found.Candidates!.Items.Count);
        Assert.Equal(5, found.Sites!.Items.Count);
        Assert.Equal((8, 0), found.Sites.Numbers());
    }
}
