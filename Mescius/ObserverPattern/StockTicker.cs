namespace ObserverDemo;

/// <summary>One price update. Immutable, so it can be shared safely between observers and threads.</summary>
public sealed record PriceTick(string Symbol, decimal Price, DateTimeOffset Timestamp);

/// <summary>
/// The SUBJECT. Publishes price ticks to any number of observers.
/// </summary>
/// <remarks>
/// Real-time concerns handled here:
/// <list type="bullet">
/// <item>Thread safety: observers can subscribe or unsubscribe from any thread while ticks are being published.
/// The observer list is copy-on-write, so publishing reads a snapshot without taking a lock.</item>
/// <item>No observer code runs while the lock is held (that would risk deadlocks).</item>
/// <item>One failing observer does not stop the others from receiving the tick.</item>
/// <item>Subscribe returns an IDisposable; disposing it unsubscribes (prevents memory leaks).</item>
/// </list>
/// Ticks are delivered on the publisher's thread, one at a time, in publish order.
/// </remarks>
public sealed class StockTicker : IObservable<PriceTick>
{
    private readonly object _gate = new();
    private IObserver<PriceTick>[] _observers = [];
    private bool _completed;
    private readonly Action<IObserver<PriceTick>, Exception>? _onObserverError;

    /// <param name="onObserverError">Called when an observer throws. The tick still reaches the other observers.</param>
    public StockTicker(Action<IObserver<PriceTick>, Exception>? onObserverError = null) =>
        _onObserverError = onObserverError;

    public int ObserverCount => Volatile.Read(ref _observers).Length;

    public IDisposable Subscribe(IObserver<PriceTick> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);

        bool alreadyCompleted;
        lock (_gate)
        {
            alreadyCompleted = _completed;
            if (!alreadyCompleted)
                _observers = [.. _observers, observer]; // copy-on-write
        }

        if (alreadyCompleted)
        {
            observer.OnCompleted(); // outside the lock
            return EmptyDisposable.Instance;
        }
        return new Subscription(this, observer);
    }

    /// <summary>Sends a tick to every current observer.</summary>
    public void Publish(PriceTick tick)
    {
        ArgumentNullException.ThrowIfNull(tick);
        if (Volatile.Read(ref _completed)) throw new InvalidOperationException("The ticker has completed.");

        // Snapshot: observers added or removed during this loop affect the next tick, not this one.
        foreach (var observer in Volatile.Read(ref _observers))
        {
            try
            {
                observer.OnNext(tick);
            }
            catch (Exception ex)
            {
                _onObserverError?.Invoke(observer, ex); // isolate failures
            }
        }
    }

    /// <summary>Signals end of stream (market closed). All observers get OnCompleted and are removed.</summary>
    public void Complete() => End(o => o.OnCompleted());

    /// <summary>Signals a fatal feed error (e.g. connection lost). All observers get OnError and are removed.</summary>
    public void Fail(Exception error) => End(o => o.OnError(error));

    private void End(Action<IObserver<PriceTick>> notify)
    {
        IObserver<PriceTick>[] snapshot;
        lock (_gate)
        {
            if (_completed) return;
            _completed = true;
            snapshot = _observers;
            _observers = [];
        }
        foreach (var observer in snapshot)
        {
            try { notify(observer); }
            catch (Exception ex) { _onObserverError?.Invoke(observer, ex); }
        }
    }

    private void Unsubscribe(IObserver<PriceTick> observer)
    {
        lock (_gate)
        {
            int index = Array.IndexOf(_observers, observer);
            if (index < 0) return;
            _observers = [.. _observers[..index], .. _observers[(index + 1)..]];
        }
    }

    private sealed class Subscription(StockTicker owner, IObserver<PriceTick> observer) : IDisposable
    {
        private StockTicker? _owner = owner;

        public void Dispose() => Interlocked.Exchange(ref _owner, null)?.Unsubscribe(observer); // idempotent
    }

    private sealed class EmptyDisposable : IDisposable
    {
        public static readonly EmptyDisposable Instance = new();
        public void Dispose() { }
    }
}
