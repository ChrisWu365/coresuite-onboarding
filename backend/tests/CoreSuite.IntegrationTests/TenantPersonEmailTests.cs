using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;

namespace CoreSuite.IntegrationTests;

/// <summary>A person's earlier employment in one tenant is unknown to the others (AC-29.19).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantPersonEmailTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-29.19")]
    public async Task A_candidate_can_be_activated_with_an_address_employed_in_another_tenant()
    {
        var (a, b) = await factory.TwoTenantsAsync();

        // An employee of B of its own: the address becomes an employee of A here, which must not clash with other tests' use of B's first one.
        string sharedEmail;
        using (TenantScopeKit.Working(b.TenantId))
        {
            sharedEmail = (await factory.NewEmployeeAsync(b.Admin)).Email;
        }

        var worker = await factory.ActivateWorkerAsync(a.Admin, sharedEmail);

        // The employee exists in A with the address B's employee has, as a second person, linked to nobody.
        Assert.NotEqual(b.EmployeeId, worker.Employee.Id);
        Assert.Null((await factory.EmployeeAsync(worker.Employee.Id)).PreviousEmployeeId);
        Assert.Null((await GetDetailAsync(a.Admin, worker.CandidateId)).PreviousEmployment);
    }

    [Fact]
    [Trait("AC", "AC-29.19")]
    public async Task An_address_of_a_former_employee_of_another_tenant_gives_no_previous_employment_before_or_after_activation()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        string formerEmail;
        using (TenantScopeKit.Working(b.TenantId))
        {
            var former = await factory.NewInactiveEmployeeAsync(b.Admin);
            formerEmail = (await factory.EmployeeAsync(former.Id)).Email;
        }

        var (candidateId, token) = await factory.ContractSignedAsync(a.Admin, formerEmail);
        // Before the activation the notice is found through the address.
        Assert.Null((await GetDetailAsync(a.Admin, candidateId)).PreviousEmployment);

        (await factory.SignInductionOkAsync(token, candidateId)).Dispose();
        var employee = await ActivationKit.ActivateOkAsync(a.Admin, candidateId);

        Assert.Null((await factory.EmployeeAsync(employee.Id)).PreviousEmployeeId);
        Assert.Null((await GetDetailAsync(a.Admin, candidateId)).PreviousEmployment);
    }

    private static async Task<CandidateDetail> GetDetailAsync(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<CandidateDetail>($"{CandidatesUrl}/{id}"))!;
}
