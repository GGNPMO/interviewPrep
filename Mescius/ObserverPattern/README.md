# Observer Pattern: Real-Time Stock Ticker Example (C# / .NET 10)

A runnable example of the Observer pattern in a **real-time application**: a market feed publishes stock prices every 100 ms, and several independent observers react to each price as it arrives.

```bash
cd Mescius/ObserverPattern
dotnet run        # runs for about 3 seconds
```

---

## 1. The pattern in one minute

**Intent (Gang of Four):** define a one-to-many dependency between objects so that when one object (the **subject**) changes state, all its dependents (**observers**) are notified and updated automatically.

**Why it fits real-time systems:** the data source pushes updates as they happen. It doesn't know or care who is listening; new consumers (a dashboard, an alert service, a logger) can be added without changing the source.

```
                       ┌─────────────────────────┐
   Market feed  ─────► │  StockTicker (SUBJECT)  │
  (every 100 ms)       │  IObservable<PriceTick> │
                       │  Subscribe / Publish    │
                       └───────────┬─────────────┘
                                   │ OnNext(tick)  (push)
        ┌──────────────┬───────────┼──────────────┬─────────────────────────────┐
        ▼              ▼           ▼              ▼                             ▼
  ┌───────────┐ ┌────────────┐ ┌──────────┐ ┌────────────────┐          ┌───────────────┐
  │PriceBoard │ │ PriceAlert │ │ Moving   │ │BufferedObserver│ ─queue─► │SlowAuditLogger│
  │ live grid │ │ thresholds │ │ Average  │ │  (decorator)   │          │ 250 ms/tick   │
  └───────────┘ └────────────┘ └──────────┘ └────────────────┘          └───────────────┘
```

### Mapping to the code

| Pattern role | In this example | File |
|---|---|---|
| Subject interface | `IObservable<PriceTick>` (built into .NET) | — |
| Concrete subject | `StockTicker` | [StockTicker.cs](StockTicker.cs) |
| Observer interface | `IObserver<PriceTick>`: `OnNext`, `OnError`, `OnCompleted` | — |
| Concrete observers | `PriceBoard`, `PriceAlert`, `MovingAverage`, `SlowAuditLogger`, `FaultyObserver` | [Observers.cs](Observers.cs) |
| Subscription handle | `IDisposable` returned by `Subscribe`; `Dispose()` unsubscribes | [StockTicker.cs](StockTicker.cs) |
| Event data | `PriceTick` (immutable record) | [StockTicker.cs](StockTicker.cs) |
| Event source / client | Market feed simulator loop | [Program.cs](Program.cs) |

.NET's `IObservable<T>` / `IObserver<T>` adds two things the classic pattern lacks: **end of stream** (`OnCompleted`, e.g. market closed) and **error** (`OnError`, e.g. feed disconnected).

---

## 2. What the demo shows

| Scenario | What happens | Real-time lesson |
|---|---|---|
| 5 observers subscribe | Each tick goes to all of them | One-to-many, loosely coupled |
| `FaultyObserver` throws on every tick | The error is reported, and the others still get the tick | **Isolate failures**: one bad plug-in must not break the feed |
| Faulty observer and then alert service are disposed | They stop receiving ticks; observer count drops | **Unsubscribe** to avoid leaks and wasted work |
| `SlowAuditLogger` takes 250 ms per tick, but ticks arrive every ~33 ms | It's wrapped in a `BufferedObserver` with a bounded queue; the publisher stays fast; the oldest ticks are dropped when the queue is full | **Backpressure**: slow consumers must not slow everyone down |
| `PriceAlert` | Fires only when the price *crosses* the threshold, not on every tick | Observers can keep their own state |
| `ticker.Complete()` | Every remaining observer gets `OnCompleted` and is removed | Clean shutdown |

### Sample output (trimmed)

