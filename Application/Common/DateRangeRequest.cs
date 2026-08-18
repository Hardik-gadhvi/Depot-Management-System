namespace Application.Common
{
    /// <summary>
    /// A paged list filtered by a date range.
    ///
    /// Both bounds are inclusive *dates* as far as the caller is concerned, and
    /// both are normalised to UTC on the way in — for the same reason
    /// <see cref="PageRequest"/> clamps its page size in the setter: the values are
    /// caller-controlled, so they are pinned rather than trusted.
    /// </summary>
    public abstract class DateRangeRequest : PageRequest
    {
        private DateTime? _fromDate;
        private DateTime? _toDate;

        /// <summary>Inclusive lower bound, taken as midnight UTC on that day.</summary>
        public DateTime? FromDate
        {
            get => _fromDate;
            set => _fromDate = UtcDate.StartOfDay(value);
        }

        /// <summary>Inclusive upper bound. Compare against <see cref="ToDateExclusive"/>.</summary>
        public DateTime? ToDate
        {
            get => _toDate;
            set => _toDate = UtcDate.StartOfDay(value);
        }

        /// <summary>
        /// The upper bound as a strict less-than, so a document timed 14:30 on the
        /// end date falls inside the range.
        ///
        /// Exposed as a property rather than left to each specification to work
        /// out: the same <c>.AddDays(1)</c> was written in four places, and one of
        /// them getting it wrong would silently drop a day's worth of rows.
        /// </summary>
        public DateTime? ToDateExclusive => _toDate?.AddDays(1);
    }
}
