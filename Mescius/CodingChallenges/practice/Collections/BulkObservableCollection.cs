using System.Collections.ObjectModel;

namespace ComponentKata.Collections;

// CHALLENGE 5: Bulk-notify observable collection.  Tests: BulkObservableCollectionTests
// Read START-HERE.md, "Challenge 5", before you start.
//
// Building blocks inherited from ObservableCollection<T>:
//   Items                      -> the inner List<T>. Changing it raises NO events.
//   OnCollectionChanged(e)     -> raises CollectionChanged (override it to hold events back)
//   OnPropertyChanged(e)       -> raises PropertyChanged for "Count" and "Item[]"
//   CheckReentrancy()          -> throws if a CollectionChanged handler is modifying the collection
// A "reset" event: new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset)

public class BulkObservableCollection<T> : ObservableCollection<T>
{
    public BulkObservableCollection() { }

    public BulkObservableCollection(IEnumerable<T> items) : base(items) { }

    /// <summary>Adds all items, then raises ONE Reset event (none if items is empty).</summary>
    public void AddRange(IEnumerable<T> items)
    {
        throw new NotImplementedException("Challenge 5: AddRange");
    }

    /// <summary>Replaces the contents, then raises ONE Reset event.</summary>
    public void ReplaceAll(IEnumerable<T> items)
    {
        throw new NotImplementedException("Challenge 5: ReplaceAll");
    }

    /// <summary>
    /// No events until the returned object is disposed; then ONE Reset if anything changed.
    /// Can be nested: only the outermost Dispose raises the event.
    /// </summary>
    public IDisposable SuspendNotifications()
    {
        // TODO: a counter (_suspendCount) + a flag (_changedWhileSuspended),
        // and override OnCollectionChanged / OnPropertyChanged to skip events while suspended.
        throw new NotImplementedException("Challenge 5: SuspendNotifications");
    }
}
