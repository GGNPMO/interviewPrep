namespace ComponentKata.Editing;

/// <summary>A reversible edit.</summary>
public interface IUndoableCommand
{
    /// <summary>Text for menus, e.g. "Paste 12 cells".</summary>
    string Description { get; }

    /// <summary>Applies (or re-applies) the change.</summary>
    void Execute();

    /// <summary>Reverts the change.</summary>
    void Undo();
}

/// <summary>Adapter for simple lambda-based commands.</summary>
public sealed class DelegateCommand(string description, Action execute, Action undo) : IUndoableCommand
{
    /// <inheritdoc />
    public string Description { get; } = description;

    /// <inheritdoc />
    public void Execute() => execute();

    /// <inheritdoc />
    public void Undo() => undo();
}

/// <summary>
/// Challenge 4: undo/redo manager with transactions (grouping), bounded history and change notification.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Command pattern + Composite pattern (a transaction is one composite command).</item>
/// <item>Executing a new command clears the redo stack.</item>
/// <item>Transactions nest; only the outermost commit records history. Disposing an uncommitted
/// transaction rolls back (undoes in reverse order), giving exception safety with <c>using</c>.</item>
/// <item>History is capped so a long editing session cannot grow memory without bound.</item>
/// </list>
/// </remarks>
public sealed class UndoManager
{
    private readonly LinkedList<IUndoableCommand> _undo = new(); // Last = most recent
    private readonly Stack<IUndoableCommand> _redo = new();
    private readonly Stack<List<IUndoableCommand>> _openTransactions = new();
    private readonly int _maxHistory;

    /// <summary>Creates a manager keeping at most <paramref name="maxHistory"/> undo steps.</summary>
    public UndoManager(int maxHistory = 100)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxHistory);
        _maxHistory = maxHistory;
    }

    /// <summary>Raised when CanUndo/CanRedo or the descriptions may have changed (for toolbar state).</summary>
    public event EventHandler? StateChanged;

    /// <summary>True when there is something to undo.</summary>
    public bool CanUndo => _undo.Count > 0 && _openTransactions.Count == 0;

    /// <summary>True when there is something to redo.</summary>
    public bool CanRedo => _redo.Count > 0 && _openTransactions.Count == 0;

    /// <summary>Description of the next undo step, or null.</summary>
    public string? UndoDescription => _undo.Last?.Value.Description;

    /// <summary>Executes a command and records it.</summary>
    public void Execute(IUndoableCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        command.Execute(); // if this throws, nothing is recorded

        if (_openTransactions.TryPeek(out var current))
        {
            current.Add(command);
            return;
        }
        Record(command);
    }

    /// <summary>Undoes the most recent step.</summary>
    /// <exception cref="InvalidOperationException">Nothing to undo, or a transaction is open.</exception>
    public void Undo()
    {
        if (!CanUndo) throw new InvalidOperationException("Nothing to undo.");
        var command = _undo.Last!.Value;
        _undo.RemoveLast();
        command.Undo();
        _redo.Push(command);
        OnStateChanged();
    }

    /// <summary>Redoes the most recently undone step.</summary>
    /// <exception cref="InvalidOperationException">Nothing to redo, or a transaction is open.</exception>
    public void Redo()
    {
        if (!CanRedo) throw new InvalidOperationException("Nothing to redo.");
        var command = _redo.Pop();
        command.Execute();
        _undo.AddLast(command);
        OnStateChanged();
    }

    /// <summary>
    /// Starts a group of commands that undo as one step. Call <see cref="Transaction.Commit"/>;
    /// disposing without commit rolls the group back.
    /// </summary>
    public Transaction BeginTransaction(string description)
    {
        _openTransactions.Push(new List<IUndoableCommand>());
        return new Transaction(this, description, _openTransactions.Count);
    }

    private void Record(IUndoableCommand command)
    {
        _undo.AddLast(command);
        if (_undo.Count > _maxHistory) _undo.RemoveFirst();
        _redo.Clear();
        OnStateChanged();
    }

    private void OnStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>A unit of work grouping several commands.</summary>
    public sealed class Transaction : IDisposable
    {
        private readonly UndoManager _owner;
        private readonly string _description;
        private readonly int _depth;
        private bool _completed;

        internal Transaction(UndoManager owner, string description, int depth)
            => (_owner, _description, _depth) = (owner, description, depth);

        /// <summary>Closes the group and records it (or merges it into the enclosing transaction).</summary>
        public void Commit()
        {
            EnsureInnermost();
            var commands = _owner._openTransactions.Pop();
            _completed = true;
            if (commands.Count == 0) return;

            var composite = new CompositeCommand(_description, commands);
            if (_owner._openTransactions.TryPeek(out var parent)) parent.Add(composite);
            else _owner.Record(composite);
        }

        /// <summary>Rolls back if not committed.</summary>
        public void Dispose()
        {
            if (_completed) return;
            EnsureInnermost();
            var commands = _owner._openTransactions.Pop();
            _completed = true;
            for (int i = commands.Count - 1; i >= 0; i--) commands[i].Undo();
        }

        private void EnsureInnermost()
        {
            if (_completed) throw new InvalidOperationException("Transaction already completed.");
            if (_owner._openTransactions.Count != _depth)
                throw new InvalidOperationException("Transactions must be completed in LIFO order.");
        }
    }

    private sealed class CompositeCommand(string description, IReadOnlyList<IUndoableCommand> children) : IUndoableCommand
    {
        public string Description { get; } = description;

        public void Execute()
        {
            foreach (var c in children) c.Execute();
        }

        public void Undo()
        {
            for (int i = children.Count - 1; i >= 0; i--) children[i].Undo(); // reverse order
        }
    }
}
