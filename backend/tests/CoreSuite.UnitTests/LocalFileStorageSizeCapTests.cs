using System.Security.Cryptography;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

[Trait("AC", "AC-01.38")]
public sealed class LocalFileStorageSizeCapTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"coresuite-cap-{Guid.NewGuid():N}");
    private readonly LocalFileStorageService _storage;

    public LocalFileStorageSizeCapTests() =>
        _storage = new LocalFileStorageService(_root, new AesGcmFieldProtector(RandomNumberGenerator.GetBytes(AesGcmFieldProtector.KeySizeBytes)));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task A_stream_over_10_MB_is_refused_and_nothing_is_written()
    {
        using var content = new MemoryStream(new byte[IFileStorageService.MaxContentBytes + 1]);

        await Assert.ThrowsAsync<FileTooLargeException>(() => _storage.UploadAsync(content, "big.pdf", "application/pdf", CancellationToken.None));

        // Neither a file nor an empty date directory is left behind.
        Assert.False(Directory.Exists(_root) && Directory.EnumerateFileSystemEntries(_root, "*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public async Task A_stream_of_exactly_10_MB_is_stored_and_read_back()
    {
        var bytes = RandomNumberGenerator.GetBytes((int)IFileStorageService.MaxContentBytes);
        using var content = new MemoryStream(bytes);

        var key = await _storage.UploadAsync(content, "max.pdf", "application/pdf", CancellationToken.None);

        await using var stored = await _storage.GetStreamAsync(key, CancellationToken.None);
        using var copy = new MemoryStream();
        await stored.CopyToAsync(copy);
        Assert.Equal(bytes, copy.ToArray());
    }

    [Fact]
    public void The_limit_is_10_MB()
    {
        Assert.Equal(10L * 1024 * 1024, IFileStorageService.MaxContentBytes);
    }
}
