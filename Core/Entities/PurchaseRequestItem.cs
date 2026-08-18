using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Entities
{
    public class PurchaseRequestItem : BaseEntity
    {
        public Guid PurchaseRequestId { get; set; }
        public PurchaseRequest PurchaseRequest { get; set; } = null!;

        public Guid PartId { get; set; }
        public Part Part { get; set; } = null!;

        public decimal Quantity { get; set; }
    }

}
