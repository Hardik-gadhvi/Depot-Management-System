using System.Globalization;
using System.Text;

namespace Application.Common
{
    /// <summary>One column of a CSV export: a heading and how to read it off a row.</summary>
    public sealed record CsvColumn<T>(string Header, Func<T, string?> Value);

    /// <summary>
    /// Writes RFC 4180 CSV.
    ///
    /// Lives in Application rather than API because an export is an application
    /// output contract — what the report contains — and only the delivery of the
    /// bytes is transport. It also keeps the escaping unit-testable without
    /// standing up a controller.
    /// </summary>
    public static class CsvWriter
    {
        /// <summary>
        /// Leading characters that make a spreadsheet treat a cell as a formula.
        /// A cell beginning with one of these is a code-execution vector in Excel,
        /// LibreOffice and Sheets alike, whoever typed the data.
        /// </summary>
        private static readonly char[] FormulaTriggers = { '=', '+', '-', '@', '\t', '\r' };

        private const string LineEnding = "\r\n";

        public static string Write<T>(IEnumerable<T> rows, IReadOnlyList<CsvColumn<T>> columns)
        {
            var builder = new StringBuilder();

            builder.Append(string.Join(',', columns.Select(column => Escape(column.Header))));
            builder.Append(LineEnding);

            foreach (var row in rows)
            {
                builder.Append(string.Join(',', columns.Select(column => Escape(column.Value(row)))));
                builder.Append(LineEnding);
            }

            return builder.ToString();
        }

        /// <summary>
        /// Quotes and escapes one field, and defuses anything a spreadsheet would
        /// run as a formula.
        /// </summary>
        public static string Escape(string? value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var field = NeedsFormulaGuard(value) ? "'" + value : value;

            var mustQuote =
                field.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ||
                char.IsWhiteSpace(field[0]) ||
                char.IsWhiteSpace(field[^1]);

            // A quote inside a quoted field is written twice. Doing this before
            // wrapping is what stops a value containing '"' from terminating its
            // own field and shifting every column after it.
            return mustQuote
                ? '"' + field.Replace("\"", "\"\"") + '"'
                : field;
        }

        /// <summary>
        /// A number is left alone even when it starts with a trigger character.
        ///
        /// Guarding unconditionally would turn every negative quantity into
        /// <c>'-5</c> — text, not a number — in the one report where negative
        /// quantities are the point. Only values a spreadsheet would not read as a
        /// number are prefixed.
        /// </summary>
        private static bool NeedsFormulaGuard(string value)
        {
            if (Array.IndexOf(FormulaTriggers, value[0]) < 0)
            {
                return false;
            }

            return !decimal.TryParse(
                value, NumberStyles.Any, CultureInfo.InvariantCulture, out _);
        }
    }
}
