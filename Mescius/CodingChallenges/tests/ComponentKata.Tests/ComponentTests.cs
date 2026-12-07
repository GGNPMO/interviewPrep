using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using ComponentKata.Caching;
using ComponentKata.Collections;
using ComponentKata.Editing;
using ComponentKata.Events;

namespace ComponentKata.Tests;

public class LruCacheTests
{
    [Fact]
    public void Evicts_least_recently_used()
    {
        var cache = new LruCache<string, int>(2);
        cache.Set("a", 1);
        cache.Set("b", 2);
        cache.TryGet("a", out _);   // "a" is now most recent
        cache.Set("c", 3);          // evicts "b"

        Assert.False(cache.TryGet("b", out _));
        Assert.True(cache.TryGet("a", out var a) && a == 1);
        Assert.True(cache.TryGet("c", out var c) && c == 3);
    }

    [Fact]
    public void Disposes_evicted_values_and_raises_event()
    {
        var cache = new LruCache<int, Resource>(1);
        var first = new Resource();
        var evictedKeys = new List<int>();
        cache.Evicted += (_, e) => evictedKeys.Add(e.Key);

        cache.Set(1, first);
        cache.Set(2, new Resource());

        Assert.True(first.Disposed);
        Assert.Equal([1], evictedKeys);
    }

    [Fact]
    public async Task Is_consistent_under_concurrency()
    {
        var cache = new LruCache<int, int>(64);
        await Task.WhenAll(Enumerable.Range(0, 8).Select(t => Task.Run(() =>
        {
            for (int i = 0; i < 20_000; i++)
            {
                int key = (i * 31 + t) % 200;
                if (!cache.TryGet(key, out var v)) cache.Set(key, key);
                else Assert.Equal(key, v); // never returns another key's value
            }
        })));
        Assert.Equal(64, cache.Count);
        Assert.Equal(8 * 20_000, cache.Hits + cache.Misses);
    }

    [Fact]
    public void GetOrAdd_only_calls_factory_on_miss()
    {
        var cache = new LruCache<string, int>(4);
        int calls = 0;
        Assert.Equal(5, cache.GetOrAdd("k", _ => { calls++; return 5; }));
        Assert.Equal(5, cache.GetOrAdd("k", _ => { calls++; return 6; }));
        Assert.Equal(1, calls);
    }

    private sealed class Resource : IDisposable
    {
        public bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
    }
}

public class UndoManagerTests
{
    [Fact]
    public void Undo_and_redo_restore_state()
    {
        var text = new List<string>();
        var undo = new UndoManager();
        undo.Execute(Append(text, "a"));
        undo.Execute(Append(text, "b"));

        undo.Undo();
        Assert.Equal(["a"], text);
        undo.Redo();
        Assert.Equal(["a", "b"], text);
    }

    [Fact]
    public void New_command_clears_redo()
    {
        var text = new List<string>();
        var undo = new UndoManager();
        undo.Execute(Append(text, "a"));
        undo.Undo();
        undo.Execute(Append(text, "b"));
        Assert.False(undo.CanRedo);
    }

    [Fact]
    public void Transaction_undoes_as_one_step()
    {
        var text = new List<string>();
        var undo = new UndoManager();
        using (var tx = undo.BeginTransaction("Paste"))
        {
            undo.Execute(Append(text, "x"));
            undo.Execute(Append(text, "y"));
            Assert.False(undo.CanUndo); // not while a transaction is open
            tx.Commit();
        }
        Assert.Equal("Paste", undo.UndoDescription);
        undo.Undo();
        Assert.Empty(text);
        undo.Redo();
        Assert.Equal(["x", "y"], text);
    }

    [Fact]
    public void Uncommitted_transaction_rolls_back_on_exception()
    {
        var text = new List<string>();
        var undo = new UndoManager();
        void FailingEdit()
        {
            using var tx = undo.BeginTransaction("Fails");
            undo.Execute(Append(text, "x"));
            throw new InvalidOperationException("boom");
        }

        Assert.Throws<InvalidOperationException>(FailingEdit);
        Assert.Empty(text);
        Assert.False(undo.CanUndo);
    }

