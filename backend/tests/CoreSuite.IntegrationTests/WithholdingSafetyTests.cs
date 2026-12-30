using System.Net;
using System.Net.Http.Json;
using System.Text;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;
using CoreSuite.Modules.Hr.Features.Employees;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// The main safety test of slice 40 (AC-31.11, AC-31.12): a candidate and an employee filled with recognisable values, every admin GET
/// called with each of the three permissions missing in turn and held alone, and no value of a missing one in any response body.
/// The routes come from the endpoint metadata, so a new GET route fails this test until it is added to <see cref="UrlsOf"/>.
/// </summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class WithholdingSafetyTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private IReadOnlyList<string> GetRoutes() =>
        [.. factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith("api/admin/", StringComparison.OrdinalIgnoreCase)
                && endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.IHttpMethodMetadata>()!.HttpMethods.Contains("GET"))
            .Select(endpoint => endpoint.RoutePattern.RawText!.ToLowerInvariant()).Order()];

    /// <summary>The URLs to call for each GET route, filled with ids of the worker, so each one is exercised against recognisable data.</summary>
    private static Dictionary<string, string[]> UrlsOf(Worker worker, IReadOnlyList<Guid> documents, Guid template, Guid hs, Guid site) => new()
    {
        ["api/admin/me"] = ["/api/admin/me"],
        ["api/admin/roles"] = ["/api/admin/roles"], // role names and permission keys only; no withheld value
        ["api/admin/members"] = ["/api/admin/members"], // emails and role names only; no withheld value
        ["api/admin/candidates"] = ["/api/admin/candidates"],
        ["api/admin/candidates/next-to-activate"] = ["/api/admin/candidates/next-to-activate"],
        ["api/admin/candidates/ready-ids"] = ["/api/admin/candidates/ready-ids"], // ids only; refused as activating is
        ["api/admin/candidates/{id:guid}"] = [$"/api/admin/candidates/{worker.CandidateId}"],
        ["api/admin/candidates/{id:guid}/hs-acknowledgement"] = [$"/api/admin/candidates/{worker.CandidateId}/hs-acknowledgement"],
        ["api/admin/candidates/{id:guid}/sensitive-views"] = [$"/api/admin/candidates/{worker.CandidateId}/sensitive-views"],
        ["api/admin/employees/{id:guid}/sensitive-views"] = [$"/api/admin/employees/{worker.EmployeeId}/sensitive-views"],
        ["api/admin/contract-templates"] = ["/api/admin/contract-templates"],
        ["api/admin/contract-templates/sample"] = ["/api/admin/contract-templates/sample"],
        ["api/admin/contract-templates/{id:guid}"] = [$"/api/admin/contract-templates/{template}"],
        ["api/admin/employees/{employeeid:guid}/contracts"] = [$"/api/admin/employees/{worker.EmployeeId}/contracts"],
        ["api/admin/dashboard/overview"] = ["/api/admin/dashboard/overview"],
        ["api/admin/dashboard/attention-counts"] = ["/api/admin/dashboard/attention-counts"],
        ["api/admin/dashboard/activity"] = ["/api/admin/dashboard/activity"],
        ["api/admin/dashboard/setup"] = ["/api/admin/dashboard/setup"],
        ["api/admin/documents/{id:guid}/content"] = [.. documents.Select(id => $"/api/admin/documents/{id}/content")],
        ["api/admin/data-exports"] = ["/api/admin/data-exports"], // who exported and when; no withheld value
        ["api/admin/email-outbox"] = ["/api/admin/email-outbox"],
        ["api/admin/email-templates"] = ["/api/admin/email-templates"],
        ["api/admin/email-templates/{key}"] = ["/api/admin/email-templates/Invitation"],
        // The dashboard task filters too (slice 47). VisaExpired answers 403 without sensitive_data.read (EmployeeTaskApiTests).
        ["api/admin/employees"] =
        [
            "/api/admin/employees", "/api/admin/employees?task=LastDayPassed",
            "/api/admin/employees?task=ContractsAwaitingSignature", "/api/admin/employees?task=HsOutstanding",
            "/api/admin/employees?task=RightToWorkMissing",
        ],
        ["api/admin/employees/choices"] = ["/api/admin/employees/choices"],
        ["api/admin/employees/ids"] = ["/api/admin/employees/ids", "/api/admin/employees/ids?task=LastDayPassed"],
        ["api/admin/employees/import/template"] = ["/api/admin/employees/import/template"], // headings only; refused without sensitive_data.read or pay.read
        ["api/admin/employees/{id:guid}"] = [$"/api/admin/employees/{worker.EmployeeId}"],
        ["api/admin/hs-documents"] = ["/api/admin/hs-documents"],
        ["api/admin/hs-documents/sample"] = ["/api/admin/hs-documents/sample"],
        ["api/admin/hs-documents/{id:guid}"] = [$"/api/admin/hs-documents/{hs}"],
        ["api/admin/employees/{employeeid:guid}/hs-acknowledgements"] = [$"/api/admin/employees/{worker.EmployeeId}/hs-acknowledgements"],
        // The worker's name, so their row is in the answer (slice 59).
        ["api/admin/search"] = [SearchKit.UrlFor("Jane")],
        ["api/admin/sites"] = ["/api/admin/sites"],
        ["api/admin/sites/{id:guid}"] = [$"/api/admin/sites/{site}"],
        ["api/admin/sites/{id:guid}/assignments"] = [$"/api/admin/sites/{site}/assignments"],
    };

    private static string Text(byte[] bytes) => Encoding.Latin1.GetString(bytes);

    [Fact]
    [Trait("AC", "AC-31.11")]
    [Trait("AC", "AC-31.12")]
    [Trait("AC", "AC-31.18")]
    [Trait("AC", "AC-41.1")]
    [Trait("AC", "AC-41.7")]
    public async Task No_admin_GET_returns_a_value_of_a_permission_the_caller_lacks_and_full_access_finds_every_value()
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        var candidate = (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{worker.CandidateId}"))!;
        var employee = (await admin.GetFromJsonAsync<EmployeeDetail>($"{EmployeesUrl}/{worker.EmployeeId}"))!;
        IReadOnlyList<Guid> documents = [.. candidate.Documents.Select(document => document.Id).Concat(employee.Documents.Select(document => document.Id)).Distinct()];
        var template = (await admin.GetFromJsonAsync<List<Modules.Hr.Features.ContractTemplates.ContractTemplateResponse>>("/api/admin/contract-templates"))![0].Id;
        var hs = (await HsDocumentKit.CreateHsOkAsync(admin)).Id;
        // A site of its own with the worker assigned, so the assignments route returns a row carrying the worker's name and position.
        var site = (await admin.NewSiteAsync()).Id;
        await EmployeeSiteKit.AssignOkAsync(admin, worker.EmployeeId, site, CandidatesApiTests.FutureStartDate.AddDays(1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        var table = UrlsOf(worker, documents, template, hs, site);

        // A route the table does not know fails here, so a new GET route cannot slip past the safety test.
        Assert.Equal(table.Keys.Order(), GetRoutes());
        Assert.True(documents.Count >= 4, "The worker should own the proof, the agreement, its signed copy and the acknowledgement.");

        // An employee whose visa has lapsed (the worker's is years ahead), so the dashboard's "visa expired" task exists to be withheld (AC-31.22).
        await factory.QueryAsync(db => DashboardSeed.AddActiveEmployeeAsync(db, "Lapsed Visa Safety", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-10)));
        await factory.QueryAsync(db => DashboardSeed.AddActiveEmployeeAsync(db, "Expiring Visa Safety", EmployeeSiteKit.NzToday().AddDays(20)));
        var fileTypes = candidate.Documents.Concat(employee.Documents).DistinctBy(document => document.Id).ToDictionary(document => document.Id, document => document.DocumentTypeId);

        var foundNames = new HashSet<string>();
        foreach (var access in Access.Restricted.Prepend(Access.Full))
        {
            foreach (var url in table.Values.SelectMany(urls => urls))
            {
                using var response = await admin.GetWithoutAsync(url, access.Without);
                var bytes = await response.Content.ReadAsByteArrayAsync();
                var body = Text(bytes);
                var where = $"{url} for {access.Name}";
                if (IsPersonFile(url))
                {
                    // A PDF's text may be compressed, so a search of its bytes proves nothing: the file's rule decides (AC-31.12).
                    Assert.True(ExpectedFileStatus(url, fileTypes, access) == response.StatusCode, $"{where} answered {(int)response.StatusCode}.");
                    continue;
                }

                // Slice 48: the next candidate is refused as activating is, because it tells whose visa has expired.
                if ((url.EndsWith("/next-to-activate", StringComparison.Ordinal) || url.EndsWith("/ready-ids", StringComparison.Ordinal))
                    && !access.Holds(WithheldGroup.Personal))
                {
                    Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{where} answered {(int)response.StatusCode}.");
                    continue;
                }

                // Slice 54: the import template is refused as the import is (AC-54.1).
                if (url.EndsWith("/import/template", StringComparison.Ordinal)
                    && !(access.Holds(WithheldGroup.Personal) && access.Holds(WithheldGroup.Pay)))
                {
                    Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{where} answered {(int)response.StatusCode}.");
                    continue;
                }

                Assert.True(response.StatusCode == HttpStatusCode.OK, $"{where} answered {(int)response.StatusCode}.");
                // A site's "address" is the workplace, not a person's: the one name that means two things, so the two routes
                // that return a SiteResponse are not walked. The assignments route returns people and is walked.
                if (response.Content.Headers.ContentType?.MediaType == "application/json" && !ReturnsSites(url))
                {
                    WithholdingAsserts.AssertNoGuardedProperties(body, access, where, foundNames);
                }

                if (url.EndsWith("/assignments", StringComparison.Ordinal) && access == Access.Full)
                {
                    Assert.Contains(worker.EmployeeId.ToString(), body, StringComparison.Ordinal);
                }

                if (url == "/api/admin/dashboard/overview")
                {
                    Assert.Equal(access.Holds(WithheldGroup.Personal), body.Contains("\"VisaExpired\"", StringComparison.Ordinal));
                    Assert.Equal(access.Holds(WithheldGroup.Personal), body.Contains("\"VisaExpiresSoon\"", StringComparison.Ordinal));
                }

                // Slice 41: no GET carries a full value, with any permission; the show endpoints are the only way (SensitiveViewShowTests).
                foreach (var value in Enum.GetValues<WithheldGroup>().SelectMany(Worker.Withheld))
                {
                    Assert.False(WithholdingAsserts.HoldsValue(body, value), $"{where} holds the value '{value}'.");
                }
            }
        }

        // The control: with every permission each masked or flag property is in some response, so a test that looked in the wrong place would fail here.
        Assert.Equal(WithholdingAsserts.AllGuardedNames.Order(StringComparer.OrdinalIgnoreCase), foundNames.Order(StringComparer.OrdinalIgnoreCase));
    }

    private static bool ReturnsSites(string url) =>
        url == "/api/admin/sites" || (url.StartsWith("/api/admin/sites/", StringComparison.Ordinal) && url.Count(character => character == '/') == 4);

    private static bool IsPersonFile(string url) =>
        url.EndsWith("/content", StringComparison.Ordinal) || url.EndsWith("/hs-acknowledgement", StringComparison.Ordinal);

    /// <summary>Agreements (types 3 and 4) need Personal and Pay, every other file of a person needs Personal; so does the H&amp;S acknowledgement route.</summary>
    private static HttpStatusCode ExpectedFileStatus(string url, Dictionary<Guid, short> types, Access access)
    {
        var allowed = access.Holds(WithheldGroup.Personal);
        if (url.Contains("/documents/", StringComparison.Ordinal)
            && types[Guid.Parse(url.Split('/')[^2])] is DocumentTypeIds.EmploymentContracts or DocumentTypeIds.SignedContracts)
        {
            allowed &= access.Holds(WithheldGroup.Pay);
        }

        return allowed ? HttpStatusCode.OK : HttpStatusCode.Forbidden;
    }

    [Fact]
    [Trait("AC", "AC-31.23")]
    public async Task The_candidates_own_form_still_shows_the_candidate_everything_they_entered()
    {
        using var admin = await AdminAsync();
        var created = await CreateAsync(admin);
        using var anonymous = factory.CreateClient();
        await CompleteWizardAsync(anonymous, TokenOf(created));

        var form = (await anonymous.GetFromJsonAsync<CandidateFormResponse>($"{PortalUrl}/{TokenOf(created)}"))!;

        Assert.NotNull(form.DateOfBirth);
        Assert.NotNull(form.Address);
        Assert.NotNull(form.Onboarding.IrdNumber);
        Assert.NotNull(form.Onboarding.BankAccount);
        Assert.NotNull(form.Onboarding.TaxCode);
        Assert.NotNull(form.Onboarding.Health);
        Assert.False(form.Onboarding.VisaExpired);
        var raw = await anonymous.GetStringAsync($"{PortalUrl}/{TokenOf(created)}");
        Assert.DoesNotContain("withheld", raw);
    }
}
