using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class CreatePurchaseRequestItemDto
    {
        public Guid PartId { get; set; }
        public decimal Quantity { get; set; }
    }

}
