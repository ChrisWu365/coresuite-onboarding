using CoreSuite.Modules.Identity.Platform.Deletion;

namespace CoreSuite.IntegrationTests;

/// <summary>The list outside the database: without it in order, nothing is deleted (slice 60).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantDeletionListTests(ApiFactory factory) : DeletionRoundTest(factory)
{
    private readonly ApiFactory _factory = factory;

    private string Folder => Path.GetDirectoryName(_factory.DeletionListPath)!;

    private async Task<string> DueCompanyAsync()
    {
        var company = await _factory.NewExportCompanyAsync();
        await _factory.RequestAsync(company.TenantId);
        return company.TenantId;
    }

    [Fact]
    [Trait("AC", "AC-60.20")]
    public async Task A_missing_list_is_made_from_the_proofs_in_the_database()
    {
        var first = await DueCompanyAsync();
        await _factory.RunRoundAsync();
        File.Delete(_factory.DeletionListPath);

        await _factory.RunRoundAsync();

        Assert.Single(await _factory.LinesOfAsync(first));
        Assert.False(File.Exists(_factory.DeletionListPath + ".tmp"));
    }

    [Fact]
    [Trait("AC", "AC-60.20")]
    public async Task With_an_unreadable_list_nothing_is_deleted_and_an_error_is_logged()
    {
        var id = await DueCompanyAsync();
        Directory.CreateDirectory(Folder);
        await File.WriteAllTextAsync(_factory.DeletionListPath, "{\"tenantId\":\"half");

        using (_factory.Logs.Start())
        {
            await _factory.RunRoundAsync();
            Assert.Contains(_factory.Errors(), message => message.Contains(nameof(DeletedCompanyListException), StringComparison.Ordinal));
        }

        Assert.Equal(1, await _factory.CompanyCountAsync(id));
        Assert.Equal("{\"tenantId\":\"half", await File.ReadAllTextAsync(_factory.DeletionListPath));
        File.Delete(_factory.DeletionListPath);
        await _factory.RunRoundAsync();
        Assert.Equal(0, await _factory.CompanyCountAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-60.20")]
    public async Task With_a_list_that_cannot_be_written_nothing_is_deleted()
    {
        var id = await DueCompanyAsync();
        // A file where the folder belongs: nothing can be written there, on every system.
        await File.WriteAllTextAsync(Folder, "not a folder");

        using (_factory.Logs.Start())
        {
            await _factory.RunRoundAsync();
            Assert.Contains(_factory.Errors(), message => message.Contains(nameof(DeletedCompanyListException), StringComparison.Ordinal));
        }

        Assert.Equal((1L, "Scheduled"), (await _factory.CompanyCountAsync(id), await _factory.StatusOfAsync(id)));
    }
}
