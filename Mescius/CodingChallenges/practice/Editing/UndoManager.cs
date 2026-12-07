namespace ComponentKata.Editing;

// CHALLENGE 4: Undo/redo with transactions.  Tests: UndoManagerTests
// Read START-HERE.md, "Challenge 4", before you start.

/// <summary>Given: an edit that knows how to do and undo itself (Command pattern).</summary>
public interface IUndoableCommand
{
    string Description { get; }
    void Execute();
    void Undo();
}

/// <summary>Given: a command built from two lambdas.</summary>
public sealed class DelegateCommand(string description, Action execute, Action undo) : IUndoableCommand
{
    public string Description { get; } = description;
    public void Execute() => execute();
    public void Undo() => undo();
}

public sealed class UndoManager
{
    // Suggested fields:
    //   LinkedList<IUndoableCommand> _undo   (a list, so the OLDEST can be dropped when history is full)
    //   Stack<IUndoableCommand> _redo
    //   Stack<List<IUndoableCommand>> _openTransactions

    public UndoManager(int maxHistory = 100)
    {
        // TODO
    }

    /// <summary>Raise whenever CanUndo/CanRedo may have changed (toolbar buttons listen to this).</summary>
    public event EventHandler? StateChanged;

    /// <summary>False while a transaction is open.</summary>
    public bool CanUndo => throw new NotImplementedException("Challenge 4: CanUndo");

    public bool CanRedo => throw new NotImplementedException("Challenge 4: CanRedo");

    /// <summary>Description of the step Undo() would revert, e.g. "Paste". Null if none.</summary>
    public string? UndoDescription => throw new NotImplementedException("Challenge 4: UndoDescription");

    /// <summary>Runs the command and records it. A new command clears the redo stack.</summary>
    public void Execute(IUndoableCommand command)
    {
        // Remove this line when you raise the event (it only silences "event never used").
        _ = StateChanged;
        // TODO: if a transaction is open, add the command to it instead of the history
        throw new NotImplementedException("Challenge 4: Execute");
    }

    public void Undo()
    {
        throw new NotImplementedException("Challenge 4: Undo");
    }

    public void Redo()
    {
        throw new NotImplementedException("Challenge 4: Redo");
    }

    /// <summary>Groups commands into one undo step. Use with `using`; call Commit() at the end.</summary>
    public Transaction BeginTransaction(string description)
    {
        throw new NotImplementedException("Challenge 4: BeginTransaction");
    }

    public sealed class Transaction : IDisposable
    {
        /// <summary>
        /// Ends the group. Outermost transaction: record ONE combined command in the history.
        /// Nested transaction: add the combined command to the enclosing transaction.
        /// </summary>
        public void Commit()
        {
            throw new NotImplementedException("Challenge 4: Transaction.Commit");
        }

        /// <summary>If Commit() wasn't called (e.g. an exception), undo the group's commands in REVERSE order.</summary>
        public void Dispose()
        {
            throw new NotImplementedException("Challenge 4: Transaction.Dispose");
        }
    }
}
