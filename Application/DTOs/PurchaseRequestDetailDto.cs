using System;
using System.Collections.Generic;

namespace Application.DTOs
{
    /// <summary>
    /// Everything the detail page shows.
    ///
    /// Replaces returning the EF entity directly, which exposed navigation
    /// properties, audit columns and whatever the ORM happened to have loaded —
    /// and made the response shape depend on the query rather than the contract.
    /// </summary>
    public class PurchaseRequestDetailDto
    {
        public Guid Id { get; set; }
        public string RequestNumber { get; set; } = null!;

        public int StatusId { get; set; }
        public string StatusName { get; set; } = null!;

        public Guid DepotId { get; set; }
        public string DepotName { get; set; } = null!;

        public Guid RequestedByUserId { get; set; }
        public string RequestedByUserName { get; set; } = null!;

        public string? RejectionReason { get; set; }

        /// <summary>Ordered, non-null events only — ready to render as a timeline.</summary>
        public List<WorkflowEventDto> Timeline { get; set; } = new();

        public List<PurchaseRequestItemDto> Items { get; set; } = new();

        /// <summary>
        /// Which transitions are legal right now, from the domain state machine.
        /// The UI enables buttons from this instead of reimplementing the rules.
        /// </summary>
        public List<string> AllowedTransitions { get; set; } = new();
    }

    public class PurchaseRequestItemDto
    {
        public Guid Id { get; set; }
        public Guid PartId { get; set; }
        public string PartCode { get; set; } = null!;
        public string PartName { get; set; } = null!;
        public string Unit { get; set; } = null!;
        public decimal Quantity { get; set; }
    }

    public class WorkflowEventDto
    {
        public string Label { get; set; } = null!;
        public DateTime OccurredAt { get; set; }
        public string? ByUserName { get; set; }
        public string? Note { get; set; }
    }

    /// <summary>A rejection must carry a reason; approval does not.</summary>
    public class RejectPurchaseRequestDto
    {
        public string Reason { get; set; } = null!;
    }
}
