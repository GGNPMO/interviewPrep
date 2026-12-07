namespace ComponentKata.Caching;

// CHALLENGE 3: Thread-safe LRU cache.  Tests: LruCacheTests
// Read START-HERE.md, "Challenge 3", before you start.
//
// Suggested fields:
//   Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value)>> _map   -> find an entry in O(1)
//   LinkedList<(TKey Key, TValue Value)> _order                       -> front = most recently used
//   object _gate = new()                                               -> one lock for both
//
// Rules:
//   - Every TryGet hit moves the entry to the front.
//   - When full, Set removes the entry at the BACK (least recently used).
//   - Raise Evicted and Dispose() the evicted value AFTER leaving the lock.

public sealed class LruCache<TKey, TValue> where TKey : notnull
{
    public LruCache(int capacity, IEqualityComparer<TKey>? comparer = null)
    {
        // TODO: throw ArgumentOutOfRangeException if capacity <= 0; create the fields
    }

    /// <summary>Raised when an entry is thrown out because the cache is full.</summary>
    public event EventHandler<KeyValuePair<TKey, TValue>>? Evicted;

    public int Count => throw new NotImplementedException("Challenge 3: Count");

    /// <summary>Number of successful TryGet calls.</summary>
    public long Hits => throw new NotImplementedException("Challenge 3: Hits");

    /// <summary>Number of unsuccessful TryGet calls.</summary>
    public long Misses => throw new NotImplementedException("Challenge 3: Misses");

    public bool TryGet(TKey key, out TValue value)
    {
        throw new NotImplementedException("Challenge 3: TryGet");
    }

    public void Set(TKey key, TValue value)
    {
        // Remove this line when you raise the event (it only silences "event never used").
        _ = Evicted;
        throw new NotImplementedException("Challenge 3: Set");
    }

    /// <summary>Returns the cached value, or calls factory(key), stores and returns the result.</summary>
    public TValue GetOrAdd(TKey key, Func<TKey, TValue> factory)
    {
        // TODO: don't call factory while holding the lock (it's customer code and may be slow)
        throw new NotImplementedException("Challenge 3: GetOrAdd");
    }

    public bool Remove(TKey key)
    {
        throw new NotImplementedException("Challenge 3: Remove");
    }
}
