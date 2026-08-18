using System;
using System.Collections.Generic;

namespace Application.DTOs
{
    /// <summary>
    /// Everything the purchase order detail page shows.
    ///
    /// Replaces returning the EF entity, which leaked navigation properties and
    /// made the response shape depend on whatever the query happened to Include.
    /// </summary>
    public class PurchaseOrderDetailDto
    {
        public Guid Id { get; set; }
        public string OrderNumber { get; set; } = null!;
        public DateTime CreatedAt { get; set; }

        public Guid PurchaseRequestId { get; set; }
        public string PurchaseRequestNumber { get; set; } = null!;

        public Guid DepotId { get; set; }
        public string DepotName { get; set; } = null!;

        public decimal SubTotal { get; set; }
        public decimal GstAmount { get; set; }
        public decimal TotalAmount { get; set; }

        /// <summary>
        /// True once every line has been received in full. Drives whether the
        /// "Receive goods" action is offered at all.
        /// </summary>
        public bool IsFullyReceived { get; set; }

        public List<PurchaseOrderLineDto> Items { get; set; } = new();
        public List<GoodsReceiptSummaryDto> Receipts { get; set; } = new();
    }

    public class PurchaseOrderLineDto
    {
        public Guid Id { get; set; }
        public Guid PartId { get; set; }
        public string PartCode { get; set; } = null!;
        public string PartName { get; set; } = null!;
        public string Unit { get; set; } = null!;

        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal GstPercent { get; set; }
        public decimal LineTotal { get; set; }

        /// <summary>Cumulative across every receipt against this order.</summary>
        public decimal ReceivedQuantity { get; set; }

        /// <summary>What may still be received. Never negative.</summary>
        public decimal OutstandingQuantity { get; set; }
    }

    public class GoodsReceiptSummaryDto
    {
        public Guid Id { get; set; }
        public string GrnNumber { get; set; } = null!;
        public DateTime ReceivedDate { get; set; }

        public Guid PurchaseOrderId { get; set; }
        public string PurchaseOrderNumber { get; set; } = null!;

        public Guid DepotId { get; set; }
        public string DepotName { get; set; } = null!;

        public int LineCount { get; set; }
        public decimal TotalQuantity { get; set; }
    }

    public class GoodsReceiptDetailDto
    {
        public Guid Id { get; set; }
        public string GrnNumber { get; set; } = null!;
        public DateTime ReceivedDate { get; set; }

        public Guid PurchaseOrderId { get; set; }
        public string PurchaseOrderNumber { get; set; } = null!;

        public Guid DepotId { get; set; }
        public string DepotName { get; set; } = null!;

        public string ReceivedByUserName { get; set; } = null!;

        public List<GoodsReceiptLineDto> Items { get; set; } = new();
    }

    public class GoodsReceiptLineDto
    {
        public Guid Id { get; set; }
        public Guid PartId { get; set; }
        public string PartCode { get; set; } = null!;
        public string PartName { get; set; } = null!;
        public string Unit { get; set; } = null!;
        public decimal ReceivedQuantity { get; set; }
    }
}