```
Market open. Observers subscribed: 5
  [12:08:12.073] BOARD  MSFT    420.06
  !!! FaultyObserver threw: bug in a third-party plug-in (other observers still notified)
  [12:08:12.140] BOARD  AAPL    231.43
  ...
  --- faulty observer unsubscribed. Observers: 4
  [12:08:12.673] BOARD  MSFT    422.04  ▲  +0.25%
  >>> ALERT  MSFT crossed ABOVE 422.00 (now 422.04)
  [12:08:12.768] BOARD  MSFT    420.87  ▼  -0.28%
  >>> ALERT  MSFT crossed BELOW 422.00 (now 420.87)
  ...
  --- alert service unsubscribed. Observers: 3
  ...
  BOARD  market closed
Feed finished in 2507 ms. Published 75 ticks.

Summary
  MSFT  last   421.15   5-tick average   421.29
  AAPL  last   224.98   5-tick average   225.94
  NVDA  last   175.82   5-tick average   175.65
  Alerts raised before unsubscribing: 5
  Slow audit logger saved 18 ticks, dropped 57 (queue full), completed: True
  Saved + dropped = 75 of 75 published
  Average time inside Publish: 0.787 ms per tick
    (calling the 250 ms logger directly would make every Publish take 250 ms or more)
  Observers left after Complete(): 0
```

Prices are the same on every run (fixed random seed); timestamps and timings vary.

---

## 3. Key code, explained

### 3.1 Thread-safe subject with copy-on-write observer list

```csharp
private IObserver<PriceTick>[] _observers = [];

public IDisposable Subscribe(IObserver<PriceTick> observer)
{
    lock (_gate) { _observers = [.. _observers, observer]; }   // copy-on-write
    return new Subscription(this, observer);
}

public void Publish(PriceTick tick)
{
    foreach (var observer in Volatile.Read(ref _observers))     // snapshot, no lock
    {
        try { observer.OnNext(tick); }
        catch (Exception ex) { _onObserverError?.Invoke(observer, ex); } // isolate failures
    }
}
```

**Why this design:**
- **Publishing is far more frequent than subscribing**, so publishing is lock-free: it reads an immutable snapshot array. Subscribe and unsubscribe pay the cost of copying.
- **Observer code never runs under the lock.** If it did, an observer that subscribes another observer, or waits on another thread, could deadlock the feed.
- **Safe changes during notification:** if an observer unsubscribes itself inside `OnNext`, the loop keeps using the old snapshot, so there is no "collection was modified" exception.

### 3.2 Unsubscribe through `IDisposable`

```csharp
private sealed class Subscription(StockTicker owner, IObserver<PriceTick> observer) : IDisposable
{
    private StockTicker? _owner = owner;
    public void Dispose() => Interlocked.Exchange(ref _owner, null)?.Unsubscribe(observer); // idempotent
}
```

The subject holds a strong reference to every observer. **If an observer is never unsubscribed, it can never be garbage-collected**. This is the classic "lapsed listener" memory leak (for example, a closed window that is still subscribed to a long-lived feed). `using var sub = ticker.Subscribe(...)` makes cleanup automatic. For cases where you can't control disposal, see the weak-event challenge in [CodingChallenges](../CodingChallenges/README.md#challenge-6-weak-event-source).

### 3.3 Slow observers: a bounded queue (backpressure)

```csharp
_queue = Channel.CreateBounded<T>(
    new BoundedChannelOptions(capacity) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true },
    _ => Interlocked.Increment(ref _dropped));

public void OnNext(T value) => _queue.Writer.TryWrite(value); // never blocks the publisher
```

Observers are called **synchronously on the publisher's thread**. One slow observer would delay every other observer and every following tick. The `BufferedObserver` decorator moves the slow work to a background task behind a bounded `Channel<T>`.

Choose the policy for what happens when the queue is full:

