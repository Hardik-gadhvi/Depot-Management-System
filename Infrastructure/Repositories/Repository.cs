using Application.Common;
using Application.Interfaces;
using Application.Specifications;
using Core.Entities;
using Infrastructure.Data;
using Infrastructure.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repositories
{
    public class Repository<T> : IRepository<T> where T : BaseEntity
    {
        private readonly DataContext _context;
        private readonly DbSet<T> _set;

        public Repository(DataContext context)
        {
            _context = context;
            _set = context.Set<T>();
        }

        public async Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return await _set.FindAsync(new object?[] { id }, cancellationToken);
        }

        public async Task<T?> FirstOrDefaultAsync(
            ISpecification<T> specification,
            CancellationToken cancellationToken = default)
        {
            return await ApplySpecification(specification)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<TResult?> FirstOrDefaultAsync<TResult>(
            ISpecification<T, TResult> specification,
            CancellationToken cancellationToken = default)
        {
            return await ApplySpecification(specification)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<T>> ListAsync(
            ISpecification<T> specification,
            CancellationToken cancellationToken = default)
        {
            return await ApplySpecification(specification).ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<TResult>> ListAsync<TResult>(
            ISpecification<T, TResult> specification,
            CancellationToken cancellationToken = default)
        {
            return await ApplySpecification(specification).ToListAsync(cancellationToken);
        }

        public async Task<PagedResponse<TResult>> PagedListAsync<TResult>(
            ISpecification<T, TResult> specification,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            // Count first: if the filter matches nothing there is no point issuing
            // the second query at all.
            var total = await CountAsync(specification, cancellationToken);

            if (total == 0)
            {
                return PagedResponse<TResult>.Empty(pageNumber, pageSize);
            }

            var items = await ApplySpecification(specification).ToListAsync(cancellationToken);

            return new PagedResponse<TResult>(items, pageNumber, pageSize, total);
        }

        public async Task<int> CountAsync(
            ISpecification<T> specification,
            CancellationToken cancellationToken = default)
        {
            return await SpecificationEvaluator
                .GetQuery(_set.AsQueryable(), specification, forCounting: true)
                .CountAsync(cancellationToken);
        }

        public async Task<bool> AnyAsync(
            ISpecification<T> specification,
            CancellationToken cancellationToken = default)
        {
            return await SpecificationEvaluator
                .GetQuery(_set.AsQueryable(), specification, forCounting: true)
                .AnyAsync(cancellationToken);
        }

        public async Task AddAsync(T entity, CancellationToken cancellationToken = default)
        {
            await _set.AddAsync(entity, cancellationToken);
        }

        public void Update(T entity) => _set.Update(entity);

        public void Remove(T entity) => _set.Remove(entity);

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            _context.SaveChangesAsync(cancellationToken);

        private IQueryable<T> ApplySpecification(ISpecification<T> specification) =>
            SpecificationEvaluator.GetQuery(_set.AsQueryable(), specification);

        private IQueryable<TResult> ApplySpecification<TResult>(
            ISpecification<T, TResult> specification) =>
            SpecificationEvaluator.GetQuery(_set.AsQueryable(), specification);
    }
}
