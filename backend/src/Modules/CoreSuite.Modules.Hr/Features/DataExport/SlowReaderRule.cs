namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>
/// The minimum speed of a reader (AC-51.20): over at least the last <c>window</c> of time spent waiting for it, it must
/// have taken <c>minimumBytes</c> per window. The speed comes from finished writes only, because a write that is still
/// waiting has time and no bytes yet, and it is judged only while a write waits: after a long one, the bytes that
/// follow at once into the buffers are not counted yet. Only waiting counts, so a slow database or disk never ends a
/// download. Kestrel's own limit is not used: its grace period starts again with every write.
/// </summary>
public sealed class SlowReaderRule(TimeSpan window, long minimumBytes)
{
    private readonly Queue<(TimeSpan Wait, long Bytes)> _samples = new();
    private readonly TimeSpan _grain = window / 60;
    private TimeSpan _wait;
    private long _bytes;
    private (TimeSpan Wait, long Bytes) _open;

    public void Waited(TimeSpan wait, long bytes)
    {
        _wait += wait;
        _bytes += bytes;
        // Small writes are gathered, so the memory does not grow with their number.
        _open = (_open.Wait + wait, _open.Bytes + bytes);
        if (_open.Wait >= _grain)
        {
            _samples.Enqueue(_open);
            _open = default;
        }

        while (_samples.TryPeek(out var oldest) && _wait - oldest.Wait >= window)
        {
            _samples.Dequeue();
            _wait -= oldest.Wait;
            _bytes -= oldest.Bytes;
        }
    }

    /// <param name="pending">How long the write that has not ended yet has been waiting.</param>
    public bool IsTooSlow(TimeSpan pending)
    {
        if (pending <= TimeSpan.Zero)
        {
            return false;
        }

        // A write that has waited a whole window moved nothing in it, whatever the buffers swallowed before.
        if (pending >= window)
        {
            return true;
        }

        // The samples cover a window or somewhat more (a write is never split), so the bytes are compared by their rate.
        return _wait + pending >= window && _bytes * window.TotalSeconds < minimumBytes * _wait.TotalSeconds;
    }
}
