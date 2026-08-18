using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Entities
{
    public class StockLedger : BaseEntity
    {
        public Guid DepotId { get; set; }
        public Depot Depot { get; set; } = null!;

        public Guid PartId { get; set; }
        public Part Part { get; set; } = null!;

        public decimal AvailableQuantity { get; set; }
    }

}
