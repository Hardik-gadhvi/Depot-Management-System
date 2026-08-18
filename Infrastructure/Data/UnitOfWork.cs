using Application.Interfaces;
using Microsoft.EntityFrameworkCore.Storage;

namespace Infrastructure.Data
{
    public class UnitOfWork : IUnitOfWork
    {
        private readonly DataContext _context;

        public UnitOfWork(DataContext context)
        {
            _context = context;
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            _context.SaveChangesAsync(cancellationToken);

        public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(
            CancellationToken cancellationToken = default)
        {
            var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            return new EfTransaction(transaction);
        }

        private sealed class EfTransaction : IUnitOfWorkTransaction
        {
            private readonly IDbContextTransaction _transaction;
            private bool _completed;

            public EfTransaction(IDbContextTransaction transaction)
            {
                _transaction = transaction;
            }

            public async Task CommitAsync(CancellationToken cancellationToken = default)
            {
                await _transaction.CommitAsync(cancellationToken);
                _completed = true;
            }

            public async Task RollbackAsync(CancellationToken cancellationToken = default)
            {
                await _transaction.RollbackAsync(cancellationToken);
                _completed = true;
            }

            /// <summary>
            /// Rolls back anything not explicitly committed. This is what makes
            /// `await using` sufficient — an exception on any path leaves the
            /// transaction undone rather than dangling until the connection closes.
            /// </summary>
            public async ValueTask DisposeAsync()
            {
                if (!_completed)
                {
                    await _transaction.RollbackAsync();
                }

                await _transaction.DisposeAsync();
            }
        }
    }
}
