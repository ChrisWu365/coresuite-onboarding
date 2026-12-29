using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ActivationKit;
using static CoreSuite.IntegrationTests.EmployeeImportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// An import and another request about the same email at the same moment (AC-54.23). Both queue for the lock of the address,
/// which is granted in the order of arrival, so each order is run and not left to chance.
/// </summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce), Trait("AC", "AC-54.23")]
public class EmployeeImportRaceTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<(HttpResponseMessage Import, HttpResponseMessage Other)> RaceAsync(
        string email, bool importFirst, Func<Task<HttpResponseMessage>> import, Func<Task<HttpResponseMessage>> other)
    {
        var key = $"{DefaultTenant.Id}:{email}";
        await using var held = await HeldLocks.TakeAdvisoryAsync(factory.OwnerConnectionString, key);
        var first = (importFirst ? import : other)();
        await held.WaitForAdvisoryWaitersAsync(key, 1, first);
        var second = (importFirst ? other : import)();
        await held.WaitForAdvisoryWaitersAsync(key, 2, second);
        await held.ReleaseAsync();
        var responses = await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(30));
        return importFirst ? (responses[0], responses[1]) : (responses[1], responses[0]);
    }

    private Task<int> HoldersAsync(string email) => factory.QueryAsync(async db =>
    {
        var fingerprint = factory.Services.GetRequiredService<IFieldProtector>().FingerprintOf(email);
        return await db.EmployedWithFingerprint(fingerprint).CountAsync()
            + await db.Candidates.CountAsync(candidate => EF.Property<string>(candidate, PersonEmails.IndexColumn) == fingerprint
                && candidate.Status != CandidateStatus.Closed && candidate.ConvertedEmployeeId == null);
    });

    private static async Task AssertStatusAsync(HttpStatusCode expected, HttpResponseMessage response) =>
        Assert.True(response.StatusCode == expected, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

    // The candidate is open when the file is checked, so the row has an error then; only the activation can change that.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_import_and_an_activation_end_with_one_holder(bool importFirst)
    {
        using var admin = await AdminAsync();
        using var other = await AdminAsync();
        var person = new ImportPerson();
        var (id, token) = await factory.ContractSignedAsync(admin, person.Email);
        (await factory.SignInductionOkAsync(token, id)).Dispose();
        var file = Book(person);
        var hash = (await PreviewOkAsync(admin, file)).PreviewHash;

        var (import, activation) = await RaceAsync(
            person.Email!, importFirst, () => PostImportAsync(admin, file, hash), () => PostActivateAsync(other, id));

        await AssertStatusAsync(HttpStatusCode.OK, activation);
        await AssertStatusAsync(importFirst ? HttpStatusCode.BadRequest : HttpStatusCode.Conflict, import);
        Assert.Equal(1, await HoldersAsync(person.Email!));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_import_and_a_new_candidate_end_with_one_holder(bool importFirst)
    {
        using var admin = await AdminAsync();
        using var other = await AdminAsync();
        var person = new ImportPerson();
        await ContractTemplateKit.EnsureActiveTemplateAsync(admin);
        var file = Book(person);
        var hash = (await PreviewOkAsync(admin, file)).PreviewHash;
        var candidate = new
        {
            fullName = "Jane Doe",
            email = person.Email,
            positionTitle = "Cook",
            payRate = 25.5m,
            startDate = CandidatesApiTests.FutureStartDate,
            sendEmail = false,
        };

        var (import, created) = await RaceAsync(
            person.Email!, importFirst, () => PostImportAsync(admin, file, hash),
            () => other.PostAsJsonAsync(CandidatesApiTests.CandidatesUrl, candidate));

        await AssertStatusAsync(importFirst ? HttpStatusCode.OK : HttpStatusCode.Conflict, import);
        await AssertStatusAsync(importFirst ? HttpStatusCode.Conflict : HttpStatusCode.Created, created);
        Assert.Equal(1, await HoldersAsync(person.Email!));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_import_and_an_email_change_end_with_one_holder(bool importFirst)
    {
        using var admin = await AdminAsync();
        using var other = await AdminAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var person = new ImportPerson();
        var file = Book(person);
        var hash = (await PreviewOkAsync(admin, file)).PreviewHash;
        var update = EmployeeTestKit.ValidUpdate();
        update["email"] = person.Email;

        var (import, changed) = await RaceAsync(
            person.Email!, importFirst, () => PostImportAsync(admin, file, hash),
            () => EmployeeTestKit.PutAsync(other, employee.Id, update));

        await AssertStatusAsync(importFirst ? HttpStatusCode.OK : HttpStatusCode.Conflict, import);
        await AssertStatusAsync(importFirst ? HttpStatusCode.Conflict : HttpStatusCode.OK, changed);
        Assert.Equal(1, await HoldersAsync(person.Email!));
    }
}
