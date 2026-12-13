using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.HsDocuments.AssignHsDocument;
using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Assigning the current version of an H&amp;S document to employees.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HsAssignTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-05.6")]
    [Trait("AC", "AC-05.5")]
    public async Task Assigning_creates_one_pending_row_per_employee_for_the_current_version_and_audits_each()
    {
        using var admin = await AdminAsync();
        var first = await factory.NewEmployeeAsync(admin);
        var second = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        var before = DateTimeOffset.UtcNow.AddSeconds(-5);

        var result = await AssignHsOkAsync(admin, document.Id, first.Id, second.Id);

        Assert.Equal(new AssignHsDocumentResponse(1, 2, 0, 2), result);
        var rows = await factory.AcksOfDocumentAsync(document.Id);
        Assert.Equal(2, rows.Count);
        Assert.All(rows, row =>
        {
            Assert.Equal((HsAcknowledgementStatus.Pending, 1), (row.Status, row.DocumentVersion));
            Assert.Null(row.AcknowledgedAt);
            Assert.InRange(row.AssignedAt, before, DateTimeOffset.UtcNow.AddSeconds(5));
            Assert.Equal(TimeSpan.Zero, row.AssignedAt.Offset);
        });
        Assert.Equal(new[] { first.Id, second.Id }.Order(), rows.Select(row => row.EmployeeId).Order());
        foreach (var employee in new[] { first, second })
        {
            var audit = Assert.Single(await factory.HsAssignedAuditAsync(employee.Id));
            Assert.Equal($"{document.Id} v1", audit.Reason);
            Assert.Equal(AuditLog.EmployeeEntity, audit.EntityType);
        }
    }

    [Fact]
    [Trait("AC", "AC-05.7")]
    public async Task Assigning_again_creates_no_duplicate_and_counts_the_existing_rows()
    {
        using var admin = await AdminAsync();
        var first = await factory.NewEmployeeAsync(admin);
        var second = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, first.Id);

        var result = await AssignHsOkAsync(admin, document.Id, first.Id, second.Id);

        Assert.Equal(new AssignHsDocumentResponse(1, 1, 1, 1), result);
        Assert.Equal(2, (await factory.AcksOfDocumentAsync(document.Id)).Count);
        Assert.Single(await factory.HsAssignedAuditAsync(first.Id));
        Assert.Equal(new AssignHsDocumentResponse(1, 0, 2, 0), await AssignHsOkAsync(admin, document.Id, first.Id, second.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.7")]
    public async Task Duplicate_ids_in_one_request_are_assigned_once()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);

        var result = await AssignHsOkAsync(admin, document.Id, employee.Id, employee.Id);

        Assert.Equal(new AssignHsDocumentResponse(1, 1, 0, 1), result);
        Assert.Single(await factory.AcksOfDocumentAsync(document.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.8")]
    public async Task Assign_all_gives_every_eligible_employee_a_row()
    {
        using var admin = await AdminAsync();
        var first = await factory.NewEmployeeAsync(admin);
        var second = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, first.Id);
        var everyone = await factory.QueryAsync(db => db.Employees.AsNoTracking().Select(employee => employee.Id).ToListAsync());

        using var response = await AssignHsAsync(admin, document.Id, new { all = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<AssignHsDocumentResponse>())!;
        Assert.Equal((1, 1), (result.Version, result.AlreadyAssignedCount));
        Assert.Equal(everyone.Count, result.AssignedCount + result.AlreadyAssignedCount);
        Assert.Equal(everyone.Order(), (await factory.AcksOfDocumentAsync(document.Id)).Select(row => row.EmployeeId).Order());
        Assert.Contains(second.Id, everyone);
    }

    [Fact]
    [Trait("AC", "AC-05.10")]
    [Trait("AC", "AC-05.19")]
    public async Task An_inactive_document_cannot_be_assigned_until_it_is_reactivated()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        using (await SetActiveAsync(admin, document.Id, false))
        {
        }

        using var refused = await AssignHsAsync(admin, document.Id, new { employeeIds = new[] { employee.Id } });
        using var refusedAll = await AssignHsAsync(admin, document.Id, new { all = true });

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, refusedAll.StatusCode);
        Assert.NotNull(await ErrorAsync(refused, "status"));
        Assert.Empty(await factory.AcksOfDocumentAsync(document.Id));

        using (await SetActiveAsync(admin, document.Id, true))
        {
        }

        Assert.Equal(new AssignHsDocumentResponse(1, 1, 0, 1), await AssignHsOkAsync(admin, document.Id, employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.6")]
    public async Task An_unknown_document_returns_404()
    {
        using var admin = await AdminAsync();

        using var response = await AssignHsAsync(admin, Guid.NewGuid(), new { all = true });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-05.6")]
    public async Task An_unknown_employee_rejects_the_whole_request_with_400()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);

        using var response = await AssignHsAsync(admin, document.Id, new { employeeIds = new[] { employee.Id, Guid.NewGuid() } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(await ErrorAsync(response, "employeeIds"));
        Assert.Empty(await factory.AcksOfDocumentAsync(document.Id));
    }

    [Theory]
    [Trait("AC", "AC-05.6")]
    [InlineData("both")]
    [InlineData("neither")]
    [InlineData("all-false")]
    [InlineData("empty")]
    [InlineData("too-many")]
    public async Task A_malformed_selection_returns_400_and_assigns_nobody(string shape)
    {
        using var admin = await AdminAsync();
        var document = await CreateHsOkAsync(admin);
        var ids = new[] { Guid.NewGuid() };
        object body = shape switch
        {
            "both" => new { employeeIds = ids, all = true },
            "neither" => new { },
            "all-false" => new { all = false },
            "empty" => new { employeeIds = Array.Empty<Guid>() },
            _ => new { employeeIds = Enumerable.Range(0, 501).Select(_ => Guid.NewGuid()).ToArray() },
        };

        using var response = await AssignHsAsync(admin, document.Id, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(await ErrorAsync(response, "employeeIds"));
        Assert.Empty(await factory.AcksOfDocumentAsync(document.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.7")]
    public async Task A_duplicate_row_written_behind_the_handlers_back_is_answered_with_409()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // With foreign-key triggers off, the uncommitted raw insert takes no lock on the document or the employee, so the
        // handler gets past its locks and its pre-check and meets the unique index.
        await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.hs_acknowledgements (id, employee_id, hs_document_id, document_version, status, assigned_at)
            VALUES ({Guid.NewGuid()}, {employee.Id}, {document.Id}, 1, 'Pending', now())
            """);

        var request = AssignHsAsync(admin, document.Id, new { employeeIds = new[] { employee.Id } });
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The assignment finished although an uncommitted row held the unique index entry.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.NotNull(await ErrorAsync(response, "status"));
        Assert.Single(await factory.AcksOfDocumentAsync(document.Id));
        Assert.Empty(await factory.HsAssignedAuditAsync(employee.Id));
    }
}
