using System.Net;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.HsDocumentKit;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class BulkActivationLockTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-53.11")]
    public async Task Activating_with_two_new_mandatory_documents_and_assigning_the_second_never_deadlock()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var (candidate, _) = await factory.InductedAsync(admin);
        var documents = new[] { (await CreateHsOkAsync(admin, "Lock one")).Id, (await CreateHsOkAsync(admin, "Lock two")).Id };
        var employee = (await factory.PeopleAsync(new Person("Assigned Meanwhile")))[0];
        var key = $"{DefaultTenant.Id}:hs-link-queue";
        await using var held = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, key);
        var activation = ActivationKit.PostActivateAsync(admin, candidate);
        await held.WaitForAdvisoryWaitersAsync(key, 1, activation);
        var assign = AssignHsAsync(admin, documents[1], new { employeeIds = new[] { employee } });
        await BlockedRequest.WaitAsync(assign, TimeSpan.FromSeconds(2));
        await held.ReleaseAsync();

        using var activated = await activation;
        using var assigned = await assign;

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (activated.StatusCode, assigned.StatusCode));
        foreach (var document in documents)
        {
            (await SetActiveAsync(admin, document, false)).Dispose();
        }

        await factory.DrainOutboxAsync();
    }
}
