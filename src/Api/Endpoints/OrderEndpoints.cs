using FluentValidation;
using InformixMigration.Core.DTOs.Orders;
using InformixMigration.Core.Interfaces.Services;

namespace InformixMigration.Api.Endpoints;

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var grp = app.MapGroup("/api/orders")
                     .WithTags("Orders")
                     .WithOpenApi();

        // GET /api/orders/customer/{customerId}  — SP 6: sp_get_customer_orders
        grp.MapGet("/customer/{customerId:int}", async (
            int customerId,
            IOrderService svc,
            int days = 0,
            string? status = null) =>
        {
            var orders = await svc.GetCustomerOrdersAsync(customerId, days, status);
            return Results.Ok(orders);
        })
        .WithName("GetCustomerOrders")
        .Produces<IEnumerable<OrderResponse>>();

        // POST /api/orders  — SP 8: sp_place_order
        grp.MapPost("/", async (
            PlaceOrderRequest req,
            IOrderService svc,
            IValidator<PlaceOrderRequest> validator) =>
        {
            var validation = await validator.ValidateAsync(req);
            if (!validation.IsValid)
                return Results.ValidationProblem(validation.ToDictionary());

            var result = await svc.PlaceOrderAsync(req);
            return Results.Created($"/api/orders/{result.OrderId}", result);
        })
        .WithName("PlaceOrder")
        .Produces<PlaceOrderResponse>(201)
        .ProducesValidationProblem();

        // POST /api/orders/{id}/ship  — SP 9: sp_ship_order
        grp.MapPost("/{id:int}/ship", async (int id, ShipOrderRequest req, IOrderService svc) =>
        {
            var (success, message) = await svc.ShipOrderAsync(id, req);
            return success
                ? Results.Ok(new { message })
                : Results.BadRequest(new { message });
        })
        .WithName("ShipOrder");

        // PUT /api/orders/recalculate  — SP 14: sp_recalculate_order_totals
        grp.MapPut("/recalculate", async (RecalculateOrdersRequest req, IOrderService svc) =>
        {
            var (processed, updated) = await svc.RecalculateTotalsAsync(req);
            return Results.Ok(new { ordersProcessed = processed, ordersUpdated = updated });
        })
        .WithName("RecalculateOrderTotals");

        return app;
    }
}
