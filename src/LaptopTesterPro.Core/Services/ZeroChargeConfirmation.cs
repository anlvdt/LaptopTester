namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Confirms "battery stuck at 0% on AC" over time instead of on a single sample.
/// A healthy but deep-discharged pack reads 0% for the first minutes after the charger
/// is connected; only a pack that stays at 0% on AC without accepting charge current
/// for <see cref="Window"/> is reported as abnormal. Any sample with real charge current,
/// a non-zero charge, or AC removed resets the observation.
/// </summary>
public sealed class ZeroChargeConfirmation
{
    public static readonly TimeSpan DefaultWindow = TimeSpan.FromMinutes(2);

    private static readonly ZeroChargeConfirmation s_shared = new();
    private static readonly AsyncLocal<ZeroChargeConfirmation?> s_scoped = new();

    private readonly object _lock = new();
    private readonly Func<long> _clockMs;
    private long _zeroSinceMs = -1;

    public ZeroChargeConfirmation(Func<long>? clockMs = null, TimeSpan? window = null)
    {
        _clockMs = clockMs ?? (() => Environment.TickCount64);
        Window = window ?? DefaultWindow;
    }

    /// <summary>Process-wide tracker, or a test-scoped one set via <see cref="UseScoped"/>.</summary>
    public static ZeroChargeConfirmation Current => s_scoped.Value ?? s_shared;

    public TimeSpan Window { get; }

    /// <summary>
    /// Record one live battery reading. <paramref name="isAcceptingCharge"/> is true when the
    /// firmware reports a positive charge rate (or an explicit Charging flag).
    /// </summary>
    public void Observe(int chargePercent, bool isOnAcPower, bool isAcceptingCharge)
    {
        lock (_lock)
        {
            if (isOnAcPower && chargePercent == 0 && !isAcceptingCharge)
            {
                if (_zeroSinceMs < 0)
                    _zeroSinceMs = _clockMs();
            }
            else
            {
                _zeroSinceMs = -1;
            }
        }
    }

    /// <summary>True once 0%-on-AC without charge current has persisted for the full window.</summary>
    public bool IsConfirmed
    {
        get
        {
            lock (_lock)
                return _zeroSinceMs >= 0 && _clockMs() - _zeroSinceMs >= (long)Window.TotalMilliseconds;
        }
    }

    /// <summary>Time left before a pending 0%-on-AC observation is confirmed; the full window if none is pending.</summary>
    public TimeSpan Remaining
    {
        get
        {
            lock (_lock)
            {
                if (_zeroSinceMs < 0) return Window;
                var left = (long)Window.TotalMilliseconds - (_clockMs() - _zeroSinceMs);
                return left > 0 ? TimeSpan.FromMilliseconds(left) : TimeSpan.Zero;
            }
        }
    }

    public void Reset()
    {
        lock (_lock)
            _zeroSinceMs = -1;
    }

    /// <summary>Test hook: route <see cref="Current"/> to <paramref name="tracker"/> for the current async flow.</summary>
    internal static IDisposable UseScoped(ZeroChargeConfirmation tracker)
    {
        var previous = s_scoped.Value;
        s_scoped.Value = tracker;
        return new ScopeRestore(previous);
    }

    private sealed class ScopeRestore : IDisposable
    {
        private readonly ZeroChargeConfirmation? _previous;
        private bool _disposed;

        public ScopeRestore(ZeroChargeConfirmation? previous) => _previous = previous;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            s_scoped.Value = _previous;
        }
    }
}
