-- =============================================================================
-- IBM Informix - Sample Data & Usage Examples
-- File: 05_sample_data_and_usage.sql
-- Description: Seed data and EXECUTE examples to exercise all stored procedures
-- =============================================================================


-- ============================================================================
-- SECTION 1: SEED DATA
-- ============================================================================

-- Categories
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Electronics',    NULL, 'Electronic devices and accessories');
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Clothing',       NULL, 'Apparel and fashion');
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Home & Garden',  NULL, 'Home, garden, and outdoor products');

-- Sub-categories (parent_id references above rows; adjust IDs as inserted)
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Laptops',        1, 'Notebook computers');
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Smartphones',    1, 'Mobile phones');
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Men''s Wear',    2, 'Men''s clothing');
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Women''s Wear',  2, 'Women''s clothing');

-- Products
INSERT INTO products (category_id, product_code, product_name, unit_price, cost_price, reorder_level) VALUES
    (4, 'LAP-001', 'ProBook 15 Laptop',         899.99,  540.00, 5);
INSERT INTO products (category_id, product_code, product_name, unit_price, cost_price, reorder_level) VALUES
    (4, 'LAP-002', 'UltraSlim 13 Laptop',       1199.99, 720.00, 3);
INSERT INTO products (category_id, product_code, product_name, unit_price, cost_price, reorder_level) VALUES
    (5, 'PHN-001', 'Galaxy X20 Smartphone',     699.99,  385.00, 10);
INSERT INTO products (category_id, product_code, product_name, unit_price, cost_price, reorder_level) VALUES
    (5, 'PHN-002', 'iPhone Lite 14',            799.99,  440.00, 8);
INSERT INTO products (category_id, product_code, product_name, unit_price, cost_price, reorder_level) VALUES
    (6, 'CLO-001', 'Classic Oxford Shirt',       49.99,   18.00, 20);
INSERT INTO products (category_id, product_code, product_name, unit_price, cost_price, reorder_level) VALUES
    (7, 'CLO-002', 'Floral Summer Dress',        59.99,   22.00, 15);

-- Employees
INSERT INTO employees (first_name, last_name, email, department, job_title,
                       hire_date, salary, commission_pct) VALUES
    ('Sarah', 'Johnson', 'sarah.j@store.com', 'Sales', 'Senior Rep',
     '2020-03-15', 65000.00, 2.50);
INSERT INTO employees (first_name, last_name, email, department, job_title,
                       hire_date, salary, commission_pct) VALUES
    ('Mike',  'Chen',    'mike.c@store.com',  'Sales', 'Sales Rep',
     '2021-07-01', 52000.00, 2.00);

