using InformixMigration.Core.DTOs.Inventory;
using InformixMigration.Core.DTOs.Reports;
using InformixMigration.Core.Interfaces.Repositories;
using InformixMigration.Core.Models;
using InformixMigration.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InformixMigration.Infrastructure.Repositories;

/// <summary>
/// ProductRepository — all data access via EF Core LINQ expressions.
/// Covers inventory look-up, upsert, warehouse transfer, bulk price update,
/// and the low-stock report with 30-day average daily usage calculation.
/// </summary>
public class ProductRepository : IProductRepository
{
    private readonly InformixDbContext _ctx;
    public ProductRepository(InformixDbContext ctx) => _ctx = ctx;

    // ── SP 4 equivalent: sp_get_stock ────────────────────────────────────────
    public async Task<IEnumerable<StockResponse>> GetStockAsync(int productId)
    {
        var raw = await _ctx.Inventory
            .AsNoTracking()
            .Where(i => i.ProductId == productId)
            .Include(i => i.Product)
            .Select(i => new
            {
                i.Product!.ProductCode,
                i.Product.ProductName,
                i.WarehouseCode,
                i.QuantityOnHand,
                i.QuantityReserved
            })
            .ToListAsync();

        return raw
            .OrderBy(r => r.WarehouseCode)
            .Select(r => new StockResponse(
                r.ProductCode,
                r.ProductName,
                r.WarehouseCode,
                r.QuantityOnHand,
                r.QuantityOnHand - r.QuantityReserved));
    }

    // ── SP 5 equivalent: sp_upsert_inventory ─────────────────────────────────
    public async Task<int> UpsertInventoryAsync(int productId, string warehouseCode, int quantity)
    {
        var existing = await _ctx.Inventory
            .FirstOrDefaultAsync(i =>
                i.ProductId == productId &&
                i.WarehouseCode == warehouseCode);

        if (existing is null)
        {
            _ctx.Inventory.Add(new Inventory
            {
                ProductId       = productId,
                WarehouseCode   = warehouseCode,
                QuantityOnHand  = quantity,
                QuantityReserved = 0,
                LastUpdated     = DateTime.UtcNow
            });
            await _ctx.SaveChangesAsync();
            return 1; // 1 = Inserted
        }

        existing.QuantityOnHand += quantity;
        existing.LastUpdated     = DateTime.UtcNow;
        await _ctx.SaveChangesAsync();
        return 2; // 2 = Updated
    }

    // ── SP 13 equivalent: sp_transfer_stock ──────────────────────────────────
    public async Task<(bool Success, string Message)> TransferStockAsync(TransferStockRequest req)
    {
        if (req.Quantity <= 0)
            return (false, "Transfer quantity must be greater than zero.");

        if (req.FromWarehouse == req.ToWarehouse)
            return (false, "Source and destination warehouse cannot be the same.");

        var source = await _ctx.Inventory
            .FirstOrDefaultAsync(i =>
                i.ProductId == req.ProductId &&
                i.WarehouseCode == req.FromWarehouse);

        if (source is null)
            return (false, "Source warehouse inventory record not found.");

        var available = source.QuantityOnHand - source.QuantityReserved;
        if (available < req.Quantity)
            return (false, $"Insufficient available stock. Available: {available}");

        // Deduct from source
        source.QuantityOnHand -= req.Quantity;
        source.LastUpdated     = DateTime.UtcNow;

        // Upsert destination
        var dest = await _ctx.Inventory
            .FirstOrDefaultAsync(i =>
                i.ProductId == req.ProductId &&
                i.WarehouseCode == req.ToWarehouse);

        if (dest is null)
        {
            _ctx.Inventory.Add(new Inventory
            {
                ProductId       = req.ProductId,
                WarehouseCode   = req.ToWarehouse,
                QuantityOnHand  = req.Quantity,
                QuantityReserved = 0,
                LastUpdated     = DateTime.UtcNow
            });
        }
        else
        {
            dest.QuantityOnHand += req.Quantity;
            dest.LastUpdated     = DateTime.UtcNow;
        }

        // Audit record
        _ctx.AuditLogs.Add(new AuditLog
        {
            TableName = "inventory",
            RecordId  = req.ProductId,
            Action    = "UPDATE",
            OldValue  = $"wh={req.FromWarehouse},qty_deducted={req.Quantity}",
            NewValue  = $"wh={req.ToWarehouse},qty_added={req.Quantity}",
            ChangedBy = req.TransferredBy,
            ChangedAt = DateTime.UtcNow
        });

        await _ctx.SaveChangesAsync();
        return (true, $"Transferred {req.Quantity} units from {req.FromWarehouse} to {req.ToWarehouse}.");
    }

