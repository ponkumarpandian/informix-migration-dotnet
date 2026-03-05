namespace InformixMigration.Core.DTOs.Reports;

public record MonthlySalesRow(
    int ProductId,
    string ProductCode,
    string ProductName,
    int UnitsSold,
    decimal Revenue,
    decimal Cost,
    decimal GrossProfit
);

public record CommissionRow(
    int EmployeeId,
    string FullName,
    decimal SalesTotal,
    decimal CommissionAmount
);

public record TopCustomerRow(
    int CustomerId,
    string FullName,
    string Status,
    int OrderCount,
    decimal TotalSpent,
    decimal AvgOrderValue,
    int LoyaltyPoints,
    string LoyaltyTier
);

public record LowStockRow(
    int ProductId,
    string ProductCode,
    string ProductName,
    string WarehouseCode,
    int QuantityOnHand,
    int ReorderLevel,
    int Shortfall,
    decimal DaysOfStockRemaining
);
