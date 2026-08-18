namespace Core.Enums
{
    /// <summary>
    /// Lifecycle of a purchase request.
    ///
    /// Renumbered in the AddPurchaseRequestWorkflow migration, which shifts the
    /// stored values accordingly. The old <c>Pending</c> is now <c>Submitted</c>:
    /// it always meant "raised and awaiting a decision", and naming it for the
    /// action that produced it makes the transition table readable.
    /// </summary>
    public enum PurchaseRequestStatus
    {
        /// <summary>Being prepared. Editable, and visible only to the raising depot.</summary>
        Draft = 1,

        /// <summary>Sent to the division for a decision.</summary>
        Submitted = 2,

        /// <summary>Approved. A purchase order may now be raised against it.</summary>
        Approved = 3,

        /// <summary>Declined, with a reason. Terminal — a revision is raised as a new request.</summary>
        Rejected = 4,

        /// <summary>Withdrawn by the depot before a decision. Terminal.</summary>
        Cancelled = 5
    }
}
