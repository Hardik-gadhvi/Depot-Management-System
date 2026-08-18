using Core.Enums;
using System;
using System.Collections.Generic;

namespace Core.Entities
{
    public class Tyre : BaseEntity
    {
        public string TyreNumber { get; set; } = null!;
        public string Size { get; set; } = null!;
        public string Category { get; set; } = null!;

        public DateTime WarrantyTill { get; set; }

        /// <summary>
        /// Where the tyre is held.
        ///
        /// Added because without it a tyre existed nowhere: it could not be
        /// scoped to a caller, and "how many spares does this depot have" — the
        /// question a tyre register exists to answer — had no answer.
        /// </summary>
        public Guid DepotId { get; set; }
        public Depot Depot { get; set; } = null!;

        public TyreStatus Status { get; set; }

        /// <summary>Every time this tyre went onto a vehicle, past and present.</summary>
        public ICollection<TyreInstallation> Installations { get; set; } = new List<TyreInstallation>();
    }
}
