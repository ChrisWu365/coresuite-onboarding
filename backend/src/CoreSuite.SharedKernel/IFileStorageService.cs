namespace CoreSuite.SharedKernel;

/// <summary>
/// The only way the application touches file content. Callers keep the returned storage key (never a path)
/// and serve content exclusively through authorized endpoints.
/// </summary>
public interface IFileStorageService
{
    /// <summary>Stores the content and returns the server-generated storage key.</summary>
    Task<string> UploadAsync(Stream content, string fileName, string contentType, CancellationToken ct);

    Task<Stream> GetStreamAsync(string storageKey, CancellationToken ct);

    Task DeleteAsync(string storageKey, CancellationToken ct);
}
