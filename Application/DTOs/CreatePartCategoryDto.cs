using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Application.DTOs
{
    public class CreatePartCategoryDto
    {
        public string Name { get; set; } = null!;
        public Guid? ParentCategoryId { get; set; }
    }
}
