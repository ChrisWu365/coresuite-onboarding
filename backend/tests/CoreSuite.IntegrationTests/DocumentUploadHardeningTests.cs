using System.Net;
using System.Net.Http.Headers;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.UploadCandidateDocument;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Uploads at their edges: hostile file names and a storage that fails after the database has committed.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class DocumentUploadHardeningTests(ApiFactory factory)
{
    private async Task<(Guid Id, string Token)> NewCandidateAsync()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        return (created.Candidate.Id, TokenOf(created));
    }

    [Theory]
    [InlineData("evil\r\nSet-Cookie: session=stolen.pdf")]
    [InlineData("tab\tname.pdf")]
    public async Task A_file_name_with_control_characters_sent_as_an_encoded_file_name_returns_400(string fileName)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var filesBefore = factory.StoredFiles();
        var file = new ByteArrayContent(Pdf());
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        // filename* (RFC 5987) percent-encodes the name, so the CR/LF travel through HTTP and reach the server intact.
        file.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data") { Name = "\"file\"", FileNameStar = fileName };
        Assert.Contains("filename*=utf-8''", file.Headers.ContentDisposition.ToString());
        using var form = new MultipartFormDataContent { file, { new StringContent("2"), "documentTypeId" } };

        using var response = await client.PostAsync($"{PortalUrl}/{token}/documents", form);

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "file", "File name must not contain control characters.");
        Assert.Empty(await factory.DocumentsOfAsync(id));
        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Equal([CandidateAuditActions.Created], await factory.AuditActionsAsync(id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_replacement_still_succeeds_when_the_old_file_cannot_be_deleted(bool accessDenied)
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        var first = await UploadAsync(client, token, Pdf(), DocumentTypeIds.IdDocs, "first.pdf");
        var oldKey = Assert.Single(await factory.DocumentsOfAsync(id)).StorageKey;
        await using var scope = factory.Services.CreateAsyncScope();
        scope.TenantDb();
        var storage = new DeleteFailingStorage(scope.ServiceProvider.GetRequiredService<IFileStorageService>(), oldKey, accessDenied);
        var logger = new RecordingLogger();
        // The real handler and database, with a storage that refuses to delete the replaced file.
        var handler = ActivatorUtilities.CreateInstance<UploadCandidateDocumentHandler>(scope.ServiceProvider, storage, logger);
        var pdf = Pdf(3000);
        using var content = new MemoryStream(pdf);
        var file = new FormFile(content, 0, pdf.Length, "file", "second private name.pdf") { Headers = new HeaderDictionary(), ContentType = "application/pdf" };

        var result = await handler.HandleAsync(
            token, new UploadCandidateDocumentRequest { File = file, DocumentTypeId = DocumentTypeIds.IdDocs }, CancellationToken.None);

        // The upload is committed and reported as a success; the row points at the new file.
        Assert.True(result.IsSuccess);
        Assert.Equal(first.Id, result.Value.Id);
        var row = Assert.Single(await factory.DocumentsOfAsync(id));
        Assert.NotEqual(oldKey, row.StorageKey);
        Assert.Equal("second private name.pdf", row.OriginalFileName);
        Assert.True(File.Exists(factory.StoredPath(row.StorageKey)));
        Assert.Equal(1, storage.RefusedDeletes);
        Assert.Contains(CandidateAuditActions.DocumentReplaced, await factory.AuditActionsAsync(id));

        // The leftover file is reported for clean-up by document id, without the file name or anything personal.
        var warning = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains(first.Id.ToString(), warning.Message);
        Assert.DoesNotContain("private", warning.Message);
        Assert.DoesNotContain("first.pdf", warning.Message);
    }

    [Fact]
    public async Task An_unexpected_storage_failure_while_deleting_the_old_file_is_not_hidden()
    {
        var (id, token) = await NewCandidateAsync();
        using var client = factory.CreateClient();
        await UploadAsync(client, token, Pdf(), DocumentTypeIds.IdDocs);
        var oldKey = Assert.Single(await factory.DocumentsOfAsync(id)).StorageKey;
        await using var scope = factory.Services.CreateAsyncScope();
        scope.TenantDb();
        var storage = new DeleteFailingStorage(scope.ServiceProvider.GetRequiredService<IFileStorageService>(), oldKey, new InvalidOperationException("bug"));
        var handler = ActivatorUtilities.CreateInstance<UploadCandidateDocumentHandler>(scope.ServiceProvider, storage, new RecordingLogger());
        var pdf = Pdf();
        using var content = new MemoryStream(pdf);
        var file = new FormFile(content, 0, pdf.Length, "file", "second.pdf") { Headers = new HeaderDictionary(), ContentType = "application/pdf" };
        var request = new UploadCandidateDocumentRequest { File = file, DocumentTypeId = DocumentTypeIds.IdDocs };

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleAsync(token, request, CancellationToken.None));
    }

    /// <summary>The real storage, except that deleting one chosen key fails as a locked or protected file would.</summary>
    private sealed class DeleteFailingStorage(IFileStorageService inner, string failingKey, Exception failure) : IFileStorageService
    {
        public DeleteFailingStorage(IFileStorageService inner, string failingKey, bool accessDenied)
            : this(inner, failingKey, accessDenied ? new UnauthorizedAccessException("Access is denied.") : new IOException("The file is in use."))
        {
        }

        public int RefusedDeletes { get; private set; }

        public Task<string> UploadAsync(Stream content, string fileName, string contentType, CancellationToken ct) =>
            inner.UploadAsync(content, fileName, contentType, ct);

        public Task<Stream> GetStreamAsync(string storageKey, CancellationToken ct) => inner.GetStreamAsync(storageKey, ct);

        public Task DeleteAsync(string storageKey, CancellationToken ct)
        {
            if (storageKey != failingKey)
            {
                return inner.DeleteAsync(storageKey, ct);
            }

            RefusedDeletes++;
            return Task.FromException(failure);
        }
    }

    private sealed class RecordingLogger : ILogger<UploadCandidateDocumentHandler>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
