using InformixMigration.Core.DTOs.Orders;
using InformixMigration.Core.Interfaces.Repositories;
using InformixMigration.Core.Models;
using InformixMigration.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InformixMigration.Infrastructure.Repositories;

/// <summary>
/// OrderRepository — all data access via EF Core LINQ / Lambda expressions.
/// Complex multi-table operations (PlaceOrder, ShipOrder) are orchestrated
/// as C# sequences of LINQ queries and EF change-tracking operations.
/// </summary>
public class OrderRepository : IOrderRepository
{
    private readonly InformixDbContext _ctx;
    public OrderRepository(InformixDbContext ctx) => _ctx = ctx;

    // ── SP 6 equivalent: sp_get_customer_orders ──────────────────────────────
    public async Task<IEnumerable<OrderResponse>> GetByCustomerAsync(
        int customerId, int days, string? status)
    {
        var cutoff = days > 0 ? DateTime.UtcNow.AddDays(-days) : (DateTime?)null;

        return await _ctx.Orders
            .AsNoTracking()
            .Where(o => o.CustomerId == customerId
                     && (cutoff == null || o.OrderDate >= cutoff)
                     && (status == null || o.Status == status))
            .OrderByDescending(o => o.OrderDate)
            .Select(o => new OrderResponse(
                o.OrderId,
                o.OrderDate,
                o.Status,
                o.TotalAmount,
                o.Subtotal))
            .ToListAsync();
    }

    // ── SP 8 equivalent: sp_place_order ──────────────────────────────────────
    // Orchestrates: customer validation → promo look-up → order header insert →
    // per-item stock check + inventory reservation → discount/tax calculation →
    // order total update → loyalty points update.
    public async Task<PlaceOrderResponse> PlaceOrderAsync(PlaceOrderRequest req)
    {
        const decimal TaxRate      = 0.0875m;
        const decimal ShippingCost = 9.99m;

        // 1. Validate customer
        var customer = await _ctx.Customers
            .FirstOrDefaultAsync(c => c.CustomerId == req.CustomerId && c.Status == "A")
            ?? throw new InvalidOperationException("Customer not found or not active.");

        // 2. Validate payment method
        if (!new[] { "CREDIT", "DEBIT", "CASH", "PAYPAL" }.Contains(req.PaymentMethod))
            throw new InvalidOperationException("Invalid payment method.");

        // 3. Resolve promo code
        decimal discountAmount = 0m;
        Promotion? promo = null;
        if (!string.IsNullOrWhiteSpace(req.PromoCode))
        {
            var today = DateTime.UtcNow.Date;
            promo = await _ctx.Promotions
                .FirstOrDefaultAsync(p =>
                    p.PromoCode == req.PromoCode
                    && p.Status == "A"
                    && today >= p.StartDate && today <= p.EndDate
                    && (p.MaxUses == 0 || p.TimesUsed < p.MaxUses))
                ?? throw new InvalidOperationException("Invalid or expired promo code.");
        }

        // 4. Create order header (totals filled in after line items)
        var order = new Order
        {
            CustomerId     = req.CustomerId,
            OrderDate      = DateTime.UtcNow,
            Status         = "CONFIRMED",
            PaymentMethod  = req.PaymentMethod,
            ShippingCost   = ShippingCost,
            Notes          = req.Notes
        };
        _ctx.Orders.Add(order);
        await _ctx.SaveChangesAsync(); // Persist to get OrderId

        // 5. Process line items
        decimal subtotal = 0m;
        foreach (var line in req.Items)
        {
            var product = await _ctx.Products
                .FirstOrDefaultAsync(p => p.ProductId == line.ProductId && p.Status == "A")
                ?? throw new InvalidOperationException(
                    $"Product {line.ProductId} not found or inactive.");

            var inv = await _ctx.Inventory
                .FirstOrDefaultAsync(i =>
                    i.ProductId == line.ProductId &&
                    i.WarehouseCode == req.WarehouseCode)
                ?? throw new InvalidOperationException(
                    $"No inventory record for product {line.ProductId} in {req.WarehouseCode}.");

            var available = inv.QuantityOnHand - inv.QuantityReserved;
            if (available < line.Quantity)
                throw new InvalidOperationException(
                    $"Insufficient stock for product {line.ProductId}. Available: {available}.");

            var lineTotal = line.Quantity * product.UnitPrice;
            subtotal += lineTotal;

            _ctx.OrderItems.Add(new OrderItem
            {
                OrderId       = order.OrderId,
                ProductId     = line.ProductId,
                Quantity      = line.Quantity,
                UnitPrice     = product.UnitPrice,
                DiscountPct   = 0m,
                LineTotal     = lineTotal,
                WarehouseCode = req.WarehouseCode
            });

            // Reserve inventory
            inv.QuantityReserved += line.Quantity;
            inv.LastUpdated       = DateTime.UtcNow;
        }

        // 6. Apply promo discount (now that subtotal is known)
        if (promo is not null)
        {
            if (subtotal < promo.MinOrderAmt)
                throw new InvalidOperationException(
                    "Order subtotal does not meet the minimum for this promo code.");

            discountAmount = promo.DiscountType == "P"
                ? subtotal * (promo.DiscountValue / 100m)
                : promo.DiscountValue;

            promo.TimesUsed++;
        }

        // 7. Finalise totals
        var taxAmount   = (subtotal - discountAmount) * TaxRate;
        var totalAmount = subtotal - discountAmount + taxAmount + ShippingCost;

        order.Subtotal        = subtotal;
        order.DiscountAmount  = discountAmount;
        order.TaxAmount       = taxAmount;
        order.TotalAmount     = totalAmount;

        // 8. Award loyalty points (1 point per £/$ of order)
        customer.LoyaltyPoints += (int)totalAmount;

        await _ctx.SaveChangesAsync();

        return new PlaceOrderResponse(order.OrderId, subtotal, discountAmount, taxAmount, totalAmount);
    }

