namespace Application.Common
{
    /// <summary>
    /// Turns a caller-supplied date into a UTC instant.
    ///
    /// A date arriving on a query string carries no timezone, so the model binder
    /// produces <see cref="DateTimeKind.Unspecified"/>. Npgsql refuses to write
    /// that to a <c>timestamp with time zone</c> column — rightly, since it cannot
    /// know what instant "2026-07-19" means — and the request fails with a message
    /// about DateTime Kinds that reads like an internal error to whoever hit it.
    ///
    /// This system stores every timestamp in UTC (<c>DateTime.UtcNow</c>
    /// throughout), so the boundary rule is simply: a bare date from a caller is a
    /// UTC date. Stated here once rather than at each of the five places that
    /// filter by one.
    /// </summary>
    public static class UtcDate
    {
        /// <summary>
        /// Midnight UTC on the given day. The time part is discarded: these are
        /// day bounds, and a caller who sends 14:30 means that day, not that
        /// moment.
        /// </summary>
        public static DateTime? StartOfDay(DateTime? value)
        {
            if (!value.HasValue)
            {
                return null;
            }

            return DateTime.SpecifyKind(value.Value.Date, DateTimeKind.Utc);
        }

        /// <summary>Non-nullable overload, for a date that is required.</summary>
        public static DateTime StartOfDay(DateTime value) =>
            DateTime.SpecifyKind(value.Date, DateTimeKind.Utc);

        /// <summary>
        /// Pins an *instant* to UTC, keeping its time.
        ///
        /// Distinct from <see cref="StartOfDay(DateTime?)"/> on purpose. A bound
        /// like "to 19 July" is a day and its time is meaningless, so it is
        /// floored. A moment like "fitted at" is a point in time, and flooring it
        /// would throw away when the work actually happened.
        ///
        /// Local is converted rather than relabelled — it carries a real offset,
        /// so the instant it names is knowable. Unspecified has no offset to honour
        /// and is read as UTC, matching how this system stores every timestamp.
        /// </summary>
        public static DateTime AsUtc(DateTime value) => value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

        public static DateTime? AsUtc(DateTime? value) =>
            value.HasValue ? AsUtc(value.Value) : null;
    }
}
