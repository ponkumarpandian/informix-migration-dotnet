using InformixMigration.Core.Interfaces;
using InformixMigration.Core.Interfaces.Repositories;
using InformixMigration.Infrastructure.Data;
using InformixMigration.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore.Storage;

namespace InformixMigration.Infrastructure.Data;

/// <summary>
/// Unit of Work implementation.
/// Wraps InformixDbContext and provides a single IDbContextTransaction
/// for atomic multi-repository operations (e.g. PlaceOrder + inventory reserve).
/// </summary>
public class UnitOfWork : IUnitOfWork
{
    private readonly InformixDbContext _ctx;
    private IDbContextTransaction? _transaction;

    // Lazy-initialised repositories — share the same DbContext instance
    private ICustomerRepository? _customers;
    private IOrderRepository? _orders;
    private IProductRepository? _products;
    private IReportRepository? _reports;
    private ICategoryRepository? _categories;

    public UnitOfWork(InformixDbContext ctx) => _ctx = ctx;

    public ICustomerRepository Customers => _customers ??= new CustomerRepository(_ctx);
    public IOrderRepository Orders => _orders ??= new OrderRepository(_ctx);
    public IProductRepository Products => _products ??= new ProductRepository(_ctx);
    public IReportRepository Reports => _reports ??= new ReportRepository(_ctx);
    public ICategoryRepository Categories => _categories ??= new CategoryRepository(_ctx);

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
        => _ctx.SaveChangesAsync(ct);

    public async Task BeginTransactionAsync(CancellationToken ct = default)
        => _transaction = await _ctx.Database.BeginTransactionAsync(ct);

    public async Task CommitAsync(CancellationToken ct = default)
    {
        if (_transaction is null) throw new InvalidOperationException("No active transaction.");
        await _transaction.CommitAsync(ct);
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        if (_transaction is null) throw new InvalidOperationException("No active transaction.");
        await _transaction.RollbackAsync(ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction is not null)
            await _transaction.DisposeAsync();
        await _ctx.DisposeAsync();
    }
}
