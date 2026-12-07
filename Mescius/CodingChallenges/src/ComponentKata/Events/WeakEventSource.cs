using System.Reflection;

namespace ComponentKata.Events;

/// <summary>
/// Challenge 6: an event source that holds subscribers weakly, so a long-lived publisher
/// (a theme manager, a shared data source, a static service) does not keep short-lived
/// subscribers (views, controls) alive.
/// </summary>
/// <remarks>
/// <para>The classic leak: <c>ThemeManager.Instance.ThemeChanged += control.OnThemeChanged;</c>.
/// The static publisher's delegate list references the control, so the control and everything it
/// references (its parent window, bitmaps, data) can never be collected.</para>
/// <para>Implementation: store the target in a <see cref="WeakReference{T}"/> and the method as
/// <see cref="MethodInfo"/>; never store the delegate itself (it holds a strong reference to its target).</para>
/// <para>Caveat: lambdas that capture variables are compiled to closure objects referenced only by
/// the delegate, so they are collected immediately; subscribe with methods on the subscriber.</para>
/// </remarks>
public sealed class WeakEventSource<TEventArgs> where TEventArgs : EventArgs
{
    private readonly List<Subscription> _subscriptions = new();
    private readonly object _gate = new();

    /// <summary>Number of live subscriptions (dead ones are purged first).</summary>
    public int SubscriberCount
    {
        get
        {
            lock (_gate)
            {
                _subscriptions.RemoveAll(s => s.IsDead);
                return _subscriptions.Count;
            }
        }
    }

    /// <summary>Subscribes a handler without keeping its target alive.</summary>
    public void Subscribe(EventHandler<TEventArgs> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        lock (_gate) _subscriptions.Add(new Subscription(handler));
    }

    /// <summary>Unsubscribes a handler.</summary>
    public void Unsubscribe(EventHandler<TEventArgs> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        lock (_gate) _subscriptions.RemoveAll(s => s.IsDead || s.Matches(handler));
    }

    /// <summary>Raises the event to all live subscribers; dead ones are removed.</summary>
    public void Raise(object? sender, TEventArgs args)
    {
        Subscription[] snapshot;
        lock (_gate)
        {
            _subscriptions.RemoveAll(s => s.IsDead);
            snapshot = _subscriptions.ToArray(); // invoke outside the lock: handlers may (un)subscribe
        }
        foreach (var s in snapshot) s.TryInvoke(sender, args);
    }

    private sealed class Subscription
    {
        private readonly WeakReference<object>? _target; // null for static methods
        private readonly MethodInfo _method;
        private readonly EventHandler<TEventArgs>? _staticHandler;

        public Subscription(EventHandler<TEventArgs> handler)
        {
            _method = handler.Method;
            if (handler.Target is null) _staticHandler = handler; // static: nothing to leak
            else _target = new WeakReference<object>(handler.Target);
        }

        public bool IsDead => _target is not null && !_target.TryGetTarget(out _);

        public bool Matches(EventHandler<TEventArgs> handler) =>
            handler.Method == _method &&
            (_target is null ? handler.Target is null : _target.TryGetTarget(out var t) && ReferenceEquals(t, handler.Target));

        public void TryInvoke(object? sender, TEventArgs args)
        {
            if (_staticHandler is not null) { _staticHandler(sender, args); return; }
            if (_target!.TryGetTarget(out var target))
            {
                // Rebuilding the delegate per call is simple; a production version caches an
                // open-instance delegate (Func<object, object?, TEventArgs>) to avoid reflection cost.
                var d = (EventHandler<TEventArgs>)Delegate.CreateDelegate(typeof(EventHandler<TEventArgs>), target, _method);
                d(sender, args);
            }
        }
    }
}
