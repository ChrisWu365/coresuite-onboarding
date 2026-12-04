using System.Security.Cryptography;
using System.Text;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>Files are encrypted on disk and each one is bound to its storage key.</summary>
public sealed class EncryptedFileStorageTests : IDisposable
{
    private static readonly byte[] Key = RandomNumberGenerator.GetBytes(AesGcmFieldProtector.KeySizeBytes);

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"coresuite-storage-{Guid.NewGuid():N}");
    private readonly LocalFileStorageService _storage;

    public EncryptedFileStorageTests()
    {
        _storage = new LocalFileStorageService(_root, new AesGcmFieldProtector(Key));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private async Task<string> UploadAsync(byte[] content)
    {
        using var stream = new MemoryStream(content);
        return await _storage.UploadAsync(stream, "passport.pdf", "application/pdf", CancellationToken.None);
    }

    private static async Task<byte[]> ReadAsync(LocalFileStorageService storage, string key)
    {
        using var readBack = new MemoryStream();
        await using (var stored = await storage.GetStreamAsync(key, CancellationToken.None))
        {
            await stored.CopyToAsync(readBack);
        }

        return readBack.ToArray();
    }

    [Fact]
    public async Task The_file_on_disk_is_ciphertext_and_reads_back_as_the_original()
    {
        var content = Encoding.ASCII.GetBytes("%PDF-1.7 CONFIDENTIAL-PASSPORT-NUMBER-LK123456");

        var key = await UploadAsync(content);

        var onDisk = await File.ReadAllBytesAsync(Path.Combine(_root, key));
        Assert.Equal(12 + content.Length + 16, onDisk.Length);
        var text = Encoding.Latin1.GetString(onDisk);
        Assert.DoesNotContain("%PDF-", text);
        Assert.DoesNotContain("CONFIDENTIAL", text);
        Assert.Equal(content, await ReadAsync(_storage, key));
    }

    [Fact]
    public async Task The_same_content_is_stored_differently_every_time()
    {
        var content = RandomNumberGenerator.GetBytes(1000);

        var first = await UploadAsync(content);
        var second = await UploadAsync(content);

        Assert.NotEqual(await File.ReadAllBytesAsync(Path.Combine(_root, first)), await File.ReadAllBytesAsync(Path.Combine(_root, second)));
    }

    [Fact]
    public async Task A_file_moved_to_another_storage_key_fails_to_decrypt()
    {
        var mine = await UploadAsync(RandomNumberGenerator.GetBytes(1000));
        var theirs = await UploadAsync(RandomNumberGenerator.GetBytes(1000));

        // Someone with access to the disk, but not to the key, puts one document in the place of another.
        File.Copy(Path.Combine(_root, theirs), Path.Combine(_root, mine), overwrite: true);

        await Assert.ThrowsAnyAsync<CryptographicException>(() => _storage.GetStreamAsync(mine, CancellationToken.None));
        Assert.Equal(1000, (await ReadAsync(_storage, theirs)).Length);
    }

    [Fact]
    public async Task An_altered_or_truncated_file_fails_to_decrypt()
    {
        var altered = await UploadAsync(RandomNumberGenerator.GetBytes(1000));
        var truncated = await UploadAsync(RandomNumberGenerator.GetBytes(1000));
        var alteredBytes = await File.ReadAllBytesAsync(Path.Combine(_root, altered));
        alteredBytes[500] ^= 0x01;
        await File.WriteAllBytesAsync(Path.Combine(_root, altered), alteredBytes);
        await File.WriteAllBytesAsync(Path.Combine(_root, truncated), new byte[10]);

        await Assert.ThrowsAnyAsync<CryptographicException>(() => _storage.GetStreamAsync(altered, CancellationToken.None));
        await Assert.ThrowsAnyAsync<CryptographicException>(() => _storage.GetStreamAsync(truncated, CancellationToken.None));
    }

    [Fact]
    public async Task A_file_written_with_another_key_fails_to_decrypt()
    {
        var key = await UploadAsync(RandomNumberGenerator.GetBytes(1000));
        var otherKey = new LocalFileStorageService(_root, new AesGcmFieldProtector(RandomNumberGenerator.GetBytes(AesGcmFieldProtector.KeySizeBytes)));

        await Assert.ThrowsAnyAsync<CryptographicException>(() => otherKey.GetStreamAsync(key, CancellationToken.None));
    }

    [Fact]
    public async Task An_empty_file_round_trips()
    {
        var key = await UploadAsync([]);

        Assert.Empty(await ReadAsync(_storage, key));
        Assert.Equal(12 + 16, new FileInfo(Path.Combine(_root, key)).Length);
    }

    [Fact]
    public void A_protector_is_required()
    {
        Assert.Throws<ArgumentNullException>(() => new LocalFileStorageService(_root, null!));
    }
}
