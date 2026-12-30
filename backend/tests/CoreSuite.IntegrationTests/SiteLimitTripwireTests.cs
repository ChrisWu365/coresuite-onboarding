using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>Fails for a new admin endpoint or tenant table without a decision, and holds what a limited connection may write (slice 55).</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SiteLimitTripwireTests(ApiFactory factory)
{
    private static readonly string[] Open =
    [
        "GET api/admin/employees", "GET api/admin/employees/ids", "GET api/admin/employees/choices", "GET api/admin/employees/{id:guid}",
        "GET api/admin/documents/{id:guid}/content",
        "GET api/admin/hs-documents", "GET api/admin/hs-documents/sample", "GET api/admin/hs-documents/{id:guid}",
        "POST api/admin/hs-documents/{id:guid}/assignments", "POST api/admin/employees/bulk/hs-documents",
        "POST api/admin/employees/bulk/hs-links/email", "GET api/admin/employees/{employeeId:guid}/hs-acknowledgements",
        "POST api/admin/employees/{employeeId:guid}/hs-link/email",
        "GET api/admin/dashboard/overview", "GET api/admin/dashboard/attention-counts",
        "GET api/admin/sites", "GET api/admin/sites/{id:guid}", "GET api/admin/sites/{id:guid}/assignments",
        "GET api/admin/search", "POST api/admin/members/leave",
    ];

    // A limited connection writes these four tables only.
    private static readonly string[] Writable = ["audit_logs", "email_outbox", "hs_acknowledgements", "hs_links"];

    // Per tenant table: what a limited member reads of it.
    private static readonly Dictionary<string, string> Read = new()
    {
        ["audit_logs"] = "nothing",
        ["candidate_hs_versions"] = "nothing",
        ["candidates"] = "nothing",
        ["contract_signatures"] = "nothing",
        ["contract_template_versions"] = "nothing",
        ["contract_templates"] = "nothing",
        ["contracts"] = "nothing",
        ["data_exports"] = "nothing",
        ["deleted_files"] = "nothing",
        ["documents"] = "company files",
        ["email_outbox"] = "own people",
        ["email_templates"] = "nothing",
        ["employee_sites"] = "own sites",
        ["employees"] = "own people",
        ["hs_acknowledgements"] = "own people",
        ["hs_document_versions"] = "all",
        ["hs_documents"] = "all",
        ["hs_inductions"] = "nothing",
        ["hs_links"] = "own people",
        ["sensitive_views"] = "nothing",
        ["sites"] = "own sites",
    };

    [Fact]
    [Trait("AC", "AC-55.10")]
    public void Every_admin_endpoint_is_in_the_open_list_or_closed()
    {
        var admin = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.TrimStart('/').StartsWith("api/admin/", StringComparison.Ordinal))
            .Where(endpoint => !endpoint.RoutePattern.RawText!.TrimStart('/').Equals("api/admin/me", StringComparison.OrdinalIgnoreCase))
            .Select(endpoint => (
                Route: $"{endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods[0]} {endpoint.RoutePattern.RawText!.TrimStart('/')}",
                Open: endpoint.Metadata.GetMetadata<OpenToSiteLimitedAttribute>() is not null))
            .ToList();

        // Route templates keep the casing of the controller's name, so both sides are compared in one casing.
        static IEnumerable<string> Sorted(IEnumerable<string> routes) => routes.Select(route => route.ToUpperInvariant()).Order(StringComparer.Ordinal);
        Assert.Equal(Sorted(Open), Sorted(admin.Where(row => row.Open).Select(row => row.Route)));
        // The closed ones are every route of the role matrix that is not named open, so a new endpoint has to enter the matrix too.
        Assert.Equal(
            Sorted(PermissionExpectations.Routes.Keys).Except(Sorted(Open)),
            Sorted(admin.Where(row => !row.Open).Select(row => row.Route)));
    }

    [Fact]
    [Trait("AC", "AC-55.21")]
    public async Task Every_tenant_table_has_a_decision_and_a_limited_connection_writes_only_four()
    {
        var company = await factory.NewSiteCompanyAsync();
        await using var connection = await factory.OpenAppAsync(company.TenantId);
        var tables = await RowSecurityKit.TenantTablesAsync(connection);
        Assert.Equal(Read.Keys.Order(StringComparer.Ordinal), tables.Order(StringComparer.Ordinal));
        var limited = await RowSecurityKit.CountAsync(connection,
            "SELECT count(*) FROM pg_policies WHERE schemaname = 'hr' AND policyname = 'site_limit' AND permissive = 'RESTRICTIVE'");
        Assert.Equal(tables.Count, (int)limited);

        await RowSecurityKit.ExecuteAsync(connection,
            "SELECT set_config('app.site_access', 'sites', false), set_config('app.site_ids', @ids, false)", ("ids", $"{{{company.SiteA}}}"));
        foreach (var table in tables.Except(Writable))
        {
            await AssertNotWrittenAsync(connection, $"UPDATE hr.{table} SET tenant_id = tenant_id");
            await AssertNotWrittenAsync(connection, $"DELETE FROM hr.{table}");
            await AssertNotWrittenAsync(connection, $"INSERT INTO hr.{table} SELECT * FROM hr.{table} LIMIT 1");
        }

        foreach (var table in Read.Where(row => row.Value == "nothing").Select(row => row.Key))
        {
            Assert.Equal(0, await RowSecurityKit.CountAsync(connection, $"SELECT count(*) FROM hr.{table}"));
        }

        Assert.Equal(3, await RowSecurityKit.CountAsync(connection, "SELECT count(*) FROM hr.employees"));
        Assert.Equal(1, await RowSecurityKit.CountAsync(connection, "SELECT count(*) FROM hr.sites"));
        // No stated limit at all: no person and no site.
        await RowSecurityKit.ExecuteAsync(connection, "SELECT set_config('app.site_access', '', false), set_config('app.site_ids', '', false)");
        Assert.Equal(0, await RowSecurityKit.CountAsync(connection, "SELECT (SELECT count(*) FROM hr.employees) + (SELECT count(*) FROM hr.sites)"));
    }

    // Refused by the policy, or no row is reached.
    private static async Task AssertNotWrittenAsync(NpgsqlConnection connection, string sql)
    {
        try
        {
            Assert.Equal((sql, 0), (sql, await RowSecurityKit.ExecuteAsync(connection, sql)));
        }
        catch (PostgresException exception)
        {
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, exception.SqlState);
        }
    }
}
