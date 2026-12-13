using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.HsDocuments.ListEmployeeHsAcknowledgements;
using CoreSuite.Modules.Hr.HsDocuments;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The H&amp;S acknowledgement rows of one employee.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HsEmployeeAcknowledgementsTests(ApiFactory factory)
{
    private static string UrlOf(Guid employeeId) => $"/api/admin/employees/{employeeId}/hs-acknowledgements";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static async Task<IReadOnlyList<EmployeeHsAcknowledgementResponse>> ListAsync(HttpClient admin, Guid employeeId)
    {
        using var response = await admin.GetAsync(UrlOf(employeeId));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<IReadOnlyList<EmployeeHsAcknowledgementResponse>>())!;
    }

    [Fact]
    [Trait("AC", "AC-05.17")]
    public async Task An_employee_without_rows_gets_an_empty_list()
    {
        using var admin = await AdminAsync();
        // An activated worker always has the onboarding H&S rows; only a row from before Slice 17 has none.
        var employee = await factory.NewLegacyEmployeeAsync(admin);

        Assert.Empty(await ListAsync(admin, employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.17")]
    [Trait("AC", "AC-05.20")]
    public async Task Rows_are_ordered_by_title_then_newest_version_and_a_pending_old_version_is_superseded()
    {
        using var admin = await AdminAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var other = await factory.NewLegacyEmployeeAsync(admin);
        var alpha = await CreateHsOkAsync(admin, $"Alpha {suffix}");
        var beta = await CreateHsOkAsync(admin, $"Beta {suffix}");
        var gamma = await CreateHsOkAsync(admin, $"Gamma {suffix}");
        await AssignHsOkAsync(admin, alpha.Id, employee.Id, other.Id);
        await AssignHsOkAsync(admin, beta.Id, employee.Id);
        await AssignHsOkAsync(admin, gamma.Id, employee.Id);
        await factory.AcknowledgeAsync((await factory.AcksOfAsync(beta.Id, employee.Id)).Single().Id);
        await PublishOkAsync(admin, alpha.Id);
        await PublishOkAsync(admin, beta.Id);
        using var deactivated = await SetActiveAsync(admin, gamma.Id, false);
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);

        var rows = await ListAsync(admin, employee.Id);

        Assert.Equal(
            [
                ($"Alpha {suffix}", 2, HsAcknowledgementStatus.Pending, false),
                ($"Alpha {suffix}", 1, HsAcknowledgementStatus.Pending, true),
                ($"Beta {suffix}", 2, HsAcknowledgementStatus.Pending, false),
                ($"Beta {suffix}", 1, HsAcknowledgementStatus.Acknowledged, false),
                ($"Gamma {suffix}", 1, HsAcknowledgementStatus.Pending, false),
            ],
            rows.Select(row => (row.Title, row.Version, row.Status, row.IsSuperseded)));
        Assert.Equal(alpha.Id, rows[0].HsDocumentId);
        Assert.All(rows.Where(row => row.Status == HsAcknowledgementStatus.Pending), row => Assert.Null(row.AcknowledgedAt));
        Assert.NotNull(rows[3].AcknowledgedAt);
        Assert.Equal(TimeSpan.Zero, rows[3].AssignedAt.Offset);
        Assert.Equal(2, (await ListAsync(admin, other.Id)).Count);
    }

    [Fact]
    [Trait("AC", "AC-05.17")]
    public async Task Two_documents_with_the_same_title_are_grouped_per_document_with_versions_descending()
    {
        using var admin = await AdminAsync();
        var title = $"Same {Guid.NewGuid():N}"[..13];
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var first = await CreateHsOkAsync(admin, title);
        var second = await CreateHsOkAsync(admin, title);
        await AssignHsOkAsync(admin, first.Id, employee.Id);
        await AssignHsOkAsync(admin, second.Id, employee.Id);
        await PublishOkAsync(admin, first.Id);
        await PublishOkAsync(admin, second.Id);

        var rows = await ListAsync(admin, employee.Id);

        Assert.Equal(4, rows.Count);
        Assert.Equal(rows[0].HsDocumentId, rows[1].HsDocumentId);
        Assert.Equal(rows[2].HsDocumentId, rows[3].HsDocumentId);
        Assert.NotEqual(rows[0].HsDocumentId, rows[2].HsDocumentId);
        Assert.Equal([2, 1, 2, 1], rows.Select(row => row.Version));
    }

    [Fact]
    [Trait("AC", "AC-05.17")]
    public async Task The_status_is_written_by_name()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);

        var json = await admin.GetStringAsync(UrlOf(employee.Id));

        Assert.Contains("\"status\":\"Pending\"", json);
        Assert.Contains("\"isSuperseded\":false", json);
    }

    [Fact]
    [Trait("AC", "AC-05.16")]
    public async Task An_unknown_employee_gets_404()
    {
        using var admin = await AdminAsync();

        using var response = await admin.GetAsync(UrlOf(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-05.16")]
    public async Task Unauthenticated_requests_return_401()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(UrlOf(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-05.16")]
    public async Task A_user_without_the_admin_role_gets_403()
    {
        using var client = await factory.CreateStaffClientAsync();

        using var response = await client.GetAsync(UrlOf(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