    [Fact]
    public void Nested_transactions_merge_into_outer()
    {
        var text = new List<string>();
        var undo = new UndoManager();
        using (var outer = undo.BeginTransaction("Outer"))
        {
            undo.Execute(Append(text, "a"));
            using (var inner = undo.BeginTransaction("Inner"))
            {
                undo.Execute(Append(text, "b"));
                inner.Commit();
            }
            outer.Commit();
        }
        undo.Undo();
        Assert.Empty(text);
        Assert.False(undo.CanUndo);
    }

    [Fact]
    public void History_is_bounded()
    {
        var text = new List<string>();
        var undo = new UndoManager(maxHistory: 3);
        foreach (var s in new[] { "1", "2", "3", "4", "5" }) undo.Execute(Append(text, s));
        undo.Undo(); undo.Undo(); undo.Undo();
        Assert.False(undo.CanUndo);
        Assert.Equal(["1", "2"], text);
    }

    private static DelegateCommand Append(List<string> list, string value) =>
        new($"Type {value}", () => list.Add(value), () => list.RemoveAt(list.Count - 1));
}

public class BulkObservableCollectionTests
{
    [Fact]
    public void AddRange_raises_single_reset()
    {
        var items = new BulkObservableCollection<int>();
        var events = new List<NotifyCollectionChangedAction>();
        items.CollectionChanged += (_, e) => events.Add(e.Action);

        items.AddRange(Enumerable.Range(0, 10_000));

        Assert.Equal(10_000, items.Count);
        Assert.Equal([NotifyCollectionChangedAction.Reset], events);
    }

    [Fact]
    public void Suspend_batches_notifications_and_nests()
    {
        var items = new BulkObservableCollection<int>();
        int events = 0;
        items.CollectionChanged += (_, _) => events++;

        using (items.SuspendNotifications())
        {
            items.Add(1);
            using (items.SuspendNotifications()) items.Add(2);
            items.Remove(1);
            Assert.Equal(0, events);
        }
        Assert.Equal(1, events);
        Assert.Equal([2], items);
    }

    [Fact]
    public void Empty_AddRange_raises_nothing()
    {
        var items = new BulkObservableCollection<int>();
        int events = 0;
        items.CollectionChanged += (_, _) => events++;
        items.AddRange([]);
        Assert.Equal(0, events);
    }
}

public class WeakEventSourceTests
{
    [Fact]
    public void Delivers_events_to_live_subscribers()
    {
        var source = new WeakEventSource<EventArgs>();
        var listener = new Listener();
        source.Subscribe(listener.OnEvent);
        source.Raise(this, EventArgs.Empty);
        Assert.Equal(1, listener.Count);

        source.Unsubscribe(listener.OnEvent);
        source.Raise(this, EventArgs.Empty);
        Assert.Equal(1, listener.Count);
    }

    [Fact]
    public void Does_not_keep_subscribers_alive()
    {
        var source = new WeakEventSource<EventArgs>();
        var weak = SubscribeAndForget(source);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(weak.TryGetTarget(out _), "Subscriber leaked: the source kept it alive.");
        Assert.Equal(0, source.SubscriberCount);
    }

    [Fact]
    public void A_normal_event_does_keep_subscribers_alive()
    {
        // Contrast test: demonstrates the leak the weak source prevents.
        var publisher = new StrongPublisher();
        var weak = SubscribeStrongAndForget(publisher);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.True(weak.TryGetTarget(out _));
        GC.KeepAlive(publisher);
    }

    // NoInlining keeps the listener out of the caller's stack frame, so the JIT cannot extend its lifetime.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<Listener> SubscribeAndForget(WeakEventSource<EventArgs> source)
    {
        var listener = new Listener();
        source.Subscribe(listener.OnEvent);
        return new WeakReference<Listener>(listener);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<Listener> SubscribeStrongAndForget(StrongPublisher publisher)
    {
        var listener = new Listener();
        publisher.Changed += listener.OnEvent;
        return new WeakReference<Listener>(listener);
    }

    private sealed class Listener
    {
        public int Count { get; private set; }
        public void OnEvent(object? sender, EventArgs e) => Count++;
    }

    private sealed class StrongPublisher
    {
        public event EventHandler<EventArgs>? Changed;
        public void Raise() => Changed?.Invoke(this, EventArgs.Empty);
    }
}
