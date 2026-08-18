using Application.Common;
using Application.Specifications;
using Core.Entities;

namespace Application.Interfaces
{
    /// <summary>
    /// The generic repository, kept deliberately small.
    ///
    /// Anything beyond get-by-id / add / update / delete is expressed as a
    /// specification rather than a new method, which is what stops this interface
    /// growing a method per screen.
    /// </summary>
    public interface IRepository<T> where T : BaseEntity
    {
        Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

        Task<T?> FirstOrDefaultAsync(
            ISpecification<T> specification,
            CancellationToken cancellationToken = default);

        Task<TResult?> FirstOrDefaultAsync<TResult>(
            ISpecification<T, TResult> specification,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<T>> ListAsync(
            ISpecification<T> specification,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<TResult>> ListAsync<TResult>(
            ISpecification<T, TResult> specification,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Runs the specification's filter twice — once for the page, once for the
        /// total — and returns both in one contract. Paging and ordering are
        /// ignored for the count.
        /// </summary>
        Task<PagedResponse<TResult>> PagedListAsync<TResult>(
            ISpecification<T, TResult> specification,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default);

        Task<int> CountAsync(
            ISpecification<T> specification,
            CancellationToken cancellationToken = default);

        Task<bool> AnyAsync(
            ISpecification<T> specification,
            CancellationToken cancellationToken = default);

        Task AddAsync(T entity, CancellationToken cancellationToken = default);
        void Update(T entity);
        void Remove(T entity);

        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    }
}
