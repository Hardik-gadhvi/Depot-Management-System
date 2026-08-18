namespace Application.Common
{
    /// <summary>
    /// Base for every list query. Bound from the query string, so the values are
    /// caller-controlled and clamped rather than trusted — an unbounded page size
    /// is a denial-of-service waiting to happen.
    /// </summary>
    public class PageRequest
    {
        public const int MaxPageSize = 100;
        public const int DefaultPageSize = 20;

        private int _pageNumber = 1;
        private int _pageSize = DefaultPageSize;

        public int PageNumber
        {
            get => _pageNumber;
            set => _pageNumber = value < 1 ? 1 : value;
        }

        public int PageSize
        {
            get => _pageSize;
            set => _pageSize = value switch
            {
                < 1 => DefaultPageSize,
                > MaxPageSize => MaxPageSize,
                _ => value
            };
        }

        /// <summary>Free-text search. Meaning is defined per specification.</summary>
        public string? Search { get; set; }

        /// <summary>Property to sort by. Specifications map this to a known column.</summary>
        public string? SortBy { get; set; }

        public bool SortDescending { get; set; }

        public int Skip => (PageNumber - 1) * PageSize;

        public string? NormalizedSearch =>
            string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
    }
}
