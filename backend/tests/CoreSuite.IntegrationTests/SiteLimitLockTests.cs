using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Tenancy;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Deactivating a site ends assignments without locking the people, so the assignments are what is locked (AC-55.28).</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SiteLimitLockTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-55.28")]
    public async Task An_assigning_supervisor_waits_for_assignments_being_ended_and_then_does_not_know_the_people()
    {
        var company = await factory.NewSiteCompanyAsync();
        await factory.LimitAsync(company, company.SiteA);
        using var working = TenantScopeKit.Working(company.TenantId);

        using var response = await factory.SendWhileHeldAsync(
            db => db.Database.ExecuteSqlAsync(
                $"UPDATE hr.employee_sites SET is_active = false, end_date = start_date WHERE tenant_id = {db.RequiredTenantId()} AND site_id = {company.SiteA}"),
            () => company.Client.PostAsJsonAsync(
                $"/api/admin/hs-documents/{company.HsDocumentId}/assignments", new { employeeIds = new[] { company.Both.Id, company.Planned.Id } }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        // The same answer as for ids that never existed, and nothing was written.
        using var unknown = await company.Client.PostAsJsonAsync(
            $"/api/admin/hs-documents/{company.HsDocumentId}/assignments", new { employeeIds = new[] { Guid.NewGuid(), Guid.NewGuid() } });
        Assert.Equal(await ReasonAsync(unknown), await ReasonAsync(response));
        var written = await factory.OwnerQueryAsync(db => db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM hr.hs_acknowledgements
            WHERE hs_document_id = {company.HsDocumentId} AND employee_id = ANY({new[] { company.Both.Id, company.Planned.Id }})
            """).SingleAsync());
        Assert.Equal(0, written);
    }

    private static async Task<string> ReasonAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return $"{problem.RootElement.GetProperty("title")} {problem.RootElement.GetProperty("errors")}";
    }

    [Theory]
    [Trait("AC", "AC-55.28")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_person_who_joins_the_site_while_a_bulk_action_waits_is_as_unknown(bool documents)
    {
        var company = await factory.NewSiteCompanyAsync();
        await factory.LimitAsync(company, company.SiteA);
        using var working = TenantScopeKit.Working(company.TenantId);
        Guid[] ids = [company.Own.Id, company.Other.Id];

        // The request waits for the held assignment of its own person; the other one moves to its site in the same commit, so
        // the statement that locks does not see them and every later statement does.
        using var response = await factory.SendWhileHeldAsync(
            async db =>
            {
                await db.Database.ExecuteSqlAsync(
                    $"UPDATE hr.employee_sites SET role_at_site = role_at_site WHERE tenant_id = {db.RequiredTenantId()} AND employee_id = {company.Own.Id}");
                await db.Database.ExecuteSqlAsync(
                    $"UPDATE hr.employee_sites SET site_id = {company.SiteA} WHERE tenant_id = {db.RequiredTenantId()} AND employee_id = {company.Other.Id}");
            },
            () => documents
                ? company.Client.PostAsJsonAsync(BulkKit.DocumentsUrl, BulkKit.DocumentsBody(ids, [company.HsDocumentId], false))
                : company.Client.PostAsJsonAsync(BulkKit.LinksUrl, BulkKit.LinksBody(ids, false)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<BulkResult>())!;
        Assert.Equal(BulkOutcome.NotFound, result.People.Single(person => person.EmployeeId == company.Other.Id).Outcome);
        Assert.NotEqual(BulkOutcome.NotFound, result.People.Single(person => person.EmployeeId == company.Own.Id).Outcome);
    }

    [Fact]
    [Trait("AC", "AC-55.28")]
    public async Task Deactivating_a_site_locks_the_assignments_in_id_order()
    {
        var company = await factory.NewSiteCompanyAsync();
        // The assignment with the lowest id is stored last, so reading order and id order differ.
        var lowest = new Guid("00000000-0000-7000-8000-000000000001");
        var rows = await factory.OwnerQueryAsync(async db =>
        {
            var ids = await db.Database.SqlQuery<Guid>($"""
                SELECT id AS "Value" FROM hr.employee_sites WHERE site_id = {company.SiteA} AND is_active ORDER BY id
                """).ToListAsync();
            await db.Database.ExecuteSqlAsync($"UPDATE hr.employee_sites SET id = {lowest} WHERE id = {ids[^1]}");
            return ids;
        });
        await using var first = await factory.OpenAppAsync(company.TenantId);
        await using var transaction = await first.BeginTransactionAsync();
        await RowSecurityKit.ExecuteAsync(first, "SELECT id FROM hr.employee_sites WHERE id = @id FOR SHARE", ("id", lowest));

        var deactivate = SetActiveAsync(company.Owner, company.SiteA, false, endActiveAssignments: true);
        await BlockedRequest.WaitAsync(deactivate, TimeSpan.FromSeconds(2));
        Assert.False(deactivate.IsCompleted, "The deactivation did not wait for the assignment that is held.");
        // Waiting on the lowest id it holds no other one; locking in any other order this is a deadlock.
        await RowSecurityKit.ExecuteAsync(first, "SELECT id FROM hr.employee_sites WHERE id = @id FOR SHARE", ("id", rows[0]));
        await transaction.CommitAsync();

        using var response = await deactivate.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
