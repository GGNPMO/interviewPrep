# Start Here: What the Coding Challenges Are About

This page explains each challenge in plain language: **the real-world problem, the background you need, examples of input and output, how to approach it, and how the reference solution works.** Read the challenge's section here first, then try it yourself, then look at [README.md](README.md) for the interview follow-up questions.

---

## Part 1: How this folder works

### The big picture

The job is building **components that other developers use**: data grids, spreadsheets, report viewers. Every challenge is a small, real piece of such a product:

| # | Challenge | The real product feature behind it | Type |
|---|---|---|---|
| 1 | Cell reference parser | A spreadsheet must understand `"B7"` or `"$A$1"` typed by a user | Write code |
| 2 | Mini formula engine | Type `=A1+B1` in a cell; it updates when A1 changes | Write code |
| 3 | LRU cache | Keep recently drawn cell images in memory, but not unlimited | Write code |
| 4 | Undo/redo | Ctrl+Z / Ctrl+Y in an editor; "Paste" undoes as one step | Write code |
| 5 | Bulk observable collection | Loading 10,000 rows into a grid without it freezing | Write code |
| 6 | Weak event source | Closed windows staying in memory forever (a leak) | Write code |
| 7 | Breaking-change review | Releasing v1.4 without breaking customers' apps | Talk through |
| 8 | Bug hunt | Reviewing a colleague's code and finding the problems | Talk through |
| 9 | Optimise CSV export | A customer's export takes 40 seconds and 3 GB | Talk + code |
| 10 | Grid virtualisation (TypeScript) | Scrolling smoothly through 1,000,000 rows | Write code |

**Two kinds of challenge:**
- **Write code (1–6, 10):** you implement a class. Automated tests tell you when it's right.
- **Talk through (7, 8, 9):** you're shown code and asked to explain problems and fixes, like in a design or code-review interview. The answers are in the README; cover them up and try first.

### Folder layout

```
CodingChallenges/
├─ START-HERE.md          ← this file
├─ README.md              ← challenge statements + interview follow-up questions + answers for 7, 8, 9
├─ src/ComponentKata/     ← REFERENCE SOLUTIONS (don't look until you've tried!)
│   ├─ Cells/CellReference.cs          Challenge 1
│   ├─ Formulas/FormulaParser.cs       Challenge 2
│   ├─ Formulas/Worksheet.cs           Challenge 2
│   ├─ Caching/LruCache.cs             Challenge 3
│   ├─ Editing/UndoManager.cs          Challenge 4
│   ├─ Collections/BulkObservableCollection.cs   Challenge 5
│   └─ Events/WeakEventSource.cs       Challenge 6
├─ practice/              ← YOUR WORKSPACE: same classes, empty method bodies with hints
├─ tests/ComponentKata.Tests/   ← the tests (they define what "correct" means)
└─ ts/
    ├─ virtualRange.ts            Challenge 10 solution
    ├─ virtualRange.test.ts       Challenge 10 tests
    └─ practice/virtualRange.ts   Challenge 10 workspace
```

### How to practise a challenge (the loop)

The **same tests** can run against the reference solution or against **your code in `practice/`**.

1. Read the challenge section below.
2. Open the practice file, e.g. [practice/Cells/CellReference.cs](practice/Cells/CellReference.cs). Every method throws `NotImplementedException` and has hints.
3. Run the tests for that challenge in **practice mode**:

   ```bash
   # from the CodingChallenges folder (works in PowerShell and Git Bash)
   dotnet test tests/ComponentKata.Tests -p:Practice=true --filter "FullyQualifiedName~CellReferenceTests"
   ```

   At first everything fails with messages like `NotImplementedException : Challenge 1: TryParse`. That's expected.
4. Implement one method at a time and re-run until all tests pass.
5. Compare your code with the reference solution in `src/`, and read the follow-up questions in the README.

| Challenge | Test filter (replace in the command above) |
|---|---|
| 1 | `FullyQualifiedName~CellReferenceTests` |
| 2 | `FullyQualifiedName~WorksheetTests` |
| 3 | `FullyQualifiedName~LruCacheTests` |
| 4 | `FullyQualifiedName~UndoManagerTests` |
| 5 | `FullyQualifiedName~BulkObservableCollectionTests` |
| 6 | `FullyQualifiedName~WeakEventSourceTests` |

