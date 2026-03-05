using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEndpointsApiExplorer();

var app = builder.Build();

// -----------------------------------------------------------------------
// EventHandler receives Pub/Sub PUSH messages from Eventarc.
// Eventarc sends a CloudEvent (HTTP POST) to the Cloud Run service.
// The body is a Pub/Sub message envelope:
//   { "message": { "data": "<base64 json>", "attributes": { "eventType": "..." } } }
// -----------------------------------------------------------------------

app.MapPost("/events/customer-inserted", async (
    [FromBody] PubSubEnvelope envelope,
    ILogger<Program> logger) =>
{
    var json = DecodeData(envelope.message?.data);
    logger.LogInformation("[customer-inserted] Payload: {Json}", json);
    // TODO: Trigger CRM sync, send welcome email via SendGrid, etc.
    // Example: await crmService.SyncNewCustomerAsync(JsonSerializer.Deserialize<CustomerInsertedEvent>(json));
    return Results.Ok();
})
.WithName("HandleCustomerInserted");

app.MapPost("/events/customer-delete-attempted", async (
    [FromBody] PubSubEnvelope envelope,
    ILogger<Program> logger) =>
{
    var json = DecodeData(envelope.message?.data);
    logger.LogInformation("[customer-delete-attempted] Guard check payload: {Json}", json);
    // Mirrors Informix trg_customers_delete → sp_guard_customer_delete
    // Validate business rules before allowing downstream delete cascade
    return Results.Ok();
})
.WithName("HandleCustomerDeleteAttempted");

app.MapPost("/events/order-items-added", async (
    [FromBody] PubSubEnvelope envelope,
    ILogger<Program> logger) =>
{
    var json = DecodeData(envelope.message?.data);
    logger.LogInformation("[order-items-added] Order state sync: {Json}", json);
    // Mirrors Informix trg_order_items_after_insert → sp_sync_order_status
    // Promote PENDING → PROCESSING in downstream systems (ERP, WMS, etc.)
    return Results.Ok();
})
.WithName("HandleOrderItemsAdded");

app.MapPost("/events/inventory-updated", async (
    [FromBody] PubSubEnvelope envelope,
    ILogger<Program> logger) =>
{
    var json = DecodeData(envelope.message?.data);
    logger.LogInformation("[inventory-updated] Inventory change: {Json}", json);
    // Check reorder threshold, trigger purchase order in procurement system
    return Results.Ok();
})
.WithName("HandleInventoryUpdated");

app.MapPost("/events/order-placed", (
    [FromBody] PubSubEnvelope envelope,
    ILogger<Program> logger) =>
{
    var json = DecodeData(envelope.message?.data);
    logger.LogInformation("[order-placed] New order event: {Json}", json);
    // Notify fulfilment, send order confirmation email
    return Results.Ok();
})
.WithName("HandleOrderPlaced");

app.MapPost("/events/order-shipped", (
    [FromBody] PubSubEnvelope envelope,
    ILogger<Program> logger) =>
{
    var json = DecodeData(envelope.message?.data);
    logger.LogInformation("[order-shipped] Shipment event: {Json}", json);
    // Send shipping confirmation, update logistics tracking
    return Results.Ok();
})
.WithName("HandleOrderShipped");

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));

app.Run();

// -----------------------------------------------------------------------
// Helpers
// -----------------------------------------------------------------------
static string DecodeData(string? base64)
{
    if (string.IsNullOrWhiteSpace(base64)) return "{}";
    var bytes = Convert.FromBase64String(base64);
    return System.Text.Encoding.UTF8.GetString(bytes);
}

/// <summary>Pub/Sub push message envelope from Eventarc.</summary>
record PubSubEnvelope(PubSubMessage? message);
record PubSubMessage(string? data, Dictionary<string, string>? attributes, string? messageId);
