using System.Diagnostics;
using Xunit.Abstractions;
using static CoreSuite.IntegrationTests.EmployeeImportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>500 rows with 2,000 people on record (AC-54.31).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance), Trait("AC", "AC-54.31")]
public class EmployeeImportSpeedTests(ApiFactory factory, ITestOutputHelper output)
{
    private static readonly TimeSpan Target = TimeSpan.FromSeconds(5);

    private static ImportPerson[] People(int count)
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        return [.. Enumerable.Range(0, count).Select(number => new ImportPerson
        {
            Phone = "021 123 4567",
            Born = "1990-11-02",
            Address = "1 Street",
            ContactName = "Sam",
            ContactPhone = "027 1",
            Relationship = "Partner",
            Site = $"Speed {tag} {number % 10}",
        })];
    }

    [Fact]
    public async Task Preview_and_import_answer_in_time_with_a_constant_number_of_reads()
    {
        var tenant = await factory.CreateTenantAsync(Unique("Speed"));
        using (TenantScopeKit.Working(tenant))
        {
            await factory.SeedCompanyAsync(tenant, 1800, 200, 100);
        }

        using var admin = await factory.SignInAsync(await factory.CreateAdminAsync(tenant), tenant);
        // Warm-up, with everything the measured requests do.
        await ImportOkAsync(admin, Book(People(20)));

        var (smallPreview, smallImport) = await ReadsAsync(admin, People(5));
        var (largePreview, largeImport) = await ReadsAsync(admin, People(500));

        Assert.Equal(smallPreview, largePreview);
        Assert.Equal(smallImport, largeImport);
    }

    private async Task<(int Preview, int Import)> ReadsAsync(HttpClient admin, ImportPerson[] people)
    {
        var file = Book(people);
        var reads = factory.Statements.Reads;
        var watch = Stopwatch.StartNew();
        var preview = await PreviewOkAsync(admin, file);
        var previewTime = watch.Elapsed;
        var afterPreview = factory.Statements.Reads;
        watch.Restart();
        using var response = await PostImportAsync(admin, file, preview.PreviewHash);
        var importTime = watch.Elapsed;
        var afterImport = factory.Statements.Reads;

        response.EnsureSuccessStatusCode();
        output.WriteLine($"{people.Length} rows: preview {previewTime.TotalMilliseconds:F0} ms, import {importTime.TotalMilliseconds:F0} ms, reads {afterPreview - reads} and {afterImport - afterPreview}");
        Assert.True(previewTime < Target, $"Preview took {previewTime}.");
        Assert.True(importTime < Target, $"Import took {importTime}.");
        Assert.Equal(people.Length, preview.ToImport);
        return (afterPreview - reads, afterImport - afterPreview);
    }
}
