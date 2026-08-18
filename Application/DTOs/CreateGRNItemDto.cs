using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class CreateGRNItemDto
    {
        public Guid PartId { get; set; }
        public decimal ReceivedQuantity { get; set; }
    }

}
