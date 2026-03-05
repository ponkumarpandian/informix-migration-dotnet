using InformixMigration.Core.DTOs.Customers;
using InformixMigration.Core.DTOs.Inventory;
using InformixMigration.Core.DTOs.Orders;
using InformixMigration.Core.DTOs.Reports;

namespace InformixMigration.Core.Interfaces.Services;

public interface ICustomerService
{
    Task<CustomerResponse?> GetCustomerAsync(int customerId);
    Task<int> CreateCustomerAsync(CreateCustomerRequest request);
    Task<int> UpdateStatusAsync(int customerId, string newStatus, string changedBy);
    Task<(bool Success, string Message)> MergeCustomersAsync(MergeCustomersRequest request);
    Task<int> PurgeCancelledOrdersAsync(PurgeOrdersRequest request);
}

public interface IOrderService
{
    Task<IEnumerable<OrderResponse>> GetCustomerOrdersAsync(int customerId, int days, string? status);
    Task<PlaceOrderResponse> PlaceOrderAsync(PlaceOrderRequest request);
    Task<(bool Success, string Message)> ShipOrderAsync(int orderId, ShipOrderRequest request);
    Task<(int Processed, int Updated)> RecalculateTotalsAsync(RecalculateOrdersRequest request);
}

public interface IInventoryService
{
    Task<IEnumerable<StockResponse>> GetStockAsync(int productId);
    Task<int> UpsertInventoryAsync(UpsertInventoryRequest request);
    Task<OperationResultResponse> TransferStockAsync(TransferStockRequest request);
    Task<(int Total, int Updated, int Skipped)> BulkPriceUpdateAsync(BulkPriceUpdateRequest request);
    Task<IEnumerable<LowStockRow>> GetLowStockReportAsync(string? warehouseCode);
}

public interface IReportService
{
    Task<IEnumerable<MonthlySalesRow>> GetMonthlySalesAsync(int year, int month);
    Task<IEnumerable<CommissionRow>> GetCommissionsAsync(int year, int month);
    Task<IEnumerable<TopCustomerRow>> GetTopCustomersAsync(int limit, decimal minSpend);
}

public interface ICategoryService
{
    Task<IEnumerable<(int Id, int ParentId, string Name, int Depth)>> GetCategoryTreeAsync(int rootId);
}
