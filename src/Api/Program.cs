using InformixMigration.Application;
using InformixMigration.Infrastructure;
using InformixMigration.Api.Endpoints;
using InformixMigration.Api.Middleware;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// -----------------------------------------------------------------------
// DI — Application + Infrastructure (EF Core, Repositories, UoW, Pub/Sub)
// -----------------------------------------------------------------------
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// -----------------------------------------------------------------------
// Swagger / OpenAPI
// -----------------------------------------------------------------------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Informix Migration API",
        Version = "v1",
        Description = "REST API wrapping IBM Informix stored procedures. " +
                      "Deployed on GCP Cloud Run. Events published to Cloud Pub/Sub."
    });
});

// -----------------------------------------------------------------------
// Problem Details (RFC 7807-compliant error responses)
// -----------------------------------------------------------------------
builder.Services.AddProblemDetails();

var app = builder.Build();

// -----------------------------------------------------------------------
// Middleware pipeline
// -----------------------------------------------------------------------
app.UseMiddleware<GlobalExceptionMiddleware>();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Informix Migration API v1");
    c.RoutePrefix = "swagger";
});

// -----------------------------------------------------------------------
// Route groups
// -----------------------------------------------------------------------
app.MapCustomerEndpoints();
app.MapOrderEndpoints();
app.MapInventoryEndpoints();
app.MapReportEndpoints();
app.MapCategoryEndpoints();

// Health check (Cloud Run uses this for liveness/readiness probes)
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow }))
   .WithName("HealthCheck")
   .WithTags("Health");

app.Run();

// Required for WebApplicationFactory in integration tests
public partial class Program { }
