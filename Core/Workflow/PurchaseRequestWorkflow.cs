using Core.Enums;
using Core.Exceptions;

namespace Core.Workflow
{
    /// <summary>
    /// The purchase-request state machine.
    ///
    /// Lives in the domain because it is a business rule, not a persistence or
    /// transport concern, and it is the single authority on which moves are
    /// legal. Status is never assigned directly by a service — every change goes
    /// through <see cref="EnsureCanTransition"/> first, which is what stops an
    /// API request from setting an arbitrary status.
    ///
    ///     Draft ──submit──▶ Submitted ──approve──▶ Approved
    ///       │                   │
    ///       │                   └──reject───▶ Rejected
    ///       └──cancel──▶ Cancelled ◀──cancel──┘
    ///
    /// Approved, Rejected and Cancelled are terminal. A rejected request is not
    /// reopened — the depot raises a fresh one — which keeps the audit trail of
    /// any single request linear.
    /// </summary>
    public static class PurchaseRequestWorkflow
    {
        private static readonly IReadOnlyDictionary<PurchaseRequestStatus, PurchaseRequestStatus[]> Allowed =
            new Dictionary<PurchaseRequestStatus, PurchaseRequestStatus[]>
            {
                [PurchaseRequestStatus.Draft] = new[]
                {
                    PurchaseRequestStatus.Submitted,
                    PurchaseRequestStatus.Cancelled
                },
                [PurchaseRequestStatus.Submitted] = new[]
                {
                    PurchaseRequestStatus.Approved,
                    PurchaseRequestStatus.Rejected,
                    PurchaseRequestStatus.Cancelled
                },
                [PurchaseRequestStatus.Approved] = Array.Empty<PurchaseRequestStatus>(),
                [PurchaseRequestStatus.Rejected] = Array.Empty<PurchaseRequestStatus>(),
                [PurchaseRequestStatus.Cancelled] = Array.Empty<PurchaseRequestStatus>()
            };

        public static IReadOnlyList<PurchaseRequestStatus> AllowedFrom(PurchaseRequestStatus status) =>
            Allowed.TryGetValue(status, out var next) ? next : Array.Empty<PurchaseRequestStatus>();

        public static bool CanTransition(PurchaseRequestStatus from, PurchaseRequestStatus to) =>
            AllowedFrom(from).Contains(to);

        public static bool IsTerminal(PurchaseRequestStatus status) => AllowedFrom(status).Count == 0;

        /// <summary>Only a request that has been approved may be turned into an order.</summary>
        public static bool CanRaisePurchaseOrder(PurchaseRequestStatus status) =>
            status == PurchaseRequestStatus.Approved;

        /// <summary>
        /// Throws a <see cref="BusinessRuleException"/> describing the illegal move
        /// and what would have been valid, so the caller learns why rather than
        /// just that it failed.
        /// </summary>
        public static void EnsureCanTransition(
            PurchaseRequestStatus from,
            PurchaseRequestStatus to,
            string requestNumber)
        {
            if (CanTransition(from, to))
            {
                return;
            }

            var allowed = AllowedFrom(from);

            var detail = allowed.Count == 0
                ? $"{requestNumber} is {from}, which is final."
                : $"{requestNumber} is {from}; it can only move to {string.Join(" or ", allowed)}.";

            throw new BusinessRuleException(
                $"This request cannot be moved from {from} to {to}.",
                new[] { detail });
        }
    }
}
