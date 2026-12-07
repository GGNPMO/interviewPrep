namespace ComponentKata.Events;

// CHALLENGE 6: Weak event source.  Tests: WeakEventSourceTests
// Read START-HERE.md, "Challenge 6", before you start.
//
// Key idea: a delegate (handler) holds a STRONG reference to its object (handler.Target).
// So DON'T store the delegate. Store:
//   new WeakReference<object>(handler.Target)   -> doesn't keep the subscriber alive
//   handler.Method                              -> which method to call (a MethodInfo)
// To call it later: if (weakRef.TryGetTarget(out var target))
//   ((EventHandler<TEventArgs>)Delegate.CreateDelegate(typeof(EventHandler<TEventArgs>), target, method))(sender, args);
// Static methods have handler.Target == null: just store those delegates directly.

public sealed class WeakEventSource<TEventArgs> where TEventArgs : EventArgs
{
    /// <summary>Number of subscribers that are still alive (remove dead ones first).</summary>
    public int SubscriberCount => throw new NotImplementedException("Challenge 6: SubscriberCount");

    public void Subscribe(EventHandler<TEventArgs> handler)
    {
        throw new NotImplementedException("Challenge 6: Subscribe");
    }

    public void Unsubscribe(EventHandler<TEventArgs> handler)
    {
        throw new NotImplementedException("Challenge 6: Unsubscribe");
    }

    /// <summary>Calls every live subscriber. Take a snapshot under the lock; call handlers outside it.</summary>
    public void Raise(object? sender, TEventArgs args)
    {
        throw new NotImplementedException("Challenge 6: Raise");
    }
}
