using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Entities
{
    public class UserOrganizationMapping : BaseEntity
    {
        public Guid UserId { get; set; }
        public User User { get; set; } = null!;

        public Guid RoleId { get; set; }
        public Role Role { get; set; } = null!;

        public Guid? DivisionId { get; set; }
        public Division Division { get; set; } = null!;

        public Guid? DepotId { get; set; }
        public Depot Depot { get; set; } = null!;
    }

}