-- Inventory (warehouse codes: WH-EAST, WH-WEST)
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (1, 'WH-EAST', 50,  0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (1, 'WH-WEST', 30,  0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (2, 'WH-EAST', 25,  0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (3, 'WH-EAST', 100, 0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (3, 'WH-WEST', 80,  0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (4, 'WH-EAST', 60,  0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (5, 'WH-EAST', 200, 0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (5, 'WH-WEST', 150, 0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (6, 'WH-EAST', 120, 0);

-- Promotions
INSERT INTO promotions (promo_code, description, discount_type, discount_value,
                        min_order_amt, start_date, end_date, max_uses) VALUES
    ('SAVE10',  '10% off any order',          'P', 10.00,    0.00,   '2025-01-01', '2026-12-31', 0);
INSERT INTO promotions (promo_code, description, discount_type, discount_value,
                        min_order_amt, start_date, end_date, max_uses) VALUES
    ('FLAT50',  '$50 off orders over $500',   'A', 50.00,  500.00,   '2025-01-01', '2026-12-31', 100);
INSERT INTO promotions (promo_code, description, discount_type, discount_value,
                        min_order_amt, start_date, end_date, max_uses) VALUES
    ('VIP20',   '20% VIP customer discount',  'P', 20.00,  100.00,   '2025-01-01', '2026-12-31', 50);


-- ============================================================================
-- SECTION 2: USAGE EXAMPLES
-- ============================================================================

-- ----------------------------------------------------------------------------
-- Example 1: Add a new customer (SP 2)
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_add_customer(
    'Alice', 'Morgan', 'alice.morgan@email.com',
    '555-0101', '123 Maple St', 'Springfield', 'IL', '62701', 'USA'
);
-- Returns: new customer_id

EXECUTE PROCEDURE sp_add_customer(
    'Bob', 'Nguyen', 'bob.nguyen@email.com',
    '555-0202', '456 Oak Ave', 'Portland', 'OR', '97201', 'USA'
);


-- ----------------------------------------------------------------------------
-- Example 2: Get customer details (SP 1)
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_get_customer(1);


-- ----------------------------------------------------------------------------
-- Example 3: Update customer status (SP 3)
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_update_customer_status(1, 'A', 'admin');


-- ----------------------------------------------------------------------------
-- Example 4: Check product stock across warehouses (SP 4)
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_get_stock(1);   -- ProBook 15 Laptop
EXECUTE PROCEDURE sp_get_stock(3);   -- Galaxy X20 Smartphone


-- ----------------------------------------------------------------------------
-- Example 5: Upsert inventory (SP 5)
-- ----------------------------------------------------------------------------
-- Add 20 units of product 2 to WH-WEST (new record)
EXECUTE PROCEDURE sp_upsert_inventory(2, 'WH-WEST', 20);
-- Add 10 more units to existing record
EXECUTE PROCEDURE sp_upsert_inventory(1, 'WH-EAST', 10);


-- ----------------------------------------------------------------------------
-- Example 6: Place an order (SP 8)
-- Caller must first populate a temp table with items
-- ----------------------------------------------------------------------------
CREATE TEMP TABLE temp_order_items (
    product_id  INTEGER,
    quantity    INTEGER
) WITH NO LOG;

-- Order: 1x ProBook laptop + 2x Galaxy smartphones
INSERT INTO temp_order_items VALUES (1, 1);
INSERT INTO temp_order_items VALUES (3, 2);

EXECUTE PROCEDURE sp_place_order(
    1,          -- customer_id
    'CREDIT',   -- payment_method
    'SAVE10',   -- promo_code (10% off)
    'WH-EAST',  -- warehouse
    'Gift wrap please'
);
-- Returns: order_id, subtotal, discount, tax, total

DROP TABLE temp_order_items;


-- ----------------------------------------------------------------------------
-- Example 7: Get customer orders with optional filters (SP 6)
-- ----------------------------------------------------------------------------
-- All orders for customer 1
EXECUTE PROCEDURE sp_get_customer_orders(1, 0, NULL);

-- Orders from last 90 days, CONFIRMED status only
EXECUTE PROCEDURE sp_get_customer_orders(1, 90, 'CONFIRMED');


-- ----------------------------------------------------------------------------
-- Example 8: Ship an order (SP 9)
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_ship_order(1, 'warehouse_system');


-- ----------------------------------------------------------------------------
-- Example 9: Run monthly sales report (SP 10)
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_monthly_sales_report(2026, 3);


-- ----------------------------------------------------------------------------
-- Example 10: Calculate employee commissions (SP 11)
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_calculate_commissions(2026, 3);


-- ----------------------------------------------------------------------------
-- Example 11: Top 5 customers spending at least $100 (SP 12)
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_top_customers_report(5, 100.00);


-- ----------------------------------------------------------------------------
-- Example 12: Transfer stock between warehouses (SP 13)
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_transfer_stock(1, 'WH-EAST', 'WH-WEST', 10, 'logistics');


-- ----------------------------------------------------------------------------
-- Example 13: Recalculate order totals for a date range (SP 14)
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_recalculate_order_totals('2026-01-01', '2026-03-31');


-- ----------------------------------------------------------------------------
-- Example 14: Get the full category tree starting from Electronics (SP 15)
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_get_category_tree(1);


-- ----------------------------------------------------------------------------
-- Example 15: Bulk price update for Laptops category (SP 16)
-- 5% increase, min $499.99, max $9999.99
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_bulk_price_update(4, 5.00, 499.99, 9999.99, 'pricing_team');


-- ----------------------------------------------------------------------------
-- Example 16: Low stock report for all warehouses (SP 17)
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_low_stock_report(NULL);

-- For a specific warehouse
EXECUTE PROCEDURE sp_low_stock_report('WH-EAST');


-- ----------------------------------------------------------------------------
-- Example 17: Purge cancelled orders older than 60 days (SP 7)
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_purge_cancelled_orders(60, 'admin');


-- ----------------------------------------------------------------------------
-- Example 18: Merge two duplicate customers (SP 18)
-- Keep customer 1, absorb customer 2
-- ----------------------------------------------------------------------------
EXECUTE PROCEDURE sp_merge_customers(1, 2, 'data_team');
