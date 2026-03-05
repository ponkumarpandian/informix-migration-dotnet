namespace InformixMigration.Core.DTOs.Customers;

public record CreateCustomerRequest(
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    string? Address,
    string? City,
    string? State,
    string? ZipCode,
    string Country = "USA"
);

public record CustomerResponse(
    int CustomerId,
    string FirstName,
    string LastName,
    string Email,
    string? Phone,
    string? FullAddress,
    string Status,
    decimal CreditLimit,
    int LoyaltyPoints
);

public record UpdateStatusRequest(string NewStatus, string ChangedBy);
public record MergeCustomersRequest(int KeepId, int MergeId, string MergedBy);
