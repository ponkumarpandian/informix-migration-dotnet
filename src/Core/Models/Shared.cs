namespace InformixMigration.Core.Models;

public class Sale
{
    public int SaleId { get; set; }
    public int OrderId { get; set; }
    public int EmployeeId { get; set; }
    public DateTime SaleDate { get; set; } = DateTime.UtcNow;
    public decimal CommissionAmt { get; set; }

    // Navigation
    public Order? Order { get; set; }
    public Employee? Employee { get; set; }
}


public class Category
{
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int? ParentId { get; set; }
    public string? Description { get; set; }

    // Navigation
    public Category? Parent { get; set; }
    public ICollection<Category> Children { get; set; } = [];
    public ICollection<Product> Products { get; set; } = [];
}

public class Employee
{
    public int EmployeeId { get; set; }
    public int? ManagerId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Department { get; set; }
    public string? JobTitle { get; set; }
    public DateTime? HireDate { get; set; }
    public decimal? Salary { get; set; }
    public decimal CommissionPct { get; set; }
    public string Status { get; set; } = "A";
}

public class Promotion
{
    public int PromoId { get; set; }
    public string PromoCode { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string DiscountType { get; set; } = "P"; // P=Percent, A=Amount
    public decimal DiscountValue { get; set; }
    public decimal MinOrderAmt { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int MaxUses { get; set; }
    public int TimesUsed { get; set; }
    public string Status { get; set; } = "A";
}

public class AuditLog
{
    public int LogId { get; set; }
    public string TableName { get; set; } = string.Empty;
    public int RecordId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? ChangedBy { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}
