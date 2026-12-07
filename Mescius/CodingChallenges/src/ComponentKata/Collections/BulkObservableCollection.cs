using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace ComponentKata.Collections;

/// <summary>
/// Challenge 5: an <see cref="ObservableCollection{T}"/> that can add many items with a single
/// change notification, and suspend notifications during batch updates.
/// </summary>
/// <remarks>
/// <para>Why: adding 10,000 rows one by one to a bound grid raises 10,000 CollectionChanged events,
/// each triggering layout/measure work. One Reset event lets the control rebuild once.</para>
/// <para>Backward compatibility: it derives from <see cref="ObservableCollection{T}"/>, so existing
/// bindings and code keep working; the new behaviour is opt-in through new members.</para>
/// <para>Many WPF/WinForms controls cannot handle a multi-item Add event (they throw
/// "Range actions are not supported"), which is why a Reset is raised instead.</para>
/// </remarks>
public class BulkObservableCollection<T> : ObservableCollection<T>
{
    private int _suspendCount;
    private bool _changedWhileSuspended;

    /// <summary>Creates an empty collection.</summary>
    public BulkObservableCollection() { }

    /// <summary>Creates a collection containing the given items.</summary>
    public BulkObservableCollection(IEnumerable<T> items) : base(items) { }

    /// <summary>True while notifications are suspended.</summary>
    public bool IsNotificationSuspended => _suspendCount > 0;

    /// <summary>Adds items and raises a single Reset notification.</summary>
    public void AddRange(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        CheckReentrancy();

        bool any = false;
        foreach (var item in items)
        {
            Items.Add(item); // the protected list: no per-item events
            any = true;
        }
        if (any) RaiseReset();
    }

    /// <summary>Replaces all items with a single Reset notification.</summary>
    public void ReplaceAll(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        CheckReentrancy();
        var snapshot = items.ToList(); // materialise first: `items` may enumerate this collection
        Items.Clear();
        foreach (var item in snapshot) Items.Add(item);
        RaiseReset();
    }

    /// <summary>
    /// Suspends notifications until the returned scope is disposed; then raises one Reset if anything changed.
    /// Scopes nest.
    /// </summary>
    public IDisposable SuspendNotifications()
    {
        _suspendCount++;
        return new Scope(this);
    }

    /// <inheritdoc />
    protected override void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
    {
        if (_suspendCount > 0) { _changedWhileSuspended = true; return; }
        base.OnCollectionChanged(e);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        if (_suspendCount > 0) { _changedWhileSuspended = true; return; }
        base.OnPropertyChanged(e);
    }

    private void RaiseReset()
    {
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }

    private sealed class Scope(BulkObservableCollection<T> owner) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return; // idempotent Dispose
            _disposed = true;
            if (--owner._suspendCount == 0 && owner._changedWhileSuspended)
            {
                owner._changedWhileSuspended = false;
                owner.RaiseReset();
            }
        }
    }
}