**Useful commands:**

```bash
dotnet test                                      # run all tests against the REFERENCE solutions (67 pass)
dotnet test tests/ComponentKata.Tests -p:Practice=true                    # all tests against YOUR code
dotnet test tests/ComponentKata.Tests -p:Practice=true --filter "FullyQualifiedName~LruCacheTests" --logger "console;verbosity=detailed"   # see each test name
```

**Tips:**
- **Read the test file first.** Tests are the clearest specification. For example, [CellReferenceTests.cs](tests/ComponentKata.Tests/CellReferenceTests.cs) lists exactly which inputs are valid and invalid.
- **Challenge 2 needs Challenge 1.** If you want to do the formula engine first, copy `src/ComponentKata/Cells/CellReference.cs` over `practice/Cells/CellReference.cs`.
- **To start again from the empty starter files,** commit the `practice/` folder once now. Later you can reset with `git checkout -- practice/`.
- In Visual Studio, open `ComponentKata.slnx`. The `practice` project is in the solution. To run practice mode from Test Explorer, temporarily add `<Practice>true</Practice>` to the `PropertyGroup` in the test project file.

---

## Part 2: The challenges explained

### Challenge 1: Cell reference parser

**In one sentence:** turn text like `"B7"` or `"$AA$10"` into row and column numbers, and back again.

#### Background you need

In a spreadsheet, columns are letters and rows are numbers:

```
        A      B      C    ...   Z      AA     AB   ...   XFD
  1   [A1]   [B1]   [C1]        [Z1]   [AA1]                      ← row 1
  2   [A2]   [B2]                                                  ← row 2
  ...
  7          [B7]
```

