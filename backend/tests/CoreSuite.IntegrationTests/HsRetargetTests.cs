using System.Net.Http.Json;
using CoreSuite.Modules.Hr.HsDocuments;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Publishing a new version re-targets the earlier assignees, and the lists show the counts of the current version.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HsRetargetTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-05.9")]
    [Trait("AC", "AC-05.14")]
    [Trait("AC", "AC-05.5")]
    public async Task Publishing_v2_keeps_the_acknowledged_v1_row_and_adds_a_pending_v2_row_for_each_assignee_only()
    {
        using var admin = await AdminAsync();
        var acknowledged = await factory.NewEmployeeAsync(admin);
        var pending = await factory.NewEmployeeAsync(admin);
        var outsider = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, acknowledged.Id, pending.Id);
        var v1 = (await factory.AcksOfAsync(document.Id, acknowledged.Id)).Single();
        await factory.AcknowledgeAsync(v1.Id);
        var stamped = (await factory.AcksOfAsync(document.Id, acknowledged.Id)).Single();

        var published = await PublishOkAsync(admin, document.Id);

        var rows = await factory.AcksOfAsync(document.Id, acknowledged.Id);
        Assert.Equal([(1, HsAcknowledgementStatus.Acknowledged), (2, HsAcknowledgementStatus.Pending)], rows.Select(row => (row.DocumentVersion, row.Status)));
        Assert.Equal(stamped.AcknowledgedAt, rows[0].AcknowledgedAt);
        Assert.Null(rows[1].AcknowledgedAt);
        var other = await factory.AcksOfAsync(document.Id, pending.Id);
        Assert.Equal([(1, HsAcknowledgementStatus.Pending), (2, HsAcknowledgementStatus.Pending)], other.Select(row => (row.DocumentVersion, row.Status)));
        Assert.Empty(await factory.AcksOfAsync(document.Id, outsider.Id));
        Assert.Equal((2, 0), (published.PendingCount, published.AcknowledgedCount));
        Assert.Equal(2, (await factory.HsAssignedAuditAsync(acknowledged.Id)).Count);
        Assert.Equal($"{document.Id} v2", (await factory.HsAssignedAuditAsync(pending.Id))[1].Reason);
    }

    [Fact]
    [Trait("AC", "AC-05.9")]
    public async Task Publishing_without_assignees_creates_no_rows()
    {
        using var admin = await AdminAsync();
        var document = await CreateHsOkAsync(admin);

        var published = await PublishOkAsync(admin, document.Id);

        Assert.Empty(await factory.AcksOfDocumentAsync(document.Id));
        Assert.Equal((0, 0), (published.PendingCount, published.AcknowledgedCount));
    }

    [Fact]
    [Trait("AC", "AC-05.18")]
    public async Task Every_document_response_carries_the_counts_of_the_current_version()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        Assert.Equal((0, 0), (created.PendingCount, created.AcknowledgedCount));
        var first = await factory.NewLegacyEmployeeAsync(admin);
        var second = await factory.NewLegacyEmployeeAsync(admin);
        await AssignHsOkAsync(admin, created.Id, first.Id, second.Id);
        await factory.AcknowledgeAsync((await factory.AcksOfAsync(created.Id, first.Id)).Single().Id);

        var detail = await GetDetailAsync(admin, created.Id);
        using var active = await SetActiveAsync(admin, created.Id, false);
        var toggled = (await active.Content.ReadFromJsonAsync<Modules.Hr.Features.HsDocuments.HsDocumentResponse>())!;
        var list = await admin.GetFromJsonAsync<List<Modules.Hr.Features.HsDocuments.HsDocumentResponse>>(Url);

        Assert.Equal((1, 1), (detail.Document.PendingCount, detail.Document.AcknowledgedCount));
        Assert.Equal((1, 1), (toggled.PendingCount, toggled.AcknowledgedCount));
        var listed = Assert.Single(list!, item => item.Id == created.Id);
        Assert.Equal((1, 1), (listed.PendingCount, listed.AcknowledgedCount));

        // v2 starts a fresh count: the v1 acknowledgement does not count for it.
        using var reactivated = await SetActiveAsync(admin, created.Id, true);
        var v2 = await PublishOkAsync(admin, created.Id);
        Assert.Equal((2, 0), (v2.PendingCount, v2.AcknowledgedCount));
    }
}