    // ── SP 9 equivalent: sp_ship_order ───────────────────────────────────────
    public async Task<(bool Success, string Message)> ShipOrderAsync(int orderId, string shippedBy)
    {
        var order = await _ctx.Orders
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.OrderId == orderId);

        if (order is null)
            return (false, $"Order {orderId} does not exist.");

        if (order.Status is not ("CONFIRMED" or "PROCESSING"))
            return (false, $"Order cannot be shipped. Current status: {order.Status}.");

        foreach (var item in order.OrderItems)
        {
            var inv = await _ctx.Inventory
                .FirstOrDefaultAsync(i =>
                    i.ProductId == item.ProductId &&
                    i.WarehouseCode == item.WarehouseCode);

            if (inv is null) continue;

            inv.QuantityOnHand   -= item.Quantity;
            inv.QuantityReserved -= item.Quantity;
            inv.LastUpdated       = DateTime.UtcNow;

            // Flag products below reorder level in audit log
            var product = await _ctx.Products.FindAsync(item.ProductId);
            if (product is not null && inv.QuantityOnHand < product.ReorderLevel)
            {
                _ctx.AuditLogs.Add(new AuditLog
                {
                    TableName = "inventory",
                    RecordId  = inv.InventoryId,
                    Action    = "UPDATE",
                    NewValue  = $"REORDER_NEEDED: qty={inv.QuantityOnHand}",
                    ChangedBy = shippedBy,
                    ChangedAt = DateTime.UtcNow
                });
            }
        }

        order.Status      = "SHIPPED";
        order.ShippedDate = DateTime.UtcNow;

        await _ctx.SaveChangesAsync();
        return (true, $"Order {orderId} shipped successfully.");
    }

    // ── SP 14 equivalent: sp_recalculate_order_totals ────────────────────────
    public async Task<(int Processed, int Updated)> RecalculateTotalsAsync(
        DateTime? fromDate, DateTime? toDate)
    {
        const decimal TaxRate = 0.0875m;
        int processed = 0, updated = 0;

        var orders = await _ctx.Orders
            .Where(o => o.Status != "CANCELLED"
                     && (fromDate == null || o.OrderDate.Date >= fromDate)
                     && (toDate   == null || o.OrderDate.Date <= toDate))
            .ToListAsync();

        foreach (var order in orders)
        {
            processed++;

            // Recalculate subtotal from current order items
            var newSubtotal = await _ctx.OrderItems
                .Where(i => i.OrderId == order.OrderId)
                .SumAsync(i => (decimal?)i.LineTotal) ?? 0m;

            var newTax   = (newSubtotal - order.DiscountAmount) * TaxRate;
            var newTotal = newSubtotal - order.DiscountAmount + newTax + order.ShippingCost;

            // Only write if values actually changed (avoid unnecessary dirty tracking)
            if (order.Subtotal != newSubtotal || order.TaxAmount != newTax || order.TotalAmount != newTotal)
            {
                order.Subtotal     = newSubtotal;
                order.TaxAmount    = newTax;
                order.TotalAmount  = newTotal;
                updated++;
            }
        }

        if (updated > 0)
            await _ctx.SaveChangesAsync();

        return (processed, updated);
    }
}
