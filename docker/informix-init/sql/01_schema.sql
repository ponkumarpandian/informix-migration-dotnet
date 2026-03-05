-- =============================================================================
-- IBM Informix - Retail Order Management Schema
-- File: 01_schema.sql
-- Description: Table definitions (Informix-compatible)
--              VARCHAR max is 255; longer fields use LVARCHAR.
-- =============================================================================

-- Drop tables if they already exist (for re-runs)
DROP TABLE IF EXISTS audit_log;
DROP TABLE IF EXISTS sales;
DROP TABLE IF EXISTS order_items;
DROP TABLE IF EXISTS orders;
DROP TABLE IF EXISTS inventory;
DROP TABLE IF EXISTS promotions;
DROP TABLE IF EXISTS products;
DROP TABLE IF EXISTS categories;
DROP TABLE IF EXISTS employees;
DROP TABLE IF EXISTS customers;

-- -----------------------------------------------------------------------------
-- Customers table
-- -----------------------------------------------------------------------------
CREATE TABLE customers (
    customer_id     SERIAL          NOT NULL,
    first_name      VARCHAR(50)     NOT NULL,
    last_name       VARCHAR(50)     NOT NULL,
    email           VARCHAR(100)    NOT NULL UNIQUE,
    phone           VARCHAR(20),
    address         VARCHAR(200),
    city            VARCHAR(50),
    state           VARCHAR(50),
    zip_code        VARCHAR(10),
    country         VARCHAR(50)     DEFAULT 'USA',
    credit_limit    DECIMAL(12,2)   DEFAULT 1000.00,
    loyalty_points  INTEGER         DEFAULT 0,
    status          CHAR(1)         DEFAULT 'A',   -- A=Active, I=Inactive, S=Suspended
    created_date    DATE            DEFAULT TODAY,
    PRIMARY KEY (customer_id)
);

-- -----------------------------------------------------------------------------
-- Product Categories
-- -----------------------------------------------------------------------------
CREATE TABLE categories (
    category_id     SERIAL          NOT NULL,
    category_name   VARCHAR(100)    NOT NULL,
    parent_id       INTEGER,
    description     LVARCHAR(500),
    PRIMARY KEY (category_id),
    FOREIGN KEY (parent_id) REFERENCES categories(category_id)
);

-- -----------------------------------------------------------------------------
-- Products table
-- -----------------------------------------------------------------------------
CREATE TABLE products (
    product_id      SERIAL          NOT NULL,
    category_id     INTEGER         NOT NULL,
    product_code    VARCHAR(20)     NOT NULL UNIQUE,
    product_name    VARCHAR(200)    NOT NULL,
    description     LVARCHAR(1000),
    unit_price      DECIMAL(12,2)   NOT NULL,
    cost_price      DECIMAL(12,2)   NOT NULL,
    reorder_level   INTEGER         DEFAULT 10,
    status          CHAR(1)         DEFAULT 'A',   -- A=Active, D=Discontinued
    created_date    DATE            DEFAULT TODAY,
    PRIMARY KEY (product_id),
    FOREIGN KEY (category_id) REFERENCES categories(category_id)
);

-- -----------------------------------------------------------------------------
-- Inventory / Stock table
-- -----------------------------------------------------------------------------
CREATE TABLE inventory (
    inventory_id    SERIAL          NOT NULL,
    product_id      INTEGER         NOT NULL,
    warehouse_code  VARCHAR(10)     NOT NULL,
    quantity_on_hand    INTEGER     DEFAULT 0,
    quantity_reserved   INTEGER     DEFAULT 0,
    last_updated    DATETIME YEAR TO SECOND DEFAULT CURRENT YEAR TO SECOND,
    PRIMARY KEY (inventory_id),
    FOREIGN KEY (product_id) REFERENCES products(product_id),
    UNIQUE (product_id, warehouse_code)
);

-- -----------------------------------------------------------------------------
-- Orders table
-- -----------------------------------------------------------------------------
CREATE TABLE orders (
    order_id        SERIAL          NOT NULL,
    customer_id     INTEGER         NOT NULL,
    order_date      DATETIME YEAR TO SECOND DEFAULT CURRENT YEAR TO SECOND,
    required_date   DATE,
    shipped_date    DATETIME YEAR TO SECOND,
    status          VARCHAR(20)     DEFAULT 'PENDING',
                    -- PENDING, CONFIRMED, PROCESSING, SHIPPED, DELIVERED, CANCELLED
    payment_method  VARCHAR(20),    -- CREDIT, DEBIT, CASH, PAYPAL
    subtotal        DECIMAL(12,2)   DEFAULT 0.00,
    tax_amount      DECIMAL(12,2)   DEFAULT 0.00,
    discount_amount DECIMAL(12,2)   DEFAULT 0.00,
    shipping_cost   DECIMAL(10,2)   DEFAULT 0.00,
    total_amount    DECIMAL(12,2)   DEFAULT 0.00,
    notes           LVARCHAR(500),
    PRIMARY KEY (order_id),
    FOREIGN KEY (customer_id) REFERENCES customers(customer_id)
);

