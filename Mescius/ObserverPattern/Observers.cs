using System.Threading.Channels;

namespace ObserverDemo;

/// <summary>OBSERVER 1: a live price board (think of a grid component bound to the feed).</summary>
public sealed class PriceBoard(TextWriter output) : IObserver<PriceTick>
{
    private readonly Dictionary<string, decimal> _last = [];

    public IReadOnlyDictionary<string, decimal> LatestPrices => _last;

    public void OnNext(PriceTick tick)
    {
        string change = "";
        if (_last.TryGetValue(tick.Symbol, out var previous))
        {
            decimal pct = (tick.Price - previous) / previous * 100m;
            change = $"{(pct >= 0 ? "▲" : "▼")} {pct,6:+0.00;-0.00}%";
        }
        _last[tick.Symbol] = tick.Price;
        output.WriteLine($"  [{tick.Timestamp:HH:mm:ss.fff}] BOARD  {tick.Symbol,-5} {tick.Price,8:0.00}  {change}");
    }

    public void OnError(Exception error) => output.WriteLine($"  BOARD  feed error: {error.Message} (showing last known prices)");
    public void OnCompleted() => output.WriteLine("  BOARD  market closed");
}

/// <summary>OBSERVER 2: fires an alert when a price crosses a threshold (once per crossing, not on every tick).</summary>
public sealed class PriceAlert(string symbol, decimal threshold, TextWriter output) : IObserver<PriceTick>
{
    private bool? _wasAbove;

    public int AlertsRaised { get; private set; }

    public void OnNext(PriceTick tick)
    {
        if (tick.Symbol != symbol) return;
        bool isAbove = tick.Price >= threshold;
        if (_wasAbove is bool wasAbove && wasAbove != isAbove)
        {
            AlertsRaised++;
            output.WriteLine($"  >>> ALERT  {symbol} crossed {(isAbove ? "ABOVE" : "BELOW")} {threshold:0.00} (now {tick.Price:0.00})");
        }
        _wasAbove = isAbove;
    }

    public void OnError(Exception error) { }
    public void OnCompleted() { }
}

/// <summary>OBSERVER 3: keeps a simple moving average per symbol (analytics).</summary>
public sealed class MovingAverage(int window) : IObserver<PriceTick>
{
    private readonly Dictionary<string, Queue<decimal>> _windows = [];

    public decimal? AverageOf(string symbol) =>
        _windows.TryGetValue(symbol, out var q) && q.Count > 0 ? Math.Round(q.Average(), 2) : null;

    public void OnNext(PriceTick tick)
    {
        if (!_windows.TryGetValue(tick.Symbol, out var queue))
            _windows[tick.Symbol] = queue = new Queue<decimal>(window);
        queue.Enqueue(tick.Price);
        if (queue.Count > window) queue.Dequeue();
    }

    public void OnError(Exception error) { }
    public void OnCompleted() { }
}

/// <summary>OBSERVER 4: a deliberately SLOW observer, e.g. writing every tick to a database for auditing.</summary>
public sealed class SlowAuditLogger(TimeSpan delayPerTick) : IObserver<PriceTick>
{
    public int Saved { get; private set; }
    public bool Completed { get; private set; }

    public void OnNext(PriceTick tick)
    {
        Thread.Sleep(delayPerTick); // simulates a slow I/O call
        Saved++;
    }

    public void OnError(Exception error) => Completed = true;
    public void OnCompleted() => Completed = true;
}

/// <summary>OBSERVER 5: a buggy observer that throws, to show that the subject isolates failures.</summary>
public sealed class FaultyObserver : IObserver<PriceTick>
{
    public void OnNext(PriceTick tick) => throw new InvalidOperationException("bug in a third-party plug-in");
    public void OnError(Exception error) { }
    public void OnCompleted() { }
}

/// <summary>
/// DECORATOR around an observer: decouples a slow observer from the publisher with a bounded queue.
/// </summary>
/// <remarks>
/// Without this, the publisher calls a slow observer synchronously and every other observer waits:
/// the live board would lag behind the market. Here, OnNext only enqueues (fast). A background task
/// delivers ticks to the inner observer. When the queue is full, the OLDEST tick is dropped
/// (backpressure policy). For an audit log you might choose Wait instead, so nothing is lost.
/// </remarks>
public sealed class BufferedObserver<T> : IObserver<T>, IAsyncDisposable
{
    private readonly Channel<T> _queue;
    private readonly Task _pump;
    private int _dropped;
    private Exception? _error;

    public BufferedObserver(IObserver<T> inner, int capacity)
    {
        _queue = Channel.CreateBounded<T>(
            new BoundedChannelOptions(capacity) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true },
            _ => Interlocked.Increment(ref _dropped));

        _pump = Task.Run(async () =>
        {
            await foreach (var item in _queue.Reader.ReadAllAsync().ConfigureAwait(false))
                inner.OnNext(item);
            if (_error is not null) inner.OnError(_error);
            else inner.OnCompleted();
        });
    }

    public int Dropped => Volatile.Read(ref _dropped);

    public void OnNext(T value) => _queue.Writer.TryWrite(value); // never blocks the publisher
    public void OnCompleted() => _queue.Writer.TryComplete();
    public void OnError(Exception error) { _error = error; _queue.Writer.TryComplete(); }

    /// <summary>Waits until all queued items have been delivered.</summary>
    public async ValueTask DisposeAsync()
    {
        _queue.Writer.TryComplete();
        await _pump.ConfigureAwait(false);
    }
}
