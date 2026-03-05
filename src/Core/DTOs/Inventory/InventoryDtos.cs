namespace InformixMigration.Core.DTOs.Inventory;

public record StockResponse(
    string ProductCode,
    string ProductName,
    string WarehouseCode,
    int QuantityOnHand,
    int AvailableQuantity
);

public record UpsertInventoryRequest(
    int ProductId,
    string WarehouseCode,
    int Quantity
);

public record TransferStockRequest(
    int ProductId,
    string FromWarehouse,
    string ToWarehouse,
    int Quantity,
    string TransferredBy
);

public record BulkPriceUpdateRequest(
    int CategoryId,
    decimal PercentChange,
    decimal MinPrice,
    decimal MaxPrice,
    string ChangedBy
);

public record OperationResultResponse(bool Success, string Message);
