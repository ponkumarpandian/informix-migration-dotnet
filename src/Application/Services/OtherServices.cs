using InformixMigration.Core.DTOs.Inventory;
using InformixMigration.Core.DTOs.Reports;
using InformixMigration.Core.Interfaces;
using InformixMigration.Core.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace InformixMigration.Application.Services;

// ---- Event payloads ----
public record InventoryUpdatedEvent(int ProductId, string WarehouseCode, int NewQuantity, DateTime OccurredAt);

public class InventoryService : IInventoryService
{
    private readonly IUnitOfWork _uow;
    private readonly IGcpEventPublisher _events;
    private readonly ILogger<InventoryService> _logger;

    public InventoryService(IUnitOfWork uow, IGcpEventPublisher events, ILogger<InventoryService> logger)
    {
        _uow = uow;
        _events = events;
        _logger = logger;
    }

    public Task<IEnumerable<StockResponse>> GetStockAsync(int productId)
        => _uow.Products.GetStockAsync(productId);

    public async Task<int> UpsertInventoryAsync(UpsertInventoryRequest request)
    {
        var result = await _uow.Products.UpsertInventoryAsync(
            request.ProductId, request.WarehouseCode, request.Quantity);
        await _uow.SaveChangesAsync();

        // Mirrors Informix inventory UPDATE trigger side-effect
        await _events.PublishAsync("inventory-updated",
            new InventoryUpdatedEvent(request.ProductId, request.WarehouseCode,
                request.Quantity, DateTime.UtcNow));
        return result;
    }

    public async Task<OperationResultResponse> TransferStockAsync(TransferStockRequest request)
    {
        var (success, message) = await _uow.Products.TransferStockAsync(request);
        if (success) await _uow.SaveChangesAsync();
        return new OperationResultResponse(success, message);
    }

    public async Task<(int Total, int Updated, int Skipped)> BulkPriceUpdateAsync(BulkPriceUpdateRequest request)
        => await _uow.Products.BulkPriceUpdateAsync(request);

    public Task<IEnumerable<LowStockRow>> GetLowStockReportAsync(string? warehouseCode)
        => _uow.Products.GetLowStockAsync(warehouseCode);
}

public class ReportService : IReportService
{
    private readonly IUnitOfWork _uow;
    public ReportService(IUnitOfWork uow) => _uow = uow;

    public Task<IEnumerable<MonthlySalesRow>> GetMonthlySalesAsync(int year, int month)
        => _uow.Reports.GetMonthlySalesAsync(year, month);

    public Task<IEnumerable<CommissionRow>> GetCommissionsAsync(int year, int month)
        => _uow.Reports.GetCommissionsAsync(year, month);

    public Task<IEnumerable<TopCustomerRow>> GetTopCustomersAsync(int limit, decimal minSpend)
        => _uow.Reports.GetTopCustomersAsync(limit, minSpend);
}

public class CategoryService : ICategoryService
{
    private readonly IUnitOfWork _uow;
    public CategoryService(IUnitOfWork uow) => _uow = uow;

    public Task<IEnumerable<(int Id, int ParentId, string Name, int Depth)>> GetCategoryTreeAsync(int rootId)
        => _uow.Categories.GetTreeAsync(rootId);
}
