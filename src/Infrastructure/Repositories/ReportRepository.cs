using InformixMigration.Core.DTOs.Reports;
using InformixMigration.Core.Interfaces.Repositories;
using InformixMigration.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InformixMigration.Infrastructure.Repositories;

/// <summary>
/// ReportRepository — all aggregation queries written as EF Core LINQ expressions.
/// Equivalent logic to sp_monthly_sales_report, sp_calculate_commissions,
/// and sp_top_customers_report — expressed with GroupBy, Sum, Count, Average.
/// </summary>
public class ReportRepository : IReportRepository
{
    private readonly InformixDbContext _ctx;
    public ReportRepository(InformixDbContext ctx) => _ctx = ctx;

    // ── SP 10 equivalent: sp_monthly_sales_report ────────────────────────────
    public async Task<IEnumerable<MonthlySalesRow>> GetMonthlySalesAsync(int year, int month)
    {
        var grouped = await _ctx.OrderItems
            .AsNoTracking()
            .Join(_ctx.Orders,
                oi => oi.OrderId,
                o  => o.OrderId,
                (oi, o) => new { oi, o })
            .Where(x => x.o.Status != "CANCELLED"
                     && x.o.OrderDate.Year  == year
                     && x.o.OrderDate.Month == month)
            .Join(_ctx.Products,
                x => x.oi.ProductId,
                p => p.ProductId,
                (x, p) => new { x.oi, x.o, p })
            // Fetch raw rows matching the month to bypass DB2 aggregate casting bugs
            .Select(x => new {
                x.p.ProductId,
                x.p.ProductCode,
                x.p.ProductName,
                x.p.CostPrice,
                x.oi.Quantity,
                x.oi.LineTotal
            })
            .ToListAsync();

        return grouped
            .GroupBy(x => new { x.ProductId, x.ProductCode, x.ProductName, x.CostPrice })
            .Select(g => new MonthlySalesRow(
                g.Key.ProductId,
                g.Key.ProductCode,
                g.Key.ProductName,
                g.Sum(x => x.Quantity),
                g.Sum(x => x.LineTotal),
                g.Sum(x => x.Quantity * g.Key.CostPrice),
                g.Sum(x => x.LineTotal) - g.Sum(x => x.Quantity * g.Key.CostPrice)))
            .OrderByDescending(r => r.GrossProfit);
    }

    // ── SP 11 equivalent: sp_calculate_commissions ───────────────────────────
    public async Task<IEnumerable<CommissionRow>> GetCommissionsAsync(int year, int month)
    {
        var rawSales = await _ctx.Employees
            .AsNoTracking()
            .Where(e => e.CommissionPct > 0 && e.Status == "A")
            .Join(_ctx.Set<Core.Models.Sale>(),
                e => e.EmployeeId,
                s => s.EmployeeId,
                (e, s) => new { e, s })
            .Join(_ctx.Orders,
                x => x.s.OrderId,
                o => o.OrderId,
                (x, o) => new { x.e, x.s, o })
            .Where(x => x.o.Status != "CANCELLED"
                     && x.o.OrderDate.Year  == year
                     && x.o.OrderDate.Month == month)
            .Select(x => new {
                x.e.EmployeeId,
                x.e.FirstName,
                x.e.LastName,
                x.e.CommissionPct,
                x.o.TotalAmount
            })
            .ToListAsync();

        var rows = rawSales
            .GroupBy(x => new { x.EmployeeId, x.FirstName, x.LastName, x.CommissionPct })
            .Select(g => new
            {
                g.Key.EmployeeId,
                FullName     = g.Key.FirstName + " " + g.Key.LastName,
                CommissionPct = g.Key.CommissionPct,
                SalesTotal   = g.Sum(x => x.TotalAmount)
            });

        // Apply tiered commission logic in C# (mirrors the IF/ELIF in sp_calculate_commissions)
        return rows.Select(r =>
        {
            var pct = r.SalesTotal > 10_000m
                ? r.CommissionPct + 0.5m   // 0.5% bonus tier
                : r.CommissionPct;
            var commission = r.SalesTotal * (pct / 100m);
            return new CommissionRow(r.EmployeeId, r.FullName, r.SalesTotal, commission);
        });
    }

    // ── SP 12 equivalent: sp_top_customers_report ────────────────────────────
    public async Task<IEnumerable<TopCustomerRow>> GetTopCustomersAsync(int limit, decimal minSpend)
    {
        var rawOrders = await _ctx.Customers
            .AsNoTracking()
            .Join(_ctx.Orders,
                c => c.CustomerId,
                o => o.CustomerId,
                (c, o) => new { c, o })
            .Where(x => x.o.Status != "CANCELLED")
            .Select(x => new {
                x.c.CustomerId,
                x.c.FirstName,
                x.c.LastName,
                x.c.Status,
                x.c.LoyaltyPoints,
                x.o.TotalAmount
            })
            .ToListAsync();

        var rows = rawOrders
            .GroupBy(x => new
            {
                x.CustomerId,
                x.FirstName,
                x.LastName,
                x.Status,
                x.LoyaltyPoints
            })
            .Select(g => new
            {
                g.Key.CustomerId,
                FullName     = g.Key.FirstName + " " + g.Key.LastName,
                Status       = g.Key.Status,
                OrderCount   = g.Count(),
                TotalSpent   = g.Sum(x => x.TotalAmount),
                AvgOrder     = g.Average(x => x.TotalAmount),
                LoyaltyPoints = g.Key.LoyaltyPoints
            })
            .Where(r => r.TotalSpent >= minSpend)
            .OrderByDescending(r => r.TotalSpent)
            .Take(limit);

        // Loyalty tier logic in C# (mirrors the IF/ELIF chain in the SP)
        return rows.Select(r =>
        {
            string tier = r.LoyaltyPoints switch
            {
                >= 5000 => "PLATINUM",
                >= 2000 => "GOLD",
                >= 500  => "SILVER",
                _       => "BRONZE"
            };
            return new TopCustomerRow(r.CustomerId, r.FullName, r.Status,
                r.OrderCount, r.TotalSpent, r.AvgOrder, r.LoyaltyPoints, tier);
        });
    }
}
