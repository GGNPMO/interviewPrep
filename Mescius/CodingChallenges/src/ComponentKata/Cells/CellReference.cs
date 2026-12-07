using System.Diagnostics.CodeAnalysis;

namespace ComponentKata.Cells;

/// <summary>
/// Challenge 1: an immutable A1-style cell reference ("B7", "$AA$10").
/// Rows and columns are zero-based internally; the A1 text form is one-based.
/// </summary>
/// <remarks>
/// Design points interviewers look for:
/// <list type="bullet">
/// <item>Readonly struct with value equality: cheap, no heap allocation, safe as a dictionary key.</item>
/// <item><see cref="TryParse(ReadOnlySpan{char}, out CellReference)"/> on spans: zero allocation, no exceptions on the hot path.</item>
/// <item><see cref="Parse(string)"/> throws a descriptive <see cref="FormatException"/> for callers who prefer exceptions.</item>
/// <item>Bounds match Excel (XFD1048576) and are validated without overflow.</item>
/// </list>
/// </remarks>
public readonly record struct CellReference
{
    /// <summary>Maximum number of rows (Excel limit).</summary>
    public const int MaxRows = 1_048_576;

    /// <summary>Maximum number of columns (Excel limit, column XFD).</summary>
    public const int MaxColumns = 16_384;

    /// <summary>Creates a reference from zero-based indexes.</summary>
    /// <exception cref="ArgumentOutOfRangeException">An index is outside the sheet bounds.</exception>
    public CellReference(int row, int column, bool rowAbsolute = false, bool columnAbsolute = false)
    {
        if ((uint)row >= MaxRows) throw new ArgumentOutOfRangeException(nameof(row), row, $"Row must be in [0, {MaxRows}).");
        if ((uint)column >= MaxColumns) throw new ArgumentOutOfRangeException(nameof(column), column, $"Column must be in [0, {MaxColumns}).");
        Row = row;
        Column = column;
        RowAbsolute = rowAbsolute;
        ColumnAbsolute = columnAbsolute;
    }

    /// <summary>Zero-based row index.</summary>
    public int Row { get; }

    /// <summary>Zero-based column index.</summary>
    public int Column { get; }

    /// <summary>True when the row is anchored with <c>$</c>.</summary>
    public bool RowAbsolute { get; }

    /// <summary>True when the column is anchored with <c>$</c>.</summary>
    public bool ColumnAbsolute { get; }

    /// <summary>Parses text such as <c>"A1"</c> or <c>"$B$2"</c>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="FormatException">The text is not a valid in-bounds reference.</exception>
    public static CellReference Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return TryParse(text.AsSpan(), out var result)
            ? result
            : throw new FormatException($"'{text}' is not a valid A1 cell reference.");
    }

    /// <summary>Parses without allocating or throwing.</summary>
    public static bool TryParse(ReadOnlySpan<char> text, out CellReference result)
    {
        result = default;
        int i = 0;

        bool colAbs = i < text.Length && text[i] == '$';
        if (colAbs) i++;

        int column = 0, letters = 0;
        while (i < text.Length && IsAsciiLetter(text[i]))
        {
            column = column * 26 + (char.ToUpperInvariant(text[i]) - 'A' + 1);
            if (++letters > 3 || column > MaxColumns) return false; // stop early: no overflow
            i++;
        }
        if (letters == 0) return false;

        bool rowAbs = i < text.Length && text[i] == '$';
        if (rowAbs) i++;

        int row = 0, digits = 0;
        while (i < text.Length && (uint)(text[i] - '0') <= 9)
        {
            if (digits == 0 && text[i] == '0') return false; // "A0" / "A01" are invalid
            row = row * 10 + (text[i] - '0');
            if (++digits > 7 || row > MaxRows) return false;
            i++;
        }
        if (digits == 0 || i != text.Length) return false;

        result = new CellReference(row - 1, column - 1, rowAbs, colAbs);
        return true;
    }

    /// <summary>Converts a zero-based column index to letters (0 → "A", 26 → "AA").</summary>
    public static string ColumnName(int column)
    {
        if ((uint)column >= MaxColumns) throw new ArgumentOutOfRangeException(nameof(column));
        Span<char> buffer = stackalloc char[3];
        int pos = buffer.Length;
        int n = column + 1;
        while (n > 0)
        {
            n--;                       // bijective base-26: there is no "zero" letter
            buffer[--pos] = (char)('A' + n % 26);
            n /= 26;
        }
        return new string(buffer[pos..]);
    }

    /// <summary>Returns a copy moved by the given offsets; absolute parts do not move (copy/paste semantics).</summary>
    public CellReference Offset(int rows, int columns) => new(
        RowAbsolute ? Row : Row + rows,
        ColumnAbsolute ? Column : Column + columns,
        RowAbsolute,
        ColumnAbsolute);

    /// <inheritdoc />
    public override string ToString() =>
        $"{(ColumnAbsolute ? "$" : "")}{ColumnName(Column)}{(RowAbsolute ? "$" : "")}{Row + 1}";

    private static bool IsAsciiLetter(char c) => (uint)((c | 0x20) - 'a') <= 'z' - 'a';
}

/// <summary>A rectangular range such as <c>A1:C3</c>, normalised so Start is top-left.</summary>
public readonly record struct CellRange
{
    /// <summary>Creates a normalised range from two corners in any order.</summary>
    public CellRange(CellReference a, CellReference b)
    {
        Start = new CellReference(Math.Min(a.Row, b.Row), Math.Min(a.Column, b.Column));
        End = new CellReference(Math.Max(a.Row, b.Row), Math.Max(a.Column, b.Column));
    }

    /// <summary>Top-left cell.</summary>
    public CellReference Start { get; }

    /// <summary>Bottom-right cell.</summary>
    public CellReference End { get; }

    /// <summary>Parses <c>"A1:B2"</c> or a single cell <c>"A1"</c>.</summary>
    public static bool TryParse(ReadOnlySpan<char> text, [NotNullWhen(true)] out CellRange? range)
    {
        range = null;
        int colon = text.IndexOf(':');
        if (colon < 0)
        {
            if (!CellReference.TryParse(text, out var single)) return false;
            range = new CellRange(single, single);
            return true;
        }
        if (!CellReference.TryParse(text[..colon], out var a) || !CellReference.TryParse(text[(colon + 1)..], out var b))
            return false;
        range = new CellRange(a, b);
        return true;
    }

    /// <summary>Enumerates cells row by row.</summary>
    public IEnumerable<CellReference> Cells()
    {
        for (int r = Start.Row; r <= End.Row; r++)
            for (int c = Start.Column; c <= End.Column; c++)
                yield return new CellReference(r, c);
    }

    /// <inheritdoc />
    public override string ToString() => Start == End ? Start.ToString() : $"{Start}:{End}";
}
