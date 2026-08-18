using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class CreatePurchaseOrderDto
    {
        public Guid PurchaseRequestId { get; set; }
        public List<CreatePurchaseOrderItemDto> Items { get; set; } = new();
    }

}
