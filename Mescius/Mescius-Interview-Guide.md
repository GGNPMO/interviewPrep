# Component Library Developer (Senior / Architect): Interview Questions and Answers

> Prepared from [JD.txt](JD.txt) for a developer role on commercial component libraries (C#/.NET or JavaScript/TypeScript).
> Last reviewed: December 2026 (.NET 10 LTS, .NET 11 previews, C# 14, Visual Studio 2026).
> Hands-on practice: [CodingChallenges/README.md](CodingChallenges/README.md) has 10 challenges with tested solutions.

---

## How to use this guide

1. Read the **"Short answer"** of each question out loud. That is your 30–60 second interview answer.
2. Use the **"Deeper"** part when the interviewer asks a follow-up. Senior and architect rounds are mostly follow-ups.
3. Do the coding challenges with a timer, then compare with the solutions.
4. Prepare 5 STAR stories (section 15) from your own work. Specific numbers beat general claims.

### What this role is really about

The JD describes product engineering on **libraries other developers build on**. That changes the priorities compared with application work:

| Application development | Component / SDK development |
|---|---|
| You own the callers, so you can refactor freely | Thousands of unknown callers; every public member is a promise |
| One runtime, one deployment | Many target frameworks, OS versions, UI stacks and host apps |
| Bugs are fixed and redeployed | Bugs ship in customer binaries; fixes go through releases and hotfixes |
| Performance "good enough" for your load | Customers put 1M rows in your grid; your hot path is in their hot path |
| Documentation is internal | API reference, samples and release notes are part of the product |
| Security is about your server | Your code parses customers' untrusted files inside their process |

Use this framing in your answers: *"Because it's a library, I'd think about the caller I can't see."*

### Mapping of JD lines to sections

| JD line | Section |
|---|---|
| New features, public APIs, internal modules; OOP, API design | [1](#1-component-and-public-api-design) |
| Backward compatibility, versioning policies; NuGet, multi-targeting, assembly versioning | [2](#2-backward-compatibility-and-versioning), [6](#6-supporting-new-net-releases-and-multi-targeting), [8](#8-nuget-packaging-and-distribution) |
| Investigate defects; safely modify large codebases; debugging | [3](#3-debugging-and-working-in-large-codebases) |
| Performance, memory, stability; profiling, multithreading | [4](#4-performance-memory-and-multithreading) |
| Security | [5](#5-security-for-component-libraries) |
| Support new .NET releases | [6](#6-supporting-new-net-releases-and-multi-targeting) |
| Unit, integration and regression tests | [7](#7-testing-and-regression-strategy) |
| CI/CD, release readiness, packaging | [8](#8-nuget-packaging-and-distribution), [9](#9-cicd-and-release-readiness) |
| API references, samples, release notes, design decisions | [10](#10-documentation-samples-and-developer-experience) |
| Customer issues, root-cause analysis | [11](#11-customer-issues-and-root-cause-analysis) |
| External partner, phased transition, ownership | [12](#12-taking-over-from-an-external-partner) |
| AI-assisted development (Codex or equivalent) | [13](#13-ai-assisted-development) |
| JavaScript/TypeScript components | [14](#14-javascript--typescript-component-questions) |
| Behavioural | [15](#15-behavioural-questions-star) |

> **About the company (public information, verify before the interview):** MESCIUS was formerly GrapeCity's developer-tools business. Its publicly listed product families include ComponentOne (.NET UI controls for WinForms, WPF, Blazor, WinUI, MAUI), Spread.NET and SpreadJS (spreadsheet components), Wijmo (JavaScript UI controls), ActiveReports and ActiveReportsJS (reporting), and Document Solutions (Excel/PDF/Word/image APIs, formerly "GrapeCity Documents"). Browse their current product pages and release notes before the interview so you can relate your answers to grids, spreadsheets, reports and document APIs.

---

## 1. Component and public API design

### Q1. What makes a good public API for a component library?

**Short answer:** It is easy to use correctly and hard to use wrongly, consistent with .NET conventions, small, and possible to evolve without breaking customers. I design from the caller's code first: I write the sample before the implementation.

**Deeper:**
- **Follow the Framework Design Guidelines.** Use PascalCase, `TryXxx` patterns, `XxxAsync` with `CancellationToken`, `EventHandler<TEventArgs>`, and exceptions instead of error codes. Customers already know these conventions, so following them makes your API feel familiar.
- **Progressive disclosure.** The common case takes one line (`grid.DataSource = orders;`). Advanced cases use options objects, events, or extension points.
- **Minimise the surface.** Everything public is a lifetime commitment. Default to `internal` and `sealed`; open up deliberately.
- **Design for evolution:**
  - Prefer abstract classes over interfaces for extensibility points in libraries that target .NET Framework or netstandard2.0, where you cannot add a member to an interface without breaking implementers. Default interface members exist only on .NET Core 3.0+.
  - Use options objects (`new ExportOptions { ... }`) instead of long parameter lists, so you can add settings later.
  - Avoid `bool` parameters that will become three states later; use enums.
- **Make invalid states unrepresentable.** Validate at the public boundary and throw `ArgumentException`, `ArgumentOutOfRangeException` or `ObjectDisposedException` with clear messages. Use nullable reference types annotations so the compiler helps callers.
- **Be explicit about threading.** Document whether a member is thread-safe and whether events are raised on the UI thread.

### Q2. Abstract class vs interface for an extensibility point (e.g. custom cell renderer)?

**Short answer:** For a long-lived commercial library, I usually expose an **abstract base class** with virtual members that have sensible defaults, sometimes alongside a small interface for testing. A base class lets me add new virtual members in later versions without breaking existing customer subclasses.

**Deeper:**
- Adding a member to an interface is a breaking change for every implementer, unless the library targets only runtimes that support default interface methods (.NET Core 3.0+). If you still ship `net48` or `netstandard2.0`, you cannot rely on that.
- Abstract classes allow protected helpers, versioned behaviour, and template methods (`OnRender` calling `RenderBackground`, `RenderContent`).
- Interfaces are better when the implementer already has a base class (for example, a customer's view model) or for multiple roles.
- Consider a **delegate or event** if the extension point is a single function, such as `CellFormatting`.

### Q3. How do you decide what to make `public`, `protected`, `virtual` or `sealed`?

**Short answer:** `internal` and `sealed` by default. `public` only with a use case, documentation and tests. `virtual` only if I document what an override must do and I'm prepared to call it consistently forever.

**Deeper:**
- Every `virtual` member is a contract about *when* and *in what order* it's called. Changing the call order later is a behaviour break.
- `protected` members are public API for subclassers, so they need the same compatibility care.
- Unsealing later is non-breaking; sealing later is breaking. So start sealed.
- Use `[EditorBrowsable(EditorBrowsableState.Never)]` for members that must be public for technical reasons but that customers should not use, and `InternalsVisibleTo` for test projects.

### Q4. Design a public API for exporting a grid to Excel/CSV/PDF.

**Short answer (sketch):**

```csharp
public abstract class GridExporter
{
    public abstract string FormatName { get; }
    public abstract Task ExportAsync(GridView grid, Stream destination,
                                     ExportOptions? options = null,
                                     IProgress<ExportProgress>? progress = null,
                                     CancellationToken cancellationToken = default);
}

public sealed class ExportOptions
{
    public bool IncludeHeaders { get; init; } = true;
    public bool OnlyVisibleColumns { get; init; } = true;
    public CultureInfo Culture { get; init; } = CultureInfo.InvariantCulture;
    public CellRange? Range { get; init; }
}

// Convenience entry points.
public static class GridExportExtensions
{
    public static Task ExportToCsvAsync(this GridView grid, Stream destination, ExportOptions? options = null,
                                        CancellationToken cancellationToken = default) => ...;
}
```

**Discuss:**
- `Stream` instead of a file path: works with files, HTTP responses and memory streams. A path overload can be a convenience method.
- Async, cancellable and with progress, because exports can be large.
- An options object so that new settings are non-breaking.
- An abstract base so that third parties can add formats.
- The caller owns the stream: the exporter must not dispose it (document this; `leaveOpen` semantics).
- Read the grid data on the UI thread (or take a snapshot) and do the writing off the UI thread.
- Security: CSV formula injection (see [Challenge 9](CodingChallenges/README.md#challenge-9-optimise-a-csv-export-discussion--code)).

### Q5. Which design patterns appear most often in UI component libraries?

| Pattern | Where it shows up |
|---|---|
| Observer / events, `INotifyPropertyChanged`, `INotifyCollectionChanged` | Data binding, change notification ([Challenge 5](CodingChallenges/README.md#challenge-5-bulk-notify-observable-collection)) |
| Command + Composite | Undo/redo, transactions ([Challenge 4](CodingChallenges/README.md#challenge-4-undoredo-with-transactions)) |
| Strategy | Sorting, filtering, cell renderers, exporters |
| Template Method | `OnPaint` → `PaintBackground` / `PaintContent` override points |
| Flyweight | Shared cell styles; virtualised rows reusing a few visual objects |
| Interpreter / Visitor | Formula engines and expression trees ([Challenge 2](CodingChallenges/README.md#challenge-2-mini-formula-engine)) |
| Adapter | Wrapping `DataTable`, `IList`, `IEnumerable`, REST data into one data-source abstraction |
| Factory / Provider model | Pluggable data providers, export formats, themes |
| Weak Event | Long-lived publishers and short-lived views ([Challenge 6](CodingChallenges/README.md#challenge-6-weak-event-source)) |

### Q6. How do you design events in a component?

**Short answer:** Use `EventHandler<TEventArgs>` with a dedicated args type, raise through a `protected virtual OnXxx` method, offer "-ing" (cancellable, before) and "-ed" (after) pairs where useful, and document which thread raises it.

```csharp
public class CellValueChangingEventArgs(CellReference cell, object? oldValue, object? newValue) : CancelEventArgs
{
    public CellReference Cell { get; } = cell;
    public object? OldValue { get; } = oldValue;
    public object? NewValue { get; set; } = newValue; // handler may coerce
}

public event EventHandler<CellValueChangingEventArgs>? CellValueChanging;

protected virtual void OnCellValueChanging(CellValueChangingEventArgs e) => CellValueChanging?.Invoke(this, e);
```

**Pitfalls to mention:**
- Customer handlers can throw or re-enter your component (for example, by setting another cell inside the handler). Keep your state consistent *before* raising the event, and guard against re-entrancy.
- Never raise events while holding a lock.
- Events from a long-lived source keep subscribers alive (a memory leak). Offer weak events or make sure `Dispose` unsubscribes.

### Q7. How do you keep a large component (e.g. a grid with 300 public members) maintainable inside?

**Short answer:** Keep a thin public facade over internal subsystems with clear boundaries: data layer, layout/measure, rendering, input/selection, editing, and export. The public `Grid` class delegates; subsystems talk through internal interfaces and can be tested alone.

**Deeper:**
- Avoid "god classes" by splitting the facade with partial classes per feature *and* moving logic into internal services.
- Model-view separation: the model (rows, columns, styles, selection) knows nothing about the UI stack. That is how one engine can power WinForms, WPF and web front ends.
- Make invariants explicit with `Debug.Assert` and internal validation methods called in tests.
- Use architecture tests (for example NetArchTest or ArchUnitNET) to stop the rendering layer depending on the export layer.

---

## 2. Backward compatibility and versioning

### Q8. What kinds of breaking changes exist?

**Short answer:** Three kinds. **Binary** breaks make already-compiled customer code fail at run time (`MissingMethodException`, `TypeLoadException`). **Source** breaks make customer code fail to compile after upgrading. **Behavioural** breaks compile and load fine but do something different. Behavioural breaks are the most dangerous because nothing warns the customer.

| Change | Binary | Source | Notes |
|---|---|---|---|
| Remove or rename a public member | ✗ | ✗ | Obsolete first, remove in the next major |
| Add an optional parameter to an existing method | ✗ | ✓ | Default values are compiled into the *caller*. Add an overload instead |
| Change a default parameter value | ✓ | ✓ | Old callers keep the **old** value until recompiled: a subtle behaviour difference |
| Add an overload | ✓ | Sometimes ✗ | `null` or lambda arguments can become ambiguous |
| Add a member to an interface | ✓ (load) | ✗ for implementers | Runtime `TypeLoadException` for old implementers too on .NET Framework |
| Add an abstract member to a public abstract class | ✗ | ✗ | Add a virtual member with a default instead |
| Change a `const` value | ✓ | ✓ | Consts are compiled into callers; use `static readonly` for values that may change |
| Change a class to a struct, or vice versa | ✗ | ✗ | |
| Make a non-sealed class sealed | ✗ | ✗ | Unsealing is fine |
| Change a return type (even to a derived type) | ✗ | Usually ✓ | Signature includes the return type at IL level |
| Change the type of an exception thrown | ✓ | ✓ | Behavioural break for `catch` blocks |
| Change event order or which thread raises it | ✓ | ✓ | Behavioural break |
| Rename a parameter | ✓ | ✗ | Breaks named arguments (`Foo(count: 3)`) |
| Add an enum value | ✓ | ✓ | Behavioural risk for customer `switch` statements |

See [Challenge 7](CodingChallenges/README.md#challenge-7-breaking-change-review-discussion) for a practice set.

### Q9. How would you enforce compatibility automatically?

**Short answer:** Make the compiler and CI catch breaks, not reviewers.

1. **Public API tracking:** `Microsoft.CodeAnalysis.PublicApiAnalyzers` keeps `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` in the repo. Any change to the public surface shows up as a diff in code review and fails the build if it isn't recorded.
2. **Package validation:** `<EnablePackageValidation>true</EnablePackageValidation>` with `<PackageValidationBaselineVersion>1.4.0</PackageValidationBaselineVersion>` compares the new package against the last shipped one using ApiCompat, across every target framework. It also checks that all TFMs in the package expose compatible APIs.
3. **Behavioural regression tests:** golden files for export, snapshot/visual tests for rendering, and tests that pin documented behaviour (event order, exception types).
4. **Policy:** breaking changes need an approved ADR, an `[Obsolete]` period, and a release-note entry.

```xml
<PropertyGroup>
  <EnablePackageValidation>true</EnablePackageValidation>
  <PackageValidationBaselineVersion>1.4.0</PackageValidationBaselineVersion>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="Microsoft.CodeAnalysis.PublicApiAnalyzers" Version="*" PrivateAssets="all" />
</ItemGroup>
```

### Q10. How do you deprecate an API?

**Short answer:** Add the replacement first. Then mark the old member `[Obsolete]` with a message that names the replacement, a custom diagnostic ID and a URL. Keep it working for at least one major version. Remove it only in a major release, with a migration guide.

```csharp
[Obsolete("Use ExportAsync(Stream, ExportOptions, CancellationToken). This overload will be removed in v12.",
          DiagnosticId = "C1G0012", UrlFormat = "https://docs.example.com/obsolete/{0}")]
[EditorBrowsable(EditorBrowsableState.Never)]
public void Export(string path) => ExportAsync(File.Create(path), new ExportOptions()).GetAwaiter().GetResult();
```

- The custom `DiagnosticId` lets customers suppress *just this* warning without hiding all `CS0618` warnings.
- Stages: warning → (optionally) error (`[Obsolete(..., error: true)]`, which is still binary-compatible because the member exists) → removal in a major version.
- Provide a Roslyn analyzer and code fix for large migrations if it's worth it.

### Q11. Explain SemVer, AssemblyVersion, FileVersion and package version for a .NET library.

**Short answer:**

| Version | Purpose | Policy for a commercial library |
|---|---|---|
| **Package version** (NuGet, SemVer 2.0) | What customers see and reference | `MAJOR.MINOR.PATCH[-prerelease]`; breaking → major |
| **AssemblyVersion** | Used by the CLR for binding and strong-name identity | Change **only on major** (`12.0.0.0`), so patches drop in without binding redirects on .NET Framework |
| **AssemblyFileVersion** | Win32 file version; Windows Installer and support use it | Changes every build (`12.3.1.4567`) |
| **InformationalVersion** | Human-readable, includes commit SHA (`12.3.1+abc123`) | Shown in About boxes and support diagnostics |

**Why fixed AssemblyVersion within a major:** On .NET Framework, a customer's app compiled against `12.0.0.0` must load `12.0.0.0` exactly unless a binding redirect exists. If every patch bumped the AssemblyVersion, every customer with plugins or third-party dependencies would need redirects. On .NET (Core) the loader accepts an equal or higher version, so this matters less, but many component vendors still ship `net48` builds.

Many commercial vendors also put the year or major release in the version (for example "2025 v2"). Be ready to discuss how marketing versions map to SemVer.

### Q12. Strong naming: is it still needed?

**Short answer:** .NET (Core and 5+) ignores strong-name signatures for validation, but the **strong-name identity is still part of the assembly identity**. If you shipped strong-named assemblies before, keep signing them with the same key: removing or changing the key is a binary break, and .NET Framework customers who are themselves strong-named can only reference strong-named assemblies. Strong naming is not a security feature; Authenticode and NuGet package signing are.

### Q13. How do you introduce a necessary behavioural change without breaking customers?

**Short answer:** Make it opt-in first, then make it the default in a major version, with an opt-out switch for a while.

- **AppContext switches:** `AppContext.TryGetSwitch("Contoso.Grid.UseLegacySorting", out var legacy)`. Customers can set it in the project file (`<RuntimeHostConfigurationOption>`) or `runtimeconfig.json`. This is how the .NET runtime itself handles quirks.
- **Options flags:** `new GridOptions { CompatibilityMode = CompatibilityMode.V11 }`.
- **Feature flags per document:** for file formats, store the version in the file and keep old behaviour for old files.
- Document it in the release notes under "Behaviour changes", with the reason (a security fix, a correctness fix, or spec compliance).

### Q14. Your fix for a bug changes behaviour that some customers rely on. What do you do?

**Short answer:** Treat it as a product decision, not just a code decision. Assess the impact (support tickets, telemetry if any, sample projects, a code search of public repos). Security and data-corruption fixes ship by default even in a patch, with an opt-out if safe. Pure correctness fixes that change visible results go behind a switch in a minor release, become default in the next major, and appear under "Behaviour changes" in the release notes. Write an ADR so future maintainers know why.

### Q15. How long should a commercial library support old versions and frameworks?

**Short answer:** Publish a written support policy and follow it: for example, the current and previous major versions get fixes; security fixes for N-2; frameworks are supported while Microsoft supports them.

**Facts to know (December 2026):**
- .NET 10 is **LTS** (released November 2025, supported until November 2028).
- .NET 8 (LTS) and .NET 9 (STS) both reached end of support on **November 10, 2026**.
- .NET 11 is expected in November 2026 as an STS release. Check its current status before the interview.
- .NET Framework 4.8/4.8.1 is supported as part of Windows; many enterprise customers of component vendors still use it.
- netstandard2.0 remains useful as one target that .NET Framework 4.6.1+ and all modern .NET can consume, but it has no `Span` in the BCL, needs polyfill packages, and cannot use newer APIs.

---

## 3. Debugging and working in large codebases

### Q16. A customer reports a crash in your grid that you can't reproduce. Walk me through it.

**Short answer:** Collect evidence, reproduce, isolate, fix with a test, and prevent recurrence.

1. **Evidence:** exact package version (`InformationalVersion`), target framework, OS, DPI/scaling, culture, the full exception with stack trace, and a minimal sample if possible. For hard crashes, a memory dump (`procdump -e -ma`, `dotnet-dump collect`, or Windows Error Reporting LocalDumps).
2. **Analyse the dump:** WinDbg with SOS or `dotnet-dump analyze`: `!pe` (exception), `clrstack`, `!dumpheap -stat`, `!threads`, `!syncblk` for deadlocks.
3. **Reproduce:** match their environment (Docker image or VM, culture, DPI, data shape). Many grid bugs depend on data: nulls, very long text, RTL text, 10⁶ rows, merged cells, time zones.
4. **Isolate:** `git bisect` between the last good and first bad version, with an automated repro test.
5. **Fix with a failing test first**, then the fix. Search for the same pattern elsewhere in the codebase.
6. **Communicate:** workaround first if possible, then the fix version. Do an RCA (section 11).

### Q17. How do you safely change a large, old codebase you don't fully understand?

**Short answer:** Characterise before changing. Write **characterization tests** (also called golden master or approval tests) that pin the current behaviour, make small reversible changes behind those tests, and refactor in separate commits from behaviour changes.

**Techniques:**
- Read the history: `git log -p --follow`, `git blame`, and the linked tickets. Old code is often weird for a reason, such as a customer bug fix.
- Find seams (Michael Feathers, *Working Effectively with Legacy Code*): extract an interface, inject a dependency, or subclass and override to make code testable without rewriting it.
- Use the **strangler pattern** for subsystems: build the new implementation beside the old one, route behind a switch, compare outputs in tests ("parallel run"), then delete the old one.
- Use IDE tooling: Find All References, call hierarchy, Roslyn analyzers. Rename with refactoring tools, never search-and-replace.
- Keep PRs small. A 3,000-line PR in a codebase like this cannot be reviewed properly.
- Use the public API baseline (Q9) to prove that the refactor didn't change the public surface.

### Q18. Which tools do you use for .NET diagnostics?

| Problem | Tools |
|---|---|
| CPU hot spots | Visual Studio Profiler, dotnet-trace + PerfView or Speedscope, JetBrains dotTrace |
| Allocations / GC pressure | VS .NET Object Allocation tool, dotnet-counters (`gc-heap-size`, `alloc-rate`, `gen-0-gc-count`), PerfView GC stats, BenchmarkDotNet `[MemoryDiagnoser]` |
| Memory leaks | dotnet-gcdump or memory snapshots (VS, dotMemory), comparing two snapshots, looking at the retention path (GC roots) |
| Hangs and deadlocks | Dump + `!threads`, `!syncblk`, `clrstack -all`; VS Parallel Stacks; dotnet-stack |
| Crashes | Dumps, WinDbg + SOS, first-chance exception logging |
| UI rendering (WPF) | Visual Studio Live Visual Tree, WPF Performance Suite; for WinForms, paint counters and GDI handle counts in Task Manager |
| Microbenchmarks | BenchmarkDotNet (never `Stopwatch` loops) |
| Production telemetry | EventSource/EventCounters, `System.Diagnostics.Metrics`, OpenTelemetry (for server-side libraries) |

### Q19. A WinForms/WPF app using your control slowly leaks memory. How do you find it?

**Short answer:** Take two heap snapshots (after opening and closing the form several times), compare which types grow, then look at the **retention path** from a GC root to a leaked instance. In UI components, the usual causes are:
- Event subscriptions to long-lived objects: static events, `SystemEvents.UserPreferenceChanged`, application-wide services, or a long-lived data source.
- Timers (`System.Windows.Forms.Timer`, `DispatcherTimer`) that are not stopped.
- Static caches without eviction (fonts, brushes, images, measurement results).
- WPF bindings to non-`INotifyPropertyChanged` sources through `PropertyDescriptor` (a known leak), and `DependencyPropertyDescriptor.AddValueChanged` without removal.
- GDI/USER handle leaks in WinForms (undisposed `Font`, `Bitmap`, `Graphics`). Check the GDI Objects column in Task Manager. There is a limit of 10,000 per process.

The fix is usually: unsubscribe in `Dispose`/`Unloaded`, use weak events ([Challenge 6](CodingChallenges/README.md#challenge-6-weak-event-source)), bound caches ([Challenge 3](CodingChallenges/README.md#challenge-3-thread-safe-lru-cache)), and add a regression test that checks with a `WeakReference` that the control is collected.

### Q20. How do you debug a heisenbug: an intermittent failure in CI?

**Short answer:** Treat flaky tests as bugs, not noise. Rerun with the same seed and with a loop (`for i in 1..200`), record the environment, and look for shared state: static fields, test ordering, time (`DateTime.Now`), culture, parallel tests touching the same file, and real timers. Fix the root cause (inject `TimeProvider`, isolate state, use deterministic seeds). Quarantining a test is temporary, needs a ticket, and has an owner.

---

## 4. Performance, memory and multithreading

### Q21. How do you approach performance work on a component?

**Short answer:** Measure, don't guess. Define a scenario and a budget ("scroll a 1M-row grid at 60 fps; open a 50 MB XLSX in under 3 s with less than 500 MB peak memory"), profile to find the actual bottleneck, fix the biggest item, and protect the result with a benchmark in CI.

- **Algorithmic wins first:** O(n²) → O(n log n), virtualisation, caching, lazy evaluation. These matter more than micro-optimisations.
- **Then allocations:** in .NET, GC pressure is often the hidden cost in hot paths.
- **Then micro-optimisations** in hot loops only, proven with BenchmarkDotNet.

### Q22. How do you reduce allocations in hot paths?

| Technique | Example |
|---|---|
| `Span<T>`/`ReadOnlySpan<T>` parsing instead of `Substring`/`Split` | Cell reference parsing ([Challenge 1](CodingChallenges/README.md#challenge-1-cell-reference-parser), has a zero-allocation test) |
| `stackalloc` for small temporary buffers | Column name formatting |
| `ArrayPool<T>.Shared` / `MemoryPool<T>` for large temporary buffers | Reading file chunks; always return the buffer in `finally` |
| `string.Create`, `ISpanFormattable`, `TryFormat` | Formatting numbers without intermediate strings |
| Struct enumerators, avoiding LINQ in hot paths | LINQ allocates delegates and enumerators |
| Caching and interning repeated values | Shared style objects (flyweight), `FrozenDictionary` for read-only lookup tables |
| Avoiding boxing | Generic `IEquatable<T>`, no `object` cell values in hot paths, `CollectionsMarshal.GetValueRefOrAddDefault` |
| `SearchValues<T>` | Fast searching for sets of characters (e.g. CSV special characters) |
| Avoiding the LOH | Objects ≥ 85,000 bytes go to the Large Object Heap, are collected only in Gen 2, and can fragment. Chunk large arrays or pool them |

**netstandard2.0 / net48 note:** `Span<T>` is available through the `System.Memory` package, but many BCL span overloads (`int.TryParse(ReadOnlySpan<char>)`) aren't. Use `#if NET` paths for the fastest code.

### Q23. Explain the .NET GC as it matters for UI components.

**Short answer:** It's generational (Gen 0, 1, 2 plus LOH and POH). Short-lived allocations are cheap if they die young; objects that survive to Gen 2 and then die cause expensive full collections, which become visible pauses (stutter while scrolling).

- Workstation GC (with background/concurrent GC) is the default for desktop apps; Server GC is for throughput on servers. Libraries don't choose the mode, but should work well with both.
- **DATAS** (Dynamic Adaptation To Application Sizes) is enabled by default with Server GC since .NET 9. It adapts heap count to load.
- Finalizers delay collection and run on one thread. Implement `IDisposable` properly and use `SafeHandle` instead of finalizers for native resources.
- Use `GC.AddMemoryPressure` when wrapping large native allocations, such as native bitmaps.

### Q24. What are your rules for async code in a library?

**Short answer:**
1. Use `ConfigureAwait(false)` on every `await` in library code that doesn't need the caller's context. This avoids deadlocks when a customer blocks on your task (`.Result`) from a UI thread, and is slightly faster.
2. Never block on async code (`.Result`, `.Wait()`, `GetAwaiter().GetResult()`) inside the library. If you must offer a sync API, implement it genuinely synchronously, or document clearly.
3. Accept `CancellationToken` as the last parameter on every async public method and pass it everywhere.
4. Never use `async void`, except for event handlers. Unhandled exceptions from `async void` crash the process.
5. Return `ValueTask` only when the method often completes synchronously and is on a hot path. A `ValueTask` must be awaited only once.
6. UI components: do the slow work off the UI thread, and marshal results back with `SynchronizationContext`, `Dispatcher` or `Control.BeginInvoke`. In .NET 9+ WinForms also has `Control.InvokeAsync`.

See the bug hunt in [Challenge 8](CodingChallenges/README.md#challenge-8-bug-hunt-code-review).

### Q25. How do you make a component thread-safe, and should you?

**Short answer:** Most UI components should **not** be thread-safe; they have thread affinity like WinForms and WPF themselves, and should **fail fast** when called from the wrong thread (`VerifyAccess`/`InvokeRequired` check) rather than corrupt state. Non-UI parts (calculation engines, caches, document APIs used on servers) need an explicit, documented thread-safety model.

**Options, from simplest:**
- **Immutability** (records, `ImmutableArray`, `FrozenDictionary`): naturally safe to share.
- **Confinement:** each document instance is used by one thread at a time, which is documented, and different instances can be used in parallel. This is a common rule for document-processing APIs.
- **Locks** (`lock` on a private object, or the `System.Threading.Lock` type in .NET 9+): simple and correct. Keep critical sections short. **Never call customer code (events, callbacks, virtual methods) while holding a lock.** That is the classic library deadlock ([Challenge 3](CodingChallenges/README.md#challenge-3-thread-safe-lru-cache)).
- **Concurrent collections** (`ConcurrentDictionary`): note that `GetOrAdd` can run the factory more than once.
- **Lock-free** (`Interlocked`, `Volatile`): only when profiling shows contention, and with expert review.

### Q26. Deadlock in a customer app: UI freezes when they call your `LoadAsync().Result`. Explain and fix.

**Short answer:** The UI thread blocks on `.Result`. Inside `LoadAsync`, an `await` without `ConfigureAwait(false)` captures the UI `SynchronizationContext` and tries to resume on the UI thread, which is blocked waiting for it. Each waits for the other.

**Fix:**
- In the library: `ConfigureAwait(false)` everywhere that doesn't touch UI, so the continuation doesn't need the UI thread.
- In customer guidance: use `await` all the way up ("async all the way").
- If the library really needs a sync API, implement a sync path that doesn't use async internally.

### Q27. How would you make a grid handle 1,000,000 rows?

**Short answer:** UI and data virtualisation, plus efficient data structures.

- **UI virtualisation:** create visual elements only for visible rows plus a small overscan, and recycle them while scrolling.
- **Variable row heights:** use a Fenwick tree or segment tree of heights so offset-to-row lookup and height updates are O(log n) ([Challenge 10](CodingChallenges/README.md#challenge-10-grid-row-virtualisation-typescript)).
- **Data virtualisation:** for remote data, load pages on demand, with placeholders and cancellation of stale requests.
- **Sorting and filtering:** sort an index array, not the data. Use a stable sort. Cache sort keys. Filtering produces a view (list of indices).
- **Measuring text** is expensive: cache measurements by (text, font, width) and measure lazily.
- **Bulk updates:** suspend layout and notifications, then issue a single reset ([Challenge 5](CodingChallenges/README.md#challenge-5-bulk-notify-observable-collection)).
- **Avoid per-cell objects:** store values column-wise in arrays (struct of arrays) and keep styles in shared flyweights.

### Q28. How would you design the recalculation engine for a spreadsheet component?

**Short answer:** Parse formulas into an AST once. Maintain a dependency graph (precedents and dependents). When a cell changes, mark its transitive dependents dirty; evaluate lazily (on read) or eagerly in topological order; memoise results; detect cycles.

- This is [Challenge 2](CodingChallenges/README.md#challenge-2-mini-formula-engine), with a tested implementation.
- **At scale:**
  - Represent range dependencies as intervals rather than expanding them per cell (`SUM(A:A)` would otherwise add a million edges).
  - Use a topological order with Kahn's algorithm for full recalculation; use multi-threaded calculation of independent chains.
  - Handle volatile functions (`NOW()`, `RAND()`).
- **Culture:** formulas are stored in invariant form and shown localised (`;` vs `,` as argument separator, `,` as decimal separator).
- **Excel compatibility:** floating-point display rounding to 15 significant digits, date serial numbers (including the 1900 leap-year bug), and error values (`#DIV/0!`, `#REF!`, `#NAME?`).

### Q29. Explain benchmarking pitfalls and how you prevent performance regressions.

**Short answer:** Use BenchmarkDotNet (it handles warm-up, JIT tiering, outliers and statistics) and always add `[MemoryDiagnoser]`. Compare against a baseline in the same run. In CI, run a small set of key benchmarks on dedicated, stable hardware and alert on significant changes. Shared CI agents are too noisy for small thresholds, so compare trends or use allocation counts, which are deterministic.

```csharp
[MemoryDiagnoser]
public class CellReferenceBenchmarks
{
    [Benchmark(Baseline = true)] public CellReference Parse_Substring() => LegacyParser.Parse("XFD1048576");
    [Benchmark] public CellReference Parse_Span() => CellReference.Parse("XFD1048576");
}
```

---

## 5. Security for component libraries

### Q30. What are the main security risks for a component library?

**Short answer:** The library runs inside the customer's process with the customer's privileges and often processes **untrusted input**: uploaded spreadsheets, PDFs, images, HTML, formulas. So my vulnerabilities become their vulnerabilities.

| Risk | Example | Mitigation |
|---|---|---|
| Malicious files | Crafted XLSX/PDF causing out-of-bounds reads, infinite loops, stack overflow | Validate all lengths and offsets, cap recursion depth, fuzz the parsers |
| Zip bombs | A 40 KB XLSX expanding to 10 GB | Limit total uncompressed size, entry count and compression ratio; stream with limits |
| XXE | OOXML parts loaded with DTD processing on | `XmlReaderSettings { DtdProcessing = Prohibit, XmlResolver = null }` (safe defaults on .NET Core, but not always on older .NET Framework code paths) |
| Insecure deserialization | `BinaryFormatter`, `TypeNameHandling.All` in Json.NET | `BinaryFormatter` is removed from .NET 9+ (it always throws). Use `System.Text.Json` with known types |
| ReDoS | Regex with catastrophic backtracking on customer text | `RegexOptions.NonBacktracking`, timeouts, or `[GeneratedRegex]` with review |
| Formula / CSV injection | Exported cell `=HYPERLINK(...)` executed when opened in Excel | Escape leading `= + - @ \t \r` ([Challenge 9](CodingChallenges/README.md#challenge-9-optimise-a-csv-export-discussion--code)) |
| XSS (JS components) | Grid renders cell HTML from data | Text by default (`textContent`); sanitise if HTML templates are allowed; Trusted Types; CSP-compatible (no `eval`/inline styles) |
| Path traversal | Zip entries named `../../evil.dll` ("Zip Slip") | Normalise and verify the full path stays under the target folder |
| Supply chain | Compromised dependency or build pipeline | Minimal dependencies, lock files, NuGet/npm auditing, signed packages, protected build pipeline, SBOM |
| Resource exhaustion | Huge images, million-page reports | Configurable limits with safe defaults, cancellation |

### Q31. How do you secure parsing of untrusted documents (e.g. XLSX import)?

**Short answer:** Assume every byte is hostile.

1. Set limits with safe defaults and make them configurable: max file size, max uncompressed size, max sheets/rows/cells, max string length, max formula nesting depth, max image dimensions.
2. Use safe XML settings: no DTDs, no external resolution.
3. Reject or clamp invalid values (negative counts, offsets past the end), never trusting a length field to allocate memory (`new byte[header.Length]` with `Length = 2 GB`).
4. Limit recursion with explicit depth counters, or rewrite recursion as iteration. A `StackOverflowException` cannot be caught in .NET, so it kills the customer's process.
5. Throw a documented exception type (`InvalidFileFormatException`) and never leak internal state.
6. **Fuzz** the parser (SharpFuzz/libFuzzer, or corpus-based mutation in CI) and add every crash input to the regression corpus.
7. Treat formula functions such as `WEBSERVICE` and `HYPERLINK`, external links, and embedded macros or OLE objects as disabled or opt-in.

### Q32. How do you secure the build and release supply chain?

**Short answer:**
- **Source:** branch protection, required reviews, signed commits for release branches, secret scanning, CodeQL or another SAST tool.
- **Dependencies:**
  - Central Package Management (`Directory.Packages.props`).
  - Lock files (`packages.lock.json`, `package-lock.json`).
  - NuGet audit (`<NuGetAudit>` with `NuGetAuditMode=all` to include transitive dependencies) and `npm audit`.
  - Dependabot or Renovate.
  - Package source mapping so a package can only come from the intended feed. This prevents dependency confusion.
- **Build:**
  - Ephemeral build agents.
  - Deterministic builds (`ContinuousIntegrationBuild=true`).
  - Least-privilege pipeline tokens; secrets in a vault; OIDC/trusted publishing instead of long-lived API keys.
  - Build provenance attestations (SLSA). On npm, `--provenance` and trusted publishing.
- **Artifacts:**
  - Authenticode-sign DLLs and installers (keys in an HSM or a cloud signing service).
  - NuGet author signing; SBOM (SPDX or CycloneDX) per release.
- **Process:** a security response policy, CVE publication, and a fast patch release path.

> The 2024 xz backdoor and the 2025 npm worm incidents (malicious versions of popular packages published with stolen tokens) are good examples for discussion: they show why maintainer accounts, tokens and build pipelines are part of the attack surface.

### Q33. A customer reports a security vulnerability. What's the process?

**Short answer:** Acknowledge quickly through a private channel, triage severity (CVSS), reproduce, and fix in a private branch. Backport to all supported versions, release patch versions together, publish an advisory or CVE with affected and fixed versions, credit the reporter, and inform customers. Afterwards, do an RCA and add the pattern to analyzers, fuzzing and review checklists. Never discuss details publicly before a fix exists.

---

## 6. Supporting new .NET releases and multi-targeting

### Q34. How do you choose target frameworks for a NuGet package in 2026?

**Short answer:** Target what customers run, plus the newest LTS for the best performance. A typical commercial set for a non-UI library:

```xml
<TargetFrameworks>net10.0;net8.0;netstandard2.0;net462</TargetFrameworks>
```

- `net10.0`: current LTS; use the newest APIs (`SearchValues`, `FrozenDictionary`, `Lock`, spans everywhere), trimming and AOT annotations.
- `net8.0`: out of Microsoft support since November 2026, but many customers haven't moved yet. Decide by customer data and your support policy; keep it only with a drop date announced.
- `netstandard2.0`: one build for everything else, including Mono/Unity and older runtimes.
- `net462` or `net48`: a separate .NET Framework build if you need Framework-specific APIs (WinForms designer, `System.Configuration`), or to avoid the netstandard facade issues on old Framework versions.

For UI libraries, the TFMs are platform-specific: `net10.0-windows` (WinForms/WPF), `net48`, `net10.0-windows10.0.19041.0` (WinUI), and the MAUI TFMs (`net10.0-android`, `net10.0-ios`, ...).

**Code shape:**

```csharp
#if NET
    return int.TryParse(span, NumberStyles.None, CultureInfo.InvariantCulture, out value);
#else
    return int.TryParse(span.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out value);
#endif
```

Prefer polyfill packages or small helper methods over scattering `#if` across the code. Keep `#if` at the edges.

### Q35. A new .NET version is released. What is your adoption plan for the library?

**Short answer:** Start during the previews, not after GA.

1. **Previews:** add the new TFM to a CI job, build with `TreatWarningsAsErrors`, run all tests, and read the official breaking-changes list for each preview.
2. **Fix issues:**
   - New analyzer warnings.
   - Nullable annotation changes in the BCL.
   - Behaviour changes, for example ICU globalisation, `BinaryFormatter` removal, and WinForms/WPF changes.
   - Overload resolution changes from new BCL overloads or C# features. For example, C# 14 "first-class span" conversions can change which overload is chosen.
3. **Ship support on day one** (or soon after) for LTS releases, typically by adding the TFM, not replacing old ones.
4. **Communicate:** a supported-platforms matrix, a blog post, and release notes.
5. **Drop old TFMs** only in a major release, aligned with the published support policy.

### Q36. What should a library do to support trimming and Native AOT?

**Short answer:**
- Set `<IsTrimmable>true</IsTrimmable>` and `<IsAotCompatible>true</IsAotCompatible>` on modern TFMs. This turns on the trim, AOT and single-file analyzers.
- Fix the warnings rather than suppressing them:
  - Replace reflection-based discovery with source generators. For example, use `System.Text.Json` source generation instead of reflection-based serialization.
  - Annotate APIs that need reflection with `[DynamicallyAccessedMembers]` or `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]`, so the warning moves to the customer's call site with a clear message.
- Avoid `Type.GetType(string)` with computed names, `Activator.CreateInstance` on unknown types, and `Expression.Compile`/`Reflection.Emit` (no JIT in AOT).
- Test by publishing a sample app with `PublishAot=true` in CI.
- Desktop data-binding scenarios (WinForms/WPF) rely heavily on reflection and are not AOT-compatible today. Know this limitation.

### Q37. What changed recently in WinForms and WPF that a component vendor must know?

**Short answer (know a few, and say "I'd verify specifics"):**
- **WinForms:**
  - Async APIs in .NET 9: `Control.InvokeAsync`, `Form.ShowAsync`, `ShowDialogAsync`.
  - Dark mode/colour modes (`Application.SetColorMode`), experimental in .NET 9 and evolving.
  - The out-of-process designer for .NET (Core): custom control designers must be reworked using the WinForms Designer SDK. This is a big topic for control vendors.
  - Clipboard/drag-drop serialization changes after `BinaryFormatter` removal.
- **WPF:** Fluent theme (Windows 11 style) since .NET 9, and continued updates.
- **High DPI:** PerMonitorV2 is the expected default. Controls must scale fonts, images (provide multiple resolutions or vectors), and hit testing; test at 100/150/200% and with mixed-DPI monitors.
- **Accessibility:** UI Automation providers, keyboard navigation, screen-reader names, and high-contrast themes. Enterprise and government customers often require WCAG/Section 508 conformance.

### Q38. How do you handle C# language versions when you multi-target?

**Short answer:** The C# version is a compiler feature, not a runtime feature, so you can use C# 14 syntax even when targeting `net48`, **except** for features that need runtime or BCL support:
- Default interface methods and static abstract interface members need .NET Core 3.0+ / .NET 7+.
- `Span`-related features and `ref struct` improvements need `System.Memory` on older frameworks.
- `init` / `required` need polyfill attributes (`IsExternalInit`, `RequiredMemberAttribute`) on older frameworks.

Set `<LangVersion>` explicitly in `Directory.Build.props` so the language version doesn't change silently with the SDK version.

---

## 7. Testing and regression strategy

### Q39. What does a good test strategy look like for a component library?

**Short answer:** A pyramid adjusted for libraries:

| Layer | What | Example |
|---|---|---|
| Unit | Pure logic: parsing, formulas, layout maths, sorting | xUnit/NUnit/MSTest, many fast tests |
| Contract / API | Public surface and documented behaviour | Event order, exception types, PublicAPI baseline, package validation |
| Integration | Component in a real host | Grid inside a WinForms form; document API reading real files |
| Golden file / snapshot | Output must not change unexpectedly | Export results, PDF text, rendered images with a tolerance (Verify library) |
| Visual regression | Rendering across themes, DPI, cultures | Screenshot comparison per platform; Playwright for JS components |
| Compatibility matrix | Each TFM × OS × architecture | CI matrix: net48, net8, net10; Windows/Linux/macOS; x64/ARM64 |
| Performance | Benchmarks with budgets | BenchmarkDotNet on a dedicated agent |
| Fuzz | Untrusted input parsers | Crash corpus becomes regression tests |
| Samples | Every sample builds and runs | CI builds the docs samples too |

### Q40. How do you test UI controls?

**Short answer:** Keep most logic out of the UI layer so it can be unit-tested headlessly. For the UI layer itself:
- **Model tests:** selection, editing, keyboard navigation logic as pure state machines.
- **Rendering:** render into an off-screen bitmap and compare with approved images (tolerance for anti-aliasing; separate baselines per OS/DPI).
- **UI automation:** FlaUI or Appium for WinForms/WPF, Playwright for web. Few, focused end-to-end tests, because they are slow and flaky.
- **Accessibility:** automated checks (axe for web, Accessibility Insights for Windows) plus manual screen-reader testing.
- **Threading:** STA-thread test helpers; WPF needs a Dispatcher.

### Q41. What's a characterization (golden master) test, and when do you use it?

**Short answer:** A test that records the *current* output of existing code, whether correct or not, and fails if it changes. I use them before refactoring legacy code I don't fully understand, and for complex outputs like exports. The Verify library makes this easy (`await Verify(result);`), storing approved files in the repo so diffs are reviewed in the PR.

### Q42. How do you prevent a fixed bug from coming back?

**Short answer:** Every bug fix PR includes a test that fails without the fix, named after the ticket or scenario (`Sorting_with_null_values_keeps_nulls_last_GH1234`). For customer-reported bugs, use the customer's (anonymised) scenario. Also look for the same pattern elsewhere and add an analyzer or review checklist item if the bug class is common.

### Q43. How do you handle culture, time zone and DPI in tests?

**Short answer:** These cause many customer bugs, so make them explicit test dimensions:
- Run key tests under `de-DE` (comma decimal separator), `tr-TR` (the Turkish "I" problem with `ToUpper`), `ar-SA` (RTL), and `ja-JP`.
- Use `CultureInfo.InvariantCulture` for persisted data; use the current culture only for display.
- Inject `TimeProvider` (.NET 8+) instead of using `DateTime.Now`.
- Test the Linux ICU versus Windows NLS globalisation differences.

The [WorksheetTests](CodingChallenges/tests/ComponentKata.Tests/WorksheetTests.cs) include a de-DE culture test.

---

## 8. NuGet packaging and distribution

### Q44. What makes a professional NuGet package?

**Short answer:**

```xml
<PropertyGroup>
  <PackageId>Contoso.Grid</PackageId>
  <Authors>Contoso</Authors>
  <Description>High-performance data grid for WinForms.</Description>
  <PackageTags>grid;datagrid;winforms</PackageTags>
  <PackageReadmeFile>README.md</PackageReadmeFile>
  <PackageIcon>icon.png</PackageIcon>
  <PackageLicenseFile>LICENSE.txt</PackageLicenseFile>        <!-- commercial EULA -->
  <PackageProjectUrl>https://example.com/grid</PackageProjectUrl>
  <PackageReleaseNotes>https://example.com/grid/release-notes</PackageReleaseNotes>

  <GenerateDocumentationFile>true</GenerateDocumentationFile>  <!-- IntelliSense -->
  <IncludeSymbols>true</IncludeSymbols>
  <SymbolPackageFormat>snupkg</SymbolPackageFormat>           <!-- symbol server -->
  <PublishRepositoryUrl>true</PublishRepositoryUrl>           <!-- SourceLink -->
  <ContinuousIntegrationBuild Condition="'$(CI)' == 'true'">true</ContinuousIntegrationBuild>
  <Deterministic>true</Deterministic>
  <EnablePackageValidation>true</EnablePackageValidation>
</PropertyGroup>
```

- **XML docs** for IntelliSense; **SourceLink** + **snupkg** so customers can step into your code when debugging. For closed-source commercial products, decide deliberately: symbols without source still give useful stack traces.
- **Correct dependency ranges:** use the lowest version you need (`>= 8.0.0`), not the latest, to avoid forcing upgrades on customers.
- **Layout:**
  - `lib/<tfm>` for assemblies.
  - `buildTransitive/` for MSBuild props/targets.
  - `analyzers/dotnet/cs` for analyzers and code fixes shipped with the package.
  - `runtimes/<rid>/native` for native binaries.
- **Signing:** Authenticode-sign the DLLs, then author-sign the package.

The [ComponentKata.csproj](CodingChallenges/src/ComponentKata/ComponentKata.csproj) shows a working example that builds a `.nupkg` and `.snupkg`.

### Q45. A customer gets "Could not load file or assembly ... Version=12.0.0.0" after upgrading. Why?

**Short answer:** It's almost always a .NET Framework binding issue or a mixed-version installation:
- Two packages reference different versions of your assembly, and no binding redirect exists. Fix: `<AutoGenerateBindingRedirects>true</AutoGenerateBindingRedirects>` and check `app.config`.
- Mixed versions across your own package family (`Grid` 12.3 and `Core` 12.1). Fix: ship a family with exact or aligned version dependencies, and possibly a metapackage.
- A GAC-installed old version, or an old copy in the bin folder (designer or installer leftovers).
- AssemblyVersion changed in a patch. Fix: follow the policy from Q11.

**Diagnosis:** Fusion log (`FUSLOGVW` or the `EnableLog` registry key) on .NET Framework; `AssemblyLoadContext` tracing or `DOTNET_` host tracing on .NET.

### Q46. How do you distribute a commercial library: NuGet.org, private feed, installer?

**Short answer:** Usually all three, for different customers:
- **nuget.org:** easiest; works for trials and CI. Licensing is enforced in the product (license key/runtime check), not by feed access.
- **Private feeds** for prerelease builds, hotfixes for specific customers, and enterprise customers who mirror packages internally.
- **Installers** (MSI/EXE) for design-time tooling: Visual Studio toolbox integration, designers, templates, samples, and offline installs.

Licensing must be robust: work offline and in CI/containers, never crash a production app because of a licensing problem, give clear messages, and avoid slowing startup.

### Q47. What are MSBuild props/targets in a package used for, and what are the risks?

**Short answer:** `build/` and `buildTransitive/` files let a package add MSBuild logic to the customer's project, for example copying native files, adding analyzer configuration, or running a licensing step. They're powerful but risky: they run inside every customer build, can slow it down, and can break with other packages. Keep them minimal, conditional, well-named (prefix properties with the product name), and test them in SDK-style and old-style projects, `dotnet build` and Visual Studio, and in CI.

---

## 9. CI/CD and release readiness

### Q48. Design a CI/CD pipeline for a component library.

**Short answer:**

```
PR build (every push)
  ├─ restore (locked mode) → build all TFMs (warnings as errors)
  ├─ unit + contract tests (matrix: Windows/Linux/macOS, net48/net8/net10)
  ├─ PublicAPI analyzer + package validation vs last release
  ├─ static analysis (Roslyn analyzers, CodeQL), secret scanning, dependency audit
  └─ build samples + docs (broken links, broken code snippets)

Main branch (after merge)
  ├─ everything above + integration, visual and longer-running tests
  ├─ nightly: benchmarks on dedicated agent, fuzzing, full compat matrix
  └─ publish prerelease packages to internal feed (e.g. 12.4.0-ci.1234)

Release branch / tag
  ├─ version from tag (MinVer / Nerdbank.GitVersioning / GitVersion)
  ├─ sign assemblies + packages, generate SBOM, provenance attestation
  ├─ smoke tests installing the final packages into fresh sample apps
  ├─ manual approval gate (release manager)
  └─ publish to nuget.org / npm, installers, docs site, release notes
```

**Key points:**
- Build once, promote the same artifacts. Never rebuild for release.
- Make releases reproducible from a tag.
- Run a final test against the *packaged* output (not project references), because packaging bugs appear only there.

### Q49. What does "release readiness" mean to you? What's on your checklist?

**Short answer:** A release is ready when the evidence says so, not when the date arrives.

- [ ] All tests green on the full compatibility matrix; no new flaky tests ignored without a ticket.
- [ ] Public API diff reviewed; breaking changes approved and documented.
- [ ] Package validation against the previous release passes.
- [ ] Performance benchmarks within budget; no memory regressions.
- [ ] No open critical or high-severity bugs or vulnerabilities; dependency audit clean.
- [ ] Release notes: new features, fixes (with ticket IDs), behaviour changes, deprecations, known issues, and the supported frameworks matrix.
- [ ] API reference, samples and migration guide updated.
- [ ] Packages signed and installation tested in a clean environment (no local caches).
- [ ] Licensing tested (trial, activated, offline, CI).
- [ ] Support team briefed on changes and known issues.
- [ ] Rollback or hotfix plan ready.

### Q50. How do you manage branches and hotfixes for multiple supported versions?

**Short answer:** Trunk-based development on `main` for the next release, with `release/12.x` branches for supported versions. Fixes go to `main` first and are **cherry-picked back** (or forward-ported, if the fix only applies to the old version). Automate backport PRs (bots) and track which fixes are in which version. Keep the number of supported branches small, because each one multiplies testing cost.

### Q51. How do you version and publish prereleases?

**Short answer:** Use SemVer prerelease tags: `12.4.0-preview.1`, `12.4.0-rc.1`, CI builds such as `12.4.0-ci.20261207.3`. Publish previews publicly so customers can test early and report breaking changes before GA. Tools such as MinVer, Nerdbank.GitVersioning or GitVersion compute versions from git history, so versions are never edited by hand.

---

## 10. Documentation, samples and developer experience

### Q52. How do you produce API reference documentation?

**Short answer:**
- Write XML doc comments for every public member, covering behaviour, not just restating the name: parameters, return values, exceptions (`<exception>`), threading, and remarks with examples.
- Enable `GenerateDocumentationFile` and treat missing docs as errors (CS1591) for public APIs.
- Generate the website with DocFX (or a similar tool). Include conceptual articles, tutorials, samples and the API reference in one searchable site, versioned per major release.
- Docs are code: they live in the repo, are reviewed in PRs, and CI checks links and compiles snippets.

```csharp
/// <summary>Exports the grid to the specified stream in CSV format.</summary>
/// <param name="destination">The stream to write to. It is not closed by this method.</param>
/// <param name="options">Export settings, or <see langword="null"/> to use defaults.</param>
/// <exception cref="ArgumentNullException"><paramref name="destination"/> is <see langword="null"/>.</exception>
/// <exception cref="OperationCanceledException">The operation was cancelled.</exception>
/// <remarks>Must be called on the UI thread; writing happens on a background thread.</remarks>
```

### Q53. What makes good samples and release notes?

**Samples:**
- One sample per scenario, small and runnable, copied straight into real projects ("copy-paste ready").
- Show best practice: async, disposal, MVVM where relevant.
- Built in CI on every supported TFM, so samples never rot.

**Release notes:**
- Write for customers, grouped by: Highlights, New features, Improvements, Fixed issues (with IDs), **Behaviour changes**, **Deprecations**, **Breaking changes with migration steps**, Known issues, Supported platforms.
- Describe the effect on the customer ("Sorting a column with null values now places nulls last, as documented"), not the code change.

### Q54. How do you document design decisions?

**Short answer:** Use Architecture Decision Records (ADRs): a short Markdown file per significant decision with **Context, Decision, Alternatives considered, Consequences**, and a status (proposed, accepted, superseded). Store them in the repo next to the code. They are especially important in this role because the team is taking over from an external partner: the ADRs are how knowledge survives handovers.

### Q55. How would you measure developer experience (DX) of the library?

**Short answer:** Track time-to-first-success (how long from install to a working grid), the most common support questions (each one is a docs or API design gap), the top-visited and most-searched docs pages, sample usage, GitHub/forum issues, and NuGet download trends. Run occasional usability tests: give a new developer a task and watch where they get stuck.

---

## 11. Customer issues and root-cause analysis

### Q56. How do you work with the support team on a customer escalation?

**Short answer:**
1. Agree on what "fixed" means for this customer (a workaround now, a fix in the next patch, or a hotfix build).
2. Ask for the minimum needed: version, environment, repro steps, sample data or project, logs or dumps. Provide a diagnostic checklist template so support can collect this upfront.
3. Give support status updates in language they can pass on, without internal jargon or unpromised dates.
4. Provide a workaround if possible (a setting, an event handler, a subclass override).
5. After the fix: a hotfix package or patch release, a test that reproduces their case, and an RCA if the issue was severe.

### Q57. What's in a good RCA (root-cause analysis)?

**Short answer:** Blameless and specific:
- **Summary and impact:** which customers, versions and scenarios; severity.
- **Timeline:** introduced (commit/version), detected, mitigated, fixed.
- **Root cause:** use "5 whys" to go past the immediate code error to *why it shipped*: missing test, unclear contract, review gap, or no compatibility check.
- **Fix:** the code change plus its regression test.
- **Prevention:** process or tooling changes (a new analyzer rule, a test category, a checklist item, a CI check).
- **Detection:** how we will find this class of bug before customers do next time.

### Q58. How do you prioritise bugs against features?

**Short answer:** By customer impact and risk: data loss, security and crashes in common scenarios come first, then regressions (because they break trust in upgrades), then functional bugs with no workaround, then bugs with workarounds, then cosmetic issues. Consider frequency, the number of affected customers, contract value and release timing. Make the policy visible so support and product management can predict decisions.

---

## 12. Taking over from an external partner

The JD says you will "collaborate with an external development partner during a phased transition and progressively take ownership". Expect several questions about this.

### Q59. How would you plan the knowledge transfer from an external partner?

**Short answer:** Phased, from shadowing to full ownership, with clear exit criteria for each phase.

| Phase | You | Partner | Exit criteria |
|---|---|---|---|
| 1. Discover (weeks 1–4) | Read code, docs, build locally, shadow releases | Owns everything; presents architecture walkthroughs | You can build, test and release from a clean machine using only written docs |
| 2. Shared (months 2–3) | Fix bugs and small features; partner reviews your PRs | Reviews your work; owns complex areas | You've shipped fixes in each major subsystem |
| 3. Lead (months 4–5) | Own releases and design; partner reviews only on request | Supports; documents remaining knowledge | You've done a full release and handled escalations alone |
| 4. Own | Full ownership | Available for consultation (time-boxed contract) | Knowledge gaps list is empty or accepted |

**Practices:**
- A **knowledge map**: list each subsystem with its owner, bus factor, documentation status and risk. Prioritise high-risk, poorly documented areas first.
- Record architecture walkthroughs, turn them into ADRs and runbooks, and store recordings with the code.
- Pair programming on real tickets. That transfers tacit knowledge better than documents do.
- Make sure **build, release, signing keys, certificates, CI secrets, licensing servers and accounts** are transferred and documented. These are frequently forgotten until a release fails.

### Q60. What risks do you see in such a transition, and how do you mitigate them?

| Risk | Mitigation |
|---|---|
| Tacit knowledge leaves with the partner | Pairing, recorded sessions, ADRs, "explain this module" sessions with Q&A |
| Partner has low motivation near contract end | Tie milestones to knowledge-transfer outcomes; keep the relationship respectful and collaborative |
| Build/release depends on partner infrastructure | Reproduce the full pipeline in your own environment early (phase 1) |
| Unknown quality issues and technical debt | Baseline metrics early: test coverage, flaky tests, open bugs, build time, warnings |
| Customer impact during transition | Avoid large refactors until ownership is established; keep the release cadence |
| Different coding standards | Agree on conventions, analyzers and `.editorconfig` early; don't reformat the whole codebase in one go |

### Q61. How do you handle disagreement with the partner's design?

**Short answer:** First understand why it was built that way. There may be a customer constraint I don't know. Then discuss with data (benchmarks, bug history, maintenance cost), propose a change through an ADR, and agree on who decides. During a transition, prefer incremental improvement over rewrites, and avoid criticising past work in front of customers or management.

---

## 13. AI-assisted development

The JD explicitly asks for "AI-assisted development (OpenAI Codex or equivalent)". Expect practical questions and possibly a live exercise using an AI assistant.

> **Full version:** [AI-Assisted-Development-Interview-Guide.md](AI-Assisted-Development-Interview-Guide.md) has 51 questions covering all six JD uses (generation, debugging, refactoring, testing, documentation, code review), risks and governance, live exercise walkthroughs, "spot the AI bug" snippets and STAR answers.

### Q62. How do you use AI coding assistants in your daily work?

**Short answer:** I use agents such as OpenAI Codex, GitHub Copilot (agent mode) or Claude Code as a fast pair programmer, and I stay accountable for every line. Typical uses:

| Task | How I use AI | What I verify |
|---|---|---|
| Understanding legacy code | "Explain this module and its callers; draw the call flow" | Check against the code and tests; the AI can misread intent |
| Writing tests | Generate characterization and edge-case tests | Tests must fail when the behaviour breaks (mutation check); no tautological asserts |
| Debugging | Paste stack trace and code; ask for hypotheses | Each hypothesis is confirmed with a repro or the debugger |
| Refactoring | Mechanical refactors across many files | The public API baseline is unchanged; all tests pass; the diff is reviewed |
| Docs | Draft XML docs, release notes and samples | Technical accuracy, especially exceptions and threading claims |
| Code review | AI pre-review for common issues | A human still reviews design and compatibility |
| Migration | Updating code for a new .NET version or API | Build on all TFMs; behaviour tests |

### Q63. What are the risks of AI-generated code in a commercial library, and how do you control them?

**Short answer:**
- **Correctness:** plausible but wrong code, especially around concurrency, culture, edge cases and invented APIs. Control: tests first, then review as if it came from a new junior developer.
- **Compatibility:** AI tools don't know your public API contract and may change signatures or behaviour. Control: PublicAPI analyzers and package validation in CI.
- **Security:** insecure patterns (string-built SQL, unsafe XML settings, regex without timeouts). Control: SAST, analyzers, security review checklist.
- **IP and licensing:** generated code may resemble licensed code. Control: use enterprise tools with IP indemnity and code-referencing filters, and follow company policy.
- **Confidentiality:** never paste customer data, licence keys or secrets into tools not approved for it; use the company-approved enterprise tools.
- **Prompt injection:** agents reading repository files, issues or web pages can be instructed by malicious content. Control: run agents in sandboxes, limit permissions and network access, and review all actions before merging.
- **Skills atrophy and over-trust:** understand every change you commit. "The AI wrote it" is not an acceptable answer in a code review or RCA.

### Q64. How would you set up a repository to work well with AI coding agents?

**Short answer:**
- An `AGENTS.md` (used by Codex and others) or tool-specific instructions file describing build and test commands, coding conventions, compatibility rules ("never change public API without updating PublicAPI.Unshipped.txt"), and areas the agent must not touch (signing, licensing).
- Fast, reliable tests and one-command builds. Agents are only as good as the feedback loop.
- Strong CI guardrails (analyzers, API baselines, package validation) so mistakes fail fast.
- Small, well-scoped tasks with clear acceptance criteria.
- A policy that agent PRs get the same review as human PRs.

### Q65. Live exercise: "Use AI to write tests for this method." How do you approach it?

**Short answer:** Show your process, not just the tool:
1. Read the method and state the contract out loud (inputs, outputs, exceptions, edge cases).
2. Prompt with context: "Write xUnit tests for `CellReference.TryParse`. Cover valid boundaries (A1, XFD1048576), invalid inputs (A0, XFE1, empty, lowercase, `$` handling, overflow), and verify zero allocations."
3. Review the generated tests: remove duplicates, fix wrong expectations, add the cases it missed.
4. Run them and **break the code on purpose** to prove the tests catch it.
5. Explain what you accepted, what you changed and why.

---

## 14. JavaScript / TypeScript component questions

### Q66. How do you build a framework-agnostic JS UI component that also works with React, Angular and Vue?

**Short answer:** Write the core in plain TypeScript with no framework dependency (a class that owns a DOM element, or a Web Component/Custom Element), then publish thin wrapper packages per framework that map props/inputs to the core API and core events to framework events. This is the usual architecture for commercial JS component suites.

- The core handles rendering, state, virtualisation and accessibility.
- Wrappers handle lifecycle (`useEffect` cleanup, `ngOnDestroy`), change detection, two-way binding, and SSR safety (no `window` access at import time).
- One version number across the core and all wrappers, released together.

### Q67. What matters when publishing a TypeScript library to npm?

**Short answer:**
- **Module format:** ESM-first, with a `package.json` `exports` map; also CommonJS if customers still need it. Ship `.d.ts` types. Set `"sideEffects": false` (or list files with side effects such as CSS) so bundlers can tree-shake.
- **Targets:** compile to a modern ECMAScript target that matches the browsers you support.
- **Types are API:** a change to exported types can break customer builds, just like a C# signature change. Use API Extractor (`api-extractor`) to track the public API report, the TypeScript equivalent of PublicAPI.Shipped.txt.
- **Security:**
  - No `eval` or `new Function`.
  - CSP-compatible: no inline script requirements.
  - Trusted Types friendly.
  - Sanitise any HTML templates.
- **Supply chain:** few dependencies, lock files, `npm audit`, npm provenance and trusted publishing (OIDC) instead of long-lived tokens.

### Q68. How do you make a canvas- or DOM-based grid fast?

**Short answer:**
- Virtualise rows and columns ([Challenge 10](CodingChallenges/README.md#challenge-10-grid-row-virtualisation-typescript)).
- Batch DOM reads and writes to avoid layout thrashing (read all measurements, then write all styles); use `requestAnimationFrame`.
- Use `transform: translateY` for positioning (compositor-only) and `contain: strict` on the viewport.
- Use canvas for very large or spreadsheet-like rendering (many spreadsheet components render to canvas), with an accessible DOM layer for screen readers.
- Move heavy calculation (sorting a million rows, formula recalculation) to Web Workers.
- Use passive scroll listeners and debounce resize handling.
- Measure with Chrome DevTools Performance panel and long-task monitoring.

### Q69. How do you make a grid accessible?

**Short answer:** Use the ARIA grid pattern: `role="grid"`, `row`, `gridcell`, `columnheader`, with `aria-rowcount`/`aria-rowindex` so virtualised rows still announce correct positions. Implement full keyboard navigation (arrows, Home/End, Page Up/Down, Ctrl+Home, F2 to edit) with roving `tabindex`. Provide visible focus indicators and sufficient contrast (WCAG 2.2 AA). Test with NVDA, JAWS and VoiceOver. On Windows desktop, the equivalent is a UI Automation provider (`GridPattern`, `TablePattern`).

### Q70. TypeScript type design: how do you type a column definition so `field` must be a key of the row type?

```ts
interface Column<TRow, K extends keyof TRow = keyof TRow> {
  field: K;
  header: string;
  format?: (value: TRow[K], row: TRow) => string;
}

// Distributes over each key, so `format` gets the right value type per column.
type ColumnFor<TRow> = { [K in keyof TRow]: Column<TRow, K> }[keyof TRow];

interface Order { id: number; customer: string; total: number; shipped: Date | null }

const columns: ColumnFor<Order>[] = [
  { field: "id", header: "ID" },
  { field: "total", header: "Total", format: (v) => v.toFixed(2) },   // v: number
  { field: "shipped", header: "Shipped", format: (v) => v?.toLocaleDateString() ?? "" }, // v: Date | null
  // { field: "nope", header: "x" }  // compile error
];
```

**Talking point:** the distributive mapped type gives each column a precise `value` type. That is the TypeScript equivalent of designing an API that is "hard to use wrongly".

---

## 15. Behavioural questions (STAR)

Prepare one story for each. Use **S**ituation, **T**ask, **A**ction, **R**esult, with numbers, and say "I", not "we", for your part.

| Question | What they're testing | Story ideas |
|---|---|---|
| Tell me about a time you shipped a breaking change, or avoided one. | Compatibility mindset | Deprecation path you designed; a regression you caught |
| Describe the hardest bug you've debugged. | Debugging depth | Memory leak, deadlock, race condition, a production-only crash with dumps |
| Tell me about a performance improvement you made. | Measurement discipline | Before/after numbers and how you measured them |
| Describe a time you took over code you didn't write. | Legacy and ownership | Characterization tests, incremental refactoring, documenting |
| Tell me about a disagreement in a code review. | Collaboration | Data-driven resolution, compromise, what you learned |
| Describe a customer-facing incident. | Customer focus, RCA | Workaround, communication, prevention |
| How have you used AI tools to be more productive? | JD requirement | A concrete example with a time saving *and* a mistake the AI made that you caught |
| Tell me about mentoring or knowledge sharing. | Senior/architect expectations | Tech talks, docs, onboarding guides, pairing |
| A time you had to make a decision with incomplete information. | Architect judgment | ADR with explicit assumptions and a review date |

**Example answer (performance):**
> *S:* Customers reported that opening large Excel files took over 20 seconds. *T:* I owned the import module. *A:* I profiled with dotnet-trace and found that 60% of time was spent in string allocations from `Split` and `Substring` in the cell-reference parser and shared-string lookup. I rewrote the parser using `ReadOnlySpan<char>`, added a `FrozenDictionary` for style lookups, and streamed XML with `XmlReader` instead of loading the DOM. I added BenchmarkDotNet tests and a CI budget. *R:* Load time fell from 21 s to 4 s and peak memory from 1.8 GB to 450 MB. No public API changed. The benchmark later caught a regression in a teammate's PR.

(Replace with your own real numbers.)

---

## 16. Questions to ask the interviewer

**About the product and codebase:**
1. Which products or modules would this role own first, and what UI stacks or platforms do they target?
2. What is the oldest framework you still support, and what is the plan for .NET Framework customers?
3. How do you currently detect breaking changes: API baselines, package validation, manual review?
4. What does the release cadence look like, and how many versions do you maintain in parallel?

**About the transition:**
5. What is the timeline for the transition from the external partner, and what does "ownership" mean at each phase?
6. Which areas are most at risk in the knowledge transfer: build/release, specific subsystems?
7. How are the partner's engineers involved in code review today?

**About the team and ways of working:**
8. Which AI tools are approved, and what are the policies for using them on the codebase?
9. How do developers interact with support and customers: direct contact or through support engineers?
10. What would a great first 90 days look like for this role?

---

## 17. Cheat sheet (last-minute review)

**Compatibility:**
- Kinds of breaking change: binary, source, behavioural. Behavioural is the most dangerous.
- Add overloads, not optional parameters. Use `static readonly`, not `const`.
- Start sealed and internal. Use abstract base classes for extensibility if you target net48 or netstandard2.0.
- Tooling: PublicApiAnalyzers, `EnablePackageValidation` with a baseline version.
- `[Obsolete(DiagnosticId=..., UrlFormat=...)]` → one major version → remove.
- AssemblyVersion fixed per major; FileVersion per build; InformationalVersion with the commit SHA.
- Opt in to behaviour changes through `AppContext` switches.

**Platforms (December 2026):**
- .NET 10 LTS (to November 2028). .NET 8 and 9 ended support on November 10, 2026. .NET 11 is STS.
- C# 14: `field` keyword, extension members, null-conditional assignment, first-class span conversions.
- `BinaryFormatter` is removed (.NET 9+). WinForms has async APIs and colour modes; WPF has the Fluent theme.
- `IsTrimmable` / `IsAotCompatible`; annotate with `[RequiresUnreferencedCode]` / `[DynamicallyAccessedMembers]`.

**Performance:**
- Measure first (BenchmarkDotNet + MemoryDiagnoser, dotnet-trace, dotnet-counters, dumps).
- Tools: `Span`, `stackalloc`, `ArrayPool`, `SearchValues`, `FrozenDictionary`, `string.Create`.
- Objects ≥ 85,000 bytes go to the LOH.
- Virtualise (Fenwick tree for variable heights), batch notifications, flyweight styles, columnar storage.

**Threading:**
- UI controls: thread affinity plus fail-fast checks.
- Engines: confinement or immutability, then locks.
- Never call customer code under a lock.
- `ConfigureAwait(false)`, `CancellationToken`, no `async void`, no sync-over-async.

**Security:**
- Untrusted files: size, depth and ratio limits; no DTDs; no `BinaryFormatter`; Zip Slip checks; fuzzing.
- CSV/formula injection; XSS in JS grids; ReDoS.
- Supply chain: lock files, audit, package source mapping, signing, SBOM, provenance, OIDC publishing.

**Process:**
- Fix with a failing test first.
- RCA: blameless; covers why it shipped and how to detect it next time.
- ADRs for decisions; release notes with behaviour changes and migrations.
- Partner transition: knowledge map, pairing, own the build, release and signing early.

**AI:**
- Use AI for exploration, tests, refactors, docs and pre-review.
- Verify with tests, API baselines and review.
- No secrets or customer data in unapproved tools; sandbox agents against prompt injection.
- Use `AGENTS.md` for repository instructions.

---

## Appendix: Coding challenges

Practise these in [CodingChallenges/](CodingChallenges/README.md). All C# solutions build warning-free for `net10.0` and `net8.0` and pass 67 tests; the TypeScript solution passes 7 tests.

| # | Challenge | JD skill |
|---|---|---|
| 1 | Cell reference parser (zero-allocation `Span` parsing) | API design, performance |
| 2 | Mini formula engine (parser, dependency graph, cycle detection) | Algorithms, large-system design |
| 3 | Thread-safe LRU cache | Multithreading, memory |
| 4 | Undo/redo with transactions | OOP, patterns, API design |
| 5 | Bulk-notify observable collection | Component performance, backward-compatible extension |
| 6 | Weak event source | Memory leaks in UI components |
| 7 | Breaking-change review (discussion) | Backward compatibility |
| 8 | Bug hunt (code review) | Code review, async, threading |
| 9 | Optimise a CSV export | Profiling, memory, security |
| 10 | Grid row virtualisation (TypeScript) | JS/TS components, algorithms |
