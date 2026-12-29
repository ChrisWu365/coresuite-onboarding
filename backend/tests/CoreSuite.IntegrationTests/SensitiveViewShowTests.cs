using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.Modules.Hr.SensitiveViews;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.SensitiveViewKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 41: each "Show" writes one entry and returns the full values of one card (AC-41.2, 41.8).</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SensitiveViewShowTests(ApiFactory factory)
{
    // Member data, because the visa expiry date depends on the year of the run and an attribute takes only constants.
    public static TheoryData<string, string, string[]> CandidateCards => new()
    {
        { "Identity", "Identity details", [Worker.BirthDate, Worker.Address] },
        { "RightToWork", "Right to work details", [Worker.VisaExpiry] },
        { "TaxAndBank", "Tax and bank details", ["49091850", "12-3456-7890123-00"] },
        { "Signature", "Agreement signature details", [Worker.SignerIp] },
        { "HsInduction", "H&S acknowledgement signature details", [Worker.SignerIp] },
    };

    public static TheoryData<string, string, string, SensitiveViewPurpose?, string[]> EmployeeCards => new()
    {
        { "PersonalDetails", "Show", "Personal details", null, [Worker.BirthDate, Worker.Address] },
        { "PersonalDetails", "EditProfile", "Personal details", SensitiveViewPurpose.EditProfile, [Worker.BirthDate, Worker.Address] },
        { "RightToWork", "Show", "Right to work details", null, [Worker.VisaExpiry] },
        { "TaxAndBank", "Show", "Tax and bank details", null, ["49091850", "12-3456-7890123-00"] },
    };

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [MemberData(nameof(CandidateCards))]
    [Trait("AC", "AC-41.2")]
    [Trait("AC", "AC-41.8")]
    public async Task Showing_a_candidate_card_returns_its_full_values_and_writes_one_entry_without_them(string part, string item, string[] values)
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        var before = await factory.ViewsOfCandidateAsync(worker.CandidateId);

        using var response = await admin.PostAsJsonAsync(CandidatePersonal(worker.CandidateId), new { part });
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.All(values, value => Assert.Contains(value, body));
        var added = Assert.Single((await factory.ViewsOfCandidateAsync(worker.CandidateId)).Skip(before.Count));
        Assert.Equal((await admin.UserIdOfAsync(), ApiFactory.AdminEmail, item, true, false, false, null), (added.ViewerId, added.ViewerEmail, added.Item, added.Personal, added.Health, added.Pay, added.Purpose));
        Assert.Null(added.EmployeeId);
        // The entry never holds a value (AC-41.8).
        Assert.All(values, value => Assert.DoesNotContain(value, $"{added.Item}{added.ViewerEmail}"));
    }

    [Fact]
    [Trait("AC", "AC-41.2")]
    public async Task Showing_a_candidates_health_returns_every_answer_with_its_follow_up_flag_and_logs_the_health_group_only()
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        var before = (await factory.ViewsOfCandidateAsync(worker.CandidateId)).Count;

        using var response = await admin.PostAsync(CandidateHealth(worker.CandidateId), null);
        var health = (await response.Content.ReadFromJsonAsync<CandidateHealthDetailsResponse>(Json))!.Health!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Worker.HealthText, health.Allergies.Details);
        Assert.True(health.Allergies.NeedsFollowUp);
        Assert.True(health.Allergies.Yes);
        Assert.NotNull(health.CommunicableIllness);
        Assert.NotNull(health.ManualLifting);
        var added = Assert.Single((await factory.ViewsOfCandidateAsync(worker.CandidateId)).Skip(before));
        Assert.Equal(("Health declarations", false, true, false, null), (added.Item, added.Personal, added.Health, added.Pay, added.Purpose));
    }

    [Theory]
    [InlineData("Show", null)]
    [InlineData("Approve", SensitiveViewPurpose.Approve)]
    [Trait("AC", "AC-41.2")]
    [Trait("AC", "AC-41.4")]
    public async Task Showing_the_pay_rate_returns_it_and_stores_the_purpose(string purpose, SensitiveViewPurpose? stored)
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        var before = (await factory.ViewsOfCandidateAsync(worker.CandidateId)).Count;

        using var response = await admin.PostAsJsonAsync(CandidatePay(worker.CandidateId), new { purpose });
        var rate = await response.Content.ReadFromJsonAsync<CandidatePayRateResponse>(Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(31.37m, rate!.PayRate);
        var added = Assert.Single((await factory.ViewsOfCandidateAsync(worker.CandidateId)).Skip(before));
        Assert.Equal(("Pay rate", false, false, true, stored), (added.Item, added.Personal, added.Health, added.Pay, added.Purpose));
    }

    [Theory]
    [MemberData(nameof(EmployeeCards))]
    [Trait("AC", "AC-41.2")]
    [Trait("AC", "AC-41.4")]
    [Trait("AC", "AC-41.8")]
    public async Task Showing_an_employee_card_returns_its_full_values_and_writes_one_entry(
        string part, string purpose, string item, SensitiveViewPurpose? stored, string[] values)
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        var before = (await factory.ViewsOfEmployeeAsync(worker.EmployeeId)).Count;

        using var response = await admin.PostAsJsonAsync(EmployeePersonal(worker.EmployeeId), new { part, purpose });
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.All(values, value => Assert.Contains(value, body));
        var added = Assert.Single((await factory.ViewsOfEmployeeAsync(worker.EmployeeId)).Skip(before));
        Assert.Equal((item, true, false, false, stored, ApiFactory.AdminEmail), (added.Item, added.Personal, added.Health, added.Pay, added.Purpose, added.ViewerEmail));
        Assert.Null(added.CandidateId);
    }

    [Fact]
    [Trait("AC", "AC-41.2")]
    public async Task A_show_answer_is_never_cached()
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);

        using var response = await admin.PostAsJsonAsync(CandidatePersonal(worker.CandidateId), new { part = "Identity" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    [Trait("AC", "AC-41.1")]
    public async Task Opening_a_candidate_or_an_employee_writes_no_entry()
    {
        using var admin = await AdminAsync();
        var worker = await factory.SharedWorkerAsync(admin);
        var before = await factory.CountViewsAsync();

        using var candidate = await admin.GetAsync($"{CandidatesUrl}/{worker.CandidateId}");
        using var employee = await admin.GetAsync($"{EmployeesUrl}/{worker.EmployeeId}");

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (candidate.StatusCode, employee.StatusCode));
        Assert.Equal(before, await factory.CountViewsAsync());
    }
}
