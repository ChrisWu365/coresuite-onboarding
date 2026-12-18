using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Listing and reading employees.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeesReadTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    public async Task List_returns_employees_newest_first_with_the_summary_fields()
    {
        using var admin = await AdminAsync();
        var older = (await factory.ActivateWorkerAsync(admin)).Employee;
        var newer = (await factory.ActivateWorkerAsync(admin)).Employee;

        var rows = (await admin.GetFromJsonAsync<List<EmployeeSummary>>(EmployeesUrl))!;

        var olderIndex = rows.FindIndex(row => row.Id == older.Id);
        var newerIndex = rows.FindIndex(row => row.Id == newer.Id);
        Assert.InRange(newerIndex, 0, olderIndex - 1);
        var row = rows[newerIndex];
        Assert.Equal(newer.FullName, row.FullName);
        Assert.Equal(newer.Email, row.Email);
        Assert.Equal("Site Manager", row.PositionTitle);
        Assert.Equal(LifecycleStatus.Active, row.LifecycleStatus);
        Assert.Equal(FutureStartDate, row.StartDate);
        Assert.InRange(row.CreatedAt, newer.CreatedAt.AddSeconds(-5), newer.CreatedAt.AddSeconds(5));
    }

    [Theory]
    [InlineData("OnboardingInProgress")]
    [InlineData("onboardinginprogress")]
    public async Task The_lifecycle_filter_accepts_a_status_name_whatever_its_casing(string status)
    {
        using var admin = await AdminAsync();
        // Nothing creates an onboarding employee any more (Slice 17); a row from before is still listed and filtered.
        var employee = await factory.NewLegacyEmployeeAsync(admin);

        var rows = (await admin.GetFromJsonAsync<List<EmployeeSummary>>($"{EmployeesUrl}?lifecycleStatus={status}"))!;

        Assert.Contains(rows, row => row.Id == employee.Id);
        Assert.All(rows, row => Assert.Equal(LifecycleStatus.OnboardingInProgress, row.LifecycleStatus));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("99")]
    [InlineData("Nonsense")]
    public async Task A_number_or_an_undefined_lifecycle_status_returns_400_naming_the_parameter(string status)
    {
        using var admin = await AdminAsync();

        using var response = await admin.GetAsync($"{EmployeesUrl}?lifecycleStatus={status}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Contains("Allowed values: OnboardingInProgress", problem.RootElement.GetProperty("errors").GetProperty("lifecycleStatus")[0].GetString());
    }

    [Fact]
    public async Task An_unknown_employee_returns_404()
    {
        using var admin = await AdminAsync();

        using var response = await admin.GetAsync($"{EmployeesUrl}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    [Trait("AC", "AC-17.3")]
    [Trait("AC", "AC-17.6")]
    public async Task Detail_shows_the_candidate_the_profile_the_handed_over_documents_and_the_activation_in_its_history()
    {
        using var admin = await AdminAsync();
        using var anonymous = factory.CreateClient();
        var created = await CreateAsync(admin, fullName: "Mere Tane");
        var candidateId = created.Candidate.Id;
        var upload = await UploadAsync(anonymous, TokenOf(created), Pdf(), DocumentTypeIds.IdDocs, "passport.pdf");
        await factory.MoveToAsync(candidateId, CandidateStatus.ReadyForActivation);
        var employee = await ActivateOkAsync(admin, candidateId);

        var detail = await GetDetailAsync(admin, employee.Id);

        Assert.Equal(employee.Id, detail.Id);
        Assert.Equal(candidateId, detail.CandidateId);
        Assert.Equal("Mere Tane", detail.FullName);
        Assert.Equal(created.Candidate.Email, detail.Email);
        Assert.Equal(LifecycleStatus.Active, detail.LifecycleStatus);
        // Activation copied the six fields of the candidate's submission and its start date.
        Assert.Equal(Masked.Date(Submission.DateOfBirth!.Value), detail.DateOfBirthMasked);
        Assert.Equal(Submission.Phone, detail.Phone);
        Assert.Equal(Masked.Address(Submission.Address!), detail.AddressMasked);
        Assert.Equal(Submission.EmergencyContactName, detail.EmergencyContactName);
        Assert.Equal(Submission.EmergencyContactPhone, detail.EmergencyContactPhone);
        Assert.Equal(Submission.EmergencyContactRelationship, detail.EmergencyContactRelationship);
        Assert.Equal(FutureStartDate, detail.StartDate);
        var document = Assert.Single(detail.Documents);
        Assert.Equal(upload.Id, document.Id);
        Assert.Equal("IdDocs", document.DocumentTypeCode);
        Assert.Equal("passport.pdf", document.OriginalFileName);
        Assert.Equal(EmployeeAuditActions.Activated, detail.History[0].Action);
        Assert.Equal("Active", detail.History[0].ToStatus);
    }

    [Fact]
    public async Task Detail_lists_only_the_documents_of_that_employee_and_the_history_oldest_first()
    {
        using var admin = await AdminAsync();
        var first = await factory.NewEmployeeAsync(admin);
        var other = await factory.NewEmployeeAsync(admin);
        using var firstUpdate = await PutAsync(admin, first.Id, ValidUpdate("First Name"));
        using var secondUpdate = await PutAsync(admin, first.Id, ValidUpdate("Second Name"));
        Assert.Equal(HttpStatusCode.OK, secondUpdate.StatusCode);

        var detail = await GetDetailAsync(admin, first.Id);
        var otherDetail = await GetDetailAsync(admin, other.Id);

        Assert.NotEmpty(detail.Documents);
        Assert.NotEmpty(otherDetail.Documents);
        Assert.Empty(detail.Documents.Select(document => document.Id).Intersect(otherDetail.Documents.Select(document => document.Id)));
        Assert.Equal(["ProfileUpdated", "ProfileUpdated"], detail.History.Where(entry => entry.Action == "ProfileUpdated").Select(entry => entry.Action));
        Assert.Equal(detail.History.OrderBy(entry => entry.OccurredAt).Select(entry => entry.OccurredAt), detail.History.Select(entry => entry.OccurredAt));
        Assert.DoesNotContain(otherDetail.History, entry => entry.Action == "ProfileUpdated");
    }
}
