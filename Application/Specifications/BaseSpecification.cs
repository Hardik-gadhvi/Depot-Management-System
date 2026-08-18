using System.Linq.Expressions;

namespace Application.Specifications
{
    public abstract class BaseSpecification<T> : ISpecification<T>
    {
        private readonly List<Expression<Func<T, object>>> _includes = new();
        private readonly List<string> _includeStrings = new();

        protected BaseSpecification()
        {
        }

        protected BaseSpecification(Expression<Func<T, bool>> criteria)
        {
            Criteria = criteria;
        }

        public Expression<Func<T, bool>>? Criteria { get; private set; }

        public IReadOnlyList<Expression<Func<T, object>>> Includes => _includes;
        public IReadOnlyList<string> IncludeStrings => _includeStrings;

        public Expression<Func<T, object>>? OrderBy { get; private set; }
        public Expression<Func<T, object>>? OrderByDescending { get; private set; }

        public int Skip { get; private set; }
        public int Take { get; private set; }
        public bool IsPagingEnabled { get; private set; }

        public bool AsNoTracking { get; private set; } = true;
        public bool AsSplitQuery { get; private set; }

        /// <summary>
        /// Ands another predicate onto the criteria.
        ///
        /// The parameter of the incoming expression is rebound to the existing
        /// one — combining two lambdas with <c>AndAlso</c> without doing this
        /// produces a tree EF cannot translate, because it references two
        /// different parameter instances.
        /// </summary>
        protected void AddCriteria(Expression<Func<T, bool>> criteria)
        {
            if (Criteria is null)
            {
                Criteria = criteria;
                return;
            }

            var parameter = Criteria.Parameters[0];
            var rebound = new ParameterRebinder(criteria.Parameters[0], parameter).Visit(criteria.Body)!;

            Criteria = Expression.Lambda<Func<T, bool>>(
                Expression.AndAlso(Criteria.Body, rebound),
                parameter);
        }

        protected void AddInclude(Expression<Func<T, object>> include) => _includes.Add(include);

        protected void AddInclude(string includeString) => _includeStrings.Add(includeString);

        protected void ApplyOrderBy(Expression<Func<T, object>> orderBy)
        {
            OrderBy = orderBy;
            OrderByDescending = null;
        }

        protected void ApplyOrderByDescending(Expression<Func<T, object>> orderBy)
        {
            OrderByDescending = orderBy;
            OrderBy = null;
        }

        protected void ApplyPaging(int skip, int take)
        {
            Skip = skip;
            Take = take;
            IsPagingEnabled = true;
        }

        /// <summary>Opt back into change tracking for the rare read-then-write case.</summary>
        protected void EnableTracking() => AsNoTracking = false;

        protected void EnableSplitQuery() => AsSplitQuery = true;

        private sealed class ParameterRebinder : ExpressionVisitor
        {
            private readonly ParameterExpression _from;
            private readonly ParameterExpression _to;

            public ParameterRebinder(ParameterExpression from, ParameterExpression to)
            {
                _from = from;
                _to = to;
            }

            protected override Expression VisitParameter(ParameterExpression node) =>
                node == _from ? _to : base.VisitParameter(node);
        }
    }

    public abstract class BaseSpecification<T, TResult> : BaseSpecification<T>, ISpecification<T, TResult>
    {
        protected BaseSpecification(Expression<Func<T, TResult>> selector)
        {
            Selector = selector;
        }

        protected BaseSpecification(
            Expression<Func<T, bool>> criteria,
            Expression<Func<T, TResult>> selector)
            : base(criteria)
        {
            Selector = selector;
        }

        public Expression<Func<T, TResult>> Selector { get; }
    }
}
