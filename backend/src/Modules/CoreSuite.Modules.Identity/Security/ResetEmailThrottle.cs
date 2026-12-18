using System.Security.Cryptography;
using System.Text;

namespace CoreSuite.Modules.Identity.Security;

/// <summary>
/// At most <see cref="MaxPerHour"/> reset emails per address and hour (AC-32.11), counted in memory (one node; a restart
/// forgets the count, which only lets a few more emails go out). The key is a hash of the normalized address, so no address sits
/// in memory. Asked for known and unknown addresses alike, so the count says nothing about whether an account exists.
/// </summary>
public sealed class ResetEmailThrottle(TimeProvider time)
{
    public const int MaxPerHour = 3;

    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    // One lock for everything: reset requests are rare, and a per-address lock would race with the sweep that removes entries.
    private readonly Lock _gate = new();

    private readonly Dictionary<string, Queue<DateTimeOffset>> _sent = [];

    private DateTimeOffset _lastSweep = time.GetUtcNow();

    /// <summary>True when another email may be sent to this address; the request is then counted.</summary>
    public bool TryAcquire(string email)
    {
        var now = time.GetUtcNow();
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToUpperInvariant())));
        lock (_gate)
        {
            Sweep(now);
            if (!_sent.TryGetValue(key, out var times))
            {
                _sent[key] = times = new Queue<DateTimeOffset>();
            }

            while (times.Count > 0 && now - times.Peek() >= Window)
            {
                times.Dequeue();
            }

            if (times.Count >= MaxPerHour)
            {
                return false;
            }

            times.Enqueue(now);
            return true;
        }
    }

    // Keeps the dictionary from growing with every address ever asked for: once an hour, drop the ones with nothing left in the window.
    private void Sweep(DateTimeOffset now)
    {
        if (now - _lastSweep < Window)
        {
            return;
        }

        _lastSweep = now;
        foreach (var key in _sent.Where(entry => entry.Value.All(sentAt => now - sentAt >= Window)).Select(entry => entry.Key).ToList())
        {
            _sent.Remove(key);
        }
    }
}
