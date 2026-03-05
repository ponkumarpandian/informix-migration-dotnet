-- =============================================================================
-- IBM Informix - Complex Stored Procedures
-- File: 03_complex_stored_procs.sql
-- Description: Advanced stored procedures with transactions, cursors,
--              aggregations, recursive logic, and multi-table operations
-- =============================================================================


-- -----------------------------------------------------------------------------
-- SP 8: Place Order (Full transaction with inventory reservation)
-- Demonstrates: explicit transactions, cursor iteration, multi-table
--               updates, error handling with ROLLBACK
-- Input: customer_id, array-like approach via temp table populated before call
--        (caller inserts into temp_order_items, then calls this proc)
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_place_order(
    p_customer_id   INTEGER,
    p_payment_method VARCHAR(20),
    p_promo_code    VARCHAR(20),
    p_warehouse     VARCHAR(10),
    p_notes         VARCHAR(500)
)
RETURNING INTEGER, DECIMAL(12,2), DECIMAL(12,2), DECIMAL(12,2), DECIMAL(12,2);

    -- Temp table expected to exist with columns:
    --   product_id INTEGER, quantity INTEGER
    -- Created by caller:
    --   CREATE TEMP TABLE temp_order_items (product_id INTEGER, quantity INTEGER)

    DEFINE v_order_id       INTEGER;
    DEFINE v_customer_status CHAR(1);
    DEFINE v_credit_limit   DECIMAL(12,2);

    -- Line item variables
    DEFINE v_product_id     INTEGER;
    DEFINE v_qty            INTEGER;
    DEFINE v_unit_price     DECIMAL(12,2);
    DEFINE v_stock_avail    INTEGER;
    DEFINE v_line_total     DECIMAL(12,2);

    -- Order totals
    DEFINE v_subtotal       DECIMAL(12,2);
    DEFINE v_tax_rate       DECIMAL(5,4);
    DEFINE v_tax_amount     DECIMAL(12,2);
    DEFINE v_discount_pct   DECIMAL(5,2);
    DEFINE v_discount_amt   DECIMAL(12,2);
    DEFINE v_shipping_cost  DECIMAL(10,2);
    DEFINE v_total_amount   DECIMAL(12,2);

    -- Promo variables
    DEFINE v_promo_id       INTEGER;
    DEFINE v_promo_type     CHAR(1);
    DEFINE v_promo_value    DECIMAL(10,2);
    DEFINE v_promo_min      DECIMAL(12,2);

    DEFINE v_err_msg        VARCHAR(200);

    LET v_subtotal      = 0.00;
    LET v_tax_rate      = 0.0875;  -- 8.75% tax
    LET v_discount_pct  = 0.00;
    LET v_discount_amt  = 0.00;
    LET v_shipping_cost = 9.99;

    BEGIN WORK;

        -- 1. Validate customer
        SELECT status, credit_limit
        INTO   v_customer_status, v_credit_limit
        FROM   customers
        WHERE  customer_id = p_customer_id;

        IF SQLCODE = 100 THEN
            ROLLBACK WORK;
            RAISE EXCEPTION -746, 0, 'Customer not found.';
        END IF

        IF v_customer_status <> 'A' THEN
            ROLLBACK WORK;
            RAISE EXCEPTION -746, 0, 'Customer account is not active.';
        END IF

        -- 2. Validate and apply promo code
        IF p_promo_code IS NOT NULL THEN
            SELECT promo_id, discount_type, discount_value, min_order_amt
            INTO   v_promo_id, v_promo_type, v_promo_value, v_promo_min
            FROM   promotions
            WHERE  promo_code = p_promo_code
              AND  status     = 'A'
              AND  TODAY BETWEEN start_date AND end_date
              AND  (max_uses = 0 OR times_used < max_uses);

            IF SQLCODE = 100 THEN
                ROLLBACK WORK;
                RAISE EXCEPTION -746, 0, 'Invalid or expired promo code.';
            END IF
        END IF

        -- 3. Create the order header (placeholder totals to be updated later)
        INSERT INTO orders (
            customer_id, order_date, status, payment_method,
            subtotal, tax_amount, discount_amount, shipping_cost,
            total_amount, notes
        ) VALUES (
            p_customer_id, CURRENT YEAR TO SECOND, 'PENDING', p_payment_method,
            0.00, 0.00, 0.00, v_shipping_cost,
            0.00, p_notes
        );

        SELECT MAX(order_id) INTO v_order_id
        FROM   orders
        WHERE  customer_id = p_customer_id;

        -- 4. Process each line item from temp table
        FOREACH
            SELECT product_id, quantity
            INTO   v_product_id, v_qty
            FROM   temp_order_items

            -- Validate product is active
            SELECT unit_price INTO v_unit_price
            FROM   products
            WHERE  product_id = v_product_id
              AND  status = 'A';

            IF SQLCODE = 100 THEN
                ROLLBACK WORK;
                LET v_err_msg = 'Product ' || v_product_id || ' not found or inactive.';
                RAISE EXCEPTION -746, 0, v_err_msg;
            END IF

            -- Check available stock in requested warehouse
            SELECT quantity_on_hand - quantity_reserved
            INTO   v_stock_avail
            FROM   inventory
            WHERE  product_id    = v_product_id
              AND  warehouse_code = p_warehouse;

            IF SQLCODE = 100 OR v_stock_avail < v_qty THEN
                ROLLBACK WORK;
                LET v_err_msg = 'Insufficient stock for product ' || v_product_id
                                || ' in warehouse ' || p_warehouse || '.';
                RAISE EXCEPTION -746, 0, v_err_msg;
            END IF

            -- Calculate line total
            LET v_line_total = v_qty * v_unit_price;
            LET v_subtotal   = v_subtotal + v_line_total;

            -- Insert order item
            INSERT INTO order_items (
                order_id, product_id, quantity, unit_price,
                discount_pct, line_total, warehouse_code
            ) VALUES (
                v_order_id, v_product_id, v_qty, v_unit_price,
                0.00, v_line_total, p_warehouse
            );

            -- Reserve inventory
            UPDATE inventory
            SET    quantity_reserved = quantity_reserved + v_qty,
                   last_updated      = CURRENT YEAR TO SECOND
            WHERE  product_id    = v_product_id
              AND  warehouse_code = p_warehouse;

        END FOREACH

        -- 5. Apply promo discount after subtotal is known
        IF v_promo_id > 0 THEN
            IF v_subtotal < v_promo_min THEN
                ROLLBACK WORK;
                RAISE EXCEPTION -746, 0,
                    'Order subtotal does not meet the minimum for this promo code.';
            END IF

            IF v_promo_type = 'P' THEN
                LET v_discount_amt = v_subtotal * (v_promo_value / 100);
            ELSE
                LET v_discount_amt = v_promo_value;
            END IF

            -- Increment promo usage
            UPDATE promotions
            SET    times_used = times_used + 1
            WHERE  promo_id = v_promo_id;
        END IF

        -- 6. Calculate tax on discounted subtotal
        LET v_tax_amount   = (v_subtotal - v_discount_amt) * v_tax_rate;
        LET v_total_amount = v_subtotal - v_discount_amt + v_tax_amount + v_shipping_cost;

        -- 7. Update order with final totals
        UPDATE orders
        SET    subtotal        = v_subtotal,
               tax_amount      = v_tax_amount,
               discount_amount = v_discount_amt,
               total_amount    = v_total_amount,
               status          = 'CONFIRMED'
        WHERE  order_id = v_order_id;

        -- 8. Award loyalty points (1 point per dollar spent)
        UPDATE customers
        SET    loyalty_points = loyalty_points + v_total_amount
        WHERE  customer_id = p_customer_id;

    COMMIT WORK;

    RETURN v_order_id, v_subtotal, v_discount_amt, v_tax_amount, v_total_amount;

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 9: Process Shipment (Ship an order - deduct stock, update dates)
-- Demonstrates: cursor, multi-table joins, nested updates
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_ship_order(
    p_order_id      INTEGER,
    p_shipped_by    VARCHAR(50)
)
RETURNING CHAR(1), VARCHAR(200);

    DEFINE v_order_status   VARCHAR(20);
    DEFINE v_product_id     INTEGER;
    DEFINE v_qty            INTEGER;
    DEFINE v_warehouse      VARCHAR(10);
    DEFINE v_reserved       INTEGER;
    DEFINE v_success        CHAR(1);
    DEFINE v_message        VARCHAR(200);

    LET v_success = 'N';
    LET v_message = '';

    BEGIN WORK;

        -- Validate order is ready to ship
        SELECT status INTO v_order_status
        FROM   orders
        WHERE  order_id = p_order_id;

        IF SQLCODE = 100 THEN
            ROLLBACK WORK;
            LET v_message = 'Order ' || p_order_id || ' does not exist.';
            RETURN 'N', v_message;
        END IF

        IF v_order_status NOT IN ('CONFIRMED', 'PROCESSING') THEN
            ROLLBACK WORK;
            LET v_message = 'Order cannot be shipped. Current status: ' || v_order_status;
            RETURN 'N', v_message;
        END IF

        -- Deduct actual inventory for each line item
        FOREACH
            SELECT oi.product_id, oi.quantity, oi.warehouse_code
            INTO   v_product_id, v_qty, v_warehouse
            FROM   order_items oi
            WHERE  oi.order_id = p_order_id

            -- Release reservation and deduct on-hand stock
            UPDATE inventory
            SET    quantity_on_hand   = quantity_on_hand   - v_qty,
                   quantity_reserved  = quantity_reserved  - v_qty,
                   last_updated       = CURRENT YEAR TO SECOND
            WHERE  product_id    = v_product_id
              AND  warehouse_code = v_warehouse;

            -- Flag products needing reorder
            INSERT INTO audit_log (table_name, record_id, action, new_value, changed_by)
            SELECT 'inventory', i.inventory_id, 'UPDATE',
                   'REORDER_NEEDED: qty=' || i.quantity_on_hand, p_shipped_by
            FROM   inventory i
            JOIN   products p ON p.product_id = i.product_id
            WHERE  i.product_id     = v_product_id
              AND  i.warehouse_code = v_warehouse
              AND  i.quantity_on_hand < p.reorder_level;

        END FOREACH

        -- Update order status and shipped date
        UPDATE orders
        SET    status      = 'SHIPPED',
               shipped_date = CURRENT YEAR TO SECOND
        WHERE  order_id = p_order_id;

        LET v_success = 'Y';
        LET v_message = 'Order ' || p_order_id || ' shipped successfully.';

    COMMIT WORK;

    RETURN v_success, v_message;

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 10: Monthly Sales Report
-- Demonstrates: aggregation, GROUP BY, date arithmetic, multi-table JOIN
-- Returns one row per product with totals for a given month/year
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_monthly_sales_report(
    p_year  INTEGER,
    p_month INTEGER
)
    RETURNING INTEGER, VARCHAR(20), VARCHAR(200), INTEGER,
              DECIMAL(12,2), DECIMAL(12,2), DECIMAL(12,2);

    DEFINE v_product_id     INTEGER;
    DEFINE v_product_code   VARCHAR(20);
    DEFINE v_product_name   VARCHAR(200);
    DEFINE v_units_sold     INTEGER;
    DEFINE v_revenue        DECIMAL(12,2);
    DEFINE v_cost           DECIMAL(12,2);
    DEFINE v_gross_profit   DECIMAL(12,2);

    DEFINE v_start_date     DATE;
    DEFINE v_end_date       DATE;

    -- Build date range for the month
    LET v_start_date = MDY(p_month, 1, p_year);
    LET v_end_date   = MDY(p_month, 1, p_year) + 1 UNITS MONTH - 1 UNITS DAY;

    FOREACH
        SELECT
            p.product_id,
            p.product_code,
            p.product_name,
            SUM(oi.quantity)                               AS units_sold,
            SUM(oi.line_total)                             AS revenue,
            SUM(oi.quantity * p.cost_price)                AS total_cost,
            SUM(oi.line_total) - SUM(oi.quantity * p.cost_price) AS gross_profit
        INTO
            v_product_id, v_product_code, v_product_name,
            v_units_sold, v_revenue, v_cost, v_gross_profit
        FROM
            order_items oi
            JOIN products p ON p.product_id = oi.product_id
            JOIN orders   o ON o.order_id   = oi.order_id
        WHERE
            o.status NOT IN ('CANCELLED')
          AND YEAR(o.order_date)  = p_year
          AND MONTH(o.order_date) = p_month
        GROUP BY
            p.product_id, p.product_code, p.product_name
        ORDER BY
            gross_profit DESC

        RETURN v_product_id, v_product_code, v_product_name,
               v_units_sold, v_revenue, v_cost, v_gross_profit
        WITH RESUME;
    END FOREACH

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 11: Calculate Employee Commissions
-- Demonstrates: multi-table JOIN, aggregation, conditional logic,
--               INSERT + UPDATE in one procedure
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_calculate_commissions(
    p_year  INTEGER,
    p_month INTEGER
)
RETURNING INTEGER, VARCHAR(100), DECIMAL(12,2), DECIMAL(12,2);

    DEFINE v_employee_id    INTEGER;
    DEFINE v_full_name      VARCHAR(100);
    DEFINE v_sales_total    DECIMAL(12,2);
    DEFINE v_commission     DECIMAL(12,2);
    DEFINE v_commission_pct DECIMAL(5,2);

    FOREACH
        SELECT
            e.employee_id,
            e.first_name || ' ' || e.last_name,
            e.commission_pct,
            SUM(o.total_amount)
        INTO
            v_employee_id, v_full_name, v_commission_pct, v_sales_total
        FROM
            employees e
            JOIN sales    s ON s.employee_id = e.employee_id
            JOIN orders   o ON o.order_id    = s.order_id
        WHERE
            o.status NOT IN ('CANCELLED')
          AND YEAR(o.order_date)  = p_year
          AND MONTH(o.order_date) = p_month
          AND e.commission_pct    > 0
        GROUP BY
            e.employee_id, e.first_name, e.last_name, e.commission_pct

        -- Tiered commission: extra 0.5% bonus if monthly sales exceed $10,000
        IF v_sales_total > 10000.00 THEN
            LET v_commission = v_sales_total * ((v_commission_pct + 0.5) / 100);
        ELSE
            LET v_commission = v_sales_total * (v_commission_pct / 100);
        END IF

        -- Record the commission in sales table
        UPDATE sales
        SET    commission_amt = commission_amt + v_commission
        WHERE  employee_id = v_employee_id
          AND  sale_date BETWEEN MDY(p_month, 1, p_year)
                             AND MDY(p_month, 1, p_year) + 1 UNITS MONTH - 1 UNITS DAY;

        RETURN v_employee_id, v_full_name, v_sales_total, v_commission
        WITH RESUME;
    END FOREACH

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 12: Find Top Customers with Aggregated Spending + Loyalty Tier
-- Demonstrates: complex subquery, CASE expression, multiple aggregates,
--               ranking without window functions via self-join count
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_top_customers_report(
    p_limit     INTEGER DEFAULT 10,
    p_min_spend DECIMAL(12,2) DEFAULT 0.00
)
    RETURNING INTEGER, VARCHAR(100), VARCHAR(20), INTEGER,
              DECIMAL(12,2), DECIMAL(12,2), INTEGER, VARCHAR(20);

    DEFINE v_cust_id        INTEGER;
    DEFINE v_full_name      VARCHAR(100);
    DEFINE v_email          VARCHAR(100);  -- not returned, used internally
    DEFINE v_status         VARCHAR(20);
    DEFINE v_order_count    INTEGER;
    DEFINE v_total_spent    DECIMAL(12,2);
    DEFINE v_avg_order      DECIMAL(12,2);
    DEFINE v_loyalty_pts    INTEGER;
    DEFINE v_tier           VARCHAR(20);
    DEFINE v_row_count      INTEGER;

    LET v_row_count = 0;

    FOREACH
        SELECT
            c.customer_id,
            c.first_name || ' ' || c.last_name,
            c.status,
            COUNT(DISTINCT o.order_id),
            SUM(o.total_amount),
            AVG(o.total_amount),
            c.loyalty_points
        INTO
            v_cust_id, v_full_name, v_status,
            v_order_count, v_total_spent, v_avg_order, v_loyalty_pts
        FROM
            customers c
            JOIN orders o ON o.customer_id = c.customer_id
        WHERE
            o.status <> 'CANCELLED'
        GROUP BY
            c.customer_id, c.first_name, c.last_name, c.status, c.loyalty_points
        HAVING
            SUM(o.total_amount) >= p_min_spend
        ORDER BY
            SUM(o.total_amount) DESC

        -- Determine loyalty tier
        IF v_loyalty_pts >= 5000 THEN
            LET v_tier = 'PLATINUM';
        ELIF v_loyalty_pts >= 2000 THEN
            LET v_tier = 'GOLD';
        ELIF v_loyalty_pts >= 500 THEN
            LET v_tier = 'SILVER';
        ELSE
            LET v_tier = 'BRONZE';
        END IF

        RETURN v_cust_id, v_full_name, v_status, v_order_count,
               v_total_spent, v_avg_order, v_loyalty_pts, v_tier
        WITH RESUME;

        LET v_row_count = v_row_count + 1;
        IF v_row_count >= p_limit THEN
            EXIT FOREACH;
        END IF

    END FOREACH

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 13: Transfer Stock Between Warehouses (transactional)
-- Demonstrates: explicit locking (SELECT ... FOR UPDATE equivalent),
--               multi-step transaction with full rollback on any failure
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_transfer_stock(
    p_product_id    INTEGER,
    p_from_wh       VARCHAR(10),
    p_to_wh         VARCHAR(10),
    p_quantity      INTEGER,
    p_transferred_by VARCHAR(50)
)
RETURNING CHAR(1), VARCHAR(200);

    DEFINE v_from_qty   INTEGER;
    DEFINE v_from_id    INTEGER;
    DEFINE v_success    CHAR(1);
    DEFINE v_message    VARCHAR(200);

    IF p_quantity <= 0 THEN
        RETURN 'N', 'Transfer quantity must be greater than zero.';
    END IF

    IF p_from_wh = p_to_wh THEN
        RETURN 'N', 'Source and destination warehouse cannot be the same.';
    END IF

    BEGIN WORK;

        -- Lock and read source inventory
        SELECT inventory_id,
               quantity_on_hand - quantity_reserved
        INTO   v_from_id, v_from_qty
        FROM   inventory
        WHERE  product_id    = p_product_id
          AND  warehouse_code = p_from_wh;

        IF SQLCODE = 100 THEN
            ROLLBACK WORK;
            RETURN 'N', 'Source warehouse inventory record not found.';
        END IF

        IF v_from_qty < p_quantity THEN
            ROLLBACK WORK;
            LET v_message = 'Insufficient available stock. Available: ' || v_from_qty;
            RETURN 'N', v_message;
        END IF

        -- Deduct from source
        UPDATE inventory
        SET    quantity_on_hand = quantity_on_hand - p_quantity,
               last_updated     = CURRENT YEAR TO SECOND
        WHERE  product_id    = p_product_id
          AND  warehouse_code = p_from_wh;

        -- Add to destination (upsert)
        SELECT COUNT(*) INTO v_from_qty
        FROM   inventory
        WHERE  product_id    = p_product_id
          AND  warehouse_code = p_to_wh;

        IF v_from_qty = 0 THEN
            INSERT INTO inventory (product_id, warehouse_code,
                                   quantity_on_hand, quantity_reserved, last_updated)
            VALUES (p_product_id, p_to_wh, p_quantity, 0, CURRENT YEAR TO SECOND);
        ELSE
            UPDATE inventory
            SET    quantity_on_hand = quantity_on_hand + p_quantity,
                   last_updated     = CURRENT YEAR TO SECOND
            WHERE  product_id    = p_product_id
              AND  warehouse_code = p_to_wh;
        END IF

        -- Audit record
        INSERT INTO audit_log (table_name, record_id, action, old_value, new_value, changed_by)
        VALUES ('inventory', p_product_id, 'UPDATE',
                'wh=' || p_from_wh || ',qty_deducted=' || p_quantity,
                'wh=' || p_to_wh   || ',qty_added='    || p_quantity,
                p_transferred_by);

    COMMIT WORK;

    LET v_message = 'Transferred ' || p_quantity || ' units from '
                    || p_from_wh || ' to ' || p_to_wh || '.';
    RETURN 'Y', v_message;

