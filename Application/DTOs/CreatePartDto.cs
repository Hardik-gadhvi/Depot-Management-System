using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class CreatePartDto
    {
        public string PartCode { get; set; } = null!;
        public string PartName { get; set; } = null!;
        public string Unit { get; set; } = null!;
        public Guid CategoryId { get; set; }

        /// <summary>Balance at or below which the part is reordered. Zero = not tracked.</summary>
        public decimal ReorderLevel { get; set; }
    }
}
