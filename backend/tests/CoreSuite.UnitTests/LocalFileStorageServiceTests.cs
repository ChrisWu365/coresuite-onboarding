using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public sealed partial class LocalFileStorageServiceTests : IDisposable
{
    private readonly string _parent = Path.Combine(Path.GetTempPath(), $"coresuite-storage-{Guid.NewGuid():N}");
    private static readonly AesGcmFieldProtector Protector = new(RandomNumberGenerator.GetBytes(AesGcmFieldProtector.KeySizeBytes));

    private readonly string _root;
    private readonly LocalFileStorageService _storage;

    public LocalFileStorageServiceTests()
    {
        _root = Path.Combine(_parent, "storage");

        // The root is a mounted volume in production, so it exists before the first upload; the service no longer creates it early.
        Directory.CreateDirectory(_root);
        _storage = new LocalFileStorageService(_root, Protector);
    }

    public void Dispose()
    {
        if (Directory.Exists(_parent))
        {
            Directory.Delete(_parent, recursive: true);
        }
    }

    [GeneratedRegex("^[0-9]{4}/(0[1-9]|1[0-2])/[0-9a-f]{32}$")]
    private static partial Regex KeyFormat();

    [Fact]
    public void Key_is_year_month_and_a_random_id()
    {
        var key = LocalFileStorageService.GenerateKey(new DateTimeOffset(2026, 3, 9, 12, 0, 0, TimeSpan.Zero));

        Assert.Matches(KeyFormat(), key);
        Assert.StartsWith("2026/03/", key);
    }

    [Fact]
    public void Key_uses_the_utc_month_not_the_local_one()
    {
        // 1 January 2027 in Auckland is still December 2026 in UTC.
        var key = LocalFileStorageService.GenerateKey(new DateTimeOffset(2027, 1, 1, 8, 0, 0, TimeSpan.FromHours(13)));

        Assert.StartsWith("2026/12/", key);
    }

    [Fact]
    public void Every_key_is_unique()
    {
        var now = DateTimeOffset.UtcNow;

        var keys = Enumerable.Range(0, 1000).Select(_ => LocalFileStorageService.GenerateKey(now)).ToHashSet();

        Assert.Equal(1000, keys.Count);
    }

    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("/etc/passwd")]
    [InlineData("report.pdf")]
    public async Task Upload_never_uses_the_file_name_in_the_path(string fileName)
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("hello"));

        var key = await _storage.UploadAsync(content, fileName, "text/plain", CancellationToken.None);

        Assert.Matches(KeyFormat(), key);
        var onlyFile = Assert.Single(Directory.GetFiles(_parent, "*", SearchOption.AllDirectories));
        Assert.Equal(Path.GetFullPath(Path.Combine(_root, key)), onlyFile);
    }

    [Fact]
    public async Task Upload_then_read_returns_the_same_bytes_and_delete_removes_them()
    {
        var bytes = Encoding.UTF8.GetBytes("contract body");
        using var content = new MemoryStream(bytes);

        var key = await _storage.UploadAsync(content, "contract.txt", "text/plain", CancellationToken.None);

        using var readBack = new MemoryStream();
        await using (var stored = await _storage.GetStreamAsync(key, CancellationToken.None))
        {
            await stored.CopyToAsync(readBack);
        }

        Assert.Equal(bytes, readBack.ToArray());

        await _storage.DeleteAsync(key, CancellationToken.None);

        await Assert.ThrowsAsync<FileNotFoundException>(() => _storage.GetStreamAsync(key, CancellationToken.None));
    }

    [Fact]
    public async Task A_failed_upload_leaves_no_partial_file_behind()
    {
        using var content = new FailingStream(bytesBeforeFailure: 100_000);

        var exception = await Assert.ThrowsAsync<IOException>(
            () => _storage.UploadAsync(content, "broken.bin", "application/octet-stream", CancellationToken.None));

        Assert.Equal(FailingStream.Message, exception.Message);
        Assert.Empty(Directory.GetFiles(_root, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task A_cancelled_upload_leaves_no_partial_file_behind()
    {
        using var content = new MemoryStream(new byte[1000]);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _storage.UploadAsync(content, "cancelled.bin", "application/octet-stream", cancelled.Token));

        Assert.Empty(Directory.GetFiles(_root, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Deleting_a_missing_file_is_a_no_op()
    {
        var key = LocalFileStorageService.GenerateKey(DateTimeOffset.UtcNow);

        await _storage.DeleteAsync(key, CancellationToken.None);

        Assert.False(File.Exists(Path.Combine(_root, key)));
    }

    [Theory]
    [InlineData("../secret.txt")]
    [InlineData("2026/12/../../../secret.txt")]
    [InlineData("../storage-evil/secret.txt")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Keys_that_leave_the_root_are_rejected(string key)
    {
        var (secret, sibling) = CreateFilesOutsideTheRoot();

        await Assert.ThrowsAnyAsync<ArgumentException>(() => _storage.GetStreamAsync(key, CancellationToken.None));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _storage.DeleteAsync(key, CancellationToken.None));

        Assert.True(File.Exists(secret));
        Assert.True(File.Exists(sibling));
    }

    [Fact]
    public async Task Absolute_paths_are_rejected()
    {
        var (secret, sibling) = CreateFilesOutsideTheRoot();

        foreach (var key in new[] { secret, sibling })
        {
            await Assert.ThrowsAsync<ArgumentException>(() => _storage.GetStreamAsync(key, CancellationToken.None));
            await Assert.ThrowsAsync<ArgumentException>(() => _storage.DeleteAsync(key, CancellationToken.None));
            Assert.True(File.Exists(key));
        }
    }

    [Fact]
    public async Task A_root_configured_with_a_trailing_separator_behaves_the_same()
    {
        var storage = new LocalFileStorageService(_root + Path.DirectorySeparatorChar, Protector);
        using var content = new MemoryStream([1, 2, 3]);

        var key = await storage.UploadAsync(content, "a.bin", "application/octet-stream", CancellationToken.None);

        Assert.True(File.Exists(Path.Combine(_root, key)));
        await Assert.ThrowsAsync<ArgumentException>(() => storage.GetStreamAsync("../storage-evil/secret.txt", CancellationToken.None));
    }

    [Fact]
    public void A_root_is_required()
    {
        Assert.Throws<ArgumentException>(() => new LocalFileStorageService(" ", Protector));
    }

    /// <summary>Serves some bytes, then fails like a dropped connection in the middle of an upload.</summary>
    private sealed class FailingStream(int bytesBeforeFailure) : Stream
    {
        public const string Message = "The connection was lost.";

        private int _remaining = bytesBeforeFailure;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_remaining == 0)
            {
                throw new IOException(Message);
            }

            var served = Math.Min(count, _remaining);
            Array.Clear(buffer, offset, served);
            _remaining -= served;
            return served;
        }

        public override void Flush() => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>A file next to the root and one in a sibling directory whose name merely starts with the root's name.</summary>
    private (string Secret, string Sibling) CreateFilesOutsideTheRoot()
    {
        Directory.CreateDirectory(_root);
        var secret = Path.Combine(_parent, "secret.txt");
        var sibling = Path.Combine(_parent, "storage-evil", "secret.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(sibling)!);
        File.WriteAllText(secret, "outside");
        File.WriteAllText(sibling, "outside");
        return (secret, sibling);
    }
}