| Policy | Use when |
|---|---|
| `DropOldest` (used here) | Only the latest data matters: live prices, sensor readings, UI refresh |
| `Wait` | Nothing may be lost (audit, billing). The publisher slows down; this is true backpressure |
| `DropNewest` / `DropWrite` | Keep the earliest data; rarely what you want for real-time feeds |
| Unbounded | Almost never in real-time systems: memory grows without limit if the consumer can't keep up |

**Conflation** is a related technique for UI: keep only the latest tick *per symbol* and refresh the screen at a fixed rate (for example, 10 times per second). Users can't read 1,000 updates per second anyway.

---

## 4. Real-time checklist for the Observer pattern

| Concern | Question to ask | This example |
|---|---|---|
| Thread safety | Can subscribe, unsubscribe and publish happen on different threads at once? | Copy-on-write array + lock for writes |
| Re-entrancy | What if an observer subscribes or unsubscribes during `OnNext`? | Snapshot iteration |
| Deadlocks | Is observer code ever called while holding a lock? | Never |
| Failure isolation | What if one observer throws? | Caught, reported, others still notified |
| Slow consumers | Can one observer slow down everybody? | Bounded queue decorator |
| Memory leaks | Do observers get removed? | `IDisposable` subscriptions; `Complete()` clears the list |
| Ordering | Do observers see events in order? | Yes: a single publisher thread, sequential delivery |
| End of stream / errors | How do observers know the feed ended or failed? | `OnCompleted` / `OnError` |
| UI thread | Do UI observers update controls on the UI thread? | Not needed in a console app. In WinForms/WPF, marshal with `Control.BeginInvoke` / `Dispatcher.InvokeAsync` |
| Late subscribers | Does a new subscriber need the current state? | Not here. A *replay/behaviour subject* would send the last price on subscribe |

---

## 5. The same idea in other forms

### 5.1 C# events (the built-in observer)

C# `event` is the Observer pattern built into the language: the publisher is the subject, and `+=` / `-=` subscribe and unsubscribe.

```csharp
public sealed class PriceFeed
{
    public event EventHandler<PriceTick>? PriceChanged;

    public void Publish(PriceTick tick) => PriceChanged?.Invoke(this, tick);
}

var feed = new PriceFeed();
EventHandler<PriceTick> handler = (_, tick) => Console.WriteLine($"{tick.Symbol} {tick.Price}");
feed.PriceChanged += handler;   // subscribe
feed.Publish(new PriceTick("MSFT", 421.15m, DateTimeOffset.Now));
feed.PriceChanged -= handler;   // unsubscribe (easy to forget: leak!)
```

| | C# events | `IObservable<T>` |
|---|---|---|
| Simplicity | Simplest; built into the language | Slightly more code |
| Unsubscribe | `-=` with the *same* delegate instance (lambdas make this awkward) | `Dispose()` the returned subscription |
| End of stream / errors | No standard way | `OnCompleted` / `OnError` |
| Exceptions | One handler throwing stops the rest of the invocation list | You control it in the subject (as in this example) |
| Composition (filter, buffer, throttle) | Manual | **Reactive Extensions (Rx.NET)**: `ticker.Where(t => t.Symbol == "MSFT").Sample(TimeSpan.FromMilliseconds(100)).Subscribe(...)` |
| Typical use | UI controls (`Click`, `ValueChanged`), `INotifyPropertyChanged` | Streams of events: market data, sensors, telemetry |

### 5.2 Observer across the network: SignalR

In a real-time **web** app, the observers are browsers. ASP.NET Core SignalR is the Observer pattern across the network: the server pushes to every connected client in a group.

```csharp
// Server: bridge the in-process ticker to all connected browsers.
public sealed class PriceHub : Hub
{
    public Task Watch(string symbol) => Groups.AddToGroupAsync(Context.ConnectionId, symbol); // subscribe
}

public sealed class SignalRPricePusher(IHubContext<PriceHub> hub) : IObserver<PriceTick>
{
    public void OnNext(PriceTick tick) =>
        _ = hub.Clients.Group(tick.Symbol).SendAsync("price", tick); // push to that symbol's subscribers
    public void OnError(Exception error) { }
    public void OnCompleted() { }
}
```

