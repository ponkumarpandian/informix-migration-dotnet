using InformixMigration.Core.DTOs.Customers;
using InformixMigration.Core.DTOs.Orders;
using InformixMigration.Core.Interfaces;
using InformixMigration.Core.Interfaces.Services;
using InformixMigration.Core.Models;
using Microsoft.Extensions.Logging;

namespace InformixMigration.Application.Services;

// ---- Event payloads published to GCP Pub/Sub ----
public record CustomerInsertedEvent(int CustomerId, string Email, DateTime OccurredAt);
public record CustomerStatusChangedEvent(int CustomerId, string OldStatus, string NewStatus, string ChangedBy, DateTime OccurredAt);
public record CustomerDeleteAttemptedEvent(int CustomerId, string AttemptedBy, DateTime OccurredAt);

/// <summary>
/// Business service for customer operations.
/// Orchestrates repository calls via UoW and publishes domain events to GCP Pub/Sub
/// — replacing the side-effects of the Informix trg_customers_insert and
/// trg_customers_delete triggers.
/// </summary>
public class CustomerService : ICustomerService
{
    private readonly IUnitOfWork _uow;
    private readonly IGcpEventPublisher _events;
    private readonly ILogger<CustomerService> _logger;

    public CustomerService(IUnitOfWork uow, IGcpEventPublisher events, ILogger<CustomerService> logger)
    {
        _uow = uow;
        _events = events;
        _logger = logger;
    }

    public Task<CustomerResponse?> GetCustomerAsync(int customerId)
        => _uow.Customers.GetByIdAsync(customerId);

    public async Task<int> CreateCustomerAsync(CreateCustomerRequest request)
    {
        var newId = await _uow.Customers.AddAsync(request);
        await _uow.SaveChangesAsync();

        // Raise event — mirrors Informix trigger trg_customers_insert → sp_audit_insert
        await _events.PublishAsync("customer-inserted",
            new CustomerInsertedEvent(newId, request.Email, DateTime.UtcNow));

        _logger.LogInformation("Customer {CustomerId} created. Event published.", newId);
        return newId;
    }

    public async Task<int> UpdateStatusAsync(int customerId, string newStatus, string changedBy)
    {
        var rows = await _uow.Customers.UpdateStatusAsync(customerId, newStatus, changedBy);
        await _uow.SaveChangesAsync();

        await _events.PublishAsync("customer-status-changed",
            new CustomerStatusChangedEvent(customerId, " ", newStatus, changedBy, DateTime.UtcNow));

        return rows;
    }

    public async Task<(bool Success, string Message)> MergeCustomersAsync(MergeCustomersRequest request)
    {
        var result = await _uow.Customers.MergeAsync(request.KeepId, request.MergeId, request.MergedBy);
        if (result.Success) await _uow.SaveChangesAsync();
        return result;
    }

    public async Task<int> PurgeCancelledOrdersAsync(PurgeOrdersRequest request)
    {
        // Signal intent — mirrors trg_customers_delete guard
        await _events.PublishAsync("customer-delete-attempted",
            new CustomerDeleteAttemptedEvent(0, request.ChangedBy, DateTime.UtcNow));

        var deleted = await _uow.Customers.PurgeCancelledOrdersAsync(request.OlderThanDays, request.ChangedBy);
        await _uow.SaveChangesAsync();
        return deleted;
    }
}
