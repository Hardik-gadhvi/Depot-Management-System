using Application.Common;
using Application.DTOs;
using System.Globalization;

namespace API.Reports
{
    /// <summary>
    /// The shape of the stock CSV: which columns, in which order, formatted how.
    ///
    /// Presentation, so it lives in API rather than with the query that produced
    /// the rows. Keeping it out of the controller keeps the action to "fetch,
    /// format, return" and means the column list can be read without wading
    /// through routing attributes.
    /// </summary>
    public static class StockExport
    {
        public static readonly IReadOnlyList<CsvColumn<StockBalanceDto>> Columns = new[]
        {
            new CsvColumn<StockBalanceDto>("Depot", row => row.DepotName),
            new CsvColumn<StockBalanceDto>("Part code", row => row.PartCode),
            new CsvColumn<StockBalanceDto>("Part name", row => row.PartName),
            new CsvColumn<StockBalanceDto>("Category", row => row.CategoryName),
            new CsvColumn<StockBalanceDto>("Unit", row => row.Unit),
            new CsvColumn<StockBalanceDto>("Available", row => Number(row.AvailableQuantity)),
            new CsvColumn<StockBalanceDto>("Reorder level", row => Number(row.ReorderLevel)),

            // Written out rather than left to a spreadsheet formula: the file is
            // usually forwarded to someone who will read it, not recalculate it.
            new CsvColumn<StockBalanceDto>("Shortfall", row => Number(Shortfall(row)))
        };

        /// <summary>Names the file after what it contains, so a downloads folder stays readable.</summary>
        public static string FileName(StockQuery query)
        {
            var subject = query.Status == StockStatusFilter.BelowReorder ? "low-stock" : "stock";

            return $"{subject}-{DateTime.UtcNow:yyyy-MM-dd}.csv";
        }

        /// <summary>
        /// How much is needed to reach the reorder level. Never negative: a part
        /// at or above its level is not short by a negative amount, it is simply
        /// not short.
        /// </summary>
        private static decimal Shortfall(StockBalanceDto row) =>
            row.ReorderLevel <= 0 ? 0 : Math.Max(0, row.ReorderLevel - row.AvailableQuantity);

        // Invariant culture and no thousands separator: this is data for a machine
        // to parse, and a comma inside a number would need quoting to survive.
        private static string Number(decimal value) =>
            value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
