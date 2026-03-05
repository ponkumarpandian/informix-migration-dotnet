using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using InformixMigration.Core.Models;

namespace InformixMigration.Infrastructure.Data.Configurations;

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> b)
    {
        b.ToTable("customers");
        b.HasKey(c => c.CustomerId);
        b.Property(c => c.CustomerId).HasColumnName("customer_id").ValueGeneratedOnAdd();
        b.Property(c => c.FirstName).HasColumnName("first_name").HasMaxLength(50).IsRequired();
        b.Property(c => c.LastName).HasColumnName("last_name").HasMaxLength(50).IsRequired();
        b.Property(c => c.Email).HasColumnName("email").HasMaxLength(100).IsRequired();
        b.Property(c => c.Phone).HasColumnName("phone").HasMaxLength(20);
        b.Property(c => c.Address).HasColumnName("address").HasMaxLength(200);
        b.Property(c => c.City).HasColumnName("city").HasMaxLength(50);
        b.Property(c => c.State).HasColumnName("state").HasMaxLength(50);
        b.Property(c => c.ZipCode).HasColumnName("zip_code").HasMaxLength(10);
        b.Property(c => c.Country).HasColumnName("country").HasMaxLength(50).HasDefaultValue("USA");
        b.Property(c => c.CreditLimit).HasColumnName("credit_limit").HasColumnType("DECIMAL(12,2)");
        b.Property(c => c.LoyaltyPoints).HasColumnName("loyalty_points");
        b.Property(c => c.Status).HasColumnName("status").HasMaxLength(1);
        b.Property(c => c.CreatedDate).HasColumnName("created_date");
        b.HasIndex(c => c.Email).IsUnique();
    }
}

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.ToTable("orders");
        b.HasKey(o => o.OrderId);
        b.Property(o => o.OrderId).HasColumnName("order_id").ValueGeneratedOnAdd();
        b.Property(o => o.CustomerId).HasColumnName("customer_id");
        b.Property(o => o.OrderDate).HasColumnName("order_date");
        b.Property(o => o.RequiredDate).HasColumnName("required_date");
        b.Property(o => o.ShippedDate).HasColumnName("shipped_date");
        b.Property(o => o.Status).HasColumnName("status").HasMaxLength(20).HasDefaultValue("PENDING");
        b.Property(o => o.PaymentMethod).HasColumnName("payment_method").HasMaxLength(20);
        b.Property(o => o.Subtotal).HasColumnName("subtotal").HasColumnType("DECIMAL(12,2)");
        b.Property(o => o.TaxAmount).HasColumnName("tax_amount").HasColumnType("DECIMAL(12,2)");
        b.Property(o => o.DiscountAmount).HasColumnName("discount_amount").HasColumnType("DECIMAL(12,2)");
        b.Property(o => o.ShippingCost).HasColumnName("shipping_cost").HasColumnType("DECIMAL(10,2)");
        b.Property(o => o.TotalAmount).HasColumnName("total_amount").HasColumnType("DECIMAL(12,2)");
        b.Property(o => o.Notes).HasColumnName("notes").HasMaxLength(500);
        b.HasOne(o => o.Customer).WithMany(c => c.Orders)
            .HasForeignKey(o => o.CustomerId);
    }
}

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> b)
    {
        b.ToTable("order_items");
        b.HasKey(i => i.ItemId);
        b.Property(i => i.ItemId).HasColumnName("item_id").ValueGeneratedOnAdd();
        b.Property(i => i.OrderId).HasColumnName("order_id");
        b.Property(i => i.ProductId).HasColumnName("product_id");
        b.Property(i => i.Quantity).HasColumnName("quantity");
        b.Property(i => i.UnitPrice).HasColumnName("unit_price").HasColumnType("DECIMAL(12,2)");
        b.Property(i => i.DiscountPct).HasColumnName("discount_pct").HasColumnType("DECIMAL(5,2)");
        b.Property(i => i.LineTotal).HasColumnName("line_total").HasColumnType("DECIMAL(12,2)");
        b.Property(i => i.WarehouseCode).HasColumnName("warehouse_code").HasMaxLength(10);
        b.HasOne(i => i.Order).WithMany(o => o.OrderItems).HasForeignKey(i => i.OrderId);
        b.HasOne(i => i.Product).WithMany().HasForeignKey(i => i.ProductId);
    }
}

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.ToTable("products");
        b.HasKey(p => p.ProductId);
        b.Property(p => p.ProductId).HasColumnName("product_id").ValueGeneratedOnAdd();
        b.Property(p => p.CategoryId).HasColumnName("category_id");
        b.Property(p => p.ProductCode).HasColumnName("product_code").HasMaxLength(20).IsRequired();
        b.Property(p => p.ProductName).HasColumnName("product_name").HasMaxLength(200).IsRequired();
        b.Property(p => p.Description).HasColumnName("description").HasMaxLength(1000);
        b.Property(p => p.UnitPrice).HasColumnName("unit_price").HasColumnType("DECIMAL(12,2)");
        b.Property(p => p.CostPrice).HasColumnName("cost_price").HasColumnType("DECIMAL(12,2)");
        b.Property(p => p.ReorderLevel).HasColumnName("reorder_level");
        b.Property(p => p.Status).HasColumnName("status").HasMaxLength(1);
        b.Property(p => p.CreatedDate).HasColumnName("created_date");
        b.HasIndex(p => p.ProductCode).IsUnique();
    }
}

