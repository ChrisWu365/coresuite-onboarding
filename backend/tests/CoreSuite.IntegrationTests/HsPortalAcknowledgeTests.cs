using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.HsPortal;
using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.HsPortalKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Acknowledging an H&amp;S item through the public link.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HsPortalAcknowledgeTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private Task<List<AuditLog>> AcknowledgedAuditAsync(Guid employeeId) => factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
        .Where(log => log.EntityId == employeeId && log.Action == EmployeeAuditActions.HsAcknowledged
            && log.Actor == AuditLog.EmployeeLinkActor).ToListAsync());

    private async Task<(HttpClient Admin, Guid DocumentId, Guid EmployeeId, Guid AckId, string Token)> SetUpAsync()
    {
        var admin = await AdminAsync();
        // The employee first: a document that existed at the activation is acknowledged or pending from the start.
        var employee = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        return (admin, document.Id, employee.Id, await factory.AckIdAsync(document.Id, employee.Id, 1), await LinkTokenAsync(admin, employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.12")]
    public async Task Acknowledging_stamps_utc_records_the_link_actor_and_writes_the_audit_row()
    {
        var (admin, documentId, employeeId, ackId, token) = await SetUpAsync();
        using var _ = admin;
        using var client = factory.CreateClient();
        var before = DateTimeOffset.UtcNow;

        using var response = await client.PostAsync(ItemUrl(token, ackId), null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = (await response.Content.ReadFromJsonAsync<HsPortalAcknowledgedResponse>())!.Item;
        Assert.Equal(ackId, item.Id);
        Assert.Equal(HsAcknowledgementStatus.Acknowledged, item.Status);
        var row = (await factory.AcksOfAsync(documentId, employeeId)).Single();
        Assert.Equal(HsAcknowledgementStatus.Acknowledged, row.Status);
        Assert.InRange(row.AcknowledgedAt!.Value, before.AddSeconds(-1), DateTimeOffset.UtcNow.AddSeconds(1));
        Assert.Equal(TimeSpan.Zero, row.AcknowledgedAt.Value.Offset);
        Assert.Null(row.AcknowledgedByUserId);
        var audit = Assert.Single(await AcknowledgedAuditAsync(employeeId));
        Assert.Equal(AuditLog.EmployeeLinkActor, audit.Actor);
        Assert.Equal($"{documentId} v1", audit.Reason);
        Assert.Equal(AuditLog.EmployeeEntity, audit.EntityType);
    }

    [Fact]
    [Trait("AC", "AC-05.13")]
    public async Task Acknowledging_again_is_idempotent_with_one_timestamp_and_one_audit_row()
    {
        var (admin, documentId, employeeId, ackId, token) = await SetUpAsync();
        using var _ = admin;
        using var client = factory.CreateClient();
        using var first = await client.PostAsync(ItemUrl(token, ackId), null);
        var stamped = (await factory.AcksOfAsync(documentId, employeeId)).Single().AcknowledgedAt;

        using var second = await client.PostAsync(ItemUrl(token, ackId), null);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HsAcknowledgementStatus.Acknowledged, (await second.Content.ReadFromJsonAsync<HsPortalAcknowledgedResponse>())!.Item.Status);
        Assert.Equal(stamped, (await factory.AcksOfAsync(documentId, employeeId)).Single().AcknowledgedAt);
        Assert.Single(await AcknowledgedAuditAsync(employeeId));
    }

    [Fact]
    [Trait("AC", "AC-05.20")]
    public async Task A_superseded_row_cannot_be_acknowledged_and_stays_pending()
    {
        var (admin, documentId, employeeId, ackId, token) = await SetUpAsync();
        using var _ = admin;
        await PublishOkAsync(admin, documentId);
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(ItemUrl(token, ackId), null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("A newer version of this document has been published. Open your link again.", await EmployeeSiteKit.ErrorAsync(response, "status"));
        Assert.All(await factory.AcksOfAsync(documentId, employeeId), row => Assert.Equal(HsAcknowledgementStatus.Pending, row.Status));
        Assert.Empty(await AcknowledgedAuditAsync(employeeId));
    }

    [Fact]
    [Trait("AC", "AC-05.14")]
    [Trait("AC", "AC-05.15")]
    public async Task Another_employees_row_is_404_and_stays_pending()
    {
        var (admin, documentId, _, _, token) = await SetUpAsync();
        using var _ = admin;
        var other = await factory.NewLegacyEmployeeAsync(admin);
        await AssignHsOkAsync(admin, documentId, other.Id);
        var foreignId = await factory.AckIdAsync(documentId, other.Id, 1);
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(ItemUrl(token, foreignId), null);
        using var unknown = await client.PostAsync(ItemUrl(token, Guid.NewGuid()), null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HsAcknowledgementStatus.Pending, (await factory.AcksOfAsync(documentId, other.Id)).Single().Status);
        Assert.Empty(await AcknowledgedAuditAsync(other.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.19")]
    public async Task A_pending_row_of_an_inactive_document_can_still_be_acknowledged()
    {
        var (admin, documentId, employeeId, ackId, token) = await SetUpAsync();
        using var _ = admin;
        (await SetActiveAsync(admin, documentId, false)).Dispose();
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(ItemUrl(token, ackId), null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HsAcknowledgementStatus.Acknowledged, (await factory.AcksOfAsync(documentId, employeeId)).Single().Status);
    }
}
