using System.Globalization;

namespace CoreSuite.SharedKernel;

/// <summary>
/// Stores files on the local disk under a single root directory (a Docker volume in production). The content
/// is encrypted before it is written and decrypted when it is read, so callers work with plain streams while
/// the disk, and any backup of it, only ever holds ciphertext. Each file is bound to its storage key: a file
/// put in the place of another one fails to decrypt.
/// </summary>
/// <remarks>
/// A file is held in memory while it is encrypted or decrypted. The service itself refuses more than
/// <see cref="IFileStorageService.MaxContentBytes"/> (10 MB), which keeps that acceptable and avoids a chunked file format.
/// </remarks>
public sealed class LocalFileStorageService : IFileStorageService
{
    private const int BufferSize = 81920;

    private readonly string _root;

    private readonly IFieldProtector _protector;

    public LocalFileStorageService(string rootPath, IFieldProtector protector)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        ArgumentNullException.ThrowIfNull(protector);
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));
        _protector = protector;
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

        // Read and encrypted before anything is created: a refused, failed or cancelled upload then leaves nothing behind.
        using var plain = await ReadCappedAsync(content, ct);
        var encrypted = _protector.ProtectBytes(plain.GetBuffer().AsSpan(0, (int)plain.Length), EncryptionContext(storageKey));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Opened outside the try: if CreateNew itself fails, there is no file of ours to clean up.
        var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, useAsync: true);
        try
        {
            await using (file)
            {
                await file.WriteAsync(encrypted, ct);
            }
        }
        catch
        {
            // A failed or cancelled write must not leave a partial file whose key nobody ever received.
            // The stream is already disposed here; an open file cannot be deleted on Windows.
            File.Delete(path);
            throw;
        }

        return storageKey;
    }

    /// <summary>
    /// Copies at most <see cref="IFileStorageService.MaxContentBytes"/> into memory; a larger stream is refused as
    /// soon as the limit is crossed, so it is never buffered completely.
    /// </summary>
    private static async Task<MemoryStream> ReadCappedAsync(Stream content, CancellationToken ct)
    {
        var plain = new MemoryStream();
        try
        {
            var buffer = new byte[BufferSize];
            int read;
            while ((read = await content.ReadAsync(buffer, ct)) > 0)
            {
                if (plain.Length + read > IFileStorageService.MaxContentBytes)
                {
                    throw new FileTooLargeException(IFileStorageService.MaxContentBytes);
                }

                plain.Write(buffer, 0, read);
            }

            return plain;
        }
        catch
        {
            await plain.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Returns the decrypted content. Throws <see cref="FileNotFoundException"/>,
    /// <see cref="DirectoryNotFoundException"/> or <see cref="UnauthorizedAccessException"/> when there is no
    /// readable file for the key, and <see cref="System.Security.Cryptography.CryptographicException"/> when the
    /// file was altered, belongs to another key or was written with another encryption key.
    /// </summary>
    public async Task<Stream> GetStreamAsync(string storageKey, CancellationToken ct)
    {
        var path = ResolvePath(storageKey);
        var encrypted = await File.ReadAllBytesAsync(path, ct);
        return new MemoryStream(_protector.UnprotectBytes(encrypted, EncryptionContext(storageKey)), writable: false);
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

    // The prefix keeps file contexts apart from the "schema.table.column|id" contexts of database fields.
    private static string EncryptionContext(string storageKey) => $"file|{storageKey}";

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
