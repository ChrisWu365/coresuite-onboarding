using System.Globalization;

namespace CoreSuite.SharedKernel;

/// <summary>Stores files on the local disk under a single root directory (a Docker volume in production).</summary>
public sealed class LocalFileStorageService : IFileStorageService
{
    private const int BufferSize = 81920;

    private readonly string _root;

    public LocalFileStorageService(string rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));
    }

    /// <summary>
    /// Builds a key of the form <c>yyyy/MM/{guid}</c>. It is derived from the clock and a random id only:
    /// the uploaded file's name is user input and must never become part of a path.
    /// </summary>
    public static string GenerateKey(DateTimeOffset now) =>
        string.Create(CultureInfo.InvariantCulture, $"{now.UtcDateTime:yyyy'/'MM}/{Guid.NewGuid():N}");

    public async Task<string> UploadAsync(Stream content, string fileName, string contentType, CancellationToken ct)
    {
        var storageKey = GenerateKey(DateTimeOffset.UtcNow);
        var path = ResolvePath(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Opened outside the try: if CreateNew itself fails, there is no file of ours to clean up.
        var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, useAsync: true);
        try
        {
            await using (file)
            {
                await content.CopyToAsync(file, ct);
            }
        }
        catch
        {
            // A failed or cancelled copy must not leave a partial file whose key nobody ever received.
            // The stream is already disposed here; an open file cannot be deleted on Windows.
            File.Delete(path);
            throw;
        }

        return storageKey;
    }

    public Task<Stream> GetStreamAsync(string storageKey, CancellationToken ct)
    {
        var path = ResolvePath(storageKey);
        return Task.FromResult<Stream>(
            new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, useAsync: true));
    }

    public Task DeleteAsync(string storageKey, CancellationToken ct)
    {
        var path = ResolvePath(storageKey);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Maps a key to a path and proves the result is inside the root. The key is normalised first, so
    /// <c>../</c> segments and absolute paths are judged by where they really point; the trailing separator
    /// in the comparison stops a sibling such as <c>/app/storage-evil</c> from passing as <c>/app/storage</c>.
    /// </summary>
    private string ResolvePath(string storageKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);

        var path = Path.GetFullPath(Path.Combine(_root, storageKey));
        if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException("The storage key does not point inside the storage root.", nameof(storageKey));
        }

        return path;
    }
}
