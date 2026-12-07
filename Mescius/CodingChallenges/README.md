# Coding Challenges: Component Library Developer

Ten challenges built around the job description: public API design, backward compatibility, performance, memory, multithreading, testing, packaging and debugging. Each one is something a team building commercial grid, spreadsheet, reporting or document components actually does.

> **New to these challenges? Read [START-HERE.md](START-HERE.md) first.** It explains each challenge in plain language (background, examples, how to approach it, how the solution works) and shows how to run the tests against your own code.

Companion Q&A guide (70 senior/architect questions mapped to the JD): [../Mescius-Interview-Guide.md](../Mescius-Interview-Guide.md).

| # | Challenge | Skill tested | Format | Time |
|---|---|---|---|---|
| 1 | Cell reference parser | API design, `Span<T>`, zero allocation, validation | Code + tests | 30 min |
| 2 | Mini formula engine | Parsing, AST, dependency graph, cycle detection, caching | Code + tests | 60-90 min |
| 3 | Thread-safe LRU cache | Data structures, locking, disposal, contention | Code + tests | 30-45 min |
| 4 | Undo/redo with transactions | Command + Composite patterns, exception safety | Code + tests | 45 min |
| 5 | Bulk-notify observable collection | UI-binding performance, backward-compatible extension | Code + tests | 30 min |
| 6 | Weak event source | Memory leaks, GC, events | Code + tests | 30-45 min |
| 7 | Breaking-change review | Binary vs source compatibility | Discussion | 20 min |
| 8 | Bug hunt (code review) | Debugging, review skills | Discussion | 20 min |
| 9 | Optimise a CSV export | Profiling, allocations, correctness | Discussion + code | 30 min |
| 10 | Grid row virtualisation (TypeScript) | Algorithms, Fenwick tree, debounce | Code + tests | 45 min |

## How to practise

1. Read the challenge in [START-HERE.md](START-HERE.md), then the statement below. Time-box yourself.
2. **Write your own solution in `practice/`** (same classes as the solution, with empty method bodies and hints), and run the real tests against it with `-p:Practice=true`.
3. When the tests pass, compare with the reference solution in `src/ComponentKata` (or `ts/`), and answer the follow-up questions below.
4. Say your design decisions out loud: interviewers score the reasoning as much as the code.

```bash
# C# (.NET 10 SDK; library multi-targets net10.0 and net8.0)
dotnet test                                                    # reference solutions
dotnet test tests/ComponentKata.Tests -p:Practice=true --filter "FullyQualifiedName~CellReferenceTests"   # YOUR code, one challenge
dotnet pack src/ComponentKata -c Release -o artifacts          # produces .nupkg + .snupkg, runs package validation

# TypeScript (Node 22.6+)
node --experimental-strip-types --test ts/virtualRange.test.ts              # reference solution
PRACTICE=1 node --experimental-strip-types --test ts/virtualRange.test.ts   # YOUR code in ts/practice/ (Git Bash)
```

**Verified:**
- `dotnet test` passes 67 tests (Debug and Release).
- The library builds warning-free on both target frameworks with `TreatWarningsAsErrors`.
- `dotnet pack` succeeds.
- The TypeScript suite passes 7 tests.
- In practice mode, the starter files compile and the tests fail with `NotImplementedException : Challenge N: ...` until you implement them.

### What interviewers score in a live coding round (any challenge)

| Area | Strong signal |
|---|---|
| Clarifying questions | Asks about input limits, error behaviour, threading model and compatibility before coding |
| Public API shape | Small surface, intention-revealing names, `TryX`/`X` pair, XML docs, no leaked internals |
| Correctness | Edge cases: empty, null, bounds, overflow, culture, duplicates, re-entrancy |
| Tests | Writes tests unprompted; includes negative and boundary cases |
| Performance | States the complexity; avoids needless allocations on hot paths; measures before optimising |
| Communication | Explains trade-offs and what they would do with more time |

---

## Challenge 1: Cell reference parser

**Solution:** [`Cells/CellReference.cs`](src/ComponentKata/Cells/CellReference.cs) · **Tests:** [`CellReferenceTests.cs`](tests/ComponentKata.Tests/CellReferenceTests.cs)

