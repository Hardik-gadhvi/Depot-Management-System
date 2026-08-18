using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Core.Entities
{
    public class HistoryBaseEntity : BaseEntity
    {
        public DateTime ActionDate { get; set; }
        public Guid ActionByUserId { get; set; }
    }
}
