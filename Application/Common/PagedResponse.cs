namespace Application.Common
{
    /// <summary>
    /// Server-side pagination contract. Every list endpoint that can grow unbounded
    /// returns this rather than a bare array.
    /// </summary>
    public class PagedResponse<T>
    {
        public PagedResponse(IReadOnlyList<T> items, int pageNumber, int pageSize, int totalCount)
        {
            Items = items;
            PageNumber = pageNumber;
            PageSize = pageSize;
            TotalCount = totalCount;
        }

        public IReadOnlyList<T> Items { get; }
        public int PageNumber { get; }
        public int PageSize { get; }
        public int TotalCount { get; }

        public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
        public bool HasPreviousPage => PageNumber > 1;
        public bool HasNextPage => PageNumber < TotalPages;

        public static PagedResponse<T> Empty(int pageNumber, int pageSize) =>
            new(Array.Empty<T>(), pageNumber, pageSize, 0);
    }
}
