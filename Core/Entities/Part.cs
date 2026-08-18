
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Entities
{
    public class Part : BaseEntity
    {
        public string PartCode { get; set; } = null!;
        public string PartName { get; set; } = null!;
        public string Unit { get; set; } = null!;

        /// <summary>
        /// Balance at or below which the part should be reordered. Zero means
        /// "not tracked", so the low-stock report only surfaces parts somebody
        /// has actually set a level for rather than every part with no stock.
        /// </summary>
        public decimal ReorderLevel { get; set; }

        public Guid CategoryId { get; set; }
        public PartCategory Category { get; set; } = null!;

        public ICollection<PurchaseRequestItem> PurchaseRequestItems { get; set; } = new List<PurchaseRequestItem>();
        public ICollection<PurchaseOrderItem> PurchaseOrderItems { get; set; } = new List<PurchaseOrderItem>();
        public ICollection<GoodsReceiptItem> GoodsReceiptItems { get; set; } = new List<GoodsReceiptItem>();
        public ICollection<StockLedger> StockLedgers { get; set; } = new List<StockLedger>();
    }

}
