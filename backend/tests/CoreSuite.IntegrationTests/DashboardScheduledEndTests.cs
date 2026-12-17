using CoreSuite.Modules.Hr.Features.Dashboard.Overview;
using static CoreSuite.IntegrationTests.DashboardSeed;

namespace CoreSuite.IntegrationTests;

/// <summary>The dashboard counts an assignment with a scheduled end as active through its end date and as ended from the day after.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DashboardScheduledEndTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-26.10")]
    [Trait("AC", "AC-26.11")]
    public async Task Headcount_and_the_unassigned_list_follow_the_derived_active_rule()
    {
        var today = EmployeeSiteKit.NzToday();
        var overview = await factory.InEmptyDatabaseAsync(async db =>
        {
            var site = AddSite(db, "Alpha");
            var endsToday = await AddActiveEmployeeAsync(db, "Ends-today");
            var endsNextWeek = await AddActiveEmployeeAsync(db, "Ends-next-week");
            var lapsed = await AddActiveEmployeeAsync(db, "Lapsed");
            foreach (var employee in new[] { endsToday, endsNextWeek, lapsed })
            {
                Assign(db, employee, site);
            }

            // End(date, today) leaves the row open while the date is not before "today"; the lapsed one is scheduled as of
            // its own day and read a day later, which is the stored state once a scheduled end has passed.
            db.EmployeeSites.Local.Single(row => row.EmployeeId == endsToday.Id).End(today, today);
            db.EmployeeSites.Local.Single(row => row.EmployeeId == endsNextWeek.Id).End(today.AddDays(7), today);
            db.EmployeeSites.Local.Single(row => row.EmployeeId == lapsed.Id).End(today.AddDays(-1), today.AddDays(-1));
            await db.SaveChangesAsync();
            return await new DashboardOverviewHandler(db, FakeMember.All).HandleAsync(CancellationToken.None);
        });

        Assert.Equal(("Alpha", 2), (overview.Sites.Single().SiteName, overview.Sites.Single().Headcount));
        Assert.Equal(["Lapsed"], overview.Unassigned.Select(person => person.FullName));
        Assert.Equal(1, overview.Workforce.NotAssigned);
        Assert.Equal(1, overview.Workforce.ActiveSites);
    }
}
