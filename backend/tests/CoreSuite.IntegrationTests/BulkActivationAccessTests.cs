using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates.ListReadyIds;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;

namespace CoreSuite.IntegrationTests;

/// <summary>Who may use the three requests, and whom "select all ready" names (AC-62.4, 62.17).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class BulkActivationAccessTests(ApiFactory factory)
{
    private static readonly (HttpMethod Method, string Url, bool? ValidateOnly)[] Requests =
    [
        (HttpMethod.Get, BulkActivationKit.ReadyIdsUrl, null),
        (HttpMethod.Post, BulkActivationKit.Url, true),
        (HttpMethod.Post, BulkActivationKit.Url, false),
    ];

    [Fact]
    [Trait("AC", "AC-62.17")]
    public async Task Both_permissions_are_needed_and_a_member_limited_to_sites_is_refused()
    {
        using var company = await factory.CompanyAsync();
        using var working = company.Enter();
        var ids = await factory.SeedReadyAsync(new ReadyPerson("Ann Ready"));
        var supervisor = await factory.CreateMemberAsync(company.Tenant, SystemRole.Admin);
        using var limited = await factory.SignInAsync(supervisor, company.Tenant);
        await factory.WriteLimitAsync(company.Tenant, supervisor.Id, true, []);

        foreach (var (method, url, validateOnly) in Requests)
        {
            var body = validateOnly is { } only ? new { candidateIds = ids, validateOnly = only } : null;
            foreach (var missing in new[] { PermissionKey.CandidatesManage, PermissionKey.SensitiveDataRead })
            {
                using var refused = await company.Admin.SendWithoutAsync(method, url, [missing], body);
                Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
            }

            using var closed = await limited.SendWithoutAsync(method, url, [], body);
            Assert.Equal(HttpStatusCode.Forbidden, closed.StatusCode);
        }

        Assert.Empty(await factory.EmployeesFromAsync(ids));
    }

    [Fact]
    [Trait("AC", "AC-62.4")]
    public async Task The_ids_are_the_ready_people_of_the_list_for_every_filter_and_order()
    {
        using var company = await factory.CompanyAsync();
        using var working = company.Enter();
        await factory.QueryAsync(async db =>
        {
            for (var index = 0; index < 55; index++)
            {
                PagedListSeed.AddApplicant(db, $"{(index % 2 == 0 ? "Kea" : "Tui")} ready {index:D2}", CandidateStatus.ReadyForActivation);
            }

            PagedListSeed.AddApplicant(db, "Kea invited", CandidateStatus.Invited, expired: true);
            PagedListSeed.AddApplicant(db, "Kea review", CandidateStatus.PendingReview);
            return await db.SaveChangesAsync();
        });

        foreach (var filter in new[]
        {
            "", "?tab=InProgress", "?tab=NeedsYou", "?tab=WaitingOnCandidate", "?tab=Finished", "?status=ReadyForActivation",
            "?status=Invited", "?search=kea", "?search=tui&sort=Name", "?sort=Oldest", "?linkExpired=true",
        })
        {
            var rows = await company.Admin.AllCandidatesAsync(filter);
            var ready = rows.Where(row => row.Status == CandidateStatus.ReadyForActivation).Select(row => row.Id).ToArray();

            var selection = (await company.Admin.GetFromJsonAsync<CandidateSelection>(BulkActivationKit.ReadyIdsUrl + filter))!;

            Assert.Equal(ready, selection.Ids);
            Assert.Equal(ready.Length, selection.TotalCount);
        }

        Assert.Equal(55, (await company.Admin.CandidatePageAsync("?tab=Finished")).Counts.ReadyToActivate);
        using var refused = await company.Admin.GetAsync($"{BulkActivationKit.ReadyIdsUrl}?search={new string('a', 255)}");
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }
}
