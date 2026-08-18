using System;

namespace Application.DTOs
{
    public class PurchaseRequestResponseDto
    {
        public Guid Id { get; set; }
        public string RequestNumber { get; set; } = null!;

        /// <summary>Numeric enum value, for the client to branch on.</summary>
        public int StatusId { get; set; }

        /// <summary>Human-readable status, for display.</summary>
        public string StatusName { get; set; } = null!;

        public Guid DepotId { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