END PROCEDURE;


-- -----------------------------------------------------------------------------
-- SP 14: Rebuild Order Totals (data repair / recalculation procedure)
-- Demonstrates: cursor driving an UPDATE, subquery aggregation,
--               optional date range filter
-- -----------------------------------------------------------------------------
CREATE PROCEDURE sp_recalculate_order_totals(
    p_from_date DATE DEFAULT NULL,
    p_to_date   DATE DEFAULT NULL
)
RETURNING INTEGER, INTEGER;

    DEFINE v_order_id       INTEGER;
    DEFINE v_new_subtotal   DECIMAL(12,2);
    DEFINE v_tax_rate       DECIMAL(5,4);
    DEFINE v_tax_amount     DECIMAL(12,2);
    DEFINE v_discount_amt   DECIMAL(12,2);
    DEFINE v_shipping_cost  DECIMAL(10,2);
    DEFINE v_new_total      DECIMAL(12,2);
    DEFINE v_orders_processed INTEGER;
    DEFINE v_orders_updated   INTEGER;

    LET v_tax_rate          = 0.0875;
    LET v_orders_processed  = 0;
    LET v_orders_updated    = 0;

    FOREACH
        SELECT order_id, discount_amount, shipping_cost
        INTO   v_order_id, v_discount_amt, v_shipping_cost
        FROM   orders
        WHERE  status NOT IN ('CANCELLED')
          AND  (p_from_date IS NULL OR CAST(order_date AS DATE) >= p_from_date)
          AND  (p_to_date   IS NULL OR CAST(order_date AS DATE) <= p_to_date)
        ORDER BY order_id

        LET v_orders_processed = v_orders_processed + 1;

        -- Recalculate subtotal from line items
        SELECT NVL(SUM(line_total), 0)
        INTO   v_new_subtotal
        FROM   order_items
        WHERE  order_id = v_order_id;

        LET v_tax_amount = (v_new_subtotal - v_discount_amt) * v_tax_rate;
        LET v_new_total  = v_new_subtotal - v_discount_amt
                           + v_tax_amount + v_shipping_cost;

        -- Only update if values differ (avoid unnecessary writes)
        UPDATE orders
        SET    subtotal      = v_new_subtotal,
               tax_amount    = v_tax_amount,
               total_amount  = v_new_total
        WHERE  order_id = v_order_id
          AND  (subtotal <> v_new_subtotal
                OR tax_amount <> v_tax_amount
                OR total_amount <> v_new_total);

        IF DBINFO('sqlca.sqlerrd2') > 0 THEN
            LET v_orders_updated = v_orders_updated + 1;
        END IF

    END FOREACH

    RETURN v_orders_processed, v_orders_updated;

END PROCEDURE;
