namespace ComponentKata.Cells;

// CHALLENGE 1: Cell reference parser.  Tests: CellReferenceTests
// Read START-HERE.md, "Challenge 1", before you start.
//
// Text form ("A1", "$AA$10") is ONE-based; Row and Column are ZERO-based.
//   "A1"   -> Row 0, Column 0
//   "B7"   -> Row 6, Column 1
//   "AA10" -> Row 9, Column 26
//   "$C$3" -> Row 2, Column 2, ColumnAbsolute = true, RowAbsolute = true

public readonly record struct CellReference
{
    public const int MaxRows = 1_048_576;   // rows 1..1048576
    public const int MaxColumns = 16_384;   // columns A..XFD

    // Given: the data the struct holds. Validate the ranges and throw ArgumentOutOfRangeException.
    public CellReference(int row, int column, bool rowAbsolute = false, bool columnAbsolute = false)
    {
        // TODO: validate 0 <= row < MaxRows and 0 <= column < MaxColumns
        Row = row;
        Column = column;
        RowAbsolute = rowAbsolute;
        ColumnAbsolute = columnAbsolute;
    }

    public int Row { get; }
    public int Column { get; }
    public bool RowAbsolute { get; }
    public bool ColumnAbsolute { get; }

    /// <summary>Like TryParse, but throws FormatException (with the input text in the message) when invalid.</summary>
    public static CellReference Parse(string text)
    {
        // TODO: call TryParse; throw FormatException($"'{text}' is not a valid A1 cell reference.") on failure.
        throw new NotImplementedException("Challenge 1: Parse");
    }

    /// <summary>Returns false for invalid input. Must not throw and must not allocate memory.</summary>
    public static bool TryParse(ReadOnlySpan<char> text, out CellReference result)
    {
        // TODO, step by step:
        //  1. optional '$'                      -> column is absolute
        //  2. 1 to 3 letters (any case)         -> column = column * 26 + (letter - 'A' + 1)
        //  3. optional '$'                      -> row is absolute
        //  4. 1 to 7 digits, first digit not 0  -> row = row * 10 + digit
        //  5. nothing may follow
        //  6. check limits AS YOU GO (column <= MaxColumns, row <= MaxRows) so huge input can't overflow int
        //  7. result = new CellReference(row - 1, column - 1, rowAbs, colAbs)
        // Hint: use text[i], not text.Substring(...) (Substring allocates).
        throw new NotImplementedException("Challenge 1: TryParse");
    }

    /// <summary>Zero-based column index to letters: 0 -> "A", 25 -> "Z", 26 -> "AA", 16383 -> "XFD".</summary>
    public static string ColumnName(int column)
    {
        // TODO: "bijective base 26" (there is no zero letter).
        // Loop: n = column + 1; while (n > 0) { n--; letter = 'A' + n % 26; n /= 26; }  (letters come out right-to-left)
        throw new NotImplementedException("Challenge 1: ColumnName");
    }

    /// <summary>Moves the reference like copy/paste does. Absolute ($) parts do not move.</summary>
    public CellReference Offset(int rows, int columns)
    {
        // TODO: "$A1".Offset(rows: 2, columns: 3) -> "$A3"
        throw new NotImplementedException("Challenge 1: Offset");
    }

    /// <summary>Back to text, including the $ signs: e.g. "$A3".</summary>
    public override string ToString()
    {
        // TODO: use ColumnName(Column) and Row + 1
        throw new NotImplementedException("Challenge 1: ToString");
    }
}

/// <summary>A rectangle of cells such as "A1:C3". Start is always top-left, End bottom-right.</summary>
public readonly record struct CellRange
{
    public CellRange(CellReference a, CellReference b)
    {
        // TODO: normalise, so that "B2:A1" becomes Start = A1, End = B2 (use Math.Min / Math.Max)
        Start = a;
        End = b;
    }

    public CellReference Start { get; }
    public CellReference End { get; }

    /// <summary>Parses "A1:B2", or a single cell "A1" (a 1x1 range).</summary>
    public static bool TryParse(ReadOnlySpan<char> text, out CellRange? range)
    {
        // TODO: split at ':' with text.IndexOf(':'), parse both halves with CellReference.TryParse
        throw new NotImplementedException("Challenge 1: CellRange.TryParse");
    }

    /// <summary>All cells, row by row: A1, B1, A2, B2.</summary>
    public IEnumerable<CellReference> Cells()
    {
        // TODO: two nested for loops with yield return
        throw new NotImplementedException("Challenge 1: CellRange.Cells");
    }

    /// <summary>"A1:B2", or just "A1" when Start == End.</summary>
    public override string ToString()
    {
        throw new NotImplementedException("Challenge 1: CellRange.ToString");
    }
}
