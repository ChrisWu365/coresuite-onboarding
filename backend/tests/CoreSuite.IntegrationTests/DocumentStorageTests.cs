using System.Security.Cryptography;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class DocumentStorageTests(ApiFactory factory)
{
    [Fact]
    public async Task The_ten_document_types_are_seeded()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();

        var codes = await db.DocumentTypes.OrderBy(type => type.Id).Select(type => type.Code).ToListAsync();

        Assert.Equal(
            ["CandidateDocs", "IdDocs", "EmploymentContracts", "SignedContracts", "HsDocs", "Qualifications", "Other", "RightToWork", "ContractTemplates", "HsAcknowledgements"],
            codes);
    }

    [Fact]
    public async Task Hr_migrations_are_recorded_in_the_hr_schema()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();

        var applied = await db.Database
            .SqlQuery<string>($"""SELECT "MigrationId" AS "Value" FROM hr."__EFMigrationsHistory" """)
            .ToListAsync();

        Assert.Contains(applied, migration => migration.EndsWith("_InitialHr", StringComparison.Ordinal));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task A_file_is_uploaded_recorded_read_back_identical_and_deleted()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorageService>();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        var content = RandomNumberGenerator.GetBytes(200_000);
        const string fileName = "passport scan.pdf";

        string storageKey;
        using (var upload = new MemoryStream(content))
        {
            storageKey = await storage.UploadAsync(upload, fileName, "application/pdf", CancellationToken.None);
        }

        var otherTypeId = await db.DocumentTypes.Where(type => type.Code == "Other").Select(type => type.Id).SingleAsync();
        var document = new Document
        {
            DocumentTypeId = otherTypeId,
            OriginalFileName = fileName,
            ContentType = "application/pdf",
            SizeBytes = content.Length,
            StorageKey = storageKey,
        };
        db.Documents.Add(document);
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        var saved = await db.Documents.Include(row => row.DocumentType).SingleAsync(row => row.Id == document.Id);
        Assert.NotEqual(Guid.Empty, saved.Id);
        Assert.Equal("Other", saved.DocumentType?.Code);
        Assert.Equal(fileName, saved.OriginalFileName);
        Assert.Equal("application/pdf", saved.ContentType);
        Assert.Equal(content.Length, saved.SizeBytes);

        using var readBack = new MemoryStream();
        await using (var stored = await storage.GetStreamAsync(saved.StorageKey, CancellationToken.None))
        {
            await stored.CopyToAsync(readBack);
        }

        Assert.Equal(content, readBack.ToArray());

        // The file lives under the configured root and the user's file name is not part of its path.
        var storedFile = Assert.Single(Directory.GetFiles(factory.StoragePath, Path.GetFileName(storageKey), SearchOption.AllDirectories));
        Assert.DoesNotContain("passport", storedFile);

        await storage.DeleteAsync(saved.StorageKey, CancellationToken.None);

        Assert.False(File.Exists(storedFile));
        await Assert.ThrowsAsync<FileNotFoundException>(() => storage.GetStreamAsync(saved.StorageKey, CancellationToken.None));
    }

    [Fact]
    public async Task Two_documents_cannot_share_a_storage_key()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        var storageKey = LocalFileStorageService.GenerateKey(DateTimeOffset.UtcNow);

        db.Documents.Add(NewDocument(storageKey));
        await db.SaveChangesAsync();
        db.Documents.Add(NewDocument(storageKey));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task A_document_cannot_reference_an_unknown_type()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();

        db.Documents.Add(NewDocument(LocalFileStorageService.GenerateKey(DateTimeOffset.UtcNow), documentTypeId: 99));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    internal static Document NewDocument(string storageKey, short documentTypeId = 7) => new()
    {
        DocumentTypeId = documentTypeId,
        OriginalFileName = "file.txt",
        ContentType = "text/plain",
        SizeBytes = 1,
        StorageKey = storageKey,
    };
}
