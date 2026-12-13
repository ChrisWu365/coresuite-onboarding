using System.Net;
using CoreSuite.Modules.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ContractTemplateKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Changes to one template run in turn, and the database refuses a duplicate version number.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ContractTemplateConcurrencyTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-12.14")]
    public async Task Two_simultaneous_publishes_get_consecutive_distinct_versions()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin);

        var responses = await Task.WhenAll(PublishAsync(admin, created.Id, Docx("a")), PublishAsync(admin, created.Id, Docx("b")));

        try
        {
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
            var versions = await factory.TemplateVersionsAsync(created.Id);
            Assert.Equal([1, 2, 3], versions.Select(version => version.Version));
            Assert.Equal(3, (await factory.TemplateRowAsync(created.Id)).CurrentVersion);
            Assert.Equal(3, versions.Select(version => version.DocumentId).Distinct().Count());
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    [Trait("AC", "AC-12.14")]
    public async Task Publishing_waits_for_the_row_lock_of_the_template()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // KEY SHARE conflicts only with FOR UPDATE: the publishing UPDATE (no key change) would pass it, so only the
        // handler's own lock can make the request wait.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.contract_templates WHERE id = {created.Id} FOR KEY SHARE");

        var request = PublishAsync(admin, created.Id, Docx());
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The publish finished while another transaction held the template's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-12.13")]
    public async Task Deactivating_waits_for_the_row_lock_of_the_template()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.contract_templates WHERE id = {created.Id} FOR KEY SHARE");

        var request = SetActiveAsync(admin, created.Id, false);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The deactivation finished while another transaction held the template's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-12.13")]
    public async Task A_publish_that_waited_for_a_deactivation_sees_it_and_is_refused()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin);
        var before = await factory.SnapshotAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // The deactivation is uncommitted while the publish arrives; the publish must wait and then re-read the committed row.
        await db.Database.ExecuteSqlAsync($"UPDATE hr.contract_templates SET is_active = false WHERE id = {created.Id}");

        var request = PublishAsync(admin, created.Id, Docx());
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The publish finished while a deactivation was still uncommitted.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(before, await factory.SnapshotAsync());
    }

    [Fact]
    [Trait("AC", "AC-12.14")]
    public async Task A_duplicate_version_written_behind_the_handlers_back_is_answered_with_409_and_leaves_no_file()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin);
        var documentId = (await factory.TemplateVersionsAsync(created.Id))[0].DocumentId;
        var files = factory.StoredFiles();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // With foreign-key triggers off, the raw insert takes no lock on the template row, so the handler gets past
        // its own lock and meets the unique index on (contract_template_id, version).
        await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.contract_template_versions (id, contract_template_id, version, document_id, published_at, published_by)
            VALUES ({Guid.NewGuid()}, {created.Id}, 2, {documentId}, now(), 'raw')
            """);

        var request = PublishAsync(admin, created.Id, Docx());
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The publish finished although an uncommitted row held the unique index entry.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "status", "Another version was published at the same time. Reload and try again.");
        Assert.Equal(1, (await factory.TemplateRowAsync(created.Id)).CurrentVersion);
        Assert.Equal(2, (await factory.TemplateVersionsAsync(created.Id)).Count);
        Assert.Equal(files, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-12.14")]
    public async Task The_database_refuses_a_second_row_for_the_same_template_and_version()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin);
        var documentId = (await factory.TemplateVersionsAsync(created.Id))[0].DocumentId;

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => factory.QueryAsync(context => context.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.contract_template_versions (id, contract_template_id, version, document_id, published_at, published_by)
            VALUES ({Guid.NewGuid()}, {created.Id}, 1, {documentId}, now(), 'raw')
            """)));

        var postgres = Assert.IsType<Npgsql.PostgresException>(exception is Npgsql.PostgresException ? exception : exception.InnerException);
        Assert.Equal("ux_contract_template_versions_contract_template_id_version", postgres.ConstraintName);
    }
}
