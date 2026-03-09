namespace XboxAchievementScanner.Infrastructure;

/// <summary>
/// Sliding window rate limiter. Ensures no more than <see cref="maxRequests"/>
/// requests are made within the given <see cref="window"/> period.
/// Thread-safe for concurrent use.
/// </summary>
public sealed class RateLimiter
{
    private readonly int _maxRequests;
    private readonly TimeSpan _window;
    private readonly Queue<DateTime> _timestamps = new();
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public int MaxRequests => _maxRequests;
    public TimeSpan Window => _window;

    public RateLimiter(int maxRequests, TimeSpan window)
    {
        _maxRequests = maxRequests;
        _window = window;
    }

    /// <summary>
    /// Waits until a request slot is available, then reserves it.
    /// Call this before every HTTP request.
    /// </summary>
    public async Task WaitForSlotAsync(CancellationToken ct = default)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();

            await _semaphore.WaitAsync(ct);
            try
            {
                var now = DateTime.UtcNow;
                var windowStart = now - _window;

                // Remove timestamps outside the sliding window
                while (_timestamps.Count > 0 && _timestamps.Peek() < windowStart)
                    _timestamps.Dequeue();

                if (_timestamps.Count < _maxRequests)
                {
                    _timestamps.Enqueue(now);
                    _semaphore.Release();
                    return; // Slot acquired
                }

                // Calculate how long until the oldest request falls outside the window
                var oldestInWindow = _timestamps.Peek();
                var waitUntil = oldestInWindow + _window;
                var delay = waitUntil - now + TimeSpan.FromMilliseconds(100); // small buffer

                _semaphore.Release();
                await Task.Delay(delay, ct);
            }
            catch
            {
                _semaphore.Release();
                throw;
            }
        }
    }

    public int CurrentUsage
    {
        get
        {
            var windowStart = DateTime.UtcNow - _window;
            return _timestamps.Count(t => t >= windowStart);
        }
    }

    public int RemainingSlots => Math.Max(0, _maxRequests - CurrentUsage);
}
