namespace Application.Interfaces
{
    /// <summary>
    /// An explicit transaction boundary.
    ///
    /// Stock operations touch three tables that must move together — the ledger,
    /// its history and the source document. Until now those writes happened to be
    /// atomic only because every service shared one scoped DbContext, which is an
    /// accident of DI lifetime rather than a designed guarantee. This states the
    /// boundary where it belongs: in the operation that needs it.
    /// </summary>
    public interface IUnitOfWork
    {
        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

        Task<IUnitOfWorkTransaction> BeginTransactionAsync(
            CancellationToken cancellationToken = default);
    }

    public interface IUnitOfWorkTransaction : IAsyncDisposable
    {
        Task CommitAsync(CancellationToken cancellationToken = default);
        Task RollbackAsync(CancellationToken cancellationToken = default);
    }
}
