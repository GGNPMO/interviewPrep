using ComponentKata.Formulas;

namespace ComponentKata.Tests;

public class WorksheetTests
{
    [Theory]
    [InlineData("=1+2*3", 7)]
    [InlineData("=(1+2)*3", 9)]
    [InlineData("=-2*-3", 6)]
    [InlineData("=10/4", 2.5)]
    [InlineData("= 1 - 2 - 3", -4)]  // left-associative
    [InlineData("=8/2/2", 2)]         // left-associative
    public void Evaluates_arithmetic_with_precedence(string formula, double expected)
    {
        var sheet = new Worksheet();
        sheet.SetFormula("A1", formula);
        Assert.Equal(expected, sheet.GetValue("A1").Number, precision: 10);
    }

    [Fact]
    public void Recalculates_dependents_when_input_changes()
    {
        var sheet = new Worksheet();
        sheet.SetValue("A1", 2);
        sheet.SetFormula("B1", "=A1*10");
        sheet.SetFormula("C1", "=B1+$A$1");
        Assert.Equal(22, sheet.GetValue("C1").Number);

        sheet.SetValue("A1", 3);
        Assert.Equal(33, sheet.GetValue("C1").Number);
    }

    [Fact]
    public void Functions_over_ranges()
    {
        var sheet = new Worksheet();
        sheet.SetValue("A1", 1);
        sheet.SetValue("A2", 2);
        sheet.SetValue("A3", 3);
        sheet.SetFormula("B1", "=SUM(A1:A3, 10)");
        sheet.SetFormula("B2", "=AVERAGE(A1:A3)");
        sheet.SetFormula("B3", "=max(a3:a1)"); // case-insensitive, reversed range
        Assert.Equal(16, sheet.GetValue("B1").Number);
        Assert.Equal(2, sheet.GetValue("B2").Number);
        Assert.Equal(3, sheet.GetValue("B3").Number);
    }

    [Fact]
    public void Empty_cells_are_zero_and_range_dependencies_are_tracked()
    {
        var sheet = new Worksheet();
        sheet.SetFormula("B1", "=SUM(A1:A3)");
        Assert.Equal(0, sheet.GetValue("B1").Number);

        sheet.SetValue("A2", 5); // A2 was never set before, but is inside the range
        Assert.Equal(5, sheet.GetValue("B1").Number);
    }

    [Fact]
    public void Errors_propagate()
    {
        var sheet = new Worksheet();
        sheet.SetFormula("A1", "=1/0");
        sheet.SetFormula("B1", "=A1+1");
        sheet.SetFormula("C1", "=SUM(A1:B1)");
        sheet.SetFormula("D1", "=NOPE(1)");
        Assert.Equal("#DIV/0!", sheet.GetValue("B1").Error);
        Assert.Equal("#DIV/0!", sheet.GetValue("C1").Error);
        Assert.Equal("#NAME?", sheet.GetValue("D1").Error);
    }

    [Fact]
    public void Detects_cycles_without_stack_overflow()
    {
        var sheet = new Worksheet();
        sheet.SetFormula("A1", "=B1+1");
        sheet.SetFormula("B1", "=C1+1");
        sheet.SetFormula("C1", "=A1+1");
        Assert.Equal("#CYCLE!", sheet.GetValue("A1").Error);
        Assert.Equal("#CYCLE!", sheet.GetValue("B1").Error);

        sheet.SetValue("C1", 1); // breaking the cycle recovers
        Assert.Equal(3, sheet.GetValue("A1").Number);
    }

    [Fact]
    public void Self_reference_is_a_cycle()
    {
        var sheet = new Worksheet();
        sheet.SetFormula("A1", "=A1");
        Assert.Equal("#CYCLE!", sheet.GetValue("A1").Error);
    }

    [Fact]
    public void Caches_values_until_inputs_change()
    {
        var sheet = new Worksheet();
        sheet.SetValue("A1", 1);
        sheet.SetFormula("B1", "=A1+1");
        sheet.GetValue("B1");
        sheet.GetValue("B1");
        Assert.Equal(1, sheet.EvaluationCount);

        sheet.SetValue("A1", 2);
        sheet.GetValue("B1");
        Assert.Equal(2, sheet.EvaluationCount);
    }

    [Fact]
    public void Replacing_a_formula_removes_old_dependencies()
    {
        var sheet = new Worksheet();
        sheet.SetFormula("B1", "=A1");
        sheet.SetFormula("B1", "=5");
        sheet.GetValue("B1");
        int before = sheet.EvaluationCount;

        sheet.SetValue("A1", 99); // must no longer invalidate B1
        Assert.Equal(5, sheet.GetValue("B1").Number);
        Assert.Equal(before, sheet.EvaluationCount);
    }

    [Theory]
    [InlineData("=1+")]
    [InlineData("=(1+2")]
    [InlineData("=1 2")]
    [InlineData("=FOO")]
    [InlineData("=1..2")]
    public void Syntax_errors_throw_and_leave_sheet_unchanged(string bad)
    {
        var sheet = new Worksheet();
        sheet.SetValue("A1", 7);
        Assert.Throws<FormatException>(() => sheet.SetFormula("A1", bad));
        Assert.Equal(7, sheet.GetValue("A1").Number);
    }

    [Fact]
    public void Number_parsing_is_culture_invariant()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE"); // uses ',' as decimal separator
            var sheet = new Worksheet();
            sheet.SetFormula("A1", "=1.5*2");
            Assert.Equal(3, sheet.GetValue("A1").Number);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }
}
