-- =============================================================================
-- IBM Informix - Seed Data (no stored procedures)
-- File: 05_seed_data.sql
-- Description: INSERT-only seed data for local dev / testing
--              informix default DATE format requires MM/DD/YYYY
-- =============================================================================

-- Categories (top-level)
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Electronics',    NULL, 'Electronic devices and accessories');
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Clothing',       NULL, 'Apparel and fashion');
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Home & Garden',  NULL, 'Home, garden, and outdoor products');

-- Sub-categories
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Laptops',        1, 'Notebook computers');
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Smartphones',    1, 'Mobile phones');
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Men''s Wear',    2, 'Men''s clothing');
INSERT INTO categories (category_name, parent_id, description) VALUES
    ('Women''s Wear',  2, 'Women''s clothing');

-- Products
INSERT INTO products (category_id, product_code, product_name, description, unit_price, cost_price, reorder_level) VALUES
    (4, 'LAP-001', 'ProBook 15 Laptop',      '15-inch business laptop',   899.99,  540.00, 5);
INSERT INTO products (category_id, product_code, product_name, description, unit_price, cost_price, reorder_level) VALUES
    (4, 'LAP-002', 'UltraSlim 13 Laptop',    '13-inch ultrabook',         1199.99, 720.00, 3);
INSERT INTO products (category_id, product_code, product_name, description, unit_price, cost_price, reorder_level) VALUES
    (5, 'PHN-001', 'Galaxy X20 Smartphone',  'Android flagship phone',    699.99,  385.00, 10);
INSERT INTO products (category_id, product_code, product_name, description, unit_price, cost_price, reorder_level) VALUES
    (5, 'PHN-002', 'iPhone Lite 14',         'Apple smartphone',          799.99,  440.00, 8);
INSERT INTO products (category_id, product_code, product_name, description, unit_price, cost_price, reorder_level) VALUES
    (6, 'CLO-001', 'Classic Oxford Shirt',   'Men''s formal shirt',        49.99,   18.00, 20);
INSERT INTO products (category_id, product_code, product_name, description, unit_price, cost_price, reorder_level) VALUES
    (7, 'CLO-002', 'Floral Summer Dress',    'Women''s casual dress',      59.99,   22.00, 15);

-- Employees
INSERT INTO employees (first_name, last_name, email, department, job_title,
                       hire_date, salary, commission_pct) VALUES
    ('Sarah', 'Johnson', 'sarah.j@store.com', 'Sales', 'Senior Rep',
     '03/15/2020', 65000.00, 2.50);
INSERT INTO employees (first_name, last_name, email, department, job_title,
                       hire_date, salary, commission_pct) VALUES
    ('Mike',  'Chen',    'mike.c@store.com',  'Sales', 'Sales Rep',
     '07/01/2021', 52000.00, 2.00);

-- Inventory
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (1, 'WH-EAST', 50,  0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (1, 'WH-WEST', 30,  0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (2, 'WH-EAST', 25,  0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (3, 'WH-EAST', 100, 0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (3, 'WH-WEST', 80,  0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (4, 'WH-EAST', 60,  0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (5, 'WH-EAST', 200, 0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (5, 'WH-WEST', 150, 0);
INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand, quantity_reserved) VALUES (6, 'WH-EAST', 120, 0);

-- Customers
INSERT INTO customers (first_name, last_name, email, phone, address, city, state, zip_code, country) VALUES
    ('Alice', 'Morgan', 'alice.morgan@email.com', '555-0101', '123 Maple St', 'Springfield', 'IL', '62701', 'USA');
INSERT INTO customers (first_name, last_name, email, phone, address, city, state, zip_code, country) VALUES
    ('Bob',   'Nguyen', 'bob.nguyen@email.com',   '555-0202', '456 Oak Ave',  'Portland',    'OR', '97201', 'USA');
INSERT INTO customers (first_name, last_name, email, phone, address, city, state, zip_code, country) VALUES
    ('Carol', 'Smith',  'carol.smith@email.com',  '555-0303', '789 Pine Rd',  'Austin',      'TX', '78701', 'USA');

-- Promotions
INSERT INTO promotions (promo_code, description, discount_type, discount_value,
                        min_order_amt, start_date, end_date, max_uses) VALUES
    ('SAVE10',  '10% off any order',          'P', 10.00,    0.00,   '01/01/2025', '12/31/2026', 0);
INSERT INTO promotions (promo_code, description, discount_type, discount_value,
                        min_order_amt, start_date, end_date, max_uses) VALUES
    ('FLAT50',  '$50 off orders over $500',   'A', 50.00,  500.00,   '01/01/2025', '12/31/2026', 100);
INSERT INTO promotions (promo_code, description, discount_type, discount_value,
                        min_order_amt, start_date, end_date, max_uses) VALUES
    ('VIP20',   '20% VIP customer discount',  'P', 20.00,  100.00,   '01/01/2025', '12/31/2026', 50);

-- Orders
INSERT INTO orders (customer_id, required_date, status, payment_method,
                    subtotal, tax_amount, shipping_cost, total_amount, notes) VALUES
    (1, '03/10/2026', 'CONFIRMED', 'CREDIT', 899.99, 72.00, 9.99, 981.98, 'Gift wrap please');
INSERT INTO orders (customer_id, required_date, status, payment_method,
                    subtotal, tax_amount, shipping_cost, total_amount) VALUES
    (2, '03/15/2026', 'PENDING', 'PAYPAL', 1399.98, 112.00, 0.00, 1511.98);

-- Order Items
INSERT INTO order_items (order_id, product_id, quantity, unit_price, discount_pct, line_total, warehouse_code) VALUES
    (1, 1, 1, 899.99, 0.00, 899.99, 'WH-EAST');
INSERT INTO order_items (order_id, product_id, quantity, unit_price, discount_pct, line_total, warehouse_code) VALUES
    (2, 3, 1, 699.99, 0.00, 699.99, 'WH-EAST');
INSERT INTO order_items (order_id, product_id, quantity, unit_price, discount_pct, line_total, warehouse_code) VALUES
    (2, 4, 1, 799.99, 0.00, 799.99, 'WH-EAST');

-- Sales (commission tracking)
INSERT INTO sales (order_id, employee_id, sale_date, commission_amt) VALUES
    (1, 1, TODAY, 22.50);
INSERT INTO sales (order_id, employee_id, sale_date, commission_amt) VALUES
    (2, 2, TODAY, 28.00);