```js
// Browser (observer):
connection.on("price", tick => grid.updateCell(tick.symbol, tick.price));
await connection.invoke("Watch", "MSFT");
```

In production you'd also wrap `SignalRPricePusher` in a buffered/conflating observer, because the network is the slowest consumer of all. At scale, use a backplane (Azure SignalR Service or Redis) so that all servers can push to all clients.

### 5.3 Where else you see it

- **UI data binding:** `INotifyPropertyChanged` and `INotifyCollectionChanged`. A grid observes its data source and repaints changed rows.
- **Spreadsheets:** cells observe the cells they depend on and recalculate when those change (see the formula-engine challenge).
- **Messaging:** publish/subscribe with Kafka, Azure Service Bus topics or Redis pub/sub. This is the distributed version of the pattern; a broker sits between subject and observers.
- **IoT / telemetry:** sensor readings pushed to dashboards, alerting and storage.

---

## 6. Interview questions on this example

**Q1. What is the Observer pattern, and why use it here?**
A subject notifies a list of observers when something happens, without knowing what they do. The feed doesn't need to change when we add a new dashboard or alert type (open/closed principle), and each observer has a single responsibility.

**Q2. Observer vs publish/subscribe: what's the difference?**
In Observer, the subject knows its observers directly and calls them, usually in-process and synchronously. In pub/sub, a **broker** (message bus, topic) sits in between: publishers and subscribers don't know each other, and delivery is usually asynchronous and can cross processes and machines.

**Q3. What are the main risks of the Observer pattern in real-time systems?**
Memory leaks from observers that never unsubscribe; slow observers blocking the publisher; one observer's exception breaking the others; deadlocks if observers run under the subject's lock; thread-safety problems when subscribing during notification; and unexpected update cascades (an observer triggering another notification).

**Q4. How do you stop a slow observer from slowing the whole feed?**
Decouple it with a bounded queue (a `Channel<T>`) and a background consumer, and choose a full-queue policy: drop oldest for live data, wait for data that must not be lost. Or conflate: keep only the latest value per key and process at a fixed rate.

**Q5. Why is the observer list copied on write instead of locked during publishing?**
Publishing happens much more often than subscribing. A snapshot makes publishing lock-free, lets observers unsubscribe during notification without breaking the loop, and guarantees no observer code runs under a lock.

**Q6. How would you update a WinForms or WPF grid from this feed?**
The feed raises ticks on a background thread, and UI controls must only be touched on the UI thread. So the UI observer marshals to it (`Control.BeginInvoke`, `Dispatcher.InvokeAsync`, or `SynchronizationContext.Post`). It should also conflate updates and refresh at a fixed rate, rather than repainting on every tick.

**Q7. C# events or `IObservable<T>`?**
Events for simple UI-style notifications. `IObservable<T>` (often with Rx.NET) for streams that need completion and error signals, filtering, throttling, buffering or combining.

**Q8. How would you test this?**
- Subscribe a test observer that records what it receives, publish known ticks, and assert on order and content.
- Test that unsubscribing stops delivery.
- Test that an observer which throws doesn't stop the others.
- Test subscribing and unsubscribing from inside `OnNext`.
- Run a concurrency test (many threads subscribing while publishing).
- Test `Complete()` delivers `OnCompleted` once.
- Test leaks with a `WeakReference` after disposing the subscription.

---

## Files

| File | Contents |
|---|---|
| [StockTicker.cs](StockTicker.cs) | `PriceTick` record and the `StockTicker` subject |
| [Observers.cs](Observers.cs) | Five observers plus the `BufferedObserver` decorator |
| [Program.cs](Program.cs) | Market feed simulator and the demo scenario |
| [ObserverDemo.csproj](ObserverDemo.csproj) | .NET 10 console project (warnings as errors) |
