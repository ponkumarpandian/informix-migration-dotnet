using InformixMigration.Core.DTOs.Customers;
using InformixMigration.Core.Interfaces.Repositories;
using InformixMigration.Core.Models;
using InformixMigration.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InformixMigration.Infrastructure.Repositories;

/// <summary>
/// CustomerRepository — all data access implemented via EF Core LINQ / Lambda expressions.
/// No stored procedures are called; business logic equivalent to the original Informix SPs
/// is expressed as LINQ queries and EF change-tracking operations.
/// </summary>
public class CustomerRepository : ICustomerRepository
{
    private readonly InformixDbContext _ctx;
    public CustomerRepository(InformixDbContext ctx) => _ctx = ctx;

    // ── SP 1 equivalent: sp_get_customer ─────────────────────────────────────
    public async Task<CustomerResponse?> GetByIdAsync(int customerId)
        => await _ctx.Customers
            .AsNoTracking()
            .Where(c => c.CustomerId == customerId)
            .Select(c => new CustomerResponse(
                c.CustomerId,
                c.FirstName,
                c.LastName,
                c.Email,
                c.Phone,
                $"{c.Address}, {c.City}, {c.State} {c.ZipCode}",
                c.Status,
                c.CreditLimit,
                c.LoyaltyPoints))
            .FirstOrDefaultAsync();

    // ── SP 2 equivalent: sp_add_customer ─────────────────────────────────────
    public async Task<int> AddAsync(CreateCustomerRequest req)
    {
        // Duplicate email guard (mirrors RAISE EXCEPTION -746 in the SP)
        var emailExists = await _ctx.Customers
            .AnyAsync(c => c.Email == req.Email);

        if (emailExists)
            throw new InvalidOperationException("Email address already exists for another customer.");

        if (string.IsNullOrWhiteSpace(req.FirstName))
            throw new InvalidOperationException("First name is required.");

        var customer = new Customer
        {
            FirstName   = req.FirstName,
            LastName    = req.LastName,
            Email       = req.Email,
            Phone       = req.Phone,
            Address     = req.Address,
            City        = req.City,
            State       = req.State,
            ZipCode     = req.ZipCode,
            Country     = req.Country ?? "USA",
            CreditLimit = 1000m,
            LoyaltyPoints = 0,
            Status      = "A",
            CreatedDate = DateTime.UtcNow
        };

        _ctx.Customers.Add(customer);
        await _ctx.SaveChangesAsync();
        return customer.CustomerId;
    }

    // ── SP 3 equivalent: sp_update_customer_status ───────────────────────────
    public async Task<int> UpdateStatusAsync(int customerId, string newStatus, string changedBy)
    {
        if (!new[] { "A", "I", "S" }.Contains(newStatus))
            throw new InvalidOperationException("Invalid status. Must be A, I, or S.");

        var customer = await _ctx.Customers.FindAsync(customerId)
            ?? throw new KeyNotFoundException("Customer not found.");

        var oldStatus = customer.Status;
        customer.Status = newStatus;

        // Write audit log entry
        _ctx.AuditLogs.Add(new AuditLog
        {
            TableName = "customers",
            RecordId  = customerId,
            Action    = "UPDATE",
            OldValue  = $"status={oldStatus}",
            NewValue  = $"status={newStatus}",
            ChangedBy = changedBy,
            ChangedAt = DateTime.UtcNow
        });

        return await _ctx.SaveChangesAsync();
    }

    // ── SP 7 equivalent: sp_purge_cancelled_orders ───────────────────────────
    public async Task<int> PurgeCancelledOrdersAsync(int olderThanDays, string changedBy)
    {
        if (olderThanDays < 30)
            throw new InvalidOperationException("Purge window must be at least 30 days.");

        var cutoff = DateTime.UtcNow.AddDays(-olderThanDays);

        var ordersToPurge = await _ctx.Orders
            .Where(o => o.Status == "CANCELLED" && o.OrderDate < cutoff)
            .ToListAsync();

        if (ordersToPurge.Count == 0)
            return 0;

        // Audit before delete
        _ctx.AuditLogs.AddRange(ordersToPurge.Select(o => new AuditLog
        {
            TableName = "orders",
            RecordId  = o.OrderId,
            Action    = "DELETE",
            OldValue  = $"status=CANCELLED,total={o.TotalAmount}",
            NewValue  = "PURGED",
            ChangedBy = changedBy,
            ChangedAt = DateTime.UtcNow
        }));

        // Delete child order items first
        var orderIds = ordersToPurge.Select(o => o.OrderId).ToList();
        var items = await _ctx.OrderItems
            .Where(i => orderIds.Contains(i.OrderId))
            .ToListAsync();

        _ctx.OrderItems.RemoveRange(items);
        _ctx.Orders.RemoveRange(ordersToPurge);

        return await _ctx.SaveChangesAsync();
    }

    // ── SP 18 equivalent: sp_merge_customers ─────────────────────────────────
    public async Task<(bool Success, string Message)> MergeAsync(int keepId, int mergeId, string mergedBy)
    {
        if (keepId == mergeId)
            return (false, "Source and target customer IDs cannot be the same.");

        var keepCustomer = await _ctx.Customers.FindAsync(keepId);
        var mergeCustomer = await _ctx.Customers
            .FirstOrDefaultAsync(c => c.CustomerId == mergeId && c.Status == "A");

        if (keepCustomer is null || keepCustomer.Status == "I")
            return (false, "Keep customer not found or already inactive.");
        if (mergeCustomer is null)
            return (false, "Merge customer not found or already inactive.");

        // Reassign all orders from mergeId → keepId
        var ordersToMove = await _ctx.Orders
            .Where(o => o.CustomerId == mergeId)
            .ToListAsync();

        ordersToMove.ForEach(o => o.CustomerId = keepId);

        // Merge loyalty points; take the higher credit limit
        keepCustomer.LoyaltyPoints += mergeCustomer.LoyaltyPoints;
        keepCustomer.CreditLimit = Math.Max(keepCustomer.CreditLimit, mergeCustomer.CreditLimit);

        // Deactivate merged customer
        mergeCustomer.Status = "I";

        // Audit trail
        _ctx.AuditLogs.AddRange(new[]
        {
            new AuditLog
            {
                TableName = "customers", RecordId = mergeId, Action = "UPDATE",
                OldValue  = $"status=A,loyalty={mergeCustomer.LoyaltyPoints}",
                NewValue  = $"MERGED_INTO={keepId},status=I",
                ChangedBy = mergedBy, ChangedAt = DateTime.UtcNow
            },
            new AuditLog
            {
                TableName = "customers", RecordId = keepId, Action = "UPDATE",
                OldValue  = $"loyalty={keepCustomer.LoyaltyPoints - mergeCustomer.LoyaltyPoints}",
                NewValue  = $"loyalty={keepCustomer.LoyaltyPoints},orders_absorbed={ordersToMove.Count}",
                ChangedBy = mergedBy, ChangedAt = DateTime.UtcNow
            }
        });

        await _ctx.SaveChangesAsync();

        return (true, $"Merged customer {mergeId} into {keepId}. " +
                      $"Orders moved: {ordersToMove.Count}. " +
                      $"Combined loyalty pts: {keepCustomer.LoyaltyPoints}");
    }

    public async Task<IEnumerable<Customer>> GetAllActiveAsync()
        => await _ctx.Customers
            .AsNoTracking()
            .Where(c => c.Status == "A")
            .ToListAsync();
}
