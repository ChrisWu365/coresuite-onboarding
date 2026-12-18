using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.Modules.Hr.SensitiveViews;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.SensitiveViewKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 41: reading the log (AC-41.14 to AC-41.17).</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SensitiveViewLogTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static async Task<SensitiveViewPage> PageAsync(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SensitiveViewPage>(Json))!;
    }

    /// <summary>Adds entries for a candidate as other members, <paramref name="minutesAgo"/> each, in the default tenant.</summary>
    private Task<int> AddEntriesAsync(Guid candidateId, params int[] minutesAgo) => factory.QueryAsync(async db =>
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var minutes in minutesAgo)
        {
            db.SensitiveViews.Add(SensitiveView.Create(
                Guid.NewGuid(), $"viewer{minutes}@example.com", candidateId, null, true, false, false, "Identity details", null, now.AddMinutes(-minutes)));
        }

        return await db.SaveChangesAsync();
    });

    [Fact]
    [Trait("AC", "AC-41.15")]
    public async Task The_list_is_newest_first_twenty_at_a_time_and_a_cursor_continues_it()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        var id = created.Candidate.Id;
        await AddEntriesAsync(id, Enumerable.Range(1, 25).ToArray());

        var first = await PageAsync(admin, CandidateLog(id));
        var second = await PageAsync(admin, CandidateLog(id, first.Items[^1].Id));

        // 25 added here and the "Personal link" entry of the invitation itself (newest).
        Assert.Equal((20, true), (first.Items.Count, first.HasMore));
        Assert.Equal((6, false), (second.Items.Count, second.HasMore));
        Assert.Equal("Personal link", first.Items[0].Item);
        Assert.Equal(Enumerable.Range(1, 25).Select(minutes => $"viewer{minutes}@example.com"), first.Items.Concat(second.Items).Skip(1).Select(item => item.ViewerEmail));
        Assert.All(first.Items.Concat(second.Items), item => Assert.False(item.AsCandidate));
    }

    [Fact]
    [Trait("AC", "AC-41.15")]
    public async Task Entries_made_at_the_same_moment_keep_one_order_across_pages()
    {
        using var admin = await AdminAsync();
        var id = (await CreateAsync(admin)).Candidate.Id;
        var moment = DateTimeOffset.UtcNow.AddMinutes(-5);
        await factory.QueryAsync(async db =>
        {
            for (var i = 0; i < 3; i++)
            {
                db.SensitiveViews.Add(SensitiveView.Create(Guid.NewGuid(), $"tie{i}@example.com", id, null, true, false, false, "Identity details", null, moment));
            }

            return await db.SaveChangesAsync();
        });

        var all = await PageAsync(admin, CandidateLog(id));
        var one = await PageAsync(admin, CandidateLog(id, all.Items[0].Id));
        var two = await PageAsync(admin, CandidateLog(id, one.Items[0].Id));

        var ties = all.Items.Where(item => item.ViewerEmail.StartsWith("tie", StringComparison.Ordinal)).Select(item => item.Id).ToList();
        Assert.Equal(3, ties.Count);
        Assert.Equal(ties.Order().Reverse(), ties);
        Assert.Equal(all.Items.Skip(1).Select(item => item.Id), one.Items.Select(item => item.Id));
        Assert.Equal(all.Items.Skip(2).Select(item => item.Id), two.Items.Select(item => item.Id));
    }

    [Fact]
    [Trait("AC", "AC-41.15")]
    public async Task A_cursor_that_belongs_to_another_record_gives_an_empty_page()
    {
        using var admin = await AdminAsync();
        var other = (await CreateAsync(admin)).Candidate.Id;
        var mine = (await CreateAsync(admin)).Candidate.Id;
        await AddEntriesAsync(other, 1);
        await AddEntriesAsync(mine, 2);
        var foreign = (await PageAsync(admin, CandidateLog(other))).Items[0].Id;

        var page = await PageAsync(admin, CandidateLog(mine, foreign));

        Assert.Empty(page.Items);
        Assert.False(page.HasMore);
    }

    [Fact]
    [Trait("AC", "AC-41.15")]
    public async Task The_owners_own_views_are_listed_and_a_new_show_is_in_the_next_read()
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);

        using (var shown = await admin.PostAsJsonAsync(CandidatePersonal(worker.CandidateId), new { part = "TaxAndBank" }))
        {
            Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        }

        var latest = (await PageAsync(admin, CandidateLog(worker.CandidateId))).Items[0];

        Assert.Equal((ApiFactory.AdminEmail, true, false, false, "Tax and bank details", null), (latest.ViewerEmail, latest.Personal, latest.Health, latest.Pay, latest.Item, latest.Purpose));
        Assert.True(latest.ViewedAt > DateTimeOffset.UtcNow.AddMinutes(-2));
    }

    [Fact]
    [Trait("AC", "AC-41.16")]
    public async Task The_employees_list_also_holds_the_candidate_records_entries_marked_as_candidate()
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        using (await admin.PostAsJsonAsync(CandidatePay(worker.CandidateId), new { purpose = "Show" }))
        {
        }

        using (await admin.PostAsJsonAsync(EmployeePersonal(worker.EmployeeId), new { part = "PersonalDetails", purpose = "Show" }))
        {
        }

        var employee = await PageAsync(admin, EmployeeLog(worker.EmployeeId));
        var candidate = await PageAsync(admin, CandidateLog(worker.CandidateId));

        Assert.Equal(("Personal details", false), (employee.Items[0].Item, employee.Items[0].AsCandidate));
        Assert.Equal(("Pay rate", true), (employee.Items[1].Item, employee.Items[1].AsCandidate));
        // The candidate's page never lists what was viewed on the employee record.
        Assert.DoesNotContain(candidate.Items, item => item.Item == "Personal details");
    }

    [Fact]
    [Trait("AC", "AC-41.17")]
    public async Task A_record_nobody_viewed_has_an_empty_list_and_an_unknown_record_is_404()
    {
        using var admin = await AdminAsync();
        // Created by a member who does not get the link back, so the invitation itself writes no entry.
        using var invited = await admin.SendWithoutAsync(HttpMethod.Post, CandidatesUrl, [PermissionKey.PayRead],
            new { fullName = "Nobody Viewed", email = UniqueEmail(), positionTitle = "Packer", startDate = FutureStartDate, sendEmail = false });
        var created = (await invited.Content.ReadFromJsonAsync<CoreSuite.Modules.Hr.Features.Candidates.CandidateLinkResponse>())!;

        var empty = await PageAsync(admin, CandidateLog(created.Candidate.Id));
        using var unknownCandidate = await admin.GetAsync(CandidateLog(Guid.NewGuid()));
        using var unknownEmployee = await admin.GetAsync(EmployeeLog(Guid.NewGuid()));

        Assert.Empty(empty.Items);
        Assert.False(empty.HasMore);
        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (unknownCandidate.StatusCode, unknownEmployee.StatusCode));
    }

    [Fact]
    [Trait("AC", "AC-41.14")]
    public async Task Only_an_owner_may_read_the_log_and_the_others_are_refused_before_any_lookup()
    {
        using var owner = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(owner);
        var adminRole = await factory.CreateMemberAsync(DefaultTenant.Id, SystemRole.Admin);
        var memberRole = await factory.CreateMemberAsync(DefaultTenant.Id, SystemRole.Member);
        using var asAdmin = await factory.SignInAsync(adminRole, DefaultTenant.Id);
        using var asMember = await factory.SignInAsync(memberRole, DefaultTenant.Id);

        foreach (var client in new[] { asAdmin, asMember })
        {
            foreach (var url in new[] { CandidateLog(worker.CandidateId), EmployeeLog(worker.EmployeeId), CandidateLog(Guid.NewGuid()), EmployeeLog(Guid.NewGuid()) })
            {
                using var response = await client.GetAsync(url);
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }
        }

        using var allowed = await owner.GetAsync(CandidateLog(worker.CandidateId));
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-41.12")]
    public async Task Another_tenants_owner_cannot_read_the_log_of_a_record_and_sees_only_its_own_entries()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        using (await a.Admin.PostAsJsonAsync(CandidatePay(a.CandidateId), new { purpose = "Show" }))
        {
        }

        using (await b.Admin.PostAsJsonAsync(CandidatePay(b.CandidateId), new { purpose = "Show" }))
        {
        }

        using var foreign = await b.Admin.GetAsync(CandidateLog(a.CandidateId));
        using var unknown = await b.Admin.GetAsync(CandidateLog(Guid.NewGuid()));
        var own = await PageAsync(b.Admin, CandidateLog(b.CandidateId));

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (foreign.StatusCode, unknown.StatusCode));
        Assert.NotEmpty(own.Items);
    }
}
