using System.Net;
using CoreSuite.Modules.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static CoreSuite.IntegrationTests.EmployeeSiteKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Changes to one H&amp;S document run in turn, and the database refuses a duplicate version number.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HsDocumentConcurrencyTests(ApiFactory factory)
{
    private const string UniqueVersionIndex = "ux_hs_document_versions_hs_document_id_version";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-05.4")]
    public async Task Two_simultaneous_publishes_give_strictly_sequential_versions_and_no_duplicate()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);

        var responses = await Task.WhenAll(PublishAsync(admin, created.Id, Pdf()), PublishAsync(admin, created.Id, Pdf()));

        try
        {
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
            var versions = await factory.HsVersionsAsync(created.Id);
            Assert.Equal([1, 2, 3], versions.Select(version => version.Version));
            var row = await factory.HsRowAsync(created.Id);
            Assert.Equal(3, row.CurrentVersion);
            Assert.Equal(versions[2].DocumentId, row.CurrentDocumentId);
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
    [Trait("AC", "AC-05.4")]
    public async Task Publishing_waits_for_the_row_lock_of_the_document()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // KEY SHARE conflicts only with FOR UPDATE: the publishing UPDATE (no key change) would pass it, so only the
        // handler's own lock can make the request wait.
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.hs_documents WHERE id = {created.Id} FOR KEY SHARE");

        var request = PublishAsync(admin, created.Id, Pdf());
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The publish finished while another transaction held the document's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-05.19")]
    public async Task Deactivating_waits_for_the_row_lock_of_the_document()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.hs_documents WHERE id = {created.Id} FOR KEY SHARE");

        var request = SetActiveAsync(admin, created.Id, false);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The deactivation finished while another transaction held the document's row lock.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-05.4")]
    public async Task A_duplicate_version_written_behind_the_handlers_back_is_answered_with_409_and_leaves_no_file()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        var files = factory.StoredFiles();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // With foreign-key triggers off, the raw insert takes no lock on the document rows, so the handler gets past
        // its own lock and meets the unique index on (hs_document_id, version).
        await db.Database.ExecuteSqlRawAsync("SET LOCAL session_replication_role = replica");
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.hs_document_versions (id, hs_document_id, version, document_id, published_at)
            VALUES ({Guid.NewGuid()}, {created.Id}, 2, {created.CurrentDocument.Id}, now())
            """);

        var request = PublishAsync(admin, created.Id, Pdf());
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
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.NotNull(await ErrorAsync(response, "status"));
        Assert.Equal(1, (await factory.HsRowAsync(created.Id)).CurrentVersion);
        Assert.Equal(2, (await factory.HsVersionsAsync(created.Id)).Count);
        Assert.Equal(files, factory.StoredFiles());
    }

    [Fact]
    [Trait("AC", "AC-05.4")]
    public async Task The_database_refuses_a_second_row_for_the_same_document_and_version()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.hs_document_versions (id, hs_document_id, version, document_id, published_at)
            VALUES ({Guid.NewGuid()}, {created.Id}, 1, {created.CurrentDocument.Id}, now())
            """)));

        var postgres = Assert.IsType<PostgresException>(exception is PostgresException ? exception : exception.InnerException);
        Assert.Equal(UniqueVersionIndex, postgres.ConstraintName);
    }
}
