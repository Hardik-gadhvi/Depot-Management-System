using Application.DTOs;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    /// <summary>
    /// One search across the documents a user works with.
    ///
    /// Deliberately a single round trip returning grouped hits, rather than the
    /// palette asking five endpoints and racing the answers: the results have to
    /// be ordered and counted together, and five in-flight requests would render
    /// in whatever order they happened to land.
    /// </summary>
    public interface ISearchService
    {
        /// <summary>
        /// Hits across parts, purchase requests, orders, receipts and tyres — each
        /// filtered by what the caller may see.
        ///
        /// Returns nothing at all for a term shorter than
        /// <see cref="MinimumTermLength"/>: a single character matches most of the
        /// database and answers no question worth asking.
        /// </summary>
        Task<SearchResultsDto> SearchAsync(
            string? term,
            CancellationToken cancellationToken = default);

        const int MinimumTermLength = 2;

        /// <summary>
        /// Hits kept per group. Small on purpose — a palette showing twenty parts
        /// and nothing else has hidden the order the user was actually looking for.
        /// </summary>
        const int HitsPerGroup = 5;
    }
}
