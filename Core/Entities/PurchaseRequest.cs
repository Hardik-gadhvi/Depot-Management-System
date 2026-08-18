using Core.Enums;
using System;
using System.Collections.Generic;

namespace Core.Entities
{
    public class PurchaseRequest : BaseEntity
    {
        public string RequestNumber { get; set; } = null!;

        public Guid DepotId { get; set; }
        public Depot Depot { get; set; } = null!;

        public Guid RequestedByUserId { get; set; }
        public User RequestedByUser { get; set; } = null!;

        public PurchaseRequestStatus Status { get; set; }

        // --- Workflow audit -------------------------------------------------
        // One timestamp per transition rather than a separate history table:
        // every state is reachable exactly once, so these columns capture the
        // whole timeline without the join. If the workflow ever gains a loop
        // (resubmit after rejection), this becomes a history table instead.

        public DateTime? SubmittedAt { get; set; }
        public Guid? SubmittedByUserId { get; set; }

        public DateTime? ApprovedAt { get; set; }
        public Guid? ApprovedByUserId { get; set; }
        public User? ApprovedByUser { get; set; }

        public DateTime? RejectedAt { get; set; }
        public Guid? RejectedByUserId { get; set; }

        /// <summary>Required when rejecting — a decision without a reason is not auditable.</summary>
        public string? RejectionReason { get; set; }

        public DateTime? CancelledAt { get; set; }
        public Guid? CancelledByUserId { get; set; }

        public ICollection<PurchaseRequestItem> Items { get; set; } = new List<PurchaseRequestItem>();
    }
}
