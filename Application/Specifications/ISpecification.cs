using System.Linq.Expressions;

namespace Application.Specifications
{
    /// <summary>
    /// A reusable, composable description of a query.
    ///
    /// The point is to keep the repository generic: instead of accumulating
    /// methods like <c>GetActivePartsByCategoryAndName…</c>, a feature declares
    /// what it wants as a specification and hands it to <c>IRepository&lt;T&gt;</c>.
    ///
    /// Deliberately kept close to what EF Core can translate — this is a thin
    /// description of an <see cref="IQueryable{T}"/>, not a query language of
    /// its own.
    /// </summary>
    public interface ISpecification<T>
    {
        Expression<Func<T, bool>>? Criteria { get; }

        IReadOnlyList<Expression<Func<T, object>>> Includes { get; }

        /// <summary>For ThenInclude chains, which cannot be expressed as a lambda list.</summary>
        IReadOnlyList<string> IncludeStrings { get; }

        Expression<Func<T, object>>? OrderBy { get; }
        Expression<Func<T, object>>? OrderByDescending { get; }

        int Skip { get; }
        int Take { get; }
        bool IsPagingEnabled { get; }

        /// <summary>Defaults to true: specifications describe reads.</summary>
        bool AsNoTracking { get; }

        /// <summary>Avoids the cartesian explosion when several collections are included.</summary>
        bool AsSplitQuery { get; }
    }

    /// <summary>
    /// A specification that also projects. Using this instead of the untyped form
    /// lets EF select only the needed columns rather than materialising whole
    /// entities — the difference between a list screen that scales and one that
    /// does not.
    /// </summary>
    public interface ISpecification<T, TResult> : ISpecification<T>
    {
        Expression<Func<T, TResult>> Selector { get; }
    }
}