    // ── SP 16 equivalent: sp_bulk_price_update ───────────────────────────────
    public async Task<(int Total, int Updated, int Skipped)> BulkPriceUpdateAsync(BulkPriceUpdateRequest req)
    {
        var products = await _ctx.Products
            .Where(p => p.CategoryId == req.CategoryId && p.Status == "A")
            .ToListAsync();

        int total = products.Count();
        int updated = 0;
        int skipped = 0;

        foreach (var product in products)
        {
            var newPrice = Math.Round(
                product.UnitPrice * (1 + req.PercentChange / 100m), 2);

            // Apply floor / ceiling guards
            newPrice = Math.Max(newPrice, req.MinPrice);
            newPrice = Math.Min(newPrice, req.MaxPrice);

            if (newPrice == product.UnitPrice)
            {
                skipped++;
                continue;
            }

            _ctx.AuditLogs.Add(new AuditLog
            {
                TableName = "products",
                RecordId  = product.ProductId,
                Action    = "UPDATE",
                OldValue  = $"unit_price={product.UnitPrice}",
                NewValue  = $"unit_price={newPrice}",
                ChangedBy = req.ChangedBy,
                ChangedAt = DateTime.UtcNow
            });

            product.UnitPrice = newPrice;
            updated++;
        }

        if (updated > 0)
            await _ctx.SaveChangesAsync();

        return (total, updated, skipped);
    }

    // ── SP 17 equivalent: sp_low_stock_report ────────────────────────────────
    public async Task<IEnumerable<LowStockRow>> GetLowStockAsync(string? warehouseCode)
    {
        var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);

        // Fetch base inventory + product join (below reorder level, active products)
        var lowStockItems = await _ctx.Inventory
            .AsNoTracking()
            .Join(_ctx.Products,
                i => i.ProductId,
                p => p.ProductId,
                (i, p) => new { i, p })
            .Where(x => x.i.QuantityOnHand <= x.p.ReorderLevel
                     && x.p.Status == "A"
                     && (warehouseCode == null || x.i.WarehouseCode == warehouseCode))
            .Select(x => new
            {
                x.p.ProductId,
                x.p.ProductCode,
                x.p.ProductName,
                x.i.WarehouseCode,
                x.i.QuantityOnHand,
                x.p.ReorderLevel,
                Shortfall = x.p.ReorderLevel - x.i.QuantityOnHand
            })
            .ToListAsync();

        // 30-day sales volume per product per warehouse (left join equivalent)
        var recentSales = await _ctx.OrderItems
            .AsNoTracking()
            .Join(_ctx.Orders,
                oi => oi.OrderId,
                o  => o.OrderId,
                (oi, o) => new { oi, o })
            .Where(x => x.o.Status != "CANCELLED"
                     && x.o.OrderDate >= thirtyDaysAgo)
            .GroupBy(x => new { x.oi.ProductId, x.oi.WarehouseCode })
            .Select(g => new
            {
                g.Key.ProductId,
                g.Key.WarehouseCode,
                Sold30d = g.Sum(x => x.oi.Quantity)
            })
            .ToListAsync();

        // Project to LowStockRow with days-of-stock calculation (C# join)
        return lowStockItems
            .GroupJoin(
                recentSales,
                item => (item.ProductId, item.WarehouseCode),
                sale => (sale.ProductId, sale.WarehouseCode),
                (item, sales) =>
                {
                    var sold30d       = sales.FirstOrDefault()?.Sold30d ?? 0;
                    var avgDailyUsage = sold30d / 30.0m;
                    var daysOfStock   = avgDailyUsage > 0
                        ? Math.Round(item.QuantityOnHand / avgDailyUsage, 1)
                        : 999.9m;

                    return new LowStockRow(
                        item.ProductId,
                        item.ProductCode,
                        item.ProductName,
                        item.WarehouseCode,
                        item.QuantityOnHand,
                        item.ReorderLevel,
                        item.Shortfall,
                        daysOfStock);
                })
            .OrderByDescending(r => r.Shortfall)
            .ThenBy(r => r.ProductCode);
    }
}
