using System;
using System.Collections.Generic;

namespace Core.Entities
{
    public class GoodsReceiptNote : BaseEntity
    {
        public string GrnNumber { get; set; } = null!;

        public Guid PurchaseOrderId { get; set; }
        public PurchaseOrder PurchaseOrder { get; set; } = null!;

        /// <summary>
        /// Where the goods were received.
        ///
        /// Previously this only existed on the request DTO, so stock was posted to
        /// a depot that the GRN row itself did not record — the receipt could not
        /// be audited back to a location.
        /// </summary>
        public Guid DepotId { get; set; }
        public Depot Depot { get; set; } = null!;

        public DateTime ReceivedDate { get; set; }

        /// <summary>
        /// Caller-supplied key that makes a retry safe. A repeat with the same key
        /// returns the original receipt instead of posting the stock a second time.
        /// Null for callers that do not opt in.
        /// </summary>
        public string? IdempotencyKey { get; set; }

        public ICollection<GoodsReceiptItem> Items { get; set; } = new List<GoodsReceiptItem>();
    }
}