**Task.** Implement an immutable type representing an A1-style spreadsheet cell reference.

- Parse `"A1"`, `"b7"`, `"AA10"`, `"$C$3"` (absolute column and/or row) into zero-based row/column.
- Validate Excel limits: columns `A`–`XFD` (16,384), rows 1–1,048,576. Reject `"A0"`, `"A01"`, `"XFE1"`, trailing characters.
- Provide `Parse(string)` (throws `FormatException`) and `TryParse(ReadOnlySpan<char>, out ...)` (no exceptions, **no allocations**).
- Convert a column index back to letters (`26 → "AA"`), and implement `Offset(rows, cols)` where absolute parts do not move.

**Hints.** Column letters are *bijective* base-26 (there is no zero digit, so `Z` = 26 and `AA` = 27): subtract 1 before each modulo. Bail out as soon as the value exceeds the limit, or `"A99999999999"` overflows `int`.

**Follow-ups the interviewer may ask.**
- Why a `readonly record struct` and not a class? (No heap allocation, value equality, safe dictionary key. But record equality includes the `$` flags, which matters for Challenge 2.)
- How would you prove "zero allocation"? (`GC.GetAllocatedBytesForCurrentThread()` in a test, or BenchmarkDotNet `[MemoryDiagnoser]`.)
- How would you add R1C1 notation without breaking existing callers? (New method or new overload with an options enum; never change the meaning of the existing `Parse`.)

---

## Challenge 2: Mini formula engine

**Solution:** [`Formulas/FormulaParser.cs`](src/ComponentKata/Formulas/FormulaParser.cs), [`Formulas/Worksheet.cs`](src/ComponentKata/Formulas/Worksheet.cs) · **Tests:** [`WorksheetTests.cs`](tests/ComponentKata.Tests/WorksheetTests.cs)

**Task.** Build a `Worksheet` with `SetValue`, `SetFormula`, `Clear` and `GetValue`.

- Formulas support numbers, `+ - * /`, unary minus, parentheses, cell references and `SUM/MIN/MAX/AVERAGE` over ranges (`A1:B3`) and values.
- Correct precedence and left-associativity (`8/2/2 = 2`).
- Changing a cell updates every dependent formula, including through ranges and cells that were empty when the formula was written.
- Errors: `#DIV/0!`, `#NAME?` (unknown function), `#VALUE!`, and `#CYCLE!` for circular references. **No stack overflow** on cycles.
- A formula with a syntax error throws and leaves the sheet unchanged.
- Number parsing must not depend on the current culture.

**Design used in the reference.** A recursive-descent parser produces an immutable AST. The sheet keeps a precedents map and a reverse **dependents** index. A change **marks dependents dirty** (iterative traversal), and values are recalculated **lazily** with memoisation. Cycles are detected with an "in progress" set, and the error propagates around the cycle.

