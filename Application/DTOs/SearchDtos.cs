using System;
using System.Collections.Generic;

namespace Application.DTOs
{
    /// <summary>
    /// What kind of thing a hit is.
    ///
    /// The client turns this into a route. The server deliberately does not
    /// return a URL: it would be asserting the shape of a client it has no other
    /// knowledge of, and the two would drift the first time a route changed.
    /// </summary>
    public enum SearchHitType
    {
        Part = 1,
        PurchaseRequest = 2,
        PurchaseOrder = 3,
        GoodsReceipt = 4,
        Tyre = 5
    }

    public class SearchHitDto
    {
        public SearchHitType Type { get; set; }
        public string TypeName { get; set; } = null!;

        public Guid Id { get; set; }

        /// <summary>What the user searched for — a code or a document number.</summary>
        public string Title { get; set; } = null!;

        /// <summary>Enough context to tell two similar hits apart.</summary>
        public string? Subtitle { get; set; }
    }

    public class SearchGroupDto
    {
        public SearchHitType Type { get; set; }

        /// <summary>Plural, for the group heading.</summary>
        public string Label { get; set; } = null!;

        public IReadOnlyList<SearchHitDto> Hits { get; set; } = Array.Empty<SearchHitDto>();

        /// <summary>
        /// True when the group was cut short. The palette says so rather than
        /// implying five hits are all there were.
        /// </summary>
        public bool HasMore { get; set; }
    }

    public class SearchResultsDto
    {
        public string Query { get; set; } = null!;

        /// <summary>Empty groups are dropped, so the palette shows only what matched.</summary>
        public IReadOnlyList<SearchGroupDto> Groups { get; set; } = Array.Empty<SearchGroupDto>();

        public int TotalHits { get; set; }
    }
}