- After `Z` come `AA`, `AB`, …, `AZ`, `BA`, … `ZZ`, `AAA`, … up to `XFD` (column 16,384, Excel's limit). Rows go up to 1,048,576.
- **`$` means "absolute" (fixed).** When you copy a formula to another cell, normal references move but `$` parts stay. For example, copy `=A1` one row down and it becomes `=A2`; copy `=$A$1` and it stays `=$A$1`. `$A1` fixes only the column; `A$1` fixes only the row.
- Inside the code, rows and columns are **zero-based** (`A1` = row 0, column 0), because arrays start at 0.

#### What you build

A small value type `CellReference` with `Row`, `Column`, `RowAbsolute`, `ColumnAbsolute`, and:

| Method | Example input | Result |
|---|---|---|
| `TryParse(text, out result)` | `"A1"` | true; Row 0, Column 0 |
| | `"b7"` (lowercase is fine) | true; Row 6, Column 1 |
| | `"AA10"` | true; Row 9, Column 26 |
| | `"$C$3"` | true; Row 2, Column 2, both absolute |
| | `"A0"`, `"A01"`, `"XFE1"`, `"A1 "`, `""`, `"A99999999999"` | false (invalid) |
| `Parse(text)` | `"A0"` | throws `FormatException` |
| `ColumnName(column)` | `0` / `25` / `26` / `16383` | `"A"` / `"Z"` / `"AA"` / `"XFD"` |
| `Offset(rows, columns)` | `"$A1"` moved 2 rows, 3 columns | `"$A3"` (the column is fixed) |
| `ToString()` | Row 2, Column 0, column absolute | `"$A3"` |

Plus a `CellRange` for `"A1:B2"`, which lists its cells as A1, B1, A2, B2.

#### How to think about it

**Letters to a number** works like reading a decimal number, but in base 26 with A=1 … Z=26:

```
"AB":  start column = 0
       'A' → column = 0 * 26 + 1 = 1
       'B' → column = 1 * 26 + 2 = 28        → 28th column → zero-based 27
```

**Number to letters** is the reverse, with one twist: there is **no zero letter** (it's called *bijective* base 26). Subtract 1 before each step:

```
ColumnName(27):  n = 27 + 1 = 28
   n-- → 27;  27 % 26 = 1 → 'B';  n = 27 / 26 = 1
   n-- → 0;    0 % 26 = 0 → 'A';  n = 0 / 26 = 0  → stop
   letters were produced right-to-left → "AB"
```

**Parsing step by step** (`"$AB$123"`): optional `$` → letters (`AB`) → optional `$` → digits (`123`) → end of text. Reject if any part is missing, if a row starts with `0`, or if anything follows.

**Why "check limits as you go":** `"A99999999999"` would overflow an `int` if you first read all digits and then checked. Stop as soon as the number gets too big.

#### Why it's an interview question

It looks easy, but it tests **API design** (`Parse` that throws vs `TryParse` that returns false), **edge cases** (zero, leading zeros, overflow, lowercase, trailing spaces), and **performance**. A spreadsheet parses millions of references, so `TryParse` must not create garbage. It takes a `ReadOnlySpan<char>`, a view of the text without copying it. One test even measures that it allocates 0 bytes.

#### The reference solution

[src/ComponentKata/Cells/CellReference.cs](src/ComponentKata/Cells/CellReference.cs):
- `TryParse` is a single loop over the characters using an index `i`. No `Substring`, no `Regex`, so no allocations.
- `ColumnName` uses `stackalloc char[3]` (a tiny buffer on the stack) and builds the letters from the right.
- It's a `readonly record struct`: small, copied by value, and compared by value. That makes it safe as a dictionary key, which Challenge 2 relies on.

---

### Challenge 2: Mini formula engine

**In one sentence:** build a tiny spreadsheet. Cells hold numbers or formulas like `=A1*10+SUM(B1:B3)`, and when a cell changes, every formula that uses it gives the new answer.

#### Background you need

```
A1 = 2
B1 = =A1*10        → 20
C1 = =B1+$A$1      → 22
Now change A1 to 3:   B1 → 30,  C1 → 33   (both update automatically)
```

Three ideas make this work:

**1. Parsing: text into a tree.** `=1+2*3` must give 7, not 9, because `*` binds tighter than `+`. The parser turns the text into a tree (an **AST**, abstract syntax tree), and evaluating the tree gives the answer:

```
      +              =1+2*3
     / \
    1   *
       / \
      2   3
```

The reference uses **recursive descent**: one small function per precedence level, each calling the next.

```
ParseExpr    handles  + and -    →  calls ParseTerm
ParseTerm    handles  * and /    →  calls ParseUnary
ParseUnary   handles  -x         →  calls ParsePrimary
ParsePrimary handles  numbers, A1, SUM(...), ( ... )
```

**2. The dependency graph.** For each formula cell, remember which cells it reads (its **precedents**), and the reverse: for each cell, which formulas read it (its **dependents**).

```
A1 ──► B1 ──► C1         (arrows = "is used by")
 └────────────►┘          (C1 also uses $A$1)
```

When A1 changes, follow the arrows to find every cell to recalculate: B1 and C1.

**3. Caching (memoisation) and dirty marking.** Calculating every formula on every read is slow. So remember each result, and when a cell changes, **forget** (mark "dirty") the cached results of all its dependents. A value is recalculated the next time someone asks for it.

**Cycles:** `A1 = B1+1`, `B1 = C1+1`, `C1 = A1+1` would loop forever and crash with a stack overflow. Keep a set of "cells I'm currently calculating". If you meet one again, it's a cycle: return the `#CYCLE!` error.

#### What you build

A `Worksheet` with `SetValue("A1", 2)`, `SetFormula("B1", "=A1*10")`, `Clear("A1")` and `GetValue("B1")`. `GetValue` returns a `CellValue`, which is a number or an error:

| Formula | Result |
|---|---|
| `=1+2*3` | 7 |
| `=(1+2)*3` | 9 |
| `=8/2/2` | 2 (left to right: (8/2)/2) |
| `=-2*-3` | 6 |
| `=SUM(A1:A3, 10)` with A1..A3 = 1, 2, 3 | 16 |
| `=max(a3:a1)` | 3 (case-insensitive; reversed range is fine) |
| `=1/0` | `#DIV/0!` |
| `=NOPE(1)` | `#NAME?` (unknown function) |
| `=A1+1` where A1 is `#DIV/0!` | `#DIV/0!` (errors spread) |
| A1 → B1 → C1 → A1 | `#CYCLE!` |
| `=1+` (syntax error) | `SetFormula` throws `FormatException`; the cell keeps its old value |

Also: empty cells count as 0, and `=1.5*2` must work even on a German computer, where the decimal separator is a comma.

#### How to approach it (suggested order)

1. Numbers and `+ - * /` with precedence (parser + evaluator). Get `=1+2*3` working.
2. Cell references: `=A1+1`. Evaluate a reference by calling `GetValue` for that cell.
3. Caching, plus forgetting dependents when a cell changes (`Recalculates_dependents...` and `Caches_values...` tests).
4. Functions and ranges: `SUM(A1:A3)`.
5. Errors and cycles.

#### Why it's an interview question

It's literally what a spreadsheet component company builds. It tests parsing, data structures (graphs), recursion vs iteration, caching and invalidation, and error design.

#### The reference solution

- [FormulaParser.cs](src/ComponentKata/Formulas/FormulaParser.cs): the tree node types (`NumberExpr`, `CellExpr`, `BinaryExpr`, `CallExpr`, …) and the recursive-descent parser.
- [Worksheet.cs](src/ComponentKata/Formulas/Worksheet.cs):
  - `_precedents` and `_dependents` dictionaries store the graph.
  - `Invalidate` walks dependents with a loop and an explicit stack (not recursion), clearing the cache.
  - `Evaluate` checks the cache, uses `_evaluating` for cycle detection, and increments `EvaluationCount`, which the tests use to prove caching works.

---

### Challenge 3: Thread-safe LRU cache

**In one sentence:** a cache with a size limit. When it's full, it throws away the item that hasn't been used for the longest time.

#### Background you need

A grid draws thousands of cells. Measuring text or rendering an image is slow, so you **cache** results. But memory isn't unlimited: a cache needs a **maximum size** and a rule for what to throw away. **LRU = Least Recently Used**: throw away whatever was used longest ago.

```
Capacity 2
Set a        → [a]
Set b        → [b, a]          (front = most recent)
Get a        → [a, b]          (using a moves it to the front)
Set c        → full! evict the back (b) → [c, a]
Get b        → miss (it was evicted)
```

#### What you build

`LruCache<TKey, TValue>(capacity)` with `TryGet`, `Set`, `GetOrAdd(key, factory)`, `Remove`, `Count`, `Hits`/`Misses` counters, and an `Evicted` event. **All operations must be fast (O(1))**, and it must work when **many threads** use it at once.

#### How to think about it

You need two things at once: find an item by key quickly, and keep items in "recently used" order.
- **Dictionary** → find by key in O(1).
- **Doubly linked list** → move any item to the front, or remove from the back, in O(1).
- The dictionary stores a pointer to the list node, so you get both.

```
Dictionary:  "a" ─┐   "c" ─┐
                  ▼        ▼
List:  front → [ c ] ⇄ [ a ] ← back (next to evict)
```

**Thread safety:** use one `lock` around every operation. Even `TryGet` changes the list order, so it needs the lock too.

**The important rule:** when an item is evicted, you raise the `Evicted` event and call `Dispose()` on it. Both run *other people's code*. **Do that after leaving the lock.** If that code is slow or takes another lock, you'd freeze or deadlock every thread using the cache.

#### Why it's an interview question

It's a classic data-structure question, and in a component library it also tests threading discipline: locks, and never calling customer code while holding one. There's also a race to discuss in `GetOrAdd`: two threads may both create the value; one wins and the other copy is disposed.

#### The reference solution

[src/ComponentKata/Caching/LruCache.cs](src/ComponentKata/Caching/LruCache.cs): `Set` records the evicted entry inside the lock but raises the event and disposes it after the lock. `GetOrAdd` calls the factory outside the lock and handles the race.

---

### Challenge 4: Undo/redo with transactions

**In one sentence:** Ctrl+Z and Ctrl+Y for an editor, where some actions (like pasting 12 cells) must undo as **one** step.

#### Background you need

The **Command pattern**: each edit is an object that knows how to **do** and **undo** itself.

```csharp
new DelegateCommand("Type a", execute: () => list.Add("a"), undo: () => list.RemoveAt(list.Count - 1));
```

Two stacks:

```
Execute "a", Execute "b"     undo: [a, b]   redo: []
Undo                         undo: [a]      redo: [b]     (b was undone)
Redo                         undo: [a, b]   redo: []
Undo, then Execute "c"       undo: [a, c]   redo: []      (a NEW edit clears redo)
```

**Transactions** group commands into one undo step. This is the **Composite pattern**: a group of commands is itself a command.

```csharp
using (var tx = undo.BeginTransaction("Paste"))
{
    undo.Execute(setCell1);
    undo.Execute(setCell2);
    tx.Commit();                 // now "Paste" is ONE undo step
}
```

**Safety:** if an exception happens before `Commit()`, the `using` block disposes the transaction, which must **roll back** (undo what was done, in reverse order). The editor must never be left half-changed.

#### What you build

`UndoManager` with `Execute`, `Undo`, `Redo`, `CanUndo`, `CanRedo`, `UndoDescription`, a `StateChanged` event (toolbar buttons listen to it), a maximum history size, and `BeginTransaction` with `Commit` and rollback on `Dispose`. Transactions can nest: an inner one merges into the outer one.

#### Why it's an interview question

It tests object-oriented design and patterns (Command, Composite), exception safety with `using`/`IDisposable`, and API design for a feature every editor component needs.

#### The reference solution

[src/ComponentKata/Editing/UndoManager.cs](src/ComponentKata/Editing/UndoManager.cs):
- History is a `LinkedList`, so the oldest entry can be dropped when it's full.
- Open transactions are a stack of lists.
- `CompositeCommand` undoes its children in reverse order.

---

### Challenge 5: Bulk observable collection

**In one sentence:** let a grid load 10,000 rows with **one** "I changed" notification instead of 10,000.

#### Background you need

In WPF and similar UI frameworks, a grid is **bound** to an `ObservableCollection<T>`. Every `Add` raises a `CollectionChanged` event, and the grid reacts each time: it updates its layout, measures, and repaints.

```
for 10,000 rows:  items.Add(row)  →  10,000 events  →  10,000 grid updates  →  UI freezes
```

The fix: add the items **silently**, then raise **one** event that says "everything changed, re-read the list" (a **Reset** event).

#### What you build

A class that **inherits** from `ObservableCollection<T>`:
- `AddRange(items)`: add all, then one Reset (and nothing at all if the list was empty).
- `ReplaceAll(items)`.
- `SuspendNotifications()`: returns an `IDisposable`. While it's active, no events are raised; when it's disposed, one Reset is raised if anything changed. It can be nested.

```csharp
using (items.SuspendNotifications())
{
    items.Add(1);
    items.Remove(5);
    // ... no events yet
}   // ← one Reset event here
```

#### How to think about it

`ObservableCollection<T>` has a protected `Items` list. Changing *it* directly raises no events. Afterwards, call `OnCollectionChanged` once with a Reset. For suspension, override `OnCollectionChanged` to skip events while a counter is above zero.

**Why Reset and not "Add these 10,000 items"?** Many WPF controls throw an exception ("Range actions are not supported") when they receive a multi-item Add event.

#### Why it's an interview question

It's a real performance problem in UI components. It also tests **backward compatibility**: by inheriting from `ObservableCollection<T>`, all existing customer code keeps working, and the new fast path is opt-in.

#### The reference solution

[src/ComponentKata/Collections/BulkObservableCollection.cs](src/ComponentKata/Collections/BulkObservableCollection.cs).

---

### Challenge 6: Weak event source

**In one sentence:** an event that does **not** keep its subscribers alive, which fixes a classic memory leak.

#### Background you need

When you subscribe to an event, the **publisher keeps a reference to the subscriber**:

```csharp
ThemeManager.Instance.ThemeChanged += myGridControl.OnThemeChanged;
//  the event's handler list now points to myGridControl
```

The .NET garbage collector frees an object only when nothing references it. `ThemeManager.Instance` lives for the whole application, so `myGridControl` can **never** be freed, even after its window is closed, unless someone remembers to unsubscribe. Every window opened and closed leaks memory.

```
ThemeManager (lives forever) ──strong reference──► GridControl ──► Window ──► big data...
                                                    (closed, but can't be freed)
```

A **weak reference** points to an object *without* keeping it alive. If nothing else uses the object, the GC frees it, and the weak reference then reports "gone".

#### What you build

`WeakEventSource<TEventArgs>` with `Subscribe`, `Unsubscribe`, `Raise` and `SubscriberCount`. Subscribers that have been garbage-collected are silently removed.

#### How to think about it

A delegate (the handler) holds a strong reference to its object (`handler.Target`), so **don't store the delegate**. Store:
- `new WeakReference<object>(handler.Target)`: the subscriber, held weakly.
- `handler.Method`: which method to call.

When raising: if the target is still alive, rebuild the delegate and call it; if not, remove the entry.

**How the test proves there's no leak:** create a subscriber inside a helper method, keep only a `WeakReference` to it, force a garbage collection (`GC.Collect()`), then check that the subscriber is gone. A second test shows a normal event *does* keep it alive, for contrast.

#### Why it's an interview question

Memory leaks through events are one of the most common bugs in UI component libraries. It tests your understanding of the garbage collector, references and delegates.

#### The reference solution

[src/ComponentKata/Events/WeakEventSource.cs](src/ComponentKata/Events/WeakEventSource.cs). See also the GC tests in [ComponentTests.cs](tests/ComponentKata.Tests/ComponentTests.cs) (`WeakEventSourceTests`).

---

### Challenge 7: Breaking-change review (talk-through)

**In one sentence:** you're shown the public API of version 1.x and a list of changes planned for version 1.4. For each one, say whether it would break customers and what to do instead.

#### Background you need: three ways to break a customer

Imagine a customer built their app against **your v1.3 DLL**. You ship **v1.4**.

| Kind of break | What the customer experiences | Example |
|---|---|---|
| **Binary breaking** | They replace the DLL **without recompiling** their app, and it **crashes at run time** (`MissingMethodException`) | You changed a method's signature |
| **Source breaking** | Their app still runs, but when they **recompile**, they get **compile errors** | You renamed a parameter they used by name |
| **Behaviour breaking** | Everything compiles and runs, but it **does something different** | `AutoFit()` now throws where it used to do nothing |

**The trickiest example (item b):** adding an optional parameter.

```csharp
// v1.3                                       // v1.4
public static void ToCsv(Grid g, string path)  public static void ToCsv(Grid g, string path, char separator = ',')
```

It looks harmless, because calling code `ToCsv(grid, "x.csv")` still compiles. But the customer's **already compiled** app contains a call to "ToCsv with 2 parameters", and that method no longer exists in v1.4. It crashes at run time. **Fix:** keep the old method and add a new **overload**.

#### How to do the exercise

Open [README.md, Challenge 7](README.md#challenge-7-breaking-change-review-discussion). Cover the right-hand columns of the table, and for each change (a–l) say: binary, source, behaviour, or safe, and what you'd do instead. Then check your answers.

---

### Challenge 8: Bug hunt (talk-through)

**In one sentence:** read a short class (a data loader for a grid) and find at least ten problems, like a code reviewer.

#### How to do the exercise

Open [README.md, Challenge 8](README.md#challenge-8-bug-hunt-code-review). Cover the answer table. Go through the code line by line with this checklist in mind:

| Category | Ask yourself |
|---|---|
| Async | `async void`? `.Result` or `.Wait()` (can freeze the UI)? Missing `CancellationToken`? |
| Resources | Is something created on each call that should be reused (`HttpClient`)? Anything not disposed? |
| Memory | Subscribing to a long-lived object without unsubscribing? A `static` list that only grows? |
| Threading | `lock (this)`? Shared data without protection? Events raised on a background thread? |
| Null | Can this be null (event with no subscribers, deserialisation result)? |
| Culture | `ToString()` or `Parse` without a culture (different output on a German PC)? |
| Performance | String `+=` in a loop (quadratic)? |
| Security | Untrusted input (JSON, CSV values) used without checks? |

Aim to find 8–10 in 15 minutes, then compare with the table. Each line marked `// 1` … `// 11` has at least one problem.

---

### Challenge 9: Optimise a CSV export (talk-through + code)

**In one sentence:** a customer says exporting 500,000 rows to CSV takes 40 seconds and 3 GB of memory. Explain why, and fix it.

#### Background you need

The original code builds **everything in memory first**: a string for every cell, then a string for every row, then a list of all rows, and finally one giant string. All of it exists at the same time, which is where the gigabytes come from. The customer then writes the giant string to a file anyway.

The fix is **streaming**: write each cell straight to the file (through a buffer) as you go. Memory stays small however many rows there are, and the file starts appearing immediately.

It also has **correctness bugs**:
- **CSV escaping:** a value containing a comma, quote or newline must be wrapped in quotes, with embedded quotes doubled. `Smith, John` becomes `"Smith, John"`; `say "hi"` becomes `"say ""hi"""`.
- **Formula injection (security):** a cell value like `=HYPERLINK("http://evil...")` becomes a live formula when the CSV is opened in Excel. Prefix such values with `'` so they stay text.
- **Culture:** `1.5` might be written as `1,5` on a German PC, which breaks the CSV.

#### How to do the exercise

Read [README.md, Challenge 9](README.md#challenge-9-optimise-a-csv-export-discussion--code). Practise explaining the three steps out loud: **measure first** (profiler, benchmark), **identify** (everything in memory, allocations, escaping bugs), **fix** (stream with a `StreamWriter`). Then try writing `ExportCsvAsync` yourself.

---

### Challenge 10: Grid row virtualisation (TypeScript)

**In one sentence:** a grid has 1,000,000 rows of **different heights**. Given the scroll position, work out quickly which ~30 rows are on screen, so the grid draws only those.

#### Background you need

**Virtualisation:** a browser can't handle 1,000,000 row elements, so you draw only the visible rows (plus a few extra above and below, called **overscan**, to avoid flicker while scrolling) and position them at the right pixel offset. A tall empty element makes the scrollbar the right size.

```
 total height: 24,000,000 px (scrollbar size)
 ┌──────────────────────┐
 │ (rows not drawn)     │
 ├──────────────────────┤ ← scrollTop = 4,800 px
 │ row 200  (drawn)     │
 │ row 201  (drawn)     │   ← viewport: only these exist in the page
 │ ...                  │
 │ row 225  (drawn)     │
 ├──────────────────────┤
 │ (rows not drawn)     │
 └──────────────────────┘
```

**The key question: "which row is at pixel 4,800?"**
- If all rows were 24 px: `row = 4800 / 24 = 200`. Easy.
- With **different heights**, you need running totals (prefix sums): row k starts at (height of row 0 + … + height of row k-1).

Example from the tests: 10 rows of 10 px, then row 2 is changed to 50 px:

```
row:      0     1     2           3     4   ...
height:   10    10    50          10    10
starts:   0     10    20          70    80   ← offsetOf(3) = 70
pixel 25 is inside row 2 (20..70) → rowAt(25) = 2
```

**The performance problem:** a prefix-sum array answers "where does row k start?" instantly. But when one row's height changes (the user expands a detail row), every running total after it changes, which is up to 1,000,000 updates. A **Fenwick tree** (binary indexed tree) stores partial sums in a clever layout, so both "update a height" and "sum up to row k" take only about 20 steps (log₂ of 1,000,000) instead of a million.

**Suggestion:** first make the tests pass with a **simple array and loops**. Then replace it with a Fenwick tree. The tests stay the same, which is a nice demonstration of why tests matter.

**Debounce:** when the window is resized, the browser fires dozens of resize events. Debounce means "wait until the events stop for N ms, then run once, with the last arguments".

#### What you build

- `RowHeightIndex`: `setHeight`, `getHeight`, `offsetOf(row)`, `rowAt(y)`, `totalHeight`, `count`.
- `getVisibleRange(index, scrollTop, viewportHeight, overscan)` returns `{ start, end, offsetTop, totalHeight }`.
- `debounce(fn, ms)` with `flush()` and `cancel()`.

#### Practise it

```bash
# Git Bash
PRACTICE=1 node --experimental-strip-types --test ts/virtualRange.test.ts
# PowerShell
$env:PRACTICE=1; node --experimental-strip-types --test ts/virtualRange.test.ts; Remove-Item Env:PRACTICE
```

Your code goes in [ts/practice/virtualRange.ts](ts/practice/virtualRange.ts). The reference is [ts/virtualRange.ts](ts/virtualRange.ts). One of the tests compares the fast version with a simple loop on random data (a "brute-force oracle"), a great testing technique to mention in interviews.

---

## Part 3: Suggested order and time

| If you have | Do |
|---|---|
| 1 hour | Challenge 1 (code) + Challenge 7 (talk-through) |
| Half a day | 1, 3, 4, then 7 and 8 |
| A full day | All C# challenges in order 1 → 6, then 7, 8, 9 |
| Your stack is JS/TS | Add Challenge 10 |

In a real interview, **say your thinking out loud**: clarify the requirements, give a couple of examples, describe your approach and its complexity, write the code, then test edge cases. The "What interviewers score" table in [README.md](README.md#what-interviewers-score-in-a-live-coding-round-any-challenge) shows what they're listening for.