**Follow-ups.**
- Lazy vs eager recalculation? (Lazy: only what is displayed is computed. Eager topological order (Kahn's algorithm) gives predictable timing and makes multi-threaded recalc possible.)
- Recursive evaluation can overflow the stack on a 100,000-cell chain. How do you fix it? (Explicit stack or a topological sort.)
- How would you support copy/paste of formulas? (Re-base relative references with `Offset`, keep absolute ones.)
- How do you keep parsing fast for 1M formulas? (Cache parsed ASTs per distinct formula text and use "shared formulas" with relative offsets, as Excel does.)

---

## Challenge 3: Thread-safe LRU cache

**Solution:** [`Caching/LruCache.cs`](src/ComponentKata/Caching/LruCache.cs) · **Tests:** `LruCacheTests` in [`ComponentTests.cs`](tests/ComponentKata.Tests/ComponentTests.cs)

**Task.** A fixed-capacity LRU cache (for example for rendered cell images or font metrics) with O(1) `TryGet`, `Set`, `GetOrAdd` and `Remove`, safe for concurrent use. Evicted values that are `IDisposable` must be disposed, and an `Evicted` event must be raised.

**Key points.**
- Dictionary + doubly linked list. `TryGet` *mutates* recency order, so a `ReaderWriterLockSlim` does not help; use one lock, and shard if contention is measured.
- **Never call user code while holding a lock.** Dispose the evicted value and raise the event after releasing it, to avoid deadlocks and long hold times.
- `GetOrAdd` runs the factory outside the lock. Discuss the race (two threads may both create the value) versus `Lazy<T>` per key if creation is expensive or must happen once.

**Follow-ups.** Size-based eviction (bytes rather than count)? Time-based expiry? Why not `MemoryCache`? (It has no strict LRU and uses compaction percentages; fine for apps, often unwanted inside a component.)

---

## Challenge 4: Undo/redo with transactions

**Solution:** [`Editing/UndoManager.cs`](src/ComponentKata/Editing/UndoManager.cs) · **Tests:** `UndoManagerTests`

**Task.** An undo manager for an editor component.

- `Execute`, `Undo`, `Redo`, `CanUndo`, `CanRedo`, `UndoDescription`, and a `StateChanged` event for toolbar buttons.
- A new command clears the redo stack. History is bounded (`maxHistory`).
- `BeginTransaction("Paste")` groups commands into one undo step; transactions nest. **If an exception escapes before `Commit`, disposing the transaction rolls back.**

**Patterns.** Command (each edit knows how to undo itself), Composite (a transaction is a command made of commands), and RAII-style disposal for exception safety.

**Follow-ups.** Merging consecutive typing into one step (coalescing by time window)? Memory of large commands (store diffs, not snapshots)? Undo across a collaborative session (operational transforms or CRDTs; out of scope, but name them)?

---

## Challenge 5: Bulk-notify observable collection

**Solution:** [`Collections/BulkObservableCollection.cs`](src/ComponentKata/Collections/BulkObservableCollection.cs) · **Tests:** `BulkObservableCollectionTests`

**Task.** Loading 10,000 rows into a bound grid raises 10,000 `CollectionChanged` events and is slow. Extend `ObservableCollection<T>` with `AddRange`, `ReplaceAll` and a nestable `SuspendNotifications()` scope that raises **one** notification.

**Key points.**
- Write to the protected `Items` list to avoid per-item events, then raise `Count`, `Item[]` and a **Reset** notification.
- Raise **Reset**, not a multi-item Add: WPF's `CollectionView` throws "Range actions are not supported".
- Deriving from `ObservableCollection<T>` keeps existing bindings working. The new behaviour is opt-in, which is the backward-compatible way to add a feature.
- Make `Dispose` of the suspend scope idempotent.

---

## Challenge 6: Weak event source

**Solution:** [`Events/WeakEventSource.cs`](src/ComponentKata/Events/WeakEventSource.cs) · **Tests:** `WeakEventSourceTests`

**Task.** A static `ThemeManager.ThemeChanged` event keeps every subscribed control alive forever, a classic leak in UI component libraries. Implement an event source that holds subscribers weakly, and **prove with a test** that a subscriber can be garbage-collected.

**Key points.**
- A delegate strongly references its `Target`. Store a `WeakReference<object>` to the target plus the `MethodInfo`, never the delegate itself.
- Purge dead entries on subscribe and raise; invoke outside the lock on a snapshot (handlers may unsubscribe during the raise).
- Caveat: a capturing lambda's closure is only referenced by the delegate, so it is collected immediately. Document that handlers should be methods on the subscriber.
- Test technique: create the subscriber in a `[MethodImpl(NoInlining)]` helper, return a `WeakReference`, then `GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();`. The reference test also shows that a normal event *does* leak.

**Follow-ups.** WPF's `WeakEventManager` / `WeakEventManager<TSource,TArgs>`; `ConditionalWeakTable`; when the right fix is simply to unsubscribe in `Dispose`/`Unloaded`; how to find leaks in a customer dump (`dotnet-dump analyze` → `dumpheap -stat`, `gcroot`).

---

## Challenge 7: Breaking-change review (discussion)

Version 1.x of a component library ships this public API:

```csharp
public class GridColumn
{
    public string Header { get; set; }
    public int Width { get; set; }
    public void AutoFit() { ... }
    public virtual string Format(object value) { ... }
}

public interface ICellRenderer
{
    void Render(Graphics g, Rectangle bounds, object value);
}

public enum SelectionMode { None, Single, Multiple }

public static class GridExport
{
    public static void ToCsv(Grid grid, string path) { ... }
}
```

For each proposed change in a **minor** release (1.4), classify it as **binary-breaking**, **source-breaking**, **behaviour-breaking** or **safe**, and say what you would do instead.

| # | Proposed change | Classification | Better approach |
|---|---|---|---|
| a | Change `Width` from `int` to `double` | **Binary and source breaking.** The property getter signature changes, so compiled callers fail with `MissingMethodException`. | Add a new `double PreciseWidth` property, keep `Width` (possibly marked `[Obsolete]`), and change the type only in 2.0. |
| b | Add optional parameter: `ToCsv(Grid grid, string path, char separator = ',')` | **Binary breaking** (the old 2-parameter method no longer exists in IL; optional values are compiled into the caller). Source compatible. | Add an **overload** and keep the original method, which calls the new one. |
| c | Add a method `void Measure(...)` to `ICellRenderer` | **Breaking for implementers** (source and binary: `TypeLoadException` / missing implementation). | Add a new interface `ICellRenderer2 : ICellRenderer`, an abstract base class, or (only if all supported targets have .NET Core 3.0+ runtime support) a **default interface method**. Not available on .NET Framework. |
| d | Add a new enum member `Extended` at the end | **Safe for binary**, but **behaviour-risky**: callers' `switch` statements may not handle it. | Add it at the end with an explicit value; document it; never renumber existing members. |
| e | Insert `Range` between `Single` and `Multiple` | **Breaking**: `Multiple` changes from 2 to 3, and compiled callers silently pass the wrong value. | Never reorder or renumber. Append, with explicit values. |
| f | Rename parameter `path` to `filePath` | **Source breaking for named arguments** (`ToCsv(grid, path: x)`), and for VB late binding. Binary safe. | Keep parameter names stable in public APIs. |
| g | Make `Format` non-virtual (or seal `GridColumn`) | **Breaking** for every subclass that overrides it. | Keep it virtual; add a new extension point if needed. |
| h | Change `AutoFit()` to throw when the grid has no rows (it used to do nothing) | **Behaviour breaking.** Same signature, different contract. | Keep the old behaviour; add `TryAutoFit` or an option; document it in the release notes. |
| i | Add a new public method `AutoFit(int maxWidth)` | **Safe** (new overload). Watch for overload-resolution ambiguity, e.g. with `null` arguments. | — |
| j | Change a `public const int MaxRows = 65536` to `1048576` | **Silently ineffective:** consts are **baked into callers at compile time**, so old binaries keep 65536. | Use `public static readonly` for values that may change. |
| k | Add a new field to a public `struct` | **Binary-sensitive**: it changes layout and size (interop, `Unsafe`, serialized forms). | Avoid it in minor releases; evaluate carefully. |
| l | Bump `AssemblyVersion` 1.0.0.0 → 1.4.0.0 | **Breaking for strong-named .NET Framework consumers** without binding redirects. | Keep `AssemblyVersion` stable across 1.x (change only in majors); bump `FileVersion` and package version freely. |

**Tooling to mention:** the `Microsoft.CodeAnalysis.PublicApiAnalyzers` (`PublicAPI.Shipped.txt` / `Unshipped.txt`), **package validation** (`<EnablePackageValidation>` with `PackageValidationBaselineVersion`) or ApiCompat in CI, and `[Obsolete]` with a diagnostic ID and URL (`[Obsolete("Use PreciseWidth", DiagnosticId = "GRID0001", UrlFormat = "https://.../{0}")]`).

---

## Challenge 8: Bug hunt (code review)

Find the defects in this code from a component that loads data into a grid. There are at least **ten**.

```csharp
public class DataLoader
{
    private static List<Row> _cache = new();                       // 1
    public event EventHandler Loaded;

    public DataLoader()
    {
        ThemeManager.Instance.ThemeChanged += OnThemeChanged;       // 2
    }

    public async void LoadAsync(string url)                         // 3
    {
        var client = new HttpClient();                              // 4
        var json = client.GetStringAsync(url).Result;               // 5
        var rows = JsonSerializer.Deserialize<List<Row>>(json);
        lock (this)                                                 // 6
        {
            _cache.AddRange(rows);                                  // 7
        }
        Loaded(this, EventArgs.Empty);                              // 8
    }

    public string FormatTotal(decimal total) => total.ToString();   // 9

    public string BuildReport()
    {
        string s = "";
        foreach (var r in _cache) s += r.Name + "," + r.Value + "\n"; // 10
        return s;
    }

    ~DataLoader() { _cache.Clear(); }                               // 11
}
```

| # | Defect | Fix |
|---|---|---|
| 1 | `static` mutable list shared by **all** instances and threads: data leaks between grids, and it grows forever. | Instance field, or an explicitly designed and documented shared cache with eviction. |
| 2 | Subscribing to a long-lived singleton without unsubscribing: **memory leak** (the singleton keeps every loader alive). | Unsubscribe in `Dispose`, or use a weak event (Challenge 6). |
| 3 | `async void`: callers cannot await it, and exceptions crash the process (raised on the synchronization context). | `public async Task LoadAsync(string url, CancellationToken ct = default)`. |
| 4 | New `HttpClient` per call: **socket exhaustion** and DNS issues. | Inject `HttpClient` / `IHttpClientFactory`, or a shared static instance with `PooledConnectionLifetime`. |
| 5 | `.Result` inside an async method: **sync-over-async deadlock** on a UI thread, and it blocks a thread-pool thread elsewhere. | `await client.GetStringAsync(url, ct).ConfigureAwait(false)` (library code). |
| 6 | `lock (this)`: external code can lock the same object, causing deadlocks. | Private `readonly object _gate = new();` (or `System.Threading.Lock` on .NET 9+). |
| 7 | `rows` can be `null` (`Deserialize` returns null for `"null"`), causing an `ArgumentNullException` in `AddRange`. Also no input validation of untrusted JSON. | Null check; limit size (`MaxDepth`, response size limit); validate. |
| 8 | `Loaded` may be null (no subscribers), causing a `NullReferenceException`. In a UI component it is also raised on a background thread. | `Loaded?.Invoke(...)`; marshal to the UI context (capture the `SynchronizationContext`, or let the caller `await` and raise on its context). |
| 9 | Culture-dependent formatting: `1,234.50` vs `1.234,50`. A report/export must be explicit. | `total.ToString("N2", culture)` with an explicit `CultureInfo` parameter (CA1305). |
| 10 | String concatenation in a loop is **O(n²)** allocations; CSV values are not escaped (commas, quotes, newlines); formula injection in CSV (`=cmd...`). | `StringBuilder` or a streaming `TextWriter`; RFC 4180 escaping; prefix cells starting with `= + - @` (see Challenge 9). |
| 11 | Finalizer touching a managed object (which may already be finalized), with no unmanaged resource. Finalizers also delay GC (objects survive an extra generation). | Remove it. Implement `IDisposable` only if there is something to dispose. |
| + | No `CancellationToken`; no `ConfigureAwait(false)` in library code; public mutable state without thread-safety documentation; `Row` deserialisation not using source-generated `JsonSerializerContext` (trimming/AOT). | — |

---

## Challenge 9: Optimise a CSV export (discussion + code)

A customer reports that exporting a 500,000-row grid to CSV takes 40 seconds and 3 GB of memory.

```csharp
public string ExportCsv(IList<Row> rows)
{
    var lines = rows.Select(r => string.Join(",", r.Cells.Select(c => c.Value.ToString()))).ToList();
    return string.Join("\n", lines);
}
```

**Step 1: Measure before changing.** Reproduce with the customer's data shape. Profile with dotnet-trace / Visual Studio Profiler (CPU and allocations) or dotMemory. Write a BenchmarkDotNet benchmark with `[MemoryDiagnoser]` so the improvement is provable and protected from regressions.

**Step 2: Identify the problems.** Everything is materialised at once (every line string, then a list, then a giant final string, on the LOH). There are per-cell `ToString()` allocations, boxing of value types through `object`, LINQ iterator allocations, and culture-dependent formatting. It is also **incorrect**: no escaping of commas, quotes or newlines, and no protection against CSV formula injection.

**Step 3: Fix: stream, don't build.**

```csharp
public static async Task ExportCsvAsync(IEnumerable<Row> rows, Stream destination,
                                        CultureInfo? culture = null, CancellationToken ct = default)
{
    culture ??= CultureInfo.InvariantCulture;
    await using var writer = new StreamWriter(destination, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
                                              bufferSize: 64 * 1024, leaveOpen: true);
    int n = 0;
    foreach (var row in rows)
    {
        for (int i = 0; i < row.Cells.Count; i++)
        {
            if (i > 0) writer.Write(',');
            WriteField(writer, row.Cells[i].Value, culture);
        }
        writer.Write("\r\n");                                   // RFC 4180 line ending
        if (++n % 10_000 == 0) ct.ThrowIfCancellationRequested(); // cheap, periodic
    }
    await writer.FlushAsync(ct);
}

private static void WriteField(TextWriter w, object? value, CultureInfo culture)
{
    // Format numbers/dates directly into a stack buffer: no intermediate string for common types.
    Span<char> buffer = stackalloc char[64];
    ReadOnlySpan<char> text = value switch
    {
        null => default,
        string s => s,
        ISpanFormattable f when f.TryFormat(buffer, out int written, default, culture) => buffer[..written],
        _ => value.ToString() ?? "",
    };

    bool injection = text.Length > 0 && text[0] is '=' or '+' or '-' or '@' && value is string;
    bool quote = injection || text.IndexOfAny(",\"\r\n") >= 0;
    if (!quote) { w.Write(text); return; }

    w.Write('"');
    if (injection) w.Write('\'');                // neutralise spreadsheet formula injection
    foreach (char c in text) { if (c == '"') w.Write('"'); w.Write(c); } // double embedded quotes
    w.Write('"');
}
```

**Result to talk about.** Memory becomes O(1) in row count (a 64 KB buffer instead of GBs), with no LOH allocations and output starting immediately. The API also changes from `string` to `Stream`. That is a **new** method; keep the old one (re-implemented on top of the new one, then `[Obsolete]`) for backward compatibility.

**Follow-ups.** Parallelising? (Formatting can be parallel in chunks, but writes must be ordered; usually I/O-bound, so measure first.) `System.IO.Pipelines`? `ArrayPool<char>` for very large cells? Progress reporting (`IProgress<int>`)?

---

## Challenge 10: Grid row virtualisation (TypeScript)

**Solution:** [`ts/virtualRange.ts`](ts/virtualRange.ts) · **Tests:** [`ts/virtualRange.test.ts`](ts/virtualRange.test.ts)

**Task.** A JavaScript data grid has 1,000,000 rows with **variable heights** (auto-fit, expandable detail rows). Given `scrollTop` and the viewport height, return which rows to render plus overscan, the pixel offset of the first rendered row, and the total scroll height. Row heights change at runtime. Also write a `debounce` with `cancel` and `flush` for resize handling.

**Key points.**
- A naive prefix-sum array gives O(log n) lookups but O(n) per height change. A **Fenwick (binary indexed) tree** gives O(log n) for both. A segment tree also works.
- `rowAt(y)` is a Fenwick descent (binary lifting), not a linear scan.
- Clamp `scrollTop` to `[0, total - viewport]`; handle zero-height (collapsed) rows and an empty grid.
- The tests compare against a **brute-force oracle on random data**, a strong technique to mention in any algorithm interview.

**Follow-ups.** Browsers cap element height (around 16–33 million px), so scale the scroll space for huge grids. Column virtualisation works the same way. Estimate heights for unmeasured rows and correct after measuring (scroll anchoring). Use `ResizeObserver` to re-measure. Recycle DOM nodes instead of recreating them.
