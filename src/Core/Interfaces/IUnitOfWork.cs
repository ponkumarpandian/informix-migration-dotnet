namespace InformixMigration.Core.Interfaces;

/// <summary>
/// Unit of Work — single transaction scope across multiple repositories.
/// Commit or rollback all pending changes in one atomic operation.
/// </summary>
public interface IUnitOfWork : IAsyncDisposable
{
    Repositories.ICustomerRepository Customers { get; }
    Repositories.IOrderRepository Orders { get; }
    Repositories.IProductRepository Products { get; }
    Repositories.IReportRepository Reports { get; }
    Repositories.ICategoryRepository Categories { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task BeginTransactionAsync(CancellationToken ct = default);
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}
