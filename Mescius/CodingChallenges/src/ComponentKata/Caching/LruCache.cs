namespace ComponentKata.Caching;

/// <summary>
/// Challenge 3: a thread-safe, fixed-capacity least-recently-used cache with O(1) get/put.
/// </summary>
/// <remarks>
/// <para>Dictionary for lookup + doubly linked list for recency order. A single lock keeps the two
/// structures consistent; a "get" also mutates (moves the node to the front), so a reader/writer lock
/// would not help. Under heavy contention, shard the cache (N caches selected by key hash).</para>
/// <para>Evicted values that implement <see cref="IDisposable"/> are disposed <b>outside</b> the lock,
/// so user code never runs while the lock is held (prevents deadlocks and long lock hold times).</para>
/// </remarks>
public sealed class LruCache<TKey, TValue> where TKey : notnull
{
    private readonly int _capacity;
    private readonly Dictionary<TKey, LinkedListNode<Entry>> _map;
    private readonly LinkedList<Entry> _order = new(); // front = most recently used
    private readonly object _gate = new();
    private long _hits, _misses;

    /// <summary>Creates a cache holding at most <paramref name="capacity"/> entries.</summary>
    public LruCache(int capacity, IEqualityComparer<TKey>? comparer = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _capacity = capacity;
        _map = new Dictionary<TKey, LinkedListNode<Entry>>(capacity, comparer);
    }

    /// <summary>Raised after an entry is evicted for capacity (not on explicit removal).</summary>
    public event EventHandler<KeyValuePair<TKey, TValue>>? Evicted;

    /// <summary>Current number of entries.</summary>
    public int Count { get { lock (_gate) return _map.Count; } }

    /// <summary>Cache hits since creation.</summary>
    public long Hits => Interlocked.Read(ref _hits);

    /// <summary>Cache misses since creation.</summary>
    public long Misses => Interlocked.Read(ref _misses);

    /// <summary>Gets a value and marks it most recently used.</summary>
    public bool TryGet(TKey key, out TValue value)
    {
        lock (_gate)
        {
            if (_map.TryGetValue(key, out var node))
            {
                _order.Remove(node);
                _order.AddFirst(node);
                _hits++;
                value = node.Value.Value;
                return true;
            }
            _misses++;
            value = default!;
            return false;
        }
    }

    /// <summary>Adds or replaces a value, evicting the least recently used entry when full.</summary>
    public void Set(TKey key, TValue value)
    {
        Entry? evicted = null;
        lock (_gate)
        {
            if (_map.TryGetValue(key, out var existing))
            {
                existing.Value = new Entry(key, value);
                _order.Remove(existing);
                _order.AddFirst(existing);
                return;
            }

            if (_map.Count == _capacity)
            {
                var last = _order.Last!;
                _order.RemoveLast();
                _map.Remove(last.Value.Key);
                evicted = last.Value;
            }

            _map[key] = _order.AddFirst(new Entry(key, value));
        }

        if (evicted is { } e) // outside the lock: never call user code under a lock
        {
            Evicted?.Invoke(this, new KeyValuePair<TKey, TValue>(e.Key, e.Value));
            (e.Value as IDisposable)?.Dispose();
        }
    }

    /// <summary>
    /// Gets a value or creates it. The factory runs outside the lock, so two threads may race to create
    /// the same key; the first stored value wins and is returned to both callers.
    /// </summary>
    public TValue GetOrAdd(TKey key, Func<TKey, TValue> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        if (TryGet(key, out var found)) return found;

        var created = factory(key);
        lock (_gate)
        {
            if (_map.TryGetValue(key, out var raced)) // someone else won the race
            {
                (created as IDisposable)?.Dispose();
                return raced.Value.Value;
            }
        }
        Set(key, created);
        return created;
    }

    /// <summary>Removes an entry. The caller owns the removed value.</summary>
    public bool Remove(TKey key)
    {
        lock (_gate)
        {
            if (!_map.Remove(key, out var node)) return false;
            _order.Remove(node);
            return true;
        }
    }

    private sealed record Entry(TKey Key, TValue Value);
}
