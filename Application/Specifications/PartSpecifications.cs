using Application.DTOs;
using Core.Entities;

namespace Application.Specifications
{
    /// <summary>
    /// The parts catalogue, filtered and projected for a list screen.
    ///
    /// This replaces <c>_context.Parts.Where(...).Select(...)</c> repeated per
    /// call site: the filter, the sort whitelist and the projection now live in
    /// one place and are reused by both the page query and its count.
    /// </summary>
    public sealed class PartsWithFilterSpecification
        : BaseSpecification<Part, PartResponseDto>
    {
        public PartsWithFilterSpecification(PartQuery query, bool applyPaging = true)
            : base(part => new PartResponseDto
            {
                Id = part.Id,
                PartCode = part.PartCode,
                PartName = part.PartName,
                Unit = part.Unit,
                ReorderLevel = part.ReorderLevel,
                CategoryId = part.CategoryId
            })
        {
            AddCriteria(part => part.IsActive);

            if (query.CategoryId.HasValue)
            {
                AddCriteria(part => part.CategoryId == query.CategoryId.Value);
            }

            var search = query.NormalizedSearch;
            if (search is not null)
            {
                // ILike is PostgreSQL's case-insensitive match; EF translates
                // Contains on a string to LIKE, so we lower both sides instead to
                // stay provider-neutral.
                var lowered = search.ToLower();
                AddCriteria(part =>
                    part.PartCode.ToLower().Contains(lowered) ||
                    part.PartName.ToLower().Contains(lowered));
            }

            ApplySort(query);

            if (applyPaging)
            {
                ApplyPaging(query.Skip, query.PageSize);
            }
        }

        /// <summary>
        /// Sorting is whitelisted rather than reflected from the caller's string —
        /// an arbitrary property name would be both a translation failure and an
        /// information-disclosure vector.
        /// </summary>
        private void ApplySort(PartQuery query)
        {
            switch (query.SortBy?.ToLowerInvariant())
            {
                case "name":
                    if (query.SortDescending) ApplyOrderByDescending(p => p.PartName);
                    else ApplyOrderBy(p => p.PartName);
                    break;

                case "created":
                    if (query.SortDescending) ApplyOrderByDescending(p => p.CreatedAt);
                    else ApplyOrderBy(p => p.CreatedAt);
                    break;

                case "code":
                default:
                    if (query.SortDescending) ApplyOrderByDescending(p => p.PartCode);
                    else ApplyOrderBy(p => p.PartCode);
                    break;
            }
        }
    }
}
