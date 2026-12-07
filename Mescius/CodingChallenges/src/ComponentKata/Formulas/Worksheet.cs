using System.Globalization;
using ComponentKata.Cells;

namespace ComponentKata.Formulas;

/// <summary>The result of evaluating a cell: a number or an Excel-style error code.</summary>
public readonly record struct CellValue(double Number, string? Error)
{
    /// <summary>True when the value is an error.</summary>
    public bool IsError => Error is not null;

    /// <summary>Creates a numeric value.</summary>
    public static CellValue Of(double n) => new(n, null);

    /// <summary>Creates an error value such as <c>#DIV/0!</c>.</summary>
    public static CellValue Fail(string code) => new(double.NaN, code);

    /// <inheritdoc />
    public override string ToString() => Error ?? Number.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// Challenge 2: a tiny spreadsheet calculation engine.
/// </summary>
/// <remarks>
/// <para>
/// Strategy: <b>dirty marking + lazy evaluation with memoisation</b>.
/// Setting a cell invalidates the cached values of all its transitive dependents (via a reverse
/// dependency index); values are recomputed on demand. Cycles are detected with an
/// "in-progress" set and reported as <c>#CYCLE!</c> instead of overflowing the stack.
/// </para>
/// <para>
/// Not thread-safe: like most UI-component models it is designed for single-threaded access.
/// Evaluation is recursive, so extremely long dependency chains could exhaust the stack;
/// the follow-up exercise is to switch to an explicit topological (Kahn) recalculation.
/// </para>
/// </remarks>
public sealed class Worksheet
{
    private readonly Dictionary<CellReference, double> _constants = new();
    private readonly Dictionary<CellReference, Expr> _formulas = new();
    private readonly Dictionary<CellReference, HashSet<CellReference>> _precedents = new();
    private readonly Dictionary<CellReference, HashSet<CellReference>> _dependents = new();
    private readonly Dictionary<CellReference, CellValue> _cache = new();
    private readonly HashSet<CellReference> _evaluating = new();

    /// <summary>Number of formula evaluations performed (lets tests prove caching works).</summary>
    public int EvaluationCount { get; private set; }

    /// <summary>Sets a constant value, replacing any formula.</summary>
    public void SetValue(string cell, double value)
    {
        var at = Key(cell);
        RemoveFormula(at);
        _constants[at] = value;
        Invalidate(at);
    }

    /// <summary>Sets a formula such as <c>=A1+SUM(B1:B3)</c>.</summary>
    /// <exception cref="FormatException">The formula has a syntax error; the sheet is unchanged.</exception>
    public void SetFormula(string cell, string formula)
    {
        var at = Key(cell);
        var expr = FormulaParser.Parse(formula); // parse first: a bad formula must not corrupt state

        RemoveFormula(at);
        _constants.Remove(at);
        _formulas[at] = expr;

        var refs = new HashSet<CellReference>();
        CollectReferences(expr, refs);
        _precedents[at] = refs;
        foreach (var r in refs)
        {
            if (!_dependents.TryGetValue(r, out var set)) _dependents[r] = set = new HashSet<CellReference>();
            set.Add(at);
        }
        Invalidate(at);
    }

    /// <summary>Clears a cell.</summary>
    public void Clear(string cell)
    {
        var at = Key(cell);
        RemoveFormula(at);
        _constants.Remove(at);
        Invalidate(at);
    }

    /// <summary>Gets the evaluated value of a cell. Empty cells evaluate to 0.</summary>
    public CellValue GetValue(string cell) => Evaluate(Key(cell));

    private CellValue Evaluate(CellReference at)
    {
        at = Normalise(at);
        if (_cache.TryGetValue(at, out var cached)) return cached;
        if (_constants.TryGetValue(at, out double constant)) return CellValue.Of(constant);
        if (!_formulas.TryGetValue(at, out var expr)) return CellValue.Of(0);

        if (!_evaluating.Add(at)) return CellValue.Fail("#CYCLE!");
        try
        {
            EvaluationCount++;
            // Errors propagate, so every cell on (or downstream of) a cycle reports #CYCLE!.
            var value = Eval(expr);
            _cache[at] = value;
            return value;
        }
        finally
        {
            _evaluating.Remove(at);
        }
    }

    private CellValue Eval(Expr expr) => expr switch
    {
        NumberExpr n => CellValue.Of(n.Value),
        CellExpr c => Evaluate(c.Cell),
        NegateExpr u => Negate(Eval(u.Operand)),
        BinaryExpr b => Binary(b),
        CallExpr call => Call(call),
        RangeExpr => CellValue.Fail("#VALUE!"), // a bare range outside a function
        _ => throw new NotSupportedException(expr.GetType().Name),
    };

    private static CellValue Negate(CellValue v) => v.IsError ? v : CellValue.Of(-v.Number);

    private CellValue Binary(BinaryExpr b)
    {
        var l = Eval(b.Left);
        if (l.IsError) return l;
        var r = Eval(b.Right);
        if (r.IsError) return r;
        return b.Op switch
        {
            '+' => CellValue.Of(l.Number + r.Number),
            '-' => CellValue.Of(l.Number - r.Number),
            '*' => CellValue.Of(l.Number * r.Number),
            '/' => r.Number == 0 ? CellValue.Fail("#DIV/0!") : CellValue.Of(l.Number / r.Number),
            _ => throw new NotSupportedException(b.Op.ToString()),
        };
    }

    private CellValue Call(CallExpr call)
    {
        var values = new List<double>();
        foreach (var arg in call.Args)
        {
            IEnumerable<CellValue> items = arg is RangeExpr range
                ? range.Range.Cells().Select(Evaluate)
                : new[] { Eval(arg) };
            foreach (var item in items)
            {
                if (item.IsError) return item; // errors propagate, like Excel
                values.Add(item.Number);
            }
        }

        return call.Name switch
        {
            "SUM" => CellValue.Of(values.Sum()),
            "MIN" => values.Count == 0 ? CellValue.Of(0) : CellValue.Of(values.Min()),
            "MAX" => values.Count == 0 ? CellValue.Of(0) : CellValue.Of(values.Max()),
            "AVERAGE" => values.Count == 0 ? CellValue.Fail("#DIV/0!") : CellValue.Of(values.Average()),
            _ => CellValue.Fail("#NAME?"),
        };
    }

    private void Invalidate(CellReference changed)
    {
        // Iterative to avoid deep recursion on long chains; `seen` makes it cycle-safe.
        var stack = new Stack<CellReference>();
        var seen = new HashSet<CellReference>();
        stack.Push(changed);
        while (stack.Count > 0)
        {
            var cur = stack.Pop();
            if (!seen.Add(cur)) continue;
            _cache.Remove(cur);
            if (_dependents.TryGetValue(cur, out var deps))
                foreach (var d in deps) stack.Push(d);
        }
    }

    private void RemoveFormula(CellReference at)
    {
        if (!_formulas.Remove(at)) return;
        if (_precedents.Remove(at, out var refs))
            foreach (var r in refs)
                if (_dependents.TryGetValue(r, out var set) && set.Remove(at) && set.Count == 0)
                    _dependents.Remove(r);
    }

    private static void CollectReferences(Expr expr, HashSet<CellReference> refs)
    {
        switch (expr)
        {
            case CellExpr c: refs.Add(Normalise(c.Cell)); break;
            case RangeExpr r: foreach (var cell in r.Range.Cells()) refs.Add(cell); break;
            case NegateExpr u: CollectReferences(u.Operand, refs); break;
            case BinaryExpr b: CollectReferences(b.Left, refs); CollectReferences(b.Right, refs); break;
            case CallExpr call: foreach (var a in call.Args) CollectReferences(a, refs); break;
        }
    }

    private static CellReference Key(string cell) => Normalise(CellReference.Parse(cell));

    // "$A$1" and "A1" are the same cell for dependency purposes.
    private static CellReference Normalise(CellReference c) => new(c.Row, c.Column);
}
