using System.Data.Common;
using CoreSuite.Modules.Identity.Export;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>Real file storage that can be told to lose a file, or to run something before the first read.</summary>
internal sealed class FaultyStorage : IFileStorageService
{
    private int _read;

    public IFileStorageService Inner { get; set; } = null!;

    public HashSet<string> Missing { get; } = [];

    public Func<Task>? BeforeRead { get; set; }

    /// <summary>Runs once, after the first bytes of a file were read.</summary>
    public Action? DuringRead { get; set; }

    public Task<string> UploadAsync(Stream content, string fileName, string contentType, CancellationToken ct) =>
        Inner.UploadAsync(content, fileName, contentType, ct);

    public async Task<Stream> GetStreamAsync(string storageKey, CancellationToken ct)
    {
        if (BeforeRead is { } hook && Interlocked.Exchange(ref _read, 1) == 0)
        {
            await hook();
        }

        ct.ThrowIfCancellationRequested();
        return Missing.Contains(storageKey) ? throw new FileNotFoundException() : Watched(await Inner.GetStreamAsync(storageKey, ct));
    }

    /// <summary>Runs before every delete; a test makes it throw for a file that cannot be deleted.</summary>
    public Action<string>? BeforeDelete { get; set; }

    public Task DeleteAsync(string storageKey, CancellationToken ct)
    {
        BeforeDelete?.Invoke(storageKey);
        return Inner.DeleteAsync(storageKey, ct);
    }

    private Stream Watched(Stream content) => DuringRead is { } during ? new SecondReadStream(content, during) : content;
}

/// <summary>A file that runs something when it is read the second time: its first bytes are on their way then.</summary>
internal sealed class SecondReadStream(Stream inner, Action during) : Stream
{
    private int _reads;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => inner.Length;

    public override long Position
    {
        get => inner.Position;
        set => throw new NotSupportedException();
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (++_reads == 2)
        {
            during();
        }

        return await inner.ReadAsync(buffer, cancellationToken);
    }

    public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>Runs something right after a download has started: the view log is written and the tables are not sent yet.</summary>
internal sealed class StartHook
{
    public Func<Task>? BeforeConfirm { get; set; }

    public Func<Task>? AfterStart { get; set; }

    public Func<CancellationToken, Task>? BeforeNotify { get; set; }

    public Func<Task>? BeforeMayExport { get; set; }
}

internal sealed class HookedMembers(IServiceProvider services, StartHook hook) : IDataExportMembers
{
    private readonly DataExportMembers _real = ActivatorUtilities.CreateInstance<DataExportMembers>(services);

    public async Task<ExportConfirmation> ConfirmAsync(Guid userId, string code, CancellationToken ct)
    {
        if (hook.BeforeConfirm is { } before)
        {
            await before();
        }

        return await _real.ConfirmAsync(userId, code, ct);
    }

    public Task<string?> SecurityStampAsync(Guid userId, CancellationToken ct) => _real.SecurityStampAsync(userId, ct);

    public Task<bool> LockCompanyAsync(string tenantId, DbTransaction transaction, CancellationToken ct) => _real.LockCompanyAsync(tenantId, transaction, ct);

    public async Task<bool> MayExportAsync(Guid userId, string tenantId, CancellationToken ct)
    {
        if (hook.BeforeMayExport is { } before)
        {
            await before();
        }

        return await _real.MayExportAsync(userId, tenantId, ct);
    }

    public async Task NotifyOwnersAsync(string tenantId, string requestedByEmail, DateTimeOffset at, CancellationToken ct)
    {
        if (hook.BeforeNotify is { } before)
        {
            await before(ct);
        }

        await _real.NotifyOwnersAsync(tenantId, requestedByEmail, at, ct);
        if (hook.AfterStart is { } after)
        {
            await after();
        }
    }
}
