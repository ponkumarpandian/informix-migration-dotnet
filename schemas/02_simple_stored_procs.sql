-- =============================================================================
-- IBM Informix - Simple Stored Procedures
-- File: 02_simple_stored_procs.sql
-- Description: Basic CRUD and lookup stored procedures
-- =============================================================================


-- -----------------------------------------------------------------------------
-- SP 1: Get Customer by ID
-- Simple SELECT with single parameter
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_get_customer(p_customer_id INTEGER)
    RETURNING INTEGER, VARCHAR(50), VARCHAR(50), VARCHAR(100),
              VARCHAR(20), VARCHAR(200), CHAR(1), DECIMAL(12,2), INTEGER;

    DEFINE v_customer_id    INTEGER;
    DEFINE v_first_name     VARCHAR(50);
    DEFINE v_last_name      VARCHAR(50);
    DEFINE v_email          VARCHAR(100);
    DEFINE v_phone          VARCHAR(20);
    DEFINE v_address        VARCHAR(200);
    DEFINE v_status         CHAR(1);
    DEFINE v_credit_limit   DECIMAL(12,2);
    DEFINE v_loyalty_pts    INTEGER;

    SELECT
        customer_id,
        first_name,
        last_name,
        email,
        phone,
        address || ', ' || city || ', ' || state || ' ' || zip_code,
        status,
        credit_limit,
        loyalty_points
    INTO
        v_customer_id, v_first_name, v_last_name, v_email,
        v_phone, v_address, v_status, v_credit_limit, v_loyalty_pts
    FROM customers
    WHERE customer_id = p_customer_id;

    RETURN v_customer_id, v_first_name, v_last_name, v_email,
           v_phone, v_address, v_status, v_credit_limit, v_loyalty_pts;

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 2: Add New Customer
-- Simple INSERT with validation
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_add_customer(
    p_first_name    VARCHAR(50),
    p_last_name     VARCHAR(50),
    p_email         VARCHAR(100),
    p_phone         VARCHAR(20),
    p_address       VARCHAR(200),
    p_city          VARCHAR(50),
    p_state         VARCHAR(50),
    p_zip           VARCHAR(10),
    p_country       VARCHAR(50)
)
RETURNING INTEGER;

    DEFINE v_new_id     INTEGER;
    DEFINE v_count      INTEGER;

    -- Check for duplicate email
    SELECT COUNT(*) INTO v_count
    FROM customers
    WHERE email = p_email;

    IF v_count > 0 THEN
        RAISE EXCEPTION -746, 0, 'Email address already exists for another customer.';
    END IF

    -- Validate required fields
    IF p_first_name IS NULL OR LENGTH(TRIM(p_first_name)) = 0 THEN
        RAISE EXCEPTION -746, 0, 'First name is required.';
    END IF

    IF p_email IS NULL OR LENGTH(TRIM(p_email)) = 0 THEN
        RAISE EXCEPTION -746, 0, 'Email address is required.';
    END IF

    INSERT INTO customers (
        first_name, last_name, email, phone,
        address, city, state, zip_code, country,
        credit_limit, loyalty_points, status, created_date
    ) VALUES (
        p_first_name, p_last_name, p_email, p_phone,
        p_address, p_city, p_state, p_zip,
        NVL(p_country, 'USA'),
        1000.00, 0, 'A', TODAY
    );

    -- Get the newly inserted ID (Informix serial)
    SELECT MAX(customer_id) INTO v_new_id
    FROM customers
    WHERE email = p_email;

    RETURN v_new_id;

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 3: Update Customer Status
-- Simple UPDATE procedure
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_update_customer_status(
    p_customer_id   INTEGER,
    p_new_status    CHAR(1),
    p_changed_by    VARCHAR(50)
)
RETURNING INTEGER;

    DEFINE v_old_status CHAR(1);
    DEFINE v_rows_affected INTEGER;

    -- Validate status value
    IF p_new_status NOT IN ('A', 'I', 'S') THEN
        RAISE EXCEPTION -746, 0, 'Invalid status. Must be A (Active), I (Inactive), or S (Suspended).';
    END IF

    -- Get current status for audit
    SELECT status INTO v_old_status
    FROM customers
    WHERE customer_id = p_customer_id;

    IF SQLCODE <> 0 THEN
        RAISE EXCEPTION -746, 0, 'Customer not found.';
    END IF

    -- Perform the update
    UPDATE customers
    SET status = p_new_status
    WHERE customer_id = p_customer_id;

    LET v_rows_affected = DBINFO('sqlca.sqlerrd2');

    -- Write to audit log
    INSERT INTO audit_log (table_name, record_id, action, old_value, new_value, changed_by)
    VALUES ('customers', p_customer_id, 'UPDATE',
            'status=' || v_old_status,
            'status=' || p_new_status,
            p_changed_by);

    RETURN v_rows_affected;

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 4: Get Product Stock Level
-- Lookup with JOIN across two tables
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_get_stock(p_product_id INTEGER)
    RETURNING VARCHAR(20), VARCHAR(200), VARCHAR(10), INTEGER, INTEGER;

    DEFINE v_code       VARCHAR(20);
    DEFINE v_name       VARCHAR(200);
    DEFINE v_warehouse  VARCHAR(10);
    DEFINE v_on_hand    INTEGER;
    DEFINE v_available  INTEGER;

    FOREACH
        SELECT
            p.product_code,
            p.product_name,
            i.warehouse_code,
            i.quantity_on_hand,
            i.quantity_on_hand - i.quantity_reserved
        INTO
            v_code, v_name, v_warehouse, v_on_hand, v_available
        FROM products p
        JOIN inventory i ON p.product_id = i.product_id
        WHERE p.product_id = p_product_id
        ORDER BY i.warehouse_code

        RETURN v_code, v_name, v_warehouse, v_on_hand, v_available WITH RESUME;
    END FOREACH

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 5: Add or Update Inventory
-- Demonstrates UPSERT pattern (INSERT or UPDATE)
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_upsert_inventory(
    p_product_id    INTEGER,
    p_warehouse     VARCHAR(10),
    p_quantity      INTEGER
)
RETURNING INTEGER;

    DEFINE v_existing_id    INTEGER;
    DEFINE v_result         INTEGER;

    -- Check if inventory record exists
    SELECT inventory_id INTO v_existing_id
    FROM inventory
    WHERE product_id = p_product_id
      AND warehouse_code = p_warehouse;

    IF SQLCODE = 100 THEN
        -- No record => INSERT
        INSERT INTO inventory (product_id, warehouse_code, quantity_on_hand,
                               quantity_reserved, last_updated)
        VALUES (p_product_id, p_warehouse, p_quantity, 0,
                CURRENT YEAR TO SECOND);
        LET v_result = 1; -- Inserted
    ELSE
        -- Record exists => UPDATE
        UPDATE inventory
        SET quantity_on_hand = quantity_on_hand + p_quantity,
            last_updated     = CURRENT YEAR TO SECOND
        WHERE product_id     = p_product_id
          AND warehouse_code = p_warehouse;
        LET v_result = 2; -- Updated
    END IF

    RETURN v_result;

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 6: Get Orders by Customer (with date filter)
-- Demonstrates optional parameter pattern using default sentinel
-- p_days = 0 means no date filter; otherwise filter last N days
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_get_customer_orders(
    p_customer_id   INTEGER,
    p_days          INTEGER     DEFAULT 0,
    p_status        VARCHAR(20) DEFAULT NULL
)
    RETURNING INTEGER, DATETIME YEAR TO SECOND, VARCHAR(20),
              DECIMAL(12,2), DECIMAL(12,2);

    DEFINE v_order_id   INTEGER;
    DEFINE v_order_date DATETIME YEAR TO SECOND;
    DEFINE v_status     VARCHAR(20);
    DEFINE v_total      DECIMAL(12,2);
    DEFINE v_subtotal   DECIMAL(12,2);

    FOREACH
        SELECT  o.order_id,
                o.order_date,
                o.status,
                o.total_amount,
                o.subtotal
        INTO    v_order_id, v_order_date, v_status, v_total, v_subtotal
        FROM    orders o
        WHERE   o.customer_id = p_customer_id
          AND   (p_days = 0 OR o.order_date >= CURRENT - p_days UNITS DAY)
          AND   (p_status IS NULL OR o.status = p_status)
        ORDER BY o.order_date DESC

        RETURN v_order_id, v_order_date, v_status, v_total, v_subtotal
        WITH RESUME;
    END FOREACH

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 7: Delete Cancelled Orders older than N days
-- Demonstrates DELETE with business logic guard
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_purge_cancelled_orders(
    p_older_than_days   INTEGER,
    p_changed_by        VARCHAR(50)
)
RETURNING INTEGER;

    DEFINE v_deleted_count  INTEGER;

    -- Safety: require at least 30 days
    IF p_older_than_days < 30 THEN
        RAISE EXCEPTION -746, 0,
            'Purge window must be at least 30 days to prevent accidental deletion.';
    END IF

    -- Log before deleting
    INSERT INTO audit_log (table_name, record_id, action, old_value, new_value, changed_by)
    SELECT 'orders', order_id, 'DELETE',
           'status=CANCELLED,total=' || total_amount,
           'PURGED', p_changed_by
    FROM   orders
    WHERE  status = 'CANCELLED'
      AND  order_date < CURRENT - p_older_than_days UNITS DAY;

    -- Delete child rows first (referential integrity)
    DELETE FROM order_items
    WHERE order_id IN (
        SELECT order_id FROM orders
        WHERE  status = 'CANCELLED'
          AND  order_date < CURRENT - p_older_than_days UNITS DAY
    );

    DELETE FROM orders
    WHERE  status = 'CANCELLED'
      AND  order_date < CURRENT - p_older_than_days UNITS DAY;

    LET v_deleted_count = DBINFO('sqlca.sqlerrd2');

    RETURN v_deleted_count;

END PROCEDURE;
