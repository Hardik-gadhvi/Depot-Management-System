using Application.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Specifications
{
    /// <summary>
    /// Applies a specification to an <see cref="IQueryable{T}"/>.
    ///
    /// The one place that knows how a specification becomes EF Core calls, which
    /// is what keeps Application free of a persistence dependency.
    /// </summary>
    public static class SpecificationEvaluator
    {
        public static IQueryable<T> GetQuery<T>(
            IQueryable<T> input,
            ISpecification<T> specification,
            bool forCounting = false)
            where T : class
        {
            var query = input;

            if (specification.AsNoTracking)
            {
                query = query.AsNoTracking();
            }

            if (specification.Criteria is not null)
            {
                query = query.Where(specification.Criteria);
            }

            // A count needs the filter and nothing else. Includes, ordering and
            // paging would all be wasted work — and paging would make it wrong.
            if (forCounting)
            {
                return query;
            }

            query = specification.Includes.Aggregate(
                query, (current, include) => current.Include(include));

            query = specification.IncludeStrings.Aggregate(
                query, (current, include) => current.Include(include));

            if (specification.OrderBy is not null)
            {
                query = query.OrderBy(specification.OrderBy);
            }
            else if (specification.OrderByDescending is not null)
            {
                query = query.OrderByDescending(specification.OrderByDescending);
            }

            if (specification.AsSplitQuery)
            {
                query = query.AsSplitQuery();
            }

            // Paging must come last: Skip/Take before ordering would return an
            // arbitrary slice.
            if (specification.IsPagingEnabled)
            {
                query = query.Skip(specification.Skip).Take(specification.Take);
            }

            return query;
        }

        /// <summary>
        /// Projection form. The Select is applied after filtering and ordering so
        /// EF issues a query for only the projected columns.
        /// </summary>
        public static IQueryable<TResult> GetQuery<T, TResult>(
            IQueryable<T> input,
            ISpecification<T, TResult> specification)
            where T : class
        {
            return GetQuery(input, (ISpecification<T>)specification)
                .Select(specification.Selector);
        }
    }
}
