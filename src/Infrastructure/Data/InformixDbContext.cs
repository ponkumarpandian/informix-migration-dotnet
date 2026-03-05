using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using InformixMigration.Core.Models;
using InformixMigration.Infrastructure.Data.Configurations;

namespace InformixMigration.Infrastructure.Data;

/// <summary>
/// EF Core DbContext backed by IBM Informix via the ADO.NET driver.
/// Connection string is read from the INFORMIX_CONN environment variable
/// (injected by Cloud Run / Secret Manager at runtime).
/// Stored procedures are called via Database.SqlQueryRaw&lt;T&gt;() and
/// Database.ExecuteSqlRawAsync() rather than LINQ — this preserves the
/// existing Informix SP investment while using EF Core as the single DAL.
/// </summary>
public class InformixDbContext : DbContext
{
    public InformixDbContext(DbContextOptions<InformixDbContext> options) : base(options) { }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Inventory> Inventory => Set<Inventory>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Promotion> Promotions => Set<Promotion>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Sale> Sales => Set<Sale>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new CustomerConfiguration());
        modelBuilder.ApplyConfiguration(new OrderConfiguration());
        modelBuilder.ApplyConfiguration(new OrderItemConfiguration());
        modelBuilder.ApplyConfiguration(new ProductConfiguration());
        modelBuilder.ApplyConfiguration(new InventoryConfiguration());
        modelBuilder.ApplyConfiguration(new CategoryConfiguration());
        modelBuilder.ApplyConfiguration(new EmployeeConfiguration());
        modelBuilder.ApplyConfiguration(new PromotionConfiguration());
        modelBuilder.ApplyConfiguration(new AuditLogConfiguration());
        modelBuilder.ApplyConfiguration(new SaleConfiguration());
    }
}
