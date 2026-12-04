namespace CoreSuite.SharedKernel;

/// <summary>
/// The only way the application touches file content. Callers keep the returned storage key (never a path)
/// and serve content exclusively through authorized endpoints.
/// </summary>
public interface IFileStorageService
{
    /// <summary>The largest file the storage accepts (10 MB). Upload validation and the storage service share this one value.</summary>
    public const long MaxContentBytes = 10 * 1024 * 1024;

    /// <summary>
    /// Stores the content and returns the server-generated storage key. Throws <see cref="FileTooLargeException"/>,
    /// and writes nothing, when the content is larger than <see cref="MaxContentBytes"/>.
    /// </summary>
    Task<string> UploadAsync(Stream content, string fileName, string contentType, CancellationToken ct);

    Task<Stream> GetStreamAsync(string storageKey, CancellationToken ct);

    Task DeleteAsync(string storageKey, CancellationToken ct);
}
