using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Entities
{
    public class PartCategory : BaseEntity
    {
        public string Name { get; set; } = null!;

        public Guid? ParentCategoryId { get; set; }
        public PartCategory ParentCategory { get; set; } = null!;

        public ICollection<PartCategory> ChildCategories { get; set; } = new List<PartCategory>();
        public ICollection<Part> Parts { get; set; } = new List<Part>();
    }

}
