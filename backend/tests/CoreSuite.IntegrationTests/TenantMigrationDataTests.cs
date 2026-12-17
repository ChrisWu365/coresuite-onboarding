using System.Text;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Finbuckle.MultiTenant.Abstractions;
using Finbuckle.MultiTenant.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static CoreSuite.IntegrationTests.TenantMigrationKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What the hr migration of slice 39 leaves usable: a failed run, stored secrets and files, and portal links that already exist (AC-29.3, 29.4, 29.22).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantMigrationDataTests(ApiFactory factory)
{
    private const string LastMigrationBefore = "Slice27AssignmentDates";

    private string ApiConnection => factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default")!;

    [Fact]
    [Trait("AC", "AC-29.3")]
    public async Task A_migration_that_fails_changes_nothing_and_running_it_again_finishes_the_job()
    {
        await using var scratch = await ScratchDatabase.CreateAsync(ApiConnection);
        await using var db = scratch.NewContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(LastMigrationBefore);
        await using var connection = await scratch.OpenAsync();
        await InsertRowAsync(connection, "sites");
        // A relation that already owns the name of a constraint the migration adds late, after it has changed other tables.
        await ExecuteAsync(connection, "CREATE TABLE hr.ak_hs_documents_tenant_id_id (x int)");

        await Assert.ThrowsAnyAsync<Exception>(() => migrator.MigrateAsync());

        Assert.Equal(0L, await ScalarAsync(connection, "SELECT count(*) FROM information_schema.columns WHERE table_schema = 'hr' AND column_name = 'tenant_id'"));
        Assert.Equal(0L, await ScalarAsync(connection, "SELECT count(*) FROM hr.\"__EFMigrationsHistory\" WHERE \"MigrationId\" LIKE '%Slice39TenantData'"));
        Assert.Equal(1L, await ScalarAsync(connection, "SELECT count(*) FROM hr.sites"));

        await ExecuteAsync(connection, "DROP TABLE hr.ak_hs_documents_tenant_id_id");
        await migrator.MigrateAsync();

        Assert.Equal(1L, await ScalarAsync(connection, $"SELECT count(*) FROM hr.sites WHERE tenant_id = '{DefaultTenant.Id}'"));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    [Trait("AC", "AC-29.4")]
    public async Task A_secret_and_a_file_stored_before_the_migration_are_still_readable_after_it()
    {
        var protector = factory.Services.GetRequiredService<IFieldProtector>();
        var storage = factory.Services.GetRequiredService<IFileStorageService>();
        var content = Encoding.UTF8.GetBytes("%PDF-1.7 signed before the migration");
        await using var upload = new MemoryStream(content);
        var key = await storage.UploadAsync(upload, "signed.pdf", "application/pdf", CancellationToken.None);

        await using var scratch = await ScratchDatabase.CreateAsync(ApiConnection);
        await using var db = scratch.NewContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(LastMigrationBefore);
        await using var connection = await scratch.OpenAsync();
        await InsertRowAsync(connection, "candidates");
        await InsertRowAsync(connection, "employees");
        await InsertRowAsync(connection, "documents");
        var employeeId = Guid.Parse(await ScalarTextAsync(connection, "SELECT id::text FROM hr.employees"));
        var email = protector.Protect("kept@example.com", $"hr.employees.email|{employeeId:D}");
        await ExecuteAsync(connection, "UPDATE hr.employees SET email = @email", ("email", email));
        await ExecuteAsync(connection, "UPDATE hr.documents SET storage_key = @key", ("key", key));

        await migrator.MigrateAsync();

        await using var read = new NpgsqlCommand("SELECT id, email FROM hr.employees", connection);
        await using (var reader = await read.ExecuteReaderAsync())
        {
            Assert.True(await reader.ReadAsync());
            Assert.Equal(email, reader.GetString(1));
            Assert.Equal("kept@example.com", protector.Unprotect(reader.GetString(1), $"hr.employees.email|{reader.GetGuid(0):D}"));
        }

        var stored = await ScalarTextAsync(connection, "SELECT storage_key FROM hr.documents");
        await using var file = await storage.GetStreamAsync(stored, CancellationToken.None);
        using var copy = new MemoryStream();
        await file.CopyToAsync(copy);
        Assert.Equal(content, copy.ToArray());
    }

    [Fact]
    [Trait("AC", "AC-29.4")]
    public async Task A_signed_agreement_pdf_written_before_the_migration_is_still_readable_and_matches_the_hash_recorded_with_its_signature()
    {
        var storage = factory.Services.GetRequiredService<IFileStorageService>();
        var content = Encoding.UTF8.GetBytes("%PDF-1.7 sealed before the migration");
        await using var upload = new MemoryStream(content);
        var key = await storage.UploadAsync(upload, "agreement-signed.pdf", "application/pdf", CancellationToken.None);

        await using var scratch = await ScratchDatabase.CreateAsync(ApiConnection);
        await using var db = scratch.NewContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(LastMigrationBefore);
        await using var connection = await scratch.OpenAsync();
        // A signature is the candidate's, on a contract, and names the sealed document it produced.
        foreach (var table in new[] { "candidates", "documents", "contracts", "contract_signatures" })
        {
            await InsertRowAsync(connection, table);
        }

        await ExecuteAsync(connection, "UPDATE hr.documents SET storage_key = @key", ("key", key));
        await ExecuteAsync(connection, "UPDATE hr.contract_signatures SET signed_sha256 = @hash", ("hash", SigningKit.Sha256(content)));

        await migrator.MigrateAsync();

        // Found through the signature, as the download of the signed agreement finds it.
        var stored = await ScalarTextAsync(connection,
            "SELECT d.storage_key FROM hr.contract_signatures s JOIN hr.documents d ON d.id = s.signed_document_id AND d.tenant_id = s.tenant_id");
        await using var file = await storage.GetStreamAsync(stored, CancellationToken.None);
        using var copy = new MemoryStream();
        await file.CopyToAsync(copy);
        Assert.Equal(content, copy.ToArray());
        Assert.Equal(await ScalarTextAsync(connection, "SELECT signed_sha256 FROM hr.contract_signatures"), SigningKit.Sha256(copy.ToArray()));
    }

    [Fact]
    [Trait("AC", "AC-29.22")]
    public async Task Portal_links_issued_before_the_migration_resolve_to_the_default_tenant()
    {
        await using var scratch = await ScratchDatabase.CreateAsync(ApiConnection);
        await using var db = scratch.NewContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(LastMigrationBefore);
        await using var connection = await scratch.OpenAsync();
        foreach (var table in new[] { "candidates", "employees", "hs_links" })
        {
            await InsertRowAsync(connection, table);
        }

        var candidateToken = $"old-candidate-{Guid.NewGuid():N}";
        var hsToken = $"old-hs-{Guid.NewGuid():N}";
        await ExecuteAsync(connection, "UPDATE hr.candidates SET token_hash = @hash", ("hash", CandidateToken.Hash(candidateToken)));
        await ExecuteAsync(connection, "UPDATE hr.hs_links SET token_hash = @hash", ("hash", CandidateToken.Hash(hsToken)));

        await migrator.MigrateAsync();

        var services = new ServiceCollection();
        services.AddMultiTenant<TenantInfo>();
        services.AddDbContext<HrDbContext>(options => options.UseNpgsql(scratch.ConnectionString));
        await using var provider = services.BuildServiceProvider();
        var links = new PortalLinkTenants(provider.GetRequiredService<IServiceScopeFactory>());
        Assert.Equal(DefaultTenant.Id, await links.FindAsync(candidateToken, CancellationToken.None));
        Assert.Equal(DefaultTenant.Id, await links.FindAsync(hsToken, CancellationToken.None));
        Assert.Equal(PortalLinkTenants.UnknownLinkTenantId, await links.FindAsync("never-issued", CancellationToken.None));
    }
}
