using System;
using System.Collections.Generic;

namespace Application.DTOs
{
    /// <summary>
    /// Everything the dashboard renders, in one round trip.
    ///
    /// Deliberately a single endpoint rather than eight: the dashboard is one
    /// screen, and eight parallel requests would each pay the auth and connection
    /// cost to answer a question that is really one query plan.
    /// </summary>
    public class DashboardSummaryDto
    {
        public ProcurementSummaryDto Procurement { get; set; } = new();
        public InventorySummaryDto Inventory { get; set; } = new();
        public List<PurchaseRequestResponseDto> RecentRequests { get; set; } = new();
        public List<StockBalanceDto> StockAlerts { get; set; } = new();
    }

    public class ProcurementSummaryDto
    {
        public int Draft { get; set; }

        /// <summary>Awaiting a division decision — the number that needs action.</summary>
        public int AwaitingApproval { get; set; }

        public int Approved { get; set; }

        /// <summary>Approved requests with no purchase order raised yet.</summary>
        public int ReadyToOrder { get; set; }

        public int PurchaseOrders { get; set; }
        public int ReceiptsThisWeek { get; set; }
    }

    public class InventorySummaryDto
    {
        public int TotalParts { get; set; }
        public int StockedLines { get; set; }

        /// <summary>At or below reorder level, where a level has been set.</summary>
        public int LowStock { get; set; }

        public int ZeroStock { get; set; }

        /// <summary>Should always be zero. Anything else is a posting anomaly.</summary>
        public int NegativeStock { get; set; }
    }
}
