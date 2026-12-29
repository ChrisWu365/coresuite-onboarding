using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;
using static CoreSuite.IntegrationTests.DataExportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>AC-51.21: a company with 200 current and 1,800 former employees and 6,000 files.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DataExportSpeedTests(ApiFactory factory, ITestOutputHelper output)
{
    private const int FileCount = 6000;
    private const int FileBytes = 4 * 1024;

    private sealed record Measure(TimeSpan DataPart, TimeSpan Total, long Bytes);

    [Fact]
    [Trait("AC", "AC-51.21")]
    public async Task A_large_company_is_exported_fast_with_a_flat_number_of_statements_and_little_memory()
    {
        var small = await LargeCompanyAsync(current: 5, former: 0, files: 5);
        var first = await LargeCompanyAsync(current: 200, former: 1800, files: FileCount);
        var second = await LargeCompanyAsync(current: 200, former: 1800, files: FileCount);
        try
        {
            var statementsOfSmall = await StatementsAsync(small);
            var statementsOfLarge = await StatementsAsync(first);

            var (one, memoryOfOne) = await MemoryAsync(() => DownloadAsync(first));
            var (two, memoryOfTwo) = await MemoryAsync(() => Task.WhenAll(DownloadAsync(first), DownloadAsync(second)));

            output.WriteLine($"Statements: small {statementsOfSmall}, large {statementsOfLarge}");
            output.WriteLine($"One export: data {one.DataPart.TotalSeconds:F1} s, total {one.Total.TotalSeconds:F1} s, {one.Bytes / 1024 / 1024} MB, memory +{memoryOfOne} MB");
            foreach (var each in two)
            {
                output.WriteLine($"Two at once: data {each.DataPart.TotalSeconds:F1} s, total {each.Total.TotalSeconds:F1} s, memory +{memoryOfTwo} MB");
            }

            Assert.Equal(statementsOfSmall, statementsOfLarge);
            Assert.All(two.Append(one), each => Assert.True(each.DataPart < TimeSpan.FromSeconds(15), $"The data part took {each.DataPart}."));
            Assert.True(memoryOfOne < 150 && memoryOfTwo < 150, $"Memory grew by {memoryOfOne} and {memoryOfTwo} MB.");
        }
        finally
        {
            await DeleteFilesAsync(first, second, small);
        }
    }

    private async Task<int> StatementsAsync(ExportCompany company)
    {
        var prepared = await factory.PrepareOkAsync(company);
        var before = factory.Statements.Count;
        using var response = await DataExportKit.DownloadAsync(factory, prepared.Id, prepared.Cookie);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return factory.Statements.Count - before;
    }

    // The bytes are read and thrown away; the data part ends where the name of the first file of a person appears.
    private async Task<Measure> DownloadAsync(ExportCompany company)
    {
        var prepared = await factory.PrepareOkAsync(company);
        using var browser = factory.CreateDefaultClient();
        browser.Timeout = TimeSpan.FromMinutes(10);
        using var request = new HttpRequestMessage(HttpMethod.Get, FileUrl(prepared.Id));
        request.Headers.Add("Cookie", prepared.Cookie);
        var clock = Stopwatch.StartNew();
        using var response = await browser.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var body = await response.Content.ReadAsStreamAsync();
        var buffer = new byte[64 * 1024];
        TimeSpan? data = null;
        long total = 0;
        int read;
        while ((read = await body.ReadAsync(buffer)) > 0)
        {
            total += read;
            if (data is null && Encoding.Latin1.GetString(buffer, 0, read).Contains("files/employees/", StringComparison.Ordinal))
            {
                data = clock.Elapsed;
            }
        }

        Assert.NotNull(data);
        return new Measure(data.Value, clock.Elapsed, total);
    }

    private static async Task<(T Result, long Megabytes)> MemoryAsync<T>(Func<Task<T>> work)
    {
        var baseline = GC.GetTotalMemory(forceFullCollection: true);
        var peak = baseline;
        var running = work();
        while (!running.IsCompleted)
        {
            await Task.WhenAny(running, Task.Delay(500));
            peak = Math.Max(peak, GC.GetTotalMemory(forceFullCollection: true));
        }

        return (await running, (peak - baseline) / 1024 / 1024);
    }

    private async Task<ExportCompany> LargeCompanyAsync(int current, int former, int files)
    {
        var company = await factory.NewExportCompanyAsync();
        await factory.SeedCompanyAsync(company.TenantId, current, former, applicants: 0);
        var storage = factory.Services.GetRequiredService<IFileStorageService>();
        var keys = new string[files];
        var content = RandomNumberGenerator.GetBytes(FileBytes);
        for (var i = 0; i < files; i++)
        {
            keys[i] = await storage.UploadAsync(new MemoryStream(content), "x.pdf", "application/pdf", default);
        }

        await using var owner = await factory.OpenOwnerAsync();
        await RowSecurityKit.ExecuteAsync(owner, $"""
            WITH people AS (SELECT id, row_number() OVER (ORDER BY id) - 1 AS n, count(*) OVER () AS total FROM hr.employees WHERE tenant_id = '{company.TenantId}')
            INSERT INTO hr.documents (id, document_type_id, employee_id, original_file_name, content_type, size_bytes, storage_key,
                                      created_at, created_by, updated_at, updated_by, tenant_id)
            SELECT gen_random_uuid(), 7, people.id, 'scan.pdf', 'application/pdf', {FileBytes}, file.key, now(), 'test', now(), 'test', '{company.TenantId}'
            FROM unnest(@keys) WITH ORDINALITY AS file(key, n) JOIN people ON people.n = (file.n - 1) % people.total
            """, ("keys", keys));
        return company;
    }

    private async Task DeleteFilesAsync(params ExportCompany[] companies)
    {
        var storage = factory.Services.GetRequiredService<IFileStorageService>();
        foreach (var company in companies)
        {
            foreach (var key in await factory.OwnerStringsAsync($"SELECT storage_key FROM hr.documents WHERE tenant_id = '{company.TenantId}'"))
            {
                await storage.DeleteAsync(key, default);
            }
        }
    }
}
