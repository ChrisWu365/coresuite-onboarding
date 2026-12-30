using CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;

namespace CoreSuite.IntegrationTests;

/// <summary>The same people activated twice at the same moment (AC-62.16).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding), Trait("AC", "AC-62.16")]
public class BulkActivationRaceTests(ApiFactory factory)
{
    private async Task<(BulkCompany Company, HttpClient Second, Guid[] Ids)> SixAsync()
    {
        var company = await factory.CompanyAsync();
        using var working = company.Enter();
        var ids = await factory.SeedReadyAsync([.. Enumerable.Range(0, 6).Select(index => new ReadyPerson($"Person {index}"))]);
        var second = await factory.SignInAsync(await factory.CreateAdminAsync(company.Tenant), company.Tenant);
        return (company, second, ids);
    }

    private async Task OneEmployeeEachAsync(BulkCompany company, Guid[] ids)
    {
        using var working = company.Enter();
        var employees = await factory.EmployeesFromAsync(ids);
        Assert.Equal(ids.Order(), employees.Select(employee => employee.CandidateId!.Value).Order());
    }

    private static void OnlyDoneOrAlready(params BulkActivationResult[] results) => Assert.All(
        results.SelectMany(result => result.People),
        person => Assert.Contains(person.Outcome, new[] { ActivationOutcome.Done, ActivationOutcome.AlreadyActivated }));

    [Fact]
    public async Task The_same_request_twice_and_two_overlapping_requests_give_each_person_one_employee()
    {
        var (company, second, ids) = await SixAsync();
        using var owned = company;
        using var other = second;

        var same = await Task.WhenAll(company.Admin.ActivateAllAsync(ids[..3]), other.ActivateAllAsync(ids[..3]));
        var overlapping = await Task.WhenAll(company.Admin.ActivateAllAsync(ids[3..]), other.ActivateAllAsync([ids[5], ids[4], ids[3]]));

        OnlyDoneOrAlready([.. same, .. overlapping]);
        Assert.Equal(6, same.Concat(overlapping).Sum(result => result.DoneCount));
        await OneEmployeeEachAsync(company, ids);
    }

    [Fact]
    public async Task A_bulk_and_a_single_activation_both_answer()
    {
        var (company, second, ids) = await SixAsync();
        using var owned = company;
        using var other = second;

        var bulk = company.Admin.ActivateAllAsync(ids);
        var singles = ids.Reverse().Select(id => ActivationKit.ActivateOkAsync(other, id)).ToArray();
        await Task.WhenAll(singles);

        OnlyDoneOrAlready(await bulk);
        await OneEmployeeEachAsync(company, ids);
    }
}
