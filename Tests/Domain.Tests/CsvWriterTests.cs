using Application.Common;
using FluentAssertions;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// CSV is deceptively easy to get wrong, and every mistake is silent: a stray
/// quote shifts every column after it, and a leading '=' turns a data file into
/// something a spreadsheet will execute.
/// </summary>
public class CsvWriterTests
{
    private sealed record Row(string Text, decimal Number);

    private static readonly IReadOnlyList<CsvColumn<Row>> Columns = new[]
    {
        new CsvColumn<Row>("Text", r => r.Text),
        new CsvColumn<Row>("Number", r => r.Number.ToString("0.##"))
    };

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("", "")]
    [InlineData("has,comma", "\"has,comma\"")]
    [InlineData("has\"quote", "\"has\"\"quote\"")]
    [InlineData("has\nnewline", "\"has\nnewline\"")]
    [InlineData(" leading space", "\" leading space\"")]
    [InlineData("trailing space ", "\"trailing space \"")]
    public void Fields_are_quoted_only_when_they_have_to_be(string input, string expected)
    {
        CsvWriter.Escape(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("=1+1")]
    [InlineData("@SUM(A1)")]
    [InlineData("+44 20 7946 0000")]
    [InlineData("-- not a number")]
    public void Anything_a_spreadsheet_would_run_is_defused(string input)
    {
        CsvWriter.Escape(input).TrimStart('"').Should().StartWith("'");
    }

    [Theory]
    [InlineData("-5")]
    [InlineData("-12.5")]
    [InlineData("+7")]
    public void Numbers_are_left_alone_even_when_they_start_with_a_trigger(string input)
    {
        // Guarding these would turn every negative quantity into text in the one
        // report where negative quantities are the point.
        CsvWriter.Escape(input).Should().Be(input);
    }

    [Fact]
    public void A_header_row_is_written_even_when_there_are_no_rows()
    {
        // An empty file and an empty result look identical otherwise, and the
        // person who opened it cannot tell which they got.
        CsvWriter.Write(Array.Empty<Row>(), Columns).Should().Be("Text,Number\r\n");
    }

    [Fact]
    public void Rows_are_written_in_order_with_crlf_endings()
    {
        var csv = CsvWriter.Write(
            new[] { new Row("first", 1), new Row("second", -2.5m) },
            Columns);

        csv.Should().Be("Text,Number\r\nfirst,1\r\nsecond,-2.5\r\n");
    }

    [Fact]
    public void A_quote_inside_a_field_cannot_shift_the_columns_after_it()
    {
        var csv = CsvWriter.Write(new[] { new Row("a\"b,c", 1) }, Columns);

        // One quoted field, then the number — not three fields.
        csv.Should().Be("Text,Number\r\n\"a\"\"b,c\",1\r\n");
    }
}