public class InventoryConfiguration : IEntityTypeConfiguration<Inventory>
{
    public void Configure(EntityTypeBuilder<Inventory> b)
    {
        b.ToTable("inventory");
        b.HasKey(i => i.InventoryId);
        b.Property(i => i.InventoryId).HasColumnName("inventory_id").ValueGeneratedOnAdd();
        b.Property(i => i.ProductId).HasColumnName("product_id");
        b.Property(i => i.WarehouseCode).HasColumnName("warehouse_code").HasMaxLength(10);
        b.Property(i => i.QuantityOnHand).HasColumnName("quantity_on_hand");
        b.Property(i => i.QuantityReserved).HasColumnName("quantity_reserved");
        b.Property(i => i.LastUpdated).HasColumnName("last_updated");
        b.HasOne(i => i.Product).WithMany(p => p.InventoryRecords).HasForeignKey(i => i.ProductId);
        b.HasIndex(i => new { i.ProductId, i.WarehouseCode }).IsUnique();
    }
}

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.ToTable("categories");
        b.HasKey(c => c.CategoryId);
        b.Property(c => c.CategoryId).HasColumnName("category_id").ValueGeneratedOnAdd();
        b.Property(c => c.CategoryName).HasColumnName("category_name").HasMaxLength(100).IsRequired();
        b.Property(c => c.ParentId).HasColumnName("parent_id");
        b.Property(c => c.Description).HasColumnName("description").HasMaxLength(500);
        b.HasOne(c => c.Parent).WithMany(c => c.Children).HasForeignKey(c => c.ParentId);
    }
}

public class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> b)
    {
        b.ToTable("employees");
        b.HasKey(e => e.EmployeeId);
        b.Property(e => e.EmployeeId).HasColumnName("employee_id").ValueGeneratedOnAdd();
        b.Property(e => e.ManagerId).HasColumnName("manager_id");
        b.Property(e => e.FirstName).HasColumnName("first_name").HasMaxLength(50).IsRequired();
        b.Property(e => e.LastName).HasColumnName("last_name").HasMaxLength(50).IsRequired();
        b.Property(e => e.Email).HasColumnName("email").HasMaxLength(100).IsRequired();
        b.Property(e => e.Department).HasColumnName("department").HasMaxLength(50);
        b.Property(e => e.JobTitle).HasColumnName("job_title").HasMaxLength(100);
        b.Property(e => e.HireDate).HasColumnName("hire_date");
        b.Property(e => e.Salary).HasColumnName("salary").HasColumnType("DECIMAL(12,2)");
        b.Property(e => e.CommissionPct).HasColumnName("commission_pct").HasColumnType("DECIMAL(5,2)");
        b.Property(e => e.Status).HasColumnName("status").HasMaxLength(1);
    }
}

public class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
{
    public void Configure(EntityTypeBuilder<Promotion> b)
    {
        b.ToTable("promotions");
        b.HasKey(p => p.PromoId);
        b.Property(p => p.PromoId).HasColumnName("promo_id").ValueGeneratedOnAdd();
        b.Property(p => p.PromoCode).HasColumnName("promo_code").HasMaxLength(20).IsRequired();
        b.Property(p => p.Description).HasColumnName("description").HasMaxLength(200);
        b.Property(p => p.DiscountType).HasColumnName("discount_type").HasMaxLength(1);
        b.Property(p => p.DiscountValue).HasColumnName("discount_value").HasColumnType("DECIMAL(10,2)");
        b.Property(p => p.MinOrderAmt).HasColumnName("min_order_amt").HasColumnType("DECIMAL(12,2)");
        b.Property(p => p.StartDate).HasColumnName("start_date");
        b.Property(p => p.EndDate).HasColumnName("end_date");
        b.Property(p => p.MaxUses).HasColumnName("max_uses");
        b.Property(p => p.TimesUsed).HasColumnName("times_used");
        b.Property(p => p.Status).HasColumnName("status").HasMaxLength(1);
        b.HasIndex(p => p.PromoCode).IsUnique();
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("audit_log");
        b.HasKey(a => a.LogId);
        b.Property(a => a.LogId).HasColumnName("log_id").ValueGeneratedOnAdd();
        b.Property(a => a.TableName).HasColumnName("table_name").HasMaxLength(50).IsRequired();
        b.Property(a => a.RecordId).HasColumnName("record_id");
        b.Property(a => a.Action).HasColumnName("action").HasMaxLength(10).IsRequired();
        b.Property(a => a.OldValue).HasColumnName("old_value").HasMaxLength(2000);
        b.Property(a => a.NewValue).HasColumnName("new_value").HasMaxLength(2000);
        b.Property(a => a.ChangedBy).HasColumnName("changed_by").HasMaxLength(50);
        b.Property(a => a.ChangedAt).HasColumnName("changed_at");
    }
}

public class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> b)
    {
        b.ToTable("sales");
        b.HasKey(s => s.SaleId);
        b.Property(s => s.SaleId).HasColumnName("sale_id").ValueGeneratedOnAdd();
        b.Property(s => s.OrderId).HasColumnName("order_id");
        b.Property(s => s.EmployeeId).HasColumnName("employee_id");
        b.Property(s => s.SaleDate).HasColumnName("sale_date");
        b.Property(s => s.CommissionAmt).HasColumnName("commission_amt").HasColumnType("DECIMAL(12,2)");
        b.HasOne(s => s.Order).WithMany().HasForeignKey(s => s.OrderId);
        b.HasOne(s => s.Employee).WithMany().HasForeignKey(s => s.EmployeeId);
    }
}
