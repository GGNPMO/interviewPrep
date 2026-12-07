using ComponentKata.Cells;

namespace ComponentKata.Tests;

public class CellReferenceTests
{
    [Theory]
    [InlineData("A1", 0, 0, false, false)]
    [InlineData("b7", 6, 1, false, false)]
    [InlineData("Z1", 0, 25, false, false)]
    [InlineData("AA10", 9, 26, false, false)]
    [InlineData("$C$3", 2, 2, true, true)]
    [InlineData("C$3", 2, 2, true, false)]
    [InlineData("XFD1048576", 1_048_575, 16_383, false, false)]
    public void Parses_valid_references(string text, int row, int col, bool rowAbs, bool colAbs)
    {
        Assert.True(CellReference.TryParse(text, out var r));
        Assert.Equal((row, col, rowAbs, colAbs), (r.Row, r.Column, r.RowAbsolute, r.ColumnAbsolute));
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("1")]
    [InlineData("A0")]
    [InlineData("A01")]
    [InlineData("XFE1")]          // column past XFD
    [InlineData("A1048577")]      // row past limit
    [InlineData("AAAA1")]
    [InlineData("A1 ")]
    [InlineData("$$A1")]
    [InlineData("A99999999999")]  // would overflow int if not checked early
    public void Rejects_invalid_references(string text) => Assert.False(CellReference.TryParse(text, out _));

    [Fact]
    public void Parse_throws_format_exception_with_input_in_message()
    {
        var ex = Assert.Throws<FormatException>(() => CellReference.Parse("A0"));
        Assert.Contains("A0", ex.Message);
    }

    [Theory]
    [InlineData(0, "A")]
    [InlineData(25, "Z")]
    [InlineData(26, "AA")]
    [InlineData(51, "AZ")]
    [InlineData(52, "BA")]
    [InlineData(701, "ZZ")]
    [InlineData(702, "AAA")]
    [InlineData(16_383, "XFD")]
    public void Column_names_use_bijective_base_26(int column, string expected) =>
        Assert.Equal(expected, CellReference.ColumnName(column));

    [Fact]
    public void Round_trips_every_column()
    {
        for (int c = 0; c < CellReference.MaxColumns; c++)
        {
            var text = CellReference.ColumnName(c) + "1";
            Assert.Equal(c, CellReference.Parse(text).Column);
        }
    }

    [Fact]
    public void Offset_respects_absolute_parts()
    {
        var r = CellReference.Parse("$A1").Offset(rows: 2, columns: 3);
        Assert.Equal("$A3", r.ToString());
    }

    [Fact]
    public void TryParse_does_not_allocate()
    {
        CellReference.TryParse("AB123", out _); // warm up (JIT)
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) CellReference.TryParse("AB123", out _);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void Range_is_normalised_and_enumerates_row_major()
    {
        Assert.True(CellRange.TryParse("B2:A1", out var range));
        Assert.Equal("A1:B2", range.Value.ToString());
        Assert.Equal(["A1", "B1", "A2", "B2"], range.Value.Cells().Select(c => c.ToString()));
    }
}
