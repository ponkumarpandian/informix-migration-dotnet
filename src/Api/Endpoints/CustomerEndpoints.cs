using FluentValidation;
using InformixMigration.Core.DTOs.Customers;
using InformixMigration.Core.DTOs.Orders;
using InformixMigration.Core.Interfaces.Services;

namespace InformixMigration.Api.Endpoints;

public static class CustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerEndpoints(this IEndpointRouteBuilder app)
    {
        var grp = app.MapGroup("/api/customers")
                     .WithTags("Customers")
                     .WithOpenApi();

        // GET /api/customers/{id}  — SP 1: sp_get_customer
        grp.MapGet("/{id:int}", async (int id, ICustomerService svc) =>
        {
            var customer = await svc.GetCustomerAsync(id);
            return customer is null ? Results.NotFound() : Results.Ok(customer);
        })
        .WithName("GetCustomer")
        .Produces<CustomerResponse>()
        .Produces(404);

        // POST /api/customers  — SP 2: sp_add_customer
        grp.MapPost("/", async (
            CreateCustomerRequest req,
            ICustomerService svc,
            IValidator<CreateCustomerRequest> validator) =>
        {
            var validation = await validator.ValidateAsync(req);
            if (!validation.IsValid)
                return Results.ValidationProblem(validation.ToDictionary());

            var newId = await svc.CreateCustomerAsync(req);
            return Results.Created($"/api/customers/{newId}", new { customerId = newId });
        })
        .WithName("CreateCustomer")
        .Produces(201)
        .ProducesValidationProblem();

        // PUT /api/customers/{id}/status  — SP 3: sp_update_customer_status
        grp.MapPut("/{id:int}/status", async (
            int id,
            UpdateStatusRequest req,
            ICustomerService svc) =>
        {
            var rows = await svc.UpdateStatusAsync(id, req.NewStatus, req.ChangedBy);
            return rows == 0 ? Results.NotFound() : Results.Ok(new { rowsAffected = rows });
        })
        .WithName("UpdateCustomerStatus")
        .Produces<object>();

        // POST /api/customers/merge  — SP 18: sp_merge_customers
        grp.MapPost("/merge", async (MergeCustomersRequest req, ICustomerService svc) =>
        {
            var (success, message) = await svc.MergeCustomersAsync(req);
            return success ? Results.Ok(new { message }) : Results.BadRequest(new { message });
        })
        .WithName("MergeCustomers");

        // DELETE /api/customers/purge-cancelled-orders  — SP 7: sp_purge_cancelled_orders
        grp.MapDelete("/purge-cancelled-orders", async (
            int olderThanDays,
            string changedBy,
            ICustomerService svc) =>
        {
            var deleted = await svc.PurgeCancelledOrdersAsync(
                new PurgeOrdersRequest(olderThanDays, changedBy));
            return Results.Ok(new { ordersDeleted = deleted });
        })
        .WithName("PurgeCancelledOrders");

        return app;
    }
}
