using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Employees;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;
using static CoreSuite.IntegrationTests.ReviewTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Listing and reading employees.</summary>
[Collection(SharedApiDefinition.Name)]
public class EmployeesReadTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    public async Task List_returns_employees_newest_first_with_the_summary_fields()
    {
        using var admin = await AdminAsync();
        var older = await factory.NewEmployeeAsync(admin);
        var newer = await factory.NewEmployeeAsync(admin);

        var rows = (await admin.GetFromJsonAsync<List<EmployeeSummary>>(EmployeesUrl))!;

        var olderIndex = rows.FindIndex(row => row.Id == older.Id);
        var newerIndex = rows.FindIndex(row => row.Id == newer.Id);
        Assert.InRange(newerIndex, 0, olderIndex - 1);
        var row = rows[newerIndex];
        Assert.Equal(newer.FullName, row.FullName);
        Assert.Equal(newer.Email, row.Email);
        Assert.Equal("Site Manager", row.PositionTitle);
        Assert.Equal(LifecycleStatus.OnboardingInProgress, row.LifecycleStatus);
        Assert.Null(row.StartDate);
        Assert.InRange(row.CreatedAt, newer.CreatedAt.AddSeconds(-5), newer.CreatedAt.AddSeconds(5));
    }

    [Theory]
    [InlineData("OnboardingInProgress")]
    [InlineData("onboardinginprogress")]
    public async Task The_lifecycle_filter_accepts_a_status_name_whatever_its_casing(string status)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewEmployeeAsync(admin);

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
    public async Task Detail_shows_the_candidate_the_profile_the_handed_over_documents_and_no_history_yet()
    {
        using var admin = await AdminAsync();
        using var anonymous = factory.CreateClient();
        var created = await CreateAsync(admin, fullName: "Mere Tane");
        var candidateId = created.Candidate.Id;
        var upload = await UploadAsync(anonymous, TokenOf(created), Pdf(), DocumentTypeIds.IdDocs, "passport.pdf");
        await factory.MoveToAsync(candidateId, CandidateStatus.ReadyForActivation);
        var employee = await ConvertAsync(admin, candidateId);

        var detail = await GetDetailAsync(admin, employee.Id);

        Assert.Equal(employee.Id, detail.Id);
        Assert.Equal(candidateId, detail.CandidateId);
        Assert.Equal("Mere Tane", detail.FullName);
        Assert.Equal(created.Candidate.Email, detail.Email);
        Assert.Equal(LifecycleStatus.OnboardingInProgress, detail.LifecycleStatus);
        // Conversion copied the six fields of the candidate's submission; the start date is not part of it.
        Assert.Equal(Submission.DateOfBirth, detail.DateOfBirth);
        Assert.Equal(Submission.Phone, detail.Phone);
        Assert.Equal(Submission.Address, detail.Address);
        Assert.Equal(Submission.EmergencyContactName, detail.EmergencyContactName);
        Assert.Equal(Submission.EmergencyContactPhone, detail.EmergencyContactPhone);
        Assert.Equal(Submission.EmergencyContactRelationship, detail.EmergencyContactRelationship);
        Assert.Null(detail.StartDate);
        var document = Assert.Single(detail.Documents);
        Assert.Equal(upload.Id, document.Id);
        Assert.Equal("IdDocs", document.DocumentTypeCode);
        Assert.Equal("passport.pdf", document.OriginalFileName);
        Assert.Empty(detail.History);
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

        Assert.Empty(detail.Documents);
        Assert.Equal(["ProfileUpdated", "ProfileUpdated"], detail.History.Select(entry => entry.Action));
        Assert.True(detail.History[0].OccurredAt <= detail.History[1].OccurredAt);
        Assert.Empty(otherDetail.History);
    }
}
