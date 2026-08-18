namespace Core.Enums
{
    /// <summary>
    /// Where a tyre is in its life.
    ///
    /// Persisted as an int, so the numbers are fixed — a unit test pins them, the
    /// same way <see cref="PurchaseRequestStatus"/> is pinned.
    ///
    ///     InStock ──fit──▶ Fitted ──remove──▶ InStock
    ///        │                 │
    ///        └──scrap──▶ Scrapped ◀──scrap───┘
    ///
    /// Scrapped is terminal: a tyre that has been disposed of does not come back,
    /// and keeping the row is what preserves the history of what it was fitted to.
    /// </summary>
    public enum TyreStatus
    {
        InStock = 1,
        Fitted = 2,
        Scrapped = 3
    }
}
