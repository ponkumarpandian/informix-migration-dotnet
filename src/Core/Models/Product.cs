namespace InformixMigration.Core.Models;

public class Product
{
    public int ProductId { get; set; }
    public int CategoryId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal CostPrice { get; set; }
    public int ReorderLevel { get; set; } = 10;
    public string Status { get; set; } = "A";
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    // Navigation
    public Category? Category { get; set; }
    public ICollection<Inventory> InventoryRecords { get; set; } = [];
}

public class Inventory
{
    public int InventoryId { get; set; }
    public int ProductId { get; set; }
    public string WarehouseCode { get; set; } = string.Empty;
    public int QuantityOnHand { get; set; }
    public int QuantityReserved { get; set; }
    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;

    // Navigation
    public Product? Product { get; set; }
}
