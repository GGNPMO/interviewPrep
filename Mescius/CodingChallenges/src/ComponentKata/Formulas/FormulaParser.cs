using System.Globalization;
using ComponentKata.Cells;

namespace ComponentKata.Formulas;

/// <summary>Base type of the formula syntax tree.</summary>
public abstract record Expr;

/// <summary>A numeric literal.</summary>
public sealed record NumberExpr(double Value) : Expr;

/// <summary>A single cell reference.</summary>
public sealed record CellExpr(CellReference Cell) : Expr;

/// <summary>A range, only valid as a function argument.</summary>
public sealed record RangeExpr(CellRange Range) : Expr;

/// <summary>Unary minus.</summary>
public sealed record NegateExpr(Expr Operand) : Expr;

/// <summary>Binary arithmetic: + - * /.</summary>
public sealed record BinaryExpr(char Op, Expr Left, Expr Right) : Expr;

/// <summary>A function call such as SUM(A1:A3, 2).</summary>
public sealed record CallExpr(string Name, IReadOnlyList<Expr> Args) : Expr;

/// <summary>
/// Recursive-descent parser for a small formula language.
/// Grammar (lowest to highest precedence):
/// <code>
/// expr   := term (('+' | '-') term)*
/// term   := unary (('*' | '/') unary)*
/// unary  := '-' unary | primary
/// primary:= number | ref | ref ':' ref | name '(' [expr (',' expr)*] ')' | '(' expr ')'
/// </code>
/// </summary>
public sealed class FormulaParser
{
    private readonly string _text;
    private int _pos;

    private FormulaParser(string text) => _text = text;

    /// <summary>Parses a formula. A leading '=' is optional.</summary>
    /// <exception cref="FormatException">Syntax error, with the position in the message.</exception>
    public static Expr Parse(string formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        var p = new FormulaParser(formula.StartsWith('=') ? formula[1..] : formula);
        var expr = p.ParseExpr();
        p.SkipWhitespace();
        if (p._pos != p._text.Length) throw p.Error($"Unexpected '{p._text[p._pos]}'");
        return expr;
    }

    private Expr ParseExpr()
    {
        var left = ParseTerm();
        while (TryConsume('+', '-', out char op)) left = new BinaryExpr(op, left, ParseTerm());
        return left;
    }

    private Expr ParseTerm()
    {
        var left = ParseUnary();
        while (TryConsume('*', '/', out char op)) left = new BinaryExpr(op, left, ParseUnary());
        return left;
    }

    private Expr ParseUnary() => TryConsume('-', '-', out _) ? new NegateExpr(ParseUnary()) : ParsePrimary();

    private Expr ParsePrimary()
    {
        SkipWhitespace();
        if (_pos >= _text.Length) throw Error("Unexpected end of formula");

        char c = _text[_pos];
        if (c == '(')
        {
            _pos++;
            var inner = ParseExpr();
            Expect(')');
            return inner;
        }
        if (char.IsAsciiDigit(c) || c == '.') return ParseNumber();
        if (char.IsAsciiLetter(c) || c == '$') return ParseNameOrReference();
        throw Error($"Unexpected '{c}'");
    }

    private NumberExpr ParseNumber()
    {
        int start = _pos;
        while (_pos < _text.Length && (char.IsAsciiDigit(_text[_pos]) || _text[_pos] == '.')) _pos++;
        // Invariant culture: formula text must not depend on the user's locale ("1,5" vs "1.5").
        return double.TryParse(_text.AsSpan(start, _pos - start), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double v)
            ? new NumberExpr(v)
            : throw Error("Invalid number", start);
    }

    private Expr ParseNameOrReference()
    {
        int start = _pos;
        while (_pos < _text.Length && (char.IsAsciiLetterOrDigit(_text[_pos]) || _text[_pos] == '$')) _pos++;
        var token = _text.AsSpan(start, _pos - start);

        SkipWhitespace();
        if (_pos < _text.Length && _text[_pos] == '(') // function call
        {
            _pos++;
            var args = new List<Expr>();
            SkipWhitespace();
            if (!TryConsume(')', ')', out _))
            {
                do args.Add(ParseArgument()); while (TryConsume(',', ',', out _));
                Expect(')');
            }
            return new CallExpr(token.ToString().ToUpperInvariant(), args);
        }

        if (!CellReference.TryParse(token, out var first)) throw Error($"Unknown name '{token.ToString()}'", start);
        return new CellExpr(first);
    }

    // Ranges are only legal inside function arguments, which keeps the evaluator simple.
    private Expr ParseArgument()
    {
        SkipWhitespace();
        var expr = ParseExpr();
        if (expr is CellExpr cell && TryConsume(':', ':', out _))
        {
            SkipWhitespace();
            int start = _pos;
            while (_pos < _text.Length && (char.IsAsciiLetterOrDigit(_text[_pos]) || _text[_pos] == '$')) _pos++;
            if (!CellReference.TryParse(_text.AsSpan(start, _pos - start), out var end)) throw Error("Invalid range end", start);
            return new RangeExpr(new CellRange(cell.Cell, end));
        }
        return expr;
    }

    private bool TryConsume(char a, char b, out char matched)
    {
        SkipWhitespace();
        if (_pos < _text.Length && (_text[_pos] == a || _text[_pos] == b))
        {
            matched = _text[_pos++];
            return true;
        }
        matched = default;
        return false;
    }

    private void Expect(char c)
    {
        if (!TryConsume(c, c, out _)) throw Error($"Expected '{c}'");
    }

    private void SkipWhitespace()
    {
        while (_pos < _text.Length && char.IsWhiteSpace(_text[_pos])) _pos++;
    }

    private FormatException Error(string message, int? at = null) =>
        new($"{message} at position {(at ?? _pos) + 1} in '{_text}'.");
}
