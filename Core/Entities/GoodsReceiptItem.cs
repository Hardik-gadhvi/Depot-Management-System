using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Entities
{
    public class GoodsReceiptItem : BaseEntity
    {
        public Guid GoodsReceiptNoteId { get; set; }
        public GoodsReceiptNote GoodsReceiptNote { get; set; } = null!;

        public Guid PartId { get; set; }
        public Part Part { get; set; } = null!;

        public decimal ReceivedQuantity { get; set; }
    }

}
