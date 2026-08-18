using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Entities
{
    public class Division : BaseEntity
    {
        public string Code { get; set; } = null!;
        public string Name { get; set; } = null!;

        public ICollection<Depot> Depots { get; set; } = new List<Depot>();
        public ICollection<UserOrganizationMapping> UserMappings { get; set; } = new List<UserOrganizationMapping>();

    }
}
