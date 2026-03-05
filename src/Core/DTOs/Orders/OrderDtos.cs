namespace InformixMigration.Core.DTOs.Orders;

public record PlaceOrderRequest(
    int CustomerId,
    string PaymentMethod,
    string? PromoCode,
    string WarehouseCode,
    string? Notes,
    List<OrderLineRequest> Items
);

public record OrderLineRequest(int ProductId, int Quantity);

public record PlaceOrderResponse(
    int OrderId,
    decimal Subtotal,
    decimal Discount,
    decimal Tax,
    decimal Total
);

public record OrderResponse(
    int OrderId,
    DateTime OrderDate,
    string Status,
    decimal TotalAmount,
    decimal Subtotal
);

public record ShipOrderRequest(string ShippedBy);

public record PurgeOrdersRequest(int OlderThanDays, string ChangedBy);

public record RecalculateOrdersRequest(DateTime? FromDate, DateTime? ToDate);
