using System.Net;
using System.Text.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;
using Finbuckle.MultiTenant.Abstractions;
using Finbuckle.MultiTenant.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static CoreSuite.IntegrationTests.ContractTemplateKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The two sample downloads and the refusal of an unedited sample on every upload route (slice 20).</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class SampleDownloadTests(ApiFactory factory)
{
    private const string ContractSampleUrl = "/api/admin/contract-templates/sample";
    private const string HsSampleUrl = "/api/admin/hs-documents/sample";
    private const string Refusal = "This document still contains the sample wording. Replace the sample text, then upload it again.";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static async Task<byte[]> DownloadAsync(HttpClient admin, string url, string fileName)
    {
        using var response = await admin.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(DocxType, response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(fileName, response.Content.Headers.ContentDisposition.FileName);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.NotEmpty(bytes);
        return bytes;
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(Refusal, Assert.Single(problem.RootElement.GetProperty("errors").GetProperty("file").EnumerateArray()).GetString());
    }

    private async Task<(int Documents, int Rows, int Versions, int Audit, string Files)> HsSnapshotAsync()
    {
        var counts = await factory.QueryAsync(async db => (
            await db.Documents.CountAsync(), await db.HsDocuments.CountAsync(), await db.HsDocumentVersions.CountAsync(), await db.AuditLogs.CountAsync()));
        return (counts.Item1, counts.Item2, counts.Item3, counts.Item4, string.Join('|', factory.StoredFiles()));
    }

    [Fact]
    [Trait("AC", "AC-20.5")]
    [Trait("AC", "AC-20.8")]
    public async Task Both_samples_download_as_word_attachments()
    {
        using var admin = await AdminAsync();

        await DownloadAsync(admin, ContractSampleUrl, "contract-template-sample.docx");
        await DownloadAsync(admin, HsSampleUrl, "hs-document-sample.docx");
    }

    [Fact]
    [Trait("AC", "AC-20.10")]
    public async Task Anonymous_callers_get_401_and_non_admins_403_on_both_downloads()
    {
        using var anonymous = factory.CreateClient();
        using var staff = await factory.CreateStaffClientAsync();

        foreach (var (client, expected) in new[] { (anonymous, HttpStatusCode.Unauthorized), (staff, HttpStatusCode.Forbidden) })
        {
            using var contract = await client.GetAsync(ContractSampleUrl);
            using var hs = await client.GetAsync(HsSampleUrl);

            Assert.Equal(expected, contract.StatusCode);
            Assert.Equal(expected, hs.StatusCode);
        }
    }

    [Fact]
    [Trait("AC", "AC-20.7")]
    public async Task The_downloaded_contract_sample_is_refused_on_create_and_new_version_and_nothing_is_stored()
    {
        using var admin = await AdminAsync();
        var sample = await DownloadAsync(admin, ContractSampleUrl, "contract-template-sample.docx");
        var created = await CreateOkAsync(admin);
        var before = await factory.SnapshotAsync();
        var converted = factory.PdfConverter.Received.Count;

        using var create = await PostTemplateAsync(admin, sample, $"Sample {Guid.NewGuid():N}");
        using var publish = await PublishAsync(admin, created.Id, sample);

        await AssertRefusedAsync(create);
        await AssertRefusedAsync(publish);
        Assert.Equal(before, await factory.SnapshotAsync());
        Assert.Equal(converted, factory.PdfConverter.Received.Count);
        Assert.Equal(1, (await factory.TemplateRowAsync(created.Id)).CurrentVersion);
    }

    [Fact]
    [Trait("AC", "AC-20.6")]
    public async Task The_contract_sample_previews_like_any_valid_template()
    {
        using var admin = await AdminAsync();
        var sample = await DownloadAsync(admin, ContractSampleUrl, "contract-template-sample.docx");

        using var preview = await PreviewAsync(admin, sample);

        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal("application/pdf", preview.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    [Trait("AC", "AC-20.8")]
    public async Task The_downloaded_hs_sample_is_refused_on_create_and_new_version_before_conversion_and_nothing_is_stored()
    {
        using var admin = await AdminAsync();
        var sample = await DownloadAsync(admin, HsSampleUrl, "hs-document-sample.docx");
        var existing = await HsDocumentKit.CreateHsOkAsync(admin, $"Existing {Guid.NewGuid():N}");
        var before = await HsSnapshotAsync();
        var converted = factory.PdfConverter.Received.Count;

        using var create = await HsDocumentKit.PostHsAsync(admin, sample, $"Sample {Guid.NewGuid():N}", fileName: "sample.docx", contentType: DocxType);
        using var publish = await HsDocumentKit.PublishAsync(admin, existing.Id, sample, "sample.docx", DocxType);

        await AssertRefusedAsync(create);
        await AssertRefusedAsync(publish);
        Assert.Equal(before, await HsSnapshotAsync());
        Assert.Equal(converted, factory.PdfConverter.Received.Count);
        Assert.Single(await factory.HsVersionsAsync(existing.Id));
    }

    [Fact]
    [Trait("AC", "AC-20.9")]
    [Trait("AC", "AC-20.1")]
    public async Task A_fresh_install_seeds_the_new_default_layout_and_no_contract_or_hs_template()
    {
        // The real startup path (migrate, seed, backfill) against a new empty database: the API's own database is shared and not fresh.
        var seeded = await factory.InEmptyDatabaseAsync(async empty =>
        {
            var services = new ServiceCollection();
            // The start-up logs what it does (slice 63); the real host always has logging.
            services.AddLogging();
            services.AddSingleton(factory.Services.GetRequiredService<IFieldProtector>());
            services.AddMultiTenant<TenantInfo>();
            services.AddSingleton<ITenantDirectory>(new FixedTenantDirectory(DefaultTenant.Id));
            // Start-up runs with the owner's connection and grants the application role: both settings name this empty database.
            var emptyDatabase = new NpgsqlConnectionStringBuilder(empty.Database.GetConnectionString()).Database;
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = factory.AppConnectionString(emptyDatabase),
                ["ConnectionStrings:Owner"] = factory.OwnerConnectionStringFor(emptyDatabase),
            }).Build());
            services.AddDbContext<HrDbContext>(options => options.UseNpgsql(
                empty.Database.GetConnectionString(), npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", HrDbContext.Schema)));
            await using var provider = services.BuildServiceProvider();

            await provider.InitializeHrModuleAsync();

            return (
                await empty.ContractTemplates.CountAsync(), await empty.ContractTemplateVersions.CountAsync(),
                await empty.HsDocuments.CountAsync(), await empty.HsDocumentVersions.CountAsync(),
                await empty.EmailTemplates.AsNoTracking().Where(template => template.Key == EmailTemplateKey.Default).Select(template => template.Body).SingleAsync());
        });

        Assert.Equal((0, 0, 0, 0), (seeded.Item1, seeded.Item2, seeded.Item3, seeded.Item4));
        Assert.Equal(
            "Hello {{Name}},\n\n{{Content}}" + EmailTemplateKit.StoredSignOff,
            seeded.Item5);
    }
}
