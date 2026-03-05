using InformixMigration.Core.DTOs.Inventory;

namespace InformixMigration.Core.Interfaces.Repositories;

public interface IProductRepository
{
    Task<IEnumerable<StockResponse>> GetStockAsync(int productId);
    Task<int> UpsertInventoryAsync(int productId, string warehouseCode, int quantity);
    Task<(bool Success, string Message)> TransferStockAsync(TransferStockRequest request);
    Task<(int Total, int Updated, int Skipped)> BulkPriceUpdateAsync(BulkPriceUpdateRequest request);
    Task<IEnumerable<InformixMigration.Core.DTOs.Reports.LowStockRow>> GetLowStockAsync(string? warehouseCode);
}
