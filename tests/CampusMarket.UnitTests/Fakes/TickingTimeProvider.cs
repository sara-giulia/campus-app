namespace CampusMarket.UnitTests.Fakes;

// A TimeProvider whose timers fire only when a test calls Tick, so a PeriodicTimer never waits for real time.
// It remembers the period of every timer it created.
public sealed class TickingTimeProvider : TimeProvider
{
    private readonly object _gate = new();
    private readonly List<ManualTimer> _timers = [];

    public IReadOnlyList<TimeSpan> Periods
    {
        get
        {
            lock (_gate)
                return _timers.Select(t => t.Period).ToList();
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(callback, state, period);
        lock (_gate)
            _timers.Add(timer);
        return timer;
    }

    // Fires every timer that is not disposed.
    public void Tick()
    {
        List<ManualTimer> timers;
        lock (_gate)
            timers = _timers.Where(t => !t.Disposed).ToList();
        foreach (var timer in timers)
            timer.Fire();
    }

    private sealed class ManualTimer(TimerCallback callback, object? state, TimeSpan period) : ITimer
    {
        public TimeSpan Period { get; private set; } = period;

        public bool Disposed { get; private set; }

        public void Fire() => callback(state);

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            Period = period;
            return !Disposed;
        }

        public void Dispose() => Disposed = true;

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