-- -----------------------------------------------------------------------------
-- Order Items / Order Details
-- -----------------------------------------------------------------------------
CREATE TABLE order_items (
    item_id         SERIAL          NOT NULL,
    order_id        INTEGER         NOT NULL,
    product_id      INTEGER         NOT NULL,
    quantity        INTEGER         NOT NULL,
    unit_price      DECIMAL(12,2)   NOT NULL,
    discount_pct    DECIMAL(5,2)    DEFAULT 0.00,
    line_total      DECIMAL(12,2)   NOT NULL,
    warehouse_code  VARCHAR(10),
    PRIMARY KEY (item_id),
    FOREIGN KEY (order_id) REFERENCES orders(order_id),
    FOREIGN KEY (product_id) REFERENCES products(product_id)
);

-- -----------------------------------------------------------------------------
-- Employees / Sales Representatives
-- -----------------------------------------------------------------------------
CREATE TABLE employees (
    employee_id     SERIAL          NOT NULL,
    manager_id      INTEGER,
    first_name      VARCHAR(50)     NOT NULL,
    last_name       VARCHAR(50)     NOT NULL,
    email           VARCHAR(100)    NOT NULL UNIQUE,
    department      VARCHAR(50),
    job_title       VARCHAR(100),
    hire_date       DATE,
    salary          DECIMAL(12,2),
    commission_pct  DECIMAL(5,2)    DEFAULT 0.00,
    status          CHAR(1)         DEFAULT 'A',
    PRIMARY KEY (employee_id),
    FOREIGN KEY (manager_id) REFERENCES employees(employee_id)
);

-- -----------------------------------------------------------------------------
-- Sales (links orders to employees for commission tracking)
-- -----------------------------------------------------------------------------
CREATE TABLE sales (
    sale_id         SERIAL          NOT NULL,
    order_id        INTEGER         NOT NULL,
    employee_id     INTEGER         NOT NULL,
    sale_date       DATE            DEFAULT TODAY,
    commission_amt  DECIMAL(12,2)   DEFAULT 0.00,
    PRIMARY KEY (sale_id),
    FOREIGN KEY (order_id) REFERENCES orders(order_id),
    FOREIGN KEY (employee_id) REFERENCES employees(employee_id)
);

-- -----------------------------------------------------------------------------
-- Audit Log table
-- -----------------------------------------------------------------------------
CREATE TABLE audit_log (
    log_id          SERIAL          NOT NULL,
    table_name      VARCHAR(50)     NOT NULL,
    record_id       INTEGER         NOT NULL,
    action          VARCHAR(10)     NOT NULL,   -- INSERT, UPDATE, DELETE
    old_value       LVARCHAR(2000),
    new_value       LVARCHAR(2000),
    changed_by      VARCHAR(50),
    changed_at      DATETIME YEAR TO SECOND DEFAULT CURRENT YEAR TO SECOND,
    PRIMARY KEY (log_id)
);

-- -----------------------------------------------------------------------------
-- Promotions / Discount rules
-- -----------------------------------------------------------------------------
CREATE TABLE promotions (
    promo_id        SERIAL          NOT NULL,
    promo_code      VARCHAR(20)     NOT NULL UNIQUE,
    description     VARCHAR(200),
    discount_type   CHAR(1)         NOT NULL,   -- P=Percent, A=Amount
    discount_value  DECIMAL(10,2)   NOT NULL,
    min_order_amt   DECIMAL(12,2)   DEFAULT 0.00,
    start_date      DATE            NOT NULL,
    end_date        DATE            NOT NULL,
    max_uses        INTEGER         DEFAULT 0,   -- 0 = unlimited
    times_used      INTEGER         DEFAULT 0,
    status          CHAR(1)         DEFAULT 'A',
    PRIMARY KEY (promo_id)
);

-- -----------------------------------------------------------------------------
-- Indexes for performance
-- -----------------------------------------------------------------------------
CREATE INDEX idx_orders_customer   ON orders(customer_id);
CREATE INDEX idx_orders_status     ON orders(status);
CREATE INDEX idx_orders_date       ON orders(order_date);
CREATE INDEX idx_items_order       ON order_items(order_id);
CREATE INDEX idx_items_product     ON order_items(product_id);
CREATE INDEX idx_inventory_product ON inventory(product_id);
CREATE INDEX idx_audit_table       ON audit_log(table_name, record_id);
