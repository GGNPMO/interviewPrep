using System.Globalization;
using ComponentKata.Cells;

namespace ComponentKata.Formulas;

// CHALLENGE 2: Mini formula engine.  Tests: WorksheetTests
// Read START-HERE.md, "Challenge 2", before you start.
// This needs a working CellReference/CellRange. If you haven't done Challenge 1, copy
// src/ComponentKata/Cells/CellReference.cs over practice/Cells/CellReference.cs first.
//
// Suggested files to add yourself (in this folder):
//   FormulaParser.cs : text -> tree of nodes (AST)
//   Worksheet.cs     : stores values/formulas, evaluates, recalculates dependents

/// <summary>Given: the result of a cell, either a number or an error code such as "#DIV/0!".</summary>
public readonly record struct CellValue(double Number, string? Error)
{
    public bool IsError => Error is not null;
    public static CellValue Of(double n) => new(n, null);
    public static CellValue Fail(string code) => new(double.NaN, code);
    public override string ToString() => Error ?? Number.ToString(CultureInfo.InvariantCulture);
}

public sealed class Worksheet
{
    /// <summary>
    /// How many times a formula was actually calculated. Increase it each time you evaluate a formula
    /// (not when you return a cached value). The tests use it to check your caching.
    /// </summary>
    public int EvaluationCount { get; private set; }

    /// <summary>Puts a number in a cell (replacing any formula there).</summary>
    public void SetValue(string cell, double value)
    {
        // TODO: store the value; forget cached results of every cell that depends on this one
        throw new NotImplementedException("Challenge 2: SetValue");
    }

    /// <summary>Puts a formula such as "=A1+SUM(B1:B3)" in a cell.</summary>
    /// <exception cref="FormatException">Syntax error. The sheet must stay unchanged.</exception>
    public void SetFormula(string cell, string formula)
    {
        // TODO:
        //  1. parse FIRST (so a bad formula throws before you change anything)
        //  2. remember which cells this formula reads (its "precedents"),
        //     and record the reverse: for each of those cells, that THIS cell depends on it ("dependents")
        //  3. forget cached results of this cell and everything that depends on it
        throw new NotImplementedException("Challenge 2: SetFormula");
    }

    /// <summary>Empties a cell.</summary>
    public void Clear(string cell)
    {
        throw new NotImplementedException("Challenge 2: Clear");
    }

    /// <summary>The value of a cell. Empty cells are 0. Errors: #DIV/0!, #NAME?, #VALUE!, #CYCLE!.</summary>
    public CellValue GetValue(string cell)
    {
        // TODO: constant -> return it; formula -> cached result, or evaluate + cache; empty -> 0.
        // Cycle detection: keep a HashSet of cells "currently being evaluated";
        // if you reach one of them again, return CellValue.Fail("#CYCLE!") instead of recursing forever.
        throw new NotImplementedException("Challenge 2: GetValue");
    }
}
