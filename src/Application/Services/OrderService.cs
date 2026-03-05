using InformixMigration.Core.DTOs.Orders;
using InformixMigration.Core.Interfaces;
using InformixMigration.Core.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace InformixMigration.Application.Services;

// ---- Event payloads ----
public record OrderPlacedEvent(int OrderId, int CustomerId, decimal Total, DateTime OccurredAt);
public record OrderItemsAddedEvent(int OrderId, int ItemCount, DateTime OccurredAt);
public record OrderShippedEvent(int OrderId, string ShippedBy, DateTime OccurredAt);

/// <summary>
/// Business service for order operations.
/// Replaces Informix trigger trg_order_items_after_insert → sp_sync_order_status
/// by publishing "order-items-added" events after PlaceOrder succeeds.
/// </summary>
public class OrderService : IOrderService
{
    private readonly IUnitOfWork _uow;
    private readonly IGcpEventPublisher _events;
    private readonly ILogger<OrderService> _logger;

    public OrderService(IUnitOfWork uow, IGcpEventPublisher events, ILogger<OrderService> logger)
    {
        _uow = uow;
        _events = events;
        _logger = logger;
    }

    public Task<IEnumerable<OrderResponse>> GetCustomerOrdersAsync(
        int customerId, int days, string? status)
        => _uow.Orders.GetByCustomerAsync(customerId, days, status);

    public async Task<PlaceOrderResponse> PlaceOrderAsync(PlaceOrderRequest request)
    {
        // Wrap in explicit transaction — multi-step: temp table, order header, items, inventory
        await _uow.BeginTransactionAsync();
        try
        {
            var result = await _uow.Orders.PlaceOrderAsync(request);
            await _uow.SaveChangesAsync();
            await _uow.CommitAsync();

            // Publish application-level events replacing Informix triggers
            await _events.PublishAsync("order-placed",
                new OrderPlacedEvent(result.OrderId, request.CustomerId, result.Total, DateTime.UtcNow));

            await _events.PublishAsync("order-items-added",
                new OrderItemsAddedEvent(result.OrderId, request.Items.Count, DateTime.UtcNow));

            _logger.LogInformation("Order {OrderId} placed. Events published.", result.OrderId);
            return result;
        }
        catch
        {
            await _uow.RollbackAsync();
            throw;
        }
    }

    public async Task<(bool Success, string Message)> ShipOrderAsync(int orderId, ShipOrderRequest request)
    {
        var result = await _uow.Orders.ShipOrderAsync(orderId, request.ShippedBy);
        if (result.Success)
        {
            await _uow.SaveChangesAsync();
            await _events.PublishAsync("order-shipped",
                new OrderShippedEvent(orderId, request.ShippedBy, DateTime.UtcNow));
        }
        return result;
    }

    public async Task<(int Processed, int Updated)> RecalculateTotalsAsync(RecalculateOrdersRequest request)
        => await _uow.Orders.RecalculateTotalsAsync(request.FromDate, request.ToDate);
}
