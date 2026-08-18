using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class PartResponseDto
    {
        public Guid Id { get; set; }
        public string PartCode { get; set; } = null!;
        public string PartName { get; set; } = null!;
        public string Unit { get; set; } = null!;
        public Guid CategoryId { get; set; }
        public decimal ReorderLevel { get; set; }
    }

}
