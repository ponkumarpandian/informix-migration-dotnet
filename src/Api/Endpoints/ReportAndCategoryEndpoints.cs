using InformixMigration.Core.Interfaces.Services;

namespace InformixMigration.Api.Endpoints;

public static class ReportEndpoints
{
    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        var grp = app.MapGroup("/api/reports")
                     .WithTags("Reports")
                     .WithOpenApi();

        // GET /api/reports/sales/monthly?year=2026&month=3  — SP 10
        grp.MapGet("/sales/monthly", async (IReportService svc, int year, int month) =>
            Results.Ok(await svc.GetMonthlySalesAsync(year, month)))
            .WithName("MonthlySalesReport");

        // GET /api/reports/commissions?year=2026&month=3  — SP 11
        grp.MapGet("/commissions", async (IReportService svc, int year, int month) =>
            Results.Ok(await svc.GetCommissionsAsync(year, month)))
            .WithName("CommissionsReport");

        // GET /api/reports/top-customers?limit=10&minSpend=100  — SP 12
        grp.MapGet("/top-customers", async (
            IReportService svc,
            int limit = 10,
            decimal minSpend = 0m) =>
            Results.Ok(await svc.GetTopCustomersAsync(limit, minSpend)))
            .WithName("TopCustomersReport");

        return app;
    }
}

public static class CategoryEndpoints
{
    public static IEndpointRouteBuilder MapCategoryEndpoints(this IEndpointRouteBuilder app)
    {
        var grp = app.MapGroup("/api/categories")
                     .WithTags("Categories")
                     .WithOpenApi();

        // GET /api/categories/{id}/tree  — SP 15: sp_get_category_tree
        grp.MapGet("/{id:int}/tree", async (int id, ICategoryService svc) =>
            Results.Ok(await svc.GetCategoryTreeAsync(id)))
            .WithName("GetCategoryTree");

        return app;
    }
}
