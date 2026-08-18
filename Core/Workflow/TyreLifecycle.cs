using Core.Enums;
using Core.Exceptions;

namespace Core.Workflow
{
    /// <summary>
    /// What may happen to a tyre, and when.
    ///
    /// Lives beside <see cref="PurchaseRequestWorkflow"/> for the same reason: it
    /// is a business rule, not persistence or transport, and it is the single
    /// authority on which moves are legal. Status is never assigned directly by a
    /// service — every change goes through one of these first, which is what stops
    /// a request putting a tyre into a state it cannot be in.
    ///
    ///     InStock ──fit──▶ Fitted ──remove──▶ InStock
    ///        │                 │
    ///        └──scrap──▶ Scrapped ◀──scrap───┘
    ///
    /// Scrapped is terminal. A tyre that has been disposed of does not come back,
    /// and the row is kept so the vehicles it was fitted to still have a history.
    /// </summary>
    public static class TyreLifecycle
    {
        public static bool CanFit(TyreStatus status) => status == TyreStatus.InStock;

        public static bool CanRemove(TyreStatus status) => status == TyreStatus.Fitted;

        /// <summary>A tyre may be scrapped from stock or straight off a vehicle.</summary>
        public static bool CanScrap(TyreStatus status) => status != TyreStatus.Scrapped;

        public static void EnsureCanFit(TyreStatus status, string tyreNumber)
        {
            if (CanFit(status))
            {
                return;
            }

            throw new BusinessRuleException(
                $"Tyre {tyreNumber} cannot be fitted.",
                new[]
                {
                    status == TyreStatus.Fitted
                        ? $"{tyreNumber} is already on a vehicle. Remove it first."
                        : $"{tyreNumber} has been scrapped, which is final."
                });
        }

        public static void EnsureCanRemove(TyreStatus status, string tyreNumber)
        {
            if (CanRemove(status))
            {
                return;
            }

            throw new BusinessRuleException(
                $"Tyre {tyreNumber} is not on a vehicle.",
                new[] { $"{tyreNumber} is {status}, so there is nothing to remove it from." });
        }

        public static void EnsureCanScrap(TyreStatus status, string tyreNumber)
        {
            if (CanScrap(status))
            {
                return;
            }

            throw new BusinessRuleException(
                $"Tyre {tyreNumber} has already been scrapped.",
                new[] { "Scrapping is final; the tyre cannot be scrapped twice." });
        }
    }
}
