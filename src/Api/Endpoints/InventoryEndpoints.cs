using FluentValidation;
using InformixMigration.Core.DTOs.Inventory;
using InformixMigration.Core.Interfaces.Services;

namespace InformixMigration.Api.Endpoints;

public static class InventoryEndpoints
{
    public static IEndpointRouteBuilder MapInventoryEndpoints(this IEndpointRouteBuilder app)
    {
        var grp = app.MapGroup("/api/inventory")
                     .WithTags("Inventory")
                     .WithOpenApi();

        // GET /api/inventory/{productId}  — SP 4: sp_get_stock
        grp.MapGet("/{productId:int}", async (int productId, IInventoryService svc) =>
            Results.Ok(await svc.GetStockAsync(productId)))
            .WithName("GetStock")
            .Produces<IEnumerable<StockResponse>>();

        // PUT /api/inventory  — SP 5: sp_upsert_inventory
        grp.MapPut("/", async (UpsertInventoryRequest req, IInventoryService svc) =>
        {
            var result = await svc.UpsertInventoryAsync(req);
            return Results.Ok(new { result }); // 1=Inserted, 2=Updated
        })
        .WithName("UpsertInventory");

        // POST /api/inventory/transfer  — SP 13: sp_transfer_stock
        grp.MapPost("/transfer", async (
            TransferStockRequest req,
            IInventoryService svc,
            IValidator<TransferStockRequest> validator) =>
        {
            var validation = await validator.ValidateAsync(req);
            if (!validation.IsValid)
                return Results.ValidationProblem(validation.ToDictionary());

            var result = await svc.TransferStockAsync(req);
            return result.Success ? Results.Ok(result) : Results.BadRequest(result);
        })
        .WithName("TransferStock")
        .Produces<OperationResultResponse>();

        // PUT /api/inventory/bulk-price-update  — SP 16: sp_bulk_price_update
        grp.MapPut("/bulk-price-update", async (BulkPriceUpdateRequest req, IInventoryService svc) =>
        {
            var (total, updated, skipped) = await svc.BulkPriceUpdateAsync(req);
            return Results.Ok(new { total, updated, skipped });
        })
        .WithName("BulkPriceUpdate");

        // GET /api/inventory/low-stock  — SP 17: sp_low_stock_report
        grp.MapGet("/low-stock", async (IInventoryService svc, string? warehouseCode = null) =>
            Results.Ok(await svc.GetLowStockReportAsync(warehouseCode)))
            .WithName("LowStockReport");

        return app;
    }
}
