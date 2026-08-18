using Application.Common;
using Application.DTOs;
using System.Globalization;

namespace API.Reports
{
    /// <summary>
    /// The stock summary as CSV: the same rows the screen shows, with the totals
    /// line appended so the file stands on its own once it leaves the app.
    /// </summary>
    public static class StockSummaryExport
    {
        public static IReadOnlyList<CsvColumn<StockSummaryRowDto>> Columns(StockGrouping grouping) =>
            new[]
            {
                new CsvColumn<StockSummaryRowDto>(
                    grouping == StockGrouping.Category ? "Category" : "Depot",
                    row => row.GroupName),
                new CsvColumn<StockSummaryRowDto>("Stocked lines", row => Count(row.StockedLines)),
                new CsvColumn<StockSummaryRowDto>("In stock", row => Count(row.InStock)),
                new CsvColumn<StockSummaryRowDto>("Below reorder", row => Count(row.BelowReorder)),
                new CsvColumn<StockSummaryRowDto>("Zero", row => Count(row.ZeroStock)),
                new CsvColumn<StockSummaryRowDto>("Negative", row => Count(row.NegativeStock))
            };

        public static string Write(StockSummaryDto report)
        {
            var rows = report.Rows.Append(report.Totals);

            return CsvWriter.Write(rows, Columns(report.GroupBy));
        }

        public static string FileName(StockGrouping grouping)
        {
            var subject = grouping == StockGrouping.Category ? "category" : "depot";

            return $"stock-by-{subject}-{DateTime.UtcNow:yyyy-MM-dd}.csv";
        }

        private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The procurement report as CSV.
    ///
    /// Only the per-depot table is written. The headline figures are that table
    /// totalled, and a file that mixes a summary block with a data table is one a
    /// spreadsheet cannot sort or pivot without editing it first.
    /// </summary>
    public static class ProcurementExport
    {
        public static readonly IReadOnlyList<CsvColumn<DepotProcurementRowDto>> Columns = new[]
        {
            new CsvColumn<DepotProcurementRowDto>("Depot", row => row.DepotName),
            new CsvColumn<DepotProcurementRowDto>("Requests", row => Count(row.Requests)),
            new CsvColumn<DepotProcurementRowDto>("Orders", row => Count(row.Orders)),
            new CsvColumn<DepotProcurementRowDto>("Order value", row => Money(row.OrderValue)),
            new CsvColumn<DepotProcurementRowDto>("Receipts", row => Count(row.Receipts))
        };

        public static string Write(ProcurementReportDto report) =>
            CsvWriter.Write(report.ByDepot, Columns);

        public static string FileName(ProcurementSummaryQuery query)
        {
            var from = query.FromDate?.ToString("yyyy-MM-dd") ?? "start";
            var to = query.ToDate?.ToString("yyyy-MM-dd") ?? DateTime.UtcNow.ToString("yyyy-MM-dd");

            return $"procurement-{from}-to-{to}.csv";
        }

        private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);

        // Two decimal places always, invariant, no thousands separator: this is a
        // number for a spreadsheet to parse, not for a person to read.
        private static string Money(decimal value) =>
            value.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
