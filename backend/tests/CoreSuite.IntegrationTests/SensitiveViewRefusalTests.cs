using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.Candidates.ShowDetails;
using CoreSuite.Modules.Hr.Features.Employees.ShowPersonalDetails;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static CoreSuite.IntegrationTests.SensitiveViewKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 41: refusals write no entry, a failed entry shows nothing, and the table is append-only and isolated per tenant.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SensitiveViewRefusalTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    /// <summary>Each show route with the permission it needs besides the area's read, and a body that is valid for it.</summary>
    public static TheoryData<string, PermissionKey> Routes => new()
    {
        { "candidate-personal", PermissionKey.SensitiveDataRead },
        { "candidate-health", PermissionKey.HealthRead },
        { "candidate-pay", PermissionKey.PayRead },
        { "employee-personal", PermissionKey.SensitiveDataRead },
    };

    private static (string Url, object? Body) Request(string route, Guid candidateId, Guid employeeId) => route switch
    {
        "candidate-personal" => (CandidatePersonal(candidateId), new { part = "Identity" }),
        "candidate-health" => (CandidateHealth(candidateId), null),
        "candidate-pay" => (CandidatePay(candidateId), new { purpose = "Show" }),
        _ => (EmployeePersonal(employeeId), new { part = "PersonalDetails", purpose = "Show" }),
    };

    [Theory]
    [MemberData(nameof(Routes))]
    [Trait("AC", "AC-41.5")]
    public async Task Without_the_groups_permission_the_answer_is_403_for_a_known_and_an_unknown_record_and_no_entry_is_written(string route, PermissionKey missing)
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        var before = await factory.CountViewsAsync();

        var known = Request(route, worker.CandidateId, worker.EmployeeId);
        var unknown = Request(route, Guid.NewGuid(), Guid.NewGuid());
        using var onKnown = await admin.PostAsync(known.Url, known.Body, missing);
        using var onUnknown = await admin.PostAsync(unknown.Url, unknown.Body, missing);

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (onKnown.StatusCode, onUnknown.StatusCode));
        Assert.Equal(before, await factory.CountViewsAsync());
    }

    [Theory]
    [MemberData(nameof(Routes))]
    [Trait("AC", "AC-41.5")]
    public async Task An_unknown_record_is_404_for_a_member_with_the_permission_and_writes_no_entry(string route, PermissionKey _)
    {
        using var admin = await AdminAsync();
        var before = await factory.CountViewsAsync();

        var unknown = Request(route, Guid.NewGuid(), Guid.NewGuid());
        using var response = await admin.PostAsync(unknown.Url, unknown.Body);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(before, await factory.CountViewsAsync());
    }

    [Fact]
    [Trait("AC", "AC-41.5")]
    public async Task A_member_role_has_no_show_route_and_an_admin_role_has_all_of_them()
    {
        using var owner = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(owner);
        var member = await factory.CreateMemberAsync(DefaultTenant.Id, SystemRole.Member);
        var adminRole = await factory.CreateMemberAsync(DefaultTenant.Id, SystemRole.Admin);
        using var asMember = await factory.SignInAsync(member, DefaultTenant.Id);
        using var asAdmin = await factory.SignInAsync(adminRole, DefaultTenant.Id);

        foreach (var route in new[] { "candidate-personal", "candidate-health", "candidate-pay", "employee-personal" })
        {
            var (url, body) = Request(route, worker.CandidateId, worker.EmployeeId);
            using var denied = await asMember.PostAsync(url, body);
            using var allowed = await asAdmin.PostAsync(url, body);
            Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.OK), (denied.StatusCode, allowed.StatusCode));
        }
    }

    [Fact]
    [Trait("AC", "AC-41.11")]
    public async Task When_the_entry_cannot_be_saved_nothing_is_returned_and_nothing_is_kept()
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        var before = await factory.CountViewsAsync();
        // An email wider than sensitive_views.viewer_email: the database refuses the entry.
        var failing = new FakeUser(Guid.NewGuid().ToString(), new string('a', 400));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.TenantDb();

        await Assert.ThrowsAsync<DbUpdateException>(() => ActivatorUtilities.CreateInstance<ShowCandidatePersonalDetailsHandler>(
            scope.ServiceProvider, db, failing).HandleAsync(worker.CandidateId, new ShowCandidatePersonalDetailsRequest(CandidatePersonalPart.Identity), CancellationToken.None));
        await Assert.ThrowsAsync<DbUpdateException>(() => ActivatorUtilities.CreateInstance<ShowEmployeePersonalDetailsHandler>(
            scope.ServiceProvider, db, failing).HandleAsync(
                worker.EmployeeId, new ShowEmployeePersonalDetailsRequest(EmployeePersonalPart.PersonalDetails, EmployeeViewPurpose.Show), CancellationToken.None));

        await Assert.ThrowsAsync<DbUpdateException>(() => ActivatorUtilities.CreateInstance<ShowCandidateHealthDetailsHandler>(
            scope.ServiceProvider, db, failing).HandleAsync(worker.CandidateId, CancellationToken.None));
        await Assert.ThrowsAsync<DbUpdateException>(() => ActivatorUtilities.CreateInstance<ShowCandidatePayRateHandler>(
            scope.ServiceProvider, db, failing).HandleAsync(worker.CandidateId, new ShowPayRateRequest(PayRatePurpose.Show), CancellationToken.None));

        Assert.Equal(before, await factory.CountViewsAsync());
    }

    [Fact]
    [Trait("AC", "AC-41.13")]
    public async Task The_application_role_can_read_and_add_entries_but_not_change_or_delete_them()
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        using (await admin.PostAsJsonAsync(CandidatePay(worker.CandidateId), new { purpose = "Show" }))
        {
        }

        await using var app = await factory.OpenAppAsync(DefaultTenant.Id);

        Assert.True(await RowSecurityKit.CountAsync(app, "SELECT count(*) FROM hr.sensitive_views") > 0);
        foreach (var statement in new[] { "UPDATE hr.sensitive_views SET item = 'changed'", "DELETE FROM hr.sensitive_views", "TRUNCATE hr.sensitive_views" })
        {
            var refused = await RowSecurityKit.RefusedAsync(app, statement);
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, refused.SqlState);
        }
    }

    [Fact]
    [Trait("AC", "AC-41.12")]
    public async Task A_tenant_reads_and_creates_only_its_own_entries()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        foreach (var tenant in new[] { a, b })
        {
            using var shown = await tenant.Admin.PostAsJsonAsync(CandidatePay(tenant.CandidateId), new { purpose = "Show" });
            Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        }

        await using var owner = await factory.OpenOwnerAsync();
        await using var app = await factory.OpenAppAsync(a.TenantId);
        var own = await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM hr.sensitive_views WHERE tenant_id = @t", ("t", a.TenantId));
        var other = await RowSecurityKit.CountAsync(owner, "SELECT count(*) FROM hr.sensitive_views WHERE tenant_id = @t", ("t", b.TenantId));

        Assert.True(own > 0 && other > 0);
        Assert.Equal(own, await RowSecurityKit.CountAsync(app, "SELECT count(*) FROM hr.sensitive_views"));
        Assert.Equal(0, await RowSecurityKit.CountAsync(app, "SELECT count(*) FROM hr.sensitive_views WHERE tenant_id = @t", ("t", b.TenantId)));
        var refused = await RowSecurityKit.RefusedAsync(app, """
            INSERT INTO hr.sensitive_views (id, tenant_id, viewer_id, viewer_email, candidate_id, personal, health, pay, item, viewed_at)
            VALUES (gen_random_uuid(), @other, gen_random_uuid(), 'x@example.com', @candidate, true, false, false, 'Forged', now())
            """, ("other", b.TenantId), ("candidate", b.CandidateId));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, refused.SqlState);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    [Trait("AC", "AC-41.5")]
    public async Task Another_tenants_owner_gets_404_for_a_record_of_the_first_tenant_and_no_entry_is_written(string route, PermissionKey _)
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var before = await factory.CountViewsAsync();
        var foreign = Request(route, a.CandidateId, a.EmployeeId);

        using var response = await b.Admin.PostAsync(foreign.Url, foreign.Body);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(before, await factory.CountViewsAsync());
    }

    internal sealed class FakeUser(string userId, string? email) : ICurrentUser
    {
        public string? UserId => userId;

        public string? Email => email;
    }
}
