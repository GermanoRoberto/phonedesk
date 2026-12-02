using System.Collections.Concurrent;
using System.Net;

namespace PhoneBox.Agent;

/// <summary>
/// Per-IP sliding-window rate limiter for failed token authentication on LAN ports (8766 and 8770).
/// Blocks brute-force attempts with HTTP 429 after repeated 401 failures without penalizing valid clients.
/// </summary>
public sealed class AuthRateLimiter
{
    public const int MaxFailuresPerWindow = 10;
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(5);
    private const int MaxTrackedIps = 512;

    private sealed class Bucket
    {
        public readonly object Gate = new();
        public readonly Queue<long> Failures = new();
        public long BlockedUntilMs;
        public long LastSeenMs;
    }

    private readonly ConcurrentDictionary<string, Bucket> _buckets = new(StringComparer.Ordinal);
    private readonly Func<long> _clock;

    public AuthRateLimiter(Func<long>? clock = null)
    {
        _clock = clock ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }

    public static string KeyFor(IPAddress? remote)
    {
        if (remote is null) return "unknown";
        if (remote.IsIPv4MappedToIPv6) remote = remote.MapToIPv4();
        return remote.ToString();
    }

    /// <summary>Returns remaining lockout seconds if the IP is currently blocked, or 0 if allowed.</summary>
    public int RetryAfterSeconds(IPAddress? remote)
    {
        var key = KeyFor(remote);
        if (!_buckets.TryGetValue(key, out var b)) return 0;
        var now = _clock();
        lock (b.Gate)
        {
            if (b.BlockedUntilMs > now)
                return (int)Math.Ceiling((b.BlockedUntilMs - now) / 1000.0);
            return 0;
        }
    }

    /// <summary>Records an authentication failure for <paramref name="remote"/> and returns lockout seconds if threshold reached.</summary>
    public int RecordFailure(IPAddress? remote)
    {
        var now = _clock();
        if (_buckets.Count >= MaxTrackedIps) Prune(now);
        var b = _buckets.GetOrAdd(KeyFor(remote), _ => new Bucket());
        lock (b.Gate)
        {
            b.LastSeenMs = now;
            var cutoff = now - (long)Window.TotalMilliseconds;
            while (b.Failures.Count > 0 && b.Failures.Peek() < cutoff)
                b.Failures.Dequeue();
            b.Failures.Enqueue(now);
            if (b.Failures.Count >= MaxFailuresPerWindow)
            {
                b.BlockedUntilMs = now + (long)LockoutDuration.TotalMilliseconds;
                b.Failures.Clear();
                return (int)Math.Ceiling(LockoutDuration.TotalSeconds);
            }
            return 0;
        }
    }

    /// <summary>Clears failure history on a successful authentication from <paramref name="remote"/>.</summary>
    public void RecordSuccess(IPAddress? remote)
    {
        if (_buckets.TryGetValue(KeyFor(remote), out var b))
        {
            lock (b.Gate)
            {
                b.Failures.Clear();
                b.BlockedUntilMs = 0;
            }
        }
    }

    private void Prune(long now)
    {
        var staleBefore = now - (long)LockoutDuration.TotalMilliseconds * 2;
        foreach (var kv in _buckets)
        {
            lock (kv.Value.Gate)
            {
                if (kv.Value.BlockedUntilMs <= now && kv.Value.LastSeenMs < staleBefore)
                    _buckets.TryRemove(kv.Key, out _);
            }
        }
    }
}
