using Application.Common;
using Core.Enums;

namespace Application.DTOs
{
    /// <summary>Filters for the parts catalogue. Search matches code or name.</summary>
    public class PartQuery : PageRequest
    {
        public Guid? CategoryId { get; set; }
    }

    /// <summary>
    /// Filters for the user administration list. Search matches user name or email.
    ///
    /// Unlike the other list queries this one does not filter to active rows by
    /// default: an administrator's first job is often to find the account someone
    /// disabled, so deactivated users must be reachable.
    /// </summary>
    public class UserQuery : PageRequest
    {
        public Guid? RoleId { get; set; }
        public Guid? DivisionId { get; set; }
        public Guid? DepotId { get; set; }
        public bool? IsActive { get; set; }
    }

    /// <summary>Filters for the purchase-request worklist.</summary>
    public class PurchaseRequestQuery : DateRangeRequest
    {
        public Guid? DepotId { get; set; }
        public PurchaseRequestStatus? Status { get; set; }
    }

    public class PurchaseOrderQuery : DateRangeRequest
    {
    }

    /// <summary>Filters for the goods receipt list.</summary>
    public class GoodsReceiptQuery : DateRangeRequest
    {
        public Guid? DepotId { get; set; }
        public Guid? PurchaseOrderId { get; set; }
    }

    /// <summary>Filters for the stock overview.</summary>
    public class StockQuery : PageRequest
    {
        public Guid? DepotId { get; set; }
        public Guid? CategoryId { get; set; }

        /// <summary>Restricts to rows needing attention.</summary>
        public StockStatusFilter? Status { get; set; }
    }

    /// <summary>Filters for the stock ledger (movement history).</summary>
    public class StockLedgerQuery : DateRangeRequest
    {
        public Guid? DepotId { get; set; }
        public Guid? PartId { get; set; }

        /// <summary>GRN, ISSUE or ADJUSTMENT. Matched by name.</summary>
        public TransactionType? TransactionType { get; set; }
    }

    public enum StockStatusFilter
    {
        All = 0,
        InStock = 1,
        Zero = 2,
        Negative = 3,

        /// <summary>
        /// At or below the part's reorder level — what needs buying.
        ///
        /// Deliberately wider than the dashboard's "low stock" tile, which counts
        /// only the band above zero because it sits beside separate Zero and
        /// Negative tiles. A buyer working from this list does not care which band
        /// a part is in, only that it must be reordered, so out-of-stock lines are
        /// included rather than hidden in a different number.
        ///
        /// Parts with no reorder level are excluded: zero means "not tracked",
        /// not "everything is low".
        /// </summary>
        BelowReorder = 4
    }
}
