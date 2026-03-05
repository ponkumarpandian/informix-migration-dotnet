using InformixMigration.Core.DTOs.Customers;
using InformixMigration.Core.Models;

namespace InformixMigration.Core.Interfaces.Repositories;

public interface ICustomerRepository
{
    Task<CustomerResponse?> GetByIdAsync(int customerId);
    Task<int> AddAsync(CreateCustomerRequest request);
    Task<int> UpdateStatusAsync(int customerId, string newStatus, string changedBy);
    Task<int> PurgeCancelledOrdersAsync(int olderThanDays, string changedBy);
    Task<(bool Success, string Message)> MergeAsync(int keepId, int mergeId, string mergedBy);
    Task<IEnumerable<Customer>> GetAllActiveAsync();
}
