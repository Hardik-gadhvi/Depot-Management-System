using Application.Common;
using System;
using System.Collections.Generic;

namespace Application.DTOs
{
    /// <summary>Which way the stock summary is sliced.</summary>
    public enum StockGrouping
    {
        Depot = 0,
        Category = 1
    }

    public class StockSummaryQuery
    {
        public StockGrouping GroupBy { get; set; }

        public Guid? DepotId { get; set; }
        public Guid? CategoryId { get; set; }
    }

    /// <summary>
    /// One depot's, or one category's, stock in five numbers.
    ///
    /// Counts of lines, never a sum of quantities. Parts are held in different
    /// units — a total of "1,240" across NOS, KG and litres is a number with no
    /// meaning, and printing one invites someone to act on it. There is no value
    /// column for the same reason: a part carries no price, only purchase order
    /// lines do, so any valuation here would be invented.
    /// </summary>
    public class StockSummaryRowDto
    {
        public Guid GroupId { get; set; }
        public string GroupName { get; set; } = null!;

        /// <summary>Depot/part combinations that exist at all.</summary>
        public int StockedLines { get; set; }

        public int InStock { get; set; }

        /// <summary>At or below the reorder level, where one is set.</summary>
        public int BelowReorder { get; set; }

        public int ZeroStock { get; set; }

        /// <summary>Should always be nil. Anything else is a posting error.</summary>
        public int NegativeStock { get; set; }
    }

    public class StockSummaryDto
    {
        public StockGrouping GroupBy { get; set; }

        public IReadOnlyList<StockSummaryRowDto> Rows { get; set; } =
            Array.Empty<StockSummaryRowDto>();

        /// <summary>
        /// Totalled by the server rather than by the client adding the rows up, so
        /// the figure cannot disagree with itself once the list is paged, filtered
        /// or exported.
        /// </summary>
        public StockSummaryRowDto Totals { get; set; } = new() { GroupName = "All" };
    }

    // -------------------------------------------------------------------------

    /// <summary>
    /// Not paged, so it cannot inherit <see cref="Application.Common.DateRangeRequest"/>
    /// — but it applies the same boundary rule through the same helper, so a bare
    /// date from a caller means the same thing here as on every list.
    /// </summary>
    public class ProcurementSummaryQuery
    {
        private DateTime? _fromDate;
        private DateTime? _toDate;

        /// <summary>Inclusive lower bound, taken as midnight UTC. Unset means from the beginning.</summary>
        public DateTime? FromDate
        {
            get => _fromDate;
            set => _fromDate = UtcDate.StartOfDay(value);
        }

        /// <summary>Inclusive upper bound. Compare against <see cref="ToDateExclusive"/>.</summary>
        public DateTime? ToDate
        {
            get => _toDate;
            set => _toDate = UtcDate.StartOfDay(value);
        }

        /// <summary>Strict upper bound, so the end date itself is included.</summary>
        public DateTime? ToDateExclusive => _toDate?.AddDays(1);

        public Guid? DepotId { get; set; }
    }

    public class StatusCountDto
    {
        public int StatusId { get; set; }
        public string StatusName { get; set; } = null!;
        public int Count { get; set; }
    }

    /// <summary>One depot's procurement activity over the period.</summary>
    public class DepotProcurementRowDto
    {
        public Guid DepotId { get; set; }
        public string DepotName { get; set; } = null!;

        public int Requests { get; set; }
        public int Orders { get; set; }
        public int Receipts { get; set; }

        /// <summary>Total ordered value. Money, so unlike quantities this does sum.</summary>
        public decimal OrderValue { get; set; }
    }

    public class ProcurementReportDto
    {
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }

        /// <summary>
        /// Every status appears, including the ones with no requests in it. A
        /// missing row and a zero read very differently on a report, and only one
        /// of them is what happened.
        /// </summary>
        public IReadOnlyList<StatusCountDto> RequestsByStatus { get; set; } =
            Array.Empty<StatusCountDto>();

        public int Requests { get; set; }
        public int Orders { get; set; }
        public int Receipts { get; set; }
        public decimal OrderValue { get; set; }

        public IReadOnlyList<DepotProcurementRowDto> ByDepot { get; set; } =
            Array.Empty<DepotProcurementRowDto>();
    }
}
