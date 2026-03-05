using InformixMigration.Core.DTOs.Reports;

namespace InformixMigration.Core.Interfaces.Repositories;

public interface IReportRepository
{
    Task<IEnumerable<MonthlySalesRow>> GetMonthlySalesAsync(int year, int month);
    Task<IEnumerable<CommissionRow>> GetCommissionsAsync(int year, int month);
    Task<IEnumerable<TopCustomerRow>> GetTopCustomersAsync(int limit, decimal minSpend);
}
