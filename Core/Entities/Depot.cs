using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Entities
{
    public class Depot : BaseEntity
    {
        public string Code { get; set; } = null!;
        public string Name { get; set; } = null!;

        public Guid DivisionId { get; set; }
        public Division Division { get; set; } = null!;

        public ICollection<UserOrganizationMapping> UserMappings { get; set; } = new List<UserOrganizationMapping>();
        public ICollection<StockLedger> StockLedgers { get; set; } = new List<StockLedger>();
    }

}
