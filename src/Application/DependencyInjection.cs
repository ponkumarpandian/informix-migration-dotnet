using FluentValidation;
using InformixMigration.Application.Services;
using InformixMigration.Core.DTOs.Customers;
using InformixMigration.Core.DTOs.Inventory;
using InformixMigration.Core.DTOs.Orders;
using InformixMigration.Core.Interfaces.Services;
using Microsoft.Extensions.DependencyInjection;

namespace InformixMigration.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers all Application layer services (business logic + validators).
    /// No EF Core or GCP dependencies — those live in Infrastructure.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<ICategoryService, CategoryService>();

        // FluentValidation
        services.AddValidatorsFromAssemblyContaining<CreateCustomerValidator>();

        return services;
    }
}

// ---- FluentValidation Validators ----

public class CreateCustomerValidator : AbstractValidator<CreateCustomerRequest>
{
    public CreateCustomerValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(50);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(100);
        RuleFor(x => x.ZipCode).MaximumLength(10).When(x => x.ZipCode is not null);
    }
}

public class PlaceOrderValidator : AbstractValidator<PlaceOrderRequest>
{
    public PlaceOrderValidator()
    {
        RuleFor(x => x.CustomerId).GreaterThan(0);
        RuleFor(x => x.PaymentMethod).NotEmpty().Must(m =>
            new[] { "CREDIT", "DEBIT", "CASH", "PAYPAL" }.Contains(m))
            .WithMessage("Payment method must be CREDIT, DEBIT, CASH, or PAYPAL.");
        RuleFor(x => x.WarehouseCode).NotEmpty().MaximumLength(10);
        RuleFor(x => x.Items).NotEmpty().WithMessage("At least one order item is required.");
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ProductId).GreaterThan(0);
            item.RuleFor(i => i.Quantity).GreaterThan(0);
        });
    }
}

public class TransferStockValidator : AbstractValidator<TransferStockRequest>
{
    public TransferStockValidator()
    {
        RuleFor(x => x.ProductId).GreaterThan(0);
        RuleFor(x => x.FromWarehouse).NotEmpty();
        RuleFor(x => x.ToWarehouse).NotEmpty()
            .NotEqual(x => x.FromWarehouse).WithMessage("Source and destination warehouse must differ.");
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.TransferredBy).NotEmpty();
    }
}
