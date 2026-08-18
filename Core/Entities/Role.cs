using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Entities
{
    public class Role : BaseEntity
    {
        public string Name { get; set; } = null!;

        public ICollection<UserOrganizationMapping> UserMappings { get; set; } = new List<UserOrganizationMapping>();
    }

}
