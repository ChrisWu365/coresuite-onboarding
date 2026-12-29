using System.Diagnostics;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>
/// The response body as the ZIP writes to it: counts the bytes and the time spent waiting for the reader, and remembers that a
/// write failed (the reader is gone). Nothing is ever written to the server synchronously (it refuses that): .NET's
/// <c>ZipArchive</c> closes an entry with synchronous writes even when it is used asynchronously (the end of the compressed
/// data and the entry's sizes), so those few bytes are held here and sent with the next asynchronous write.
/// </summary>
internal sealed class ClientStream(Stream inner, SlowReaderRule rule) : Stream
{
    private readonly Lock _gate = new();
    private readonly MemoryStream _held = new();
    private long _writingSince;

    public long Written { get; private set; }

    public bool Broken { get; private set; }

    /// <summary>
    /// Ends every write, also one that brings no token of its own: <c>ZipArchive</c> writes the directory when it is disposed,
    /// and a reader that pauses there would otherwise hold the place for ever.
    /// </summary>
    public CancellationToken EndsWith { get; set; }

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => Written + _held.Length;
        set => throw new NotSupportedException();
    }

    public bool IsTooSlow()
    {
        lock (_gate)
        {
            return rule.IsTooSlow(_writingSince == 0 ? TimeSpan.Zero : Stopwatch.GetElapsedTime(_writingSince));
        }
    }

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        await SendHeldAsync(cancellationToken);
        await TimedAsync(buffer.Length, token => inner.WriteAsync(buffer, token), cancellationToken);
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override async Task FlushAsync(CancellationToken cancellationToken)
    {
        await SendHeldAsync(cancellationToken);
        await TimedAsync(0, token => new ValueTask(inner.FlushAsync(token)), cancellationToken);
    }

    // Also called while an entry is closed; the held bytes go with the next asynchronous write.
    public override void Flush()
    {
    }

    public override void Write(byte[] buffer, int offset, int count) => _held.Write(buffer, offset, count);

    public override void Write(ReadOnlySpan<byte> buffer) => _held.Write(buffer);

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    private async ValueTask SendHeldAsync(CancellationToken cancellationToken)
    {
        if (_held.Length > 0)
        {
            var bytes = _held.GetBuffer().AsMemory(0, (int)_held.Length);
            await TimedAsync(bytes.Length, token => inner.WriteAsync(bytes, token), cancellationToken);
            _held.SetLength(0);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _held.Dispose();
        }

        base.Dispose(disposing);
    }

    private async ValueTask TimedAsync(int bytes, Func<CancellationToken, ValueTask> write, CancellationToken cancellationToken)
    {
        using var both = cancellationToken.CanBeCanceled && cancellationToken != EndsWith
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, EndsWith)
            : null;
        lock (_gate)
        {
            _writingSince = Stopwatch.GetTimestamp();
        }

        try
        {
            await write(both?.Token ?? EndsWith);
            Written += bytes;
        }
        catch
        {
            Broken = true;
            throw;
        }
        finally
        {
            lock (_gate)
            {
                rule.Waited(Stopwatch.GetElapsedTime(_writingSince), bytes);
                _writingSince = 0;
            }
        }
    }
}
