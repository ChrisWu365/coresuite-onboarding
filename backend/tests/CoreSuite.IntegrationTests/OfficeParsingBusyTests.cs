using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.Documents;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ContractTemplateKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A request that cannot get one of the two parsing slots in time answers 503 and saves nothing.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class OfficeParsingBusyTests(ApiFactory factory)
{
    [Fact]
    public async Task A_template_upload_that_waits_too_long_answers_503_and_saves_nothing()
    {
        var before = await factory.SnapshotAsync();

        await AssertBusyAsync(client => PostTemplateAsync(client, Docx("busy"), $"Busy {Guid.NewGuid():N}"));

        Assert.Equal(before, await factory.SnapshotAsync());
    }

    [Fact]
    public Task An_import_preview_that_waits_too_long_answers_503() =>
        AssertBusyAsync(client => EmployeeImportKit.PostPreviewAsync(client, EmployeeImportKit.Book(new ImportPerson())));

    /// <summary>The wait happens inside the transaction that holds the candidate's lock, so giving up must undo all of it.</summary>
    [Fact]
    public async Task A_submission_whose_agreement_waits_too_long_answers_503_and_changes_nothing()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var (id, token) = await factory.InviteAndFillAsync(admin, requireReview: false);
        var contracts = await factory.ContractCountAsync();
        var before = await factory.SnapshotAsync();
        using var capture = factory.Logs.Start();

        await AssertBusyAsync(client =>
        {
            client.DefaultRequestHeaders.Clear();
            return PortalTestKit.PostSubmitAsync(client, token);
        });

        Assert.Equal(before, await factory.SnapshotAsync());
        Assert.Equal(contracts, await factory.ContractCountAsync());
        Assert.Empty(await factory.ContractsOfCandidateAsync(id));
        // The path of a portal request holds the link token (AC-61.3).
        var entries = factory.Logs.Entries.ToList();
        var busy = Assert.Single(entries, entry => entry.Message.StartsWith("The server was busy", StringComparison.Ordinal));
        Assert.Contains("Controller", busy.Values["Endpoint"], StringComparison.Ordinal);
        Assert.DoesNotContain(entries, entry => entry.AllText.Contains(token, StringComparison.Ordinal));
        using var again = factory.CreateClient();
        using var submitted = await PortalTestKit.PostSubmitAsync(again, token);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
    }

    private async Task AssertBusyAsync(Func<HttpClient, Task<HttpResponseMessage>> send)
    {
        var parsing = new OfficeParsing(TimeSpan.Zero);
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton(parsing)));
        using var signedIn = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        using var admin = host.CreateClient();
        foreach (var header in signedIn.DefaultRequestHeaders)
        {
            admin.DefaultRequestHeaders.Add(header.Key, header.Value);
        }
        using var first = await parsing.EnterAsync(CancellationToken.None);
        using var second = await parsing.EnterAsync(CancellationToken.None);

        using var response = await send(admin);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("5", response.Headers.GetValues("Retry-After").Single());
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;
        Assert.Equal("server_busy", problem.Extensions["reason"]?.ToString());
    }
}
