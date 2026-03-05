using InformixMigration.Core.DTOs.Orders;

namespace InformixMigration.Core.Interfaces.Repositories;

public interface IOrderRepository
{
    Task<IEnumerable<OrderResponse>> GetByCustomerAsync(int customerId, int days, string? status);
    Task<PlaceOrderResponse> PlaceOrderAsync(PlaceOrderRequest request);
    Task<(bool Success, string Message)> ShipOrderAsync(int orderId, string shippedBy);
    Task<(int Processed, int Updated)> RecalculateTotalsAsync(DateTime? fromDate, DateTime? toDate);
}
